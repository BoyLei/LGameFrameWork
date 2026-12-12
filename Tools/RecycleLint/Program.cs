using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Standalone Roslyn check: no Unity launch, runtime dependency or NuGet download.
string root = Path.GetFullPath(args[0]);
RuleConfig config;
try
{
    config = RuleConfig.Read(args[1]);
}
catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
{
    Console.Error.WriteLine($"RecycleLint 配置错误：{args[1]}：{exception.Message}");
    return 2;
}

LeaseRule rule = config.Rules.OnRelease;
bool listMembers = args.Contains("--list-members");
if (!listMembers && (!config.Enabled || !rule.Enabled))
{
    Console.WriteLine(config.Enabled
        ? "RecycleLint: OnRelease 规则已关闭，未执行该检查。"
        : "RecycleLint: 总开关已关闭，未执行检查。");
    return 0;
}

bool fix = !listMembers && rule.AutoFix && args.Contains("--fix");
string changes = args.Skip(2).FirstOrDefault(arg => arg is not "--fix" and not "--list-members");
HashSet<string> selected = changes == null ? null : File.ReadAllText(changes)
    .Split('\0', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
string[] scopes = ["Assets/Game/Runtime", "Assets/LGameFramework/Runtime", "Assets/LGameFramework/AddressableResources-Source/Runtime"];
IEnumerable<string> paths = scopes.SelectMany(scope => Directory.Exists(Path.Combine(root, scope))
    ? Directory.EnumerateFiles(Path.Combine(root, scope), "*.cs", SearchOption.AllDirectories) : []);
SyntaxTree[] trees = paths.Order(StringComparer.Ordinal).Select(path =>
    CSharpSyntaxTree.ParseText(File.ReadAllText(path), new CSharpParseOptions(LanguageVersion.CSharp9), path)).ToArray();

string platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");
CSharpCompilation compilation = CSharpCompilation.Create("RecycleLint", trees,
    platformAssemblies.Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)),
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
INamedTypeSymbol recycle = compilation.GetTypeByMetadataName("LGameFramework.Core.IRecycle");
if (recycle == null)
{
    Console.Error.WriteLine("RecycleLint: 无法解析 LGameFramework.Core.IRecycle，检查未完成。");
    return 2;
}

