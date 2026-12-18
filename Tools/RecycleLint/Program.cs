using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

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
if (!listMembers && !config.Enabled)
{
    Console.WriteLine("RecycleLint: 总开关已关闭，未执行检查。");
    return 0;
}

bool fix = !listMembers && rule.AutoFix && args.Contains("--fix");
string changes = args.Skip(2).FirstOrDefault(arg => arg is not "--fix" and not "--list-members");
HashSet<string> selected = changes == null ? null : File.ReadAllText(changes)
    .Split('\0', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
// 框架友元测试程序集能访问 internal setter。只检查写权限，不向测试扩展业务字段清理规则。
string[] friendTests = ["Assets/LGameFramework/Tests/EditMode", "Assets/Game/Tests/EditMode", "Assets/Game/Tests/PlayMode"];
string[] scopes = ["Assets/Game/Runtime", "Assets/LGameFramework/Runtime",
    "Assets/LGameFramework/AddressableResources-Source/Runtime", .. friendTests];
IEnumerable<string> paths = scopes.SelectMany(scope => Directory.Exists(Path.Combine(root, scope))
    ? Directory.EnumerateFiles(Path.Combine(root, scope), "*.cs", SearchOption.AllDirectories) : []);
var runtimeOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
var testOptions = runtimeOptions.WithPreprocessorSymbols("UNITY_EDITOR", "UNITY_INCLUDE_TESTS");
SyntaxTree[] trees = paths.Order(StringComparer.Ordinal).Select(path =>
    CSharpSyntaxTree.ParseText(File.ReadAllText(path), IsFriendTest(Path.GetRelativePath(root, path)
        .Replace(Path.DirectorySeparatorChar, '/')) ? testOptions : runtimeOptions, path)).ToArray();

string platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");
CSharpCompilation compilation = CSharpCompilation.Create("RecycleLint", trees,
    platformAssemblies.Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)),
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
INamedTypeSymbol factory = compilation.GetTypeByMetadataName("LGameFramework.Core.FactoryBase`1");
int errors = !listMembers && config.Rules.EntityHookCreation.Enabled ? CheckEntityHooks() : 0;
if (!listMembers && config.Rules.FactorySubmission.Enabled)
{
    errors += CheckFactorySubmission();
}
if (!listMembers && !rule.Enabled)
{
    Console.WriteLine("RecycleLint: OnRelease 规则已关闭，未执行该检查。");
    return errors == 0 ? 0 : 1;
}

INamedTypeSymbol recycle = compilation.GetTypeByMetadataName("LGameFramework.Core.IRecycle");
if (recycle == null)
{
    Console.Error.WriteLine("RecycleLint: 无法解析 LGameFramework.Core.IRecycle，检查未完成。");
    return 2;
}