INamedTypeSymbol factoryObject = compilation.GetTypeByMetadataName("LGameFramework.Core.IFactoryObject");
ISymbol interfaceInUse = recycle.GetMembers("IsInUse").Single();
var edits = new Dictionary<SyntaxTree, SortedDictionary<int, List<string>>>();
var scanned = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
var inventory = new List<MemberEntry>();
int errors = 0;
int types = 0;
int fixes = 0;
foreach (SyntaxTree tree in trees)
{
    string path = Relative(tree);
    foreach (Diagnostic diagnostic in tree.GetDiagnostics().Where(item => item.Severity == DiagnosticSeverity.Error))
    {
        if (selected == null || selected.Contains(path))
        {
            Console.Error.WriteLine(diagnostic);
            errors++;
        }
    }

    var model = compilation.GetSemanticModel(tree);
    foreach (TypeDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
    {
        if (model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type ||
            type.TypeKind == TypeKind.Interface || !type.AllInterfaces.Any(item => Same(item, recycle)) || !scanned.Add(type))
        {
            continue;
        }

        INamedTypeSymbol[] chain = TypeChain(type).ToArray();
        if (selected != null && !chain.SelectMany(item => item.DeclaringSyntaxReferences)
                .Any(syntax => selected.Contains(Relative(syntax.SyntaxTree))) &&
            !chain.Append(recycle).SelectMany(item => ChecksFor(item)).Where(check => check.Owner != null)
                .Select(check => compilation.GetTypeByMetadataName(check.Owner)).OfType<INamedTypeSymbol>()
                .SelectMany(item => item.DeclaringSyntaxReferences)
                .Any(syntax => selected.Contains(Relative(syntax.SyntaxTree))))
        {
            continue;
        }

        types++;
        IMethodSymbol[] hooks = listMembers ? [] : chain.SelectMany(item => item.GetMembers("OnRelease").OfType<IMethodSymbol>())
            .Where(method => !method.IsStatic && method.ReturnsVoid && method.Parameters.Length == 0 &&
                method.Arity == 0 && method.MethodKind == MethodKind.Ordinary).ToArray();
        IMethodSymbol anchor = hooks.LastOrDefault();
        IMethodSymbol release = hooks.FirstOrDefault(method => Overrides(method, anchor));
        MethodDeclarationSyntax body = release?.IsAsync == true ? null : SourceMethod(release);
        ISymbol inUse = type.FindImplementationForInterfaceMember(interfaceInUse);
        foreach (ISymbol member in chain.SelectMany(item => item.GetMembers()).Where(IsState))
        {
            string declaredBy = member.ContainingType.ToDisplayString();
            ISymbol checkedMember = Same(member, inUse) ? interfaceInUse : member;
            CleanupCheck check = ChecksFor(checkedMember.ContainingType)
                .FirstOrDefault(candidate => candidate.Members.Contains(checkedMember.Name, StringComparer.Ordinal));
            string entry = check == null ? "OnRelease" :
                (check.Owner ?? declaredBy) + "." + check.Method +
                (check.BeforeCall == null ? "" : " → " + check.BeforeCall);
            string skipReason = null;
            if (rule.Exemptions.TryGetValue(declaredBy, out var exemption) &&
                exemption.SkipMembers.Contains(member.Name, StringComparer.Ordinal))
            {
                skipReason = exemption.Reason;
            }

            if (listMembers)
            {
                Location source = member.Locations.First(item => item.IsInSource);
                int line = source.GetLineSpan().StartLinePosition.Line + 1;
                inventory.Add(new MemberEntry(type.ToDisplayString(), declaredBy, member.Name, member.Kind.ToString(),
                    Relative(source.SourceTree), line, skipReason == null ? entry : null, skipReason));
                continue;
            }

            if (skipReason != null)
            {
                continue;
            }

            var flow = new CleanupFlow(compilation, type, member);
            if (check == null ? body != null && flow.IsCleanAtExit(body) : CheckCleanup(check, member, checkedMember))
            {
                continue;
            }

            Location location = member.Locations.First(item => item.IsInSource);
            var start = location.GetLineSpan().StartLinePosition;
            string memberName = member.ToDisplayString();
            if (check == null && fix && body?.Body != null && Same(member.ContainingType, type) &&
                Same(release.ContainingType, type) && (selected == null || selected.Contains(Relative(body.SyntaxTree))) &&
                CanFix(member) && body.Body.Statements.LastOrDefault() is not ThrowStatementSyntax &&
                !body.Body.DescendantNodes().OfType<ReturnStatementSyntax>().Any() &&
                !body.ContainsDirectives && !flow.SawUnsupported &&
                !body.DescendantNodes().OfType<IdentifierNameSyntax>().Any(node =>
                    Same(compilation.GetSemanticModel(body.SyntaxTree).GetSymbolInfo(node).Symbol, member)) &&
                TryQueue(body, member))
            {
                fixes++;
                continue;
            }

            Console.Error.WriteLine($"{Relative(location.SourceTree)}:{start.Line + 1}:{start.Character + 1}: error P3D001: " +
                $"{memberName} 未能证明在 {entry} 的约定出口已清理或到达正确终态。");
            errors++;
        }
    }
}

if (listMembers)
{
    if (errors != 0)
    {
        return 1;
    }

    var options = new System.Text.Json.JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
    };
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new
    {
        enabled = config.Enabled,
        onReleaseEnabled = rule.Enabled,
        members = inventory.OrderBy(item => item.Type, StringComparer.Ordinal)
            .ThenBy(item => item.DeclaredBy, StringComparer.Ordinal).ThenBy(item => item.Name, StringComparer.Ordinal)
    }, options));
    return 0;
}

if (errors == 0 && fix)
{
    foreach (var entry in edits)
    {
        string content = entry.Key.GetText().ToString();
        foreach (var insertion in entry.Value.Reverse())
        {
            content = content.Insert(insertion.Key, string.Concat(insertion.Value.Distinct()));
        }

        File.WriteAllText(entry.Key.FilePath, content, new System.Text.UTF8Encoding(false));
    }
}
Console.WriteLine($"RecycleLint: 检查 {types} 类；诊断 {errors}；安全补齐 {(errors == 0 ? fixes : 0)} 处。");
return errors == 0 ? 0 : 1;

IEnumerable<CleanupCheck> ChecksFor(INamedTypeSymbol type)
{
    return rule.CleanupChecks.TryGetValue(type.ToDisplayString(), out var checks) ? checks : [];
}

bool CheckCleanup(CleanupCheck check, ISymbol original, ISymbol target)
{
    INamedTypeSymbol owner = check.Owner == null ? original.ContainingType :
        compilation.GetTypeByMetadataName(check.Owner);
    if (owner == null)
    {
        return false;
    }

    IMethodSymbol[] candidates = owner.GetMembers().OfType<IMethodSymbol>().Where(method =>
        (method.Name == check.Method ||
         (check.Method == "IRecycle.OnRecycle" && method.ExplicitInterfaceImplementations
            .Any(item => Same(item.ContainingType, recycle) && item.Name == "OnRecycle")) ||
         (check.Method == "IFactoryObject.ReleaseInFactory" && method.ExplicitInterfaceImplementations
            .Any(item => Same(item.ContainingType, factoryObject) && item.Name == "ReleaseInFactory"))) &&
        (check.Receiver == null ? method.Parameters.Length == 0 :
            method.Parameters.Any(parameter => parameter.Name == check.Receiver))).ToArray();
    if (candidates.Length != 1 || candidates[0].IsAsync || SourceMethod(candidates[0]) is not MethodDeclarationSyntax source)
    {
        return false;
    }

    IParameterSymbol receiver = candidates[0].Parameters.FirstOrDefault(parameter => parameter.Name == check.Receiver);
    INamedTypeSymbol beforeOwner = check.BeforeOwner == null ? owner : compilation.GetTypeByMetadataName(check.BeforeOwner);
    return new CleanupFlow(compilation, owner, target, receiver, check.ExpectTrue, check.BeforeCall, beforeOwner)
        .IsCleanAtExit(source);
}

string Relative(SyntaxTree tree) => Path.GetRelativePath(root, tree.FilePath).Replace(Path.DirectorySeparatorChar, '/');

bool TryQueue(MethodDeclarationSyntax body, ISymbol member)
{
    var text = body.SyntaxTree.GetText();
    int closing = body.Body.CloseBraceToken.SpanStart;
    int start = text.Lines.GetLineFromPosition(closing).Start;
    string indentation = text.ToString(Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(start, closing));
    if (!indentation.All(char.IsWhiteSpace))
    {
        return false;
    }

    string newline = text.ToString().Contains("\r\n") ? "\r\n" : "\n";
    if (!edits.TryGetValue(body.SyntaxTree, out var positions))
    {
        positions = new SortedDictionary<int, List<string>>();
        edits.Add(body.SyntaxTree, positions);
    }

    if (!positions.TryGetValue(start, out var lines))
    {
        lines = new List<string>();
        positions.Add(start, lines);
    }

    var identifier = SyntaxFacts.GetKeywordKind(member.Name) == SyntaxKind.None ? member.Name : "@" + member.Name;
    lines.Add($"{indentation}    this.{identifier} = default;{newline}");
    return true;
}

static bool IsState(ISymbol member) => !member.IsStatic && !member.IsImplicitlyDeclared && member switch
{
    IFieldSymbol field => !field.IsConst,
    IEventSymbol => true,
    IPropertySymbol property => !property.IsIndexer && property.DeclaringSyntaxReferences
        .Select(item => item.GetSyntax()).OfType<PropertyDeclarationSyntax>().Any(item =>
            item.AccessorList != null && item.AccessorList.Accessors.All(accessor =>
                accessor.Body == null && accessor.ExpressionBody == null)),
    _ => false
};

static bool CanFix(ISymbol member)
{
    if (member is not IFieldSymbol { IsReadOnly: false, IsVolatile: false, DeclaredAccessibility: Accessibility.Private } field ||
        field.GetAttributes().Length != 0 || field.DeclaringSyntaxReferences.Any(item =>
            item.GetSyntax() is VariableDeclaratorSyntax { Initializer: not null }))
    {
        return false;
    }

    return field.Type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Char or
        SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16 or
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or
        SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal or SpecialType.System_String;
}

static IEnumerable<INamedTypeSymbol> TypeChain(INamedTypeSymbol type)
{
    for (INamedTypeSymbol current = type; current != null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
    {
        yield return current;
    }
}

static bool Overrides(IMethodSymbol method, IMethodSymbol anchor)
{
    for (IMethodSymbol current = method; current != null; current = current.OverriddenMethod)
    {
        if (Same(current, anchor))
        {
            return true;
        }
    }

    return false;
}

static bool Same(ISymbol left, ISymbol right) => SymbolEqualityComparer.Default.Equals(left, right);
static MethodDeclarationSyntax SourceMethod(IMethodSymbol method) => method?.DeclaringSyntaxReferences
    .Select(item => item.GetSyntax()).OfType<MethodDeclarationSyntax>()
    .FirstOrDefault(item => item.Body != null || item.ExpressionBody != null);

internal sealed record MemberEntry(string Type, string DeclaredBy, string Name, string Kind, string File, int Line, string CheckAt, string SkipReason);