INamedTypeSymbol factoryObject = compilation.GetTypeByMetadataName("LGameFramework.Core.IFactoryObject");
INamedTypeSymbol recyclable = compilation.GetTypeByMetadataName("LGameFramework.Core.Recyclable");
INamedTypeSymbol pool = compilation.GetTypeByMetadataName("LGameFramework.Core.RecycleFactory");
INamedTypeSymbol business = compilation.GetTypeByMetadataName("LGameFramework.Core.FactoryObject");
if (pool == null || StateProperty(recycle, recyclable, "IsInUse") is not { } inUse)
{
    Console.Error.WriteLine("error P3D002: IRecycle.IsInUse 必须只读，Recyclable.IsInUse 必须是无初始值的 internal set 自动属性。");
    return 1;
}
if (factory == null || StateProperty(factoryObject, business, "IsEnded") is not { } ended)
{
    Console.Error.WriteLine("error P3D002: IFactoryObject.IsEnded 必须只读，FactoryObject.IsEnded 必须是无初始值的 internal set 自动属性。");
    return 1;
}
var edits = new Dictionary<SyntaxTree, SortedDictionary<int, List<string>>>();
var scanned = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
var inventory = new List<MemberEntry>();
if (!listMembers && !SetsStateBeforeReturn(pool, "Borrow", inUse, true))
{
    Console.Error.WriteLine("error P3D002: RecycleFactory.Borrow 必须在返回借出的对象前将其 IsInUse 置为 true。");
    errors++;
}
if (!listMembers && !SetsStateBeforeReturn(factory, "Borrow", ended, false))
{
    Console.Error.WriteLine("error P3D002: FactoryBase.Borrow 必须在返回业务对象前将其 IsEnded 置为 false。");
    errors++;
}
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
    if (!listMembers)
    {
        foreach (ExpressionSyntax target in tree.GetRoot().DescendantNodes().SelectMany(WriteTargets))
        {
            // ref/out 传属性时 SymbolInfo 只给出 NotAVariable 候选，操作树仍能识别真实属性。
            if (model.GetOperation(target) is not IPropertyReferenceOperation property)
            {
                continue;
            }

            var writer = Same(property.Property, inUse) ? pool : Same(property.Property, ended) ? factory : null;
            if (writer == null || Same(model.GetEnclosingSymbol(target.SpanStart)?.ContainingType?.OriginalDefinition, writer))
            {
                continue;
            }

            var start = target.GetLocation().GetLineSpan().StartLinePosition;
            Console.Error.WriteLine($"{path}:{start.Line + 1}:{start.Character + 1}: error P3D002: " +
                $"只有 {writer.ToDisplayString()} 可以写入 {property.Property.ToDisplayString()}。");
            errors++;
        }
    }

    if (IsFriendTest(path))
    {
        continue;
    }

    foreach (TypeDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
    {
        if (model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type ||
            type.TypeKind == TypeKind.Interface || !type.AllInterfaces.Any(item => Same(item, recycle)) || !scanned.Add(type))
        {
            continue;
        }

        INamedTypeSymbol[] chain = TypeChain(type).ToArray();
        if (selected != null && !chain.Append(recycle).SelectMany(item => item.DeclaringSyntaxReferences)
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
        foreach (ISymbol member in type.GetMembers().Where(IsState))
        {
            string declaredBy = member.ContainingType.ToDisplayString();
            CleanupCheck check = ChecksFor(member.ContainingType)
                .FirstOrDefault(candidate => candidate.Members.Contains(member.Name, StringComparer.Ordinal));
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
            if (check == null ? body != null && flow.IsCleanAtExit(body) : CheckCleanup(check, member))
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

// 只从实际 Entity 钩子的覆写出发，跟进可静态解析的同类辅助方法；不推断外部事件或委托的调用时机。
int CheckEntityHooks()
{
    var entity = compilation.GetTypeByMetadataName("LGame.Game.Entities.Entity");
    if (entity == null)
    {
        return 0;
    }

    var entityFactory = compilation.GetTypeByMetadataName("LGame.Game.Entities.EntityFactory");
    var session = compilation.GetTypeByMetadataName("LGame.Game.Entities.EntitySession");
    var contract = compilation.GetTypeByMetadataName("LGameFramework.Core.IFactory`1");
    var hooks = entity.GetMembers().OfType<IMethodSymbol>().Where(method =>
        method.Name is "OnCreate" or "OnRelease" && !method.IsStatic && method.Parameters.Length == 0).ToArray();
    var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
    int violations = 0;
    foreach (SyntaxTree tree in trees.Where(tree => Relative(tree).StartsWith("Assets/Game/Runtime/", StringComparison.Ordinal)))
    {
        var model = compilation.GetSemanticModel(tree);
        foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            if (declaration.Identifier.ValueText is "OnCreate" or "OnRelease" &&
                model.GetDeclaredSymbol(declaration) is { } method &&
                hooks.Any(hook => Overrides(method, hook)))
            {
                Visit(method);
            }
        }
    }

    return violations;

    void Visit(IMethodSymbol method)
    {
        method = method.OriginalDefinition;
        if (!visited.Add(method) || method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not { } source)
        {
            return;
        }

        var model = compilation.GetSemanticModel(source.SyntaxTree);
        var calls = source.DescendantNodes(node => node == source ||
            node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)).OfType<InvocationExpressionSyntax>();
        foreach (var call in calls)
        {
            SymbolInfo symbol = model.GetSymbolInfo(call);
            var target = symbol.Symbol as IMethodSymbol;
            // 独立分析没有链接 UnityEngine。Vector3 参数未解析时，只接受所有候选都指向实体创建的调用。
            if (target != null ? CreatesEntity(target) :
                symbol.CandidateSymbols.Length > 0 &&
                symbol.CandidateSymbols.All(candidate => candidate is IMethodSymbol m && CreatesEntity(m)))
            {
                var start = call.GetLocation().GetLineSpan().StartLinePosition;
                Console.Error.WriteLine($"{Relative(call.SyntaxTree)}:{start.Line + 1}:{start.Character + 1}: error P3D003: " +
                    "Entity.OnCreate / OnRelease 不应创建实体，请在外部业务入口创建。");
                violations++;
            }
            else if (target != null && Same(target.ContainingType?.OriginalDefinition, method.ContainingType.OriginalDefinition) &&
                !target.IsAbstract && (!target.IsVirtual && !target.IsOverride || target.IsSealed))
            {
                Visit(target);
            }
        }
    }

    bool CreatesEntity(IMethodSymbol target)
    {
        if (target.ContainingType is not { } owner)
        {
            return false;
        }

        if (target.Name == "Borrow")
        {
            return Same(owner.OriginalDefinition, factory) && Same(owner.TypeArguments[0], entity);
        }

        return target.Name == "Create" && (Same(owner, entityFactory) || Same(owner, session) ||
            (Same(owner.OriginalDefinition, contract) && Same(owner.TypeArguments[0], entity)));
    }
}

static IPropertySymbol StateProperty(INamedTypeSymbol contract, INamedTypeSymbol owner, string name)
{
    if (contract?.GetMembers(name).FirstOrDefault() is IPropertySymbol { SetMethod: null } property &&
        owner?.FindImplementationForInterfaceMember(property) is IPropertySymbol
            { SetMethod.DeclaredAccessibility: Accessibility.Internal, IsVirtual: false, Type.SpecialType: SpecialType.System_Boolean } state &&
        Same(state.ContainingType, owner) && IsState(state) &&
        !state.DeclaringSyntaxReferences.Any(item => item.GetSyntax() is PropertyDeclarationSyntax { Initializer: not null }))
    {
        return state;
    }

    return null;
}

// 只跟踪实际返回的局部变量。不能用另一对象上的写入代替这次借出。
bool SetsStateBeforeReturn(INamedTypeSymbol owner, string methodName, IPropertySymbol state, bool value)
{
    IMethodSymbol create = owner.GetMembers(methodName).OfType<IMethodSymbol>()
        .FirstOrDefault(method => method.Arity == 1 && method.Parameters.Length == 0);
    if (SourceMethod(create) is not { Body: not null } source ||
        source.Body.DescendantNodes().OfType<ReturnStatementSyntax>().ToArray() is not [{ Expression: { } result }] ||
        compilation.GetSemanticModel(source.SyntaxTree).GetSymbolInfo(result).Symbol is not ILocalSymbol item)
    {
        return false;
    }

    return new CleanupFlow(compilation, owner, state, item, expectTrue: value).IsCleanAtExit(source);
}

// 只取可写位置，不把索引、条件或右值中的普通读取误报为写入。解构目标可嵌套。
static IEnumerable<ExpressionSyntax> WriteTargets(SyntaxNode node)
{
    ExpressionSyntax target = node switch
    {
        AssignmentExpressionSyntax assignment => assignment.Left,
        ArgumentSyntax argument when argument.RefKindKeyword.Kind() is SyntaxKind.RefKeyword or SyntaxKind.OutKeyword
            => argument.Expression,
        RefExpressionSyntax reference => reference.Expression,
        PrefixUnaryExpressionSyntax prefix when prefix.Kind() is SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression
            => prefix.Operand,
        PostfixUnaryExpressionSyntax postfix when postfix.Kind() is SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression
            => postfix.Operand,
        _ => null
    };
    return target == null ? [] : Unwrap(target);

    static IEnumerable<ExpressionSyntax> Unwrap(ExpressionSyntax expression) => expression switch
    {
        ParenthesizedExpressionSyntax grouped => Unwrap(grouped.Expression),
        TupleExpressionSyntax tuple => tuple.Arguments.SelectMany(item => Unwrap(item.Expression)),
        _ => [expression]
    };
}

IEnumerable<CleanupCheck> ChecksFor(INamedTypeSymbol type)
{
    return rule.CleanupChecks.TryGetValue(type.ToDisplayString(), out var checks) ? checks : [];
}

bool CheckCleanup(CleanupCheck check, ISymbol target)
{
    INamedTypeSymbol owner = check.Owner == null ? target.ContainingType :
        compilation.GetTypeByMetadataName(check.Owner);
    if (owner == null)
    {
        return false;
    }

    IMethodSymbol[] candidates = owner.GetMembers().OfType<IMethodSymbol>().Where(method =>
        (method.Name == check.Method ||
         (check.Method == "IRecycle.OnRecycle" && method.ExplicitInterfaceImplementations
            .Any(item => Same(item.ContainingType, recycle) && item.Name == "OnRecycle")) ||
         (check.Method == "FactoryObject.ReleaseInFactory" && method.OverriddenMethod is { } hook &&
             Same(hook.ContainingType, business) && hook.Name == "ReleaseInFactory")) &&
        (check.Receiver == null ? method.Parameters.Length == 0 :
            method.Parameters.Any(parameter => parameter.Name == check.Receiver))).ToArray();
    if (candidates.Length != 1 || candidates[0].IsAsync || SourceMethod(candidates[0]) is not MethodDeclarationSyntax source)
    {
        return false;
    }

    if (check.ScopeFlag)
    {
        return target is IFieldSymbol { DeclaredAccessibility: Accessibility.Private } field &&
            field.Type.SpecialType == SpecialType.System_Boolean && Same(owner, field.ContainingType) &&
            CleanupFlow.IsScopedFlag(compilation, source, field);
    }

    IParameterSymbol receiver = candidates[0].Parameters.FirstOrDefault(parameter => parameter.Name == check.Receiver);
    INamedTypeSymbol beforeOwner = check.BeforeOwner == null ? owner : compilation.GetTypeByMetadataName(check.BeforeOwner);
    return new CleanupFlow(compilation, owner, target, receiver, check.ExpectTrue, check.BeforeCall, beforeOwner)
        .IsCleanAtExit(source);
}

bool IsFriendTest(string path) => friendTests.Any(scope => path.StartsWith(scope + "/", StringComparison.Ordinal));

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

// 限制能触达绕过正常释放流程的提交入口；不在运行时扫描失败池。
int CheckFactorySubmission()
{
    INamedTypeSymbol recyclePool = compilation.GetTypeByMetadataName("LGameFramework.Core.RecycleFactory");
    INamedTypeSymbol businessObject = compilation.GetTypeByMetadataName("LGameFramework.Core.FactoryObject");
    if (factory == null || recyclePool == null || businessObject == null)
    {
        Console.Error.WriteLine("error P3D004: 无法解析业务对象的回收入口。");
        return 1;
    }

    int violations = 0;
    foreach (SyntaxTree tree in trees)
    {
        var model = compilation.GetSemanticModel(tree);
        foreach (var name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
        {
            if (name.Identifier.ValueText != "Recycle")
            {
                continue;
            }

            SyntaxNode expression = name.Parent is MemberAccessExpressionSyntax member && member.Name == name
                ? member : name.Parent is MemberBindingExpressionSyntax binding ? binding : name;
            var info = model.GetSymbolInfo(expression);
            var method = info.Symbol as IMethodSymbol;
            if (method == null || !Same(method.ContainingType, recyclePool) ||
                method.Parameters.Length != 1 || !Same(method.Parameters[0].Type, businessObject))
            {
                continue;
            }

            var caller = model.GetEnclosingSymbol(name.SpanStart) as IMethodSymbol;
            if (expression.Parent is InvocationExpressionSyntax call && call.Expression == expression &&
                Same(caller?.ContainingType.OriginalDefinition, factory) && caller?.Name == "ReleaseObject")
            {
                continue;
            }

            var start = name.GetLocation().GetLineSpan().StartLinePosition;
            Console.Error.WriteLine($"{Relative(tree)}:{start.Line + 1}:{start.Character + 1}: error P3D004: " +
                "业务对象必须通过工厂的释放流程提交回收，不能直接调用或转交回收入口。");
            violations++;
        }
    }

    return violations;
}

internal sealed record MemberEntry(string Type, string DeclaredBy, string Name, string Kind, string File, int Line, string CheckAt, string SkipReason);
