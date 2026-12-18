using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal sealed class CleanupFlow(CSharpCompilation compilation, INamedTypeSymbol type, ISymbol member,
    ISymbol receiver = null, bool expectTrue = false, string beforeCall = null, INamedTypeSymbol beforeOwner = null)
{
    private const int Dirty = 1;
    private const int Clean = 2;
    private readonly HashSet<ISymbol> active = new(SymbolEqualityComparer.Default);
    private int boundaryState;
    private int observedStates;
    public bool SawUnsupported { get; private set; }

    public bool IsCleanAtExit(MethodDeclarationSyntax method)
    {
        int normalExit = ExitState(method, Dirty);
        return beforeCall == null ? (normalExit & Dirty) == 0
            : !SawUnsupported && boundaryState == Clean;
    }

    private int ExitState(MethodDeclarationSyntax method, int state)
    {
        var model = compilation.GetSemanticModel(method.SyntaxTree);
        var symbol = model.GetDeclaredSymbol(method);
        if (symbol == null || !active.Add(symbol))
        {
            SawUnsupported = true;
            return Dirty;
        }

        try
        {
            if (method.ExpressionBody != null)
            {
                return Apply(method.ExpressionBody.Expression, state, model);
            }

            Result exit = Scan(method.Body, state, model);
            return exit.Next | exit.Returned;
        }
        finally
        {
            active.Remove(symbol);
        }
    }

    // Track all normal paths. Throws do not return an object to the pool.
    // An unsupported statement cannot prove cleanliness or enable an automatic repair.
    private Result Scan(StatementSyntax statement, int state, SemanticModel model)
    {
        if (state == 0 || statement == null)
        {
            return new Result(state);
        }

        switch (statement)
        {
            case BlockSyntax block:
                var result = new Result(state);
                foreach (StatementSyntax child in block.Statements)
                {
                    var next = Scan(child, result.Next, model);
                    observedStates |= next.Next | next.Returned;
                    result = new Result(next.Next, result.Returned | next.Returned);
                }

                return result;
            case ExpressionStatementSyntax expression:
                return new Result(Apply(expression.Expression, state, model));
            case LocalDeclarationStatementSyntax local:
                foreach (var variable in local.Declaration.Variables)
                {
                    if (variable.Initializer != null)
                    {
                        state = Apply(variable.Initializer.Value, state, model);
                    }
                }

                return new Result(state);
            case IfStatementSyntax branch:
                state = Apply(branch.Condition, state, model);
                if (model.GetConstantValue(branch.Condition) is { HasValue: true, Value: bool taken })
                {
                    return Scan(taken ? branch.Statement : branch.Else?.Statement, state, model);
                }

                return Scan(branch.Statement, state, model) | Scan(branch.Else?.Statement, state, model);
            case TryStatementSyntax attempt:
                int outerStates = observedStates;
                observedStates = state;
                Result paths = Scan(attempt.Block, state, model);
                // A caught exception can observe the input or any intermediate state in the try.
                int catchState = observedStates;
                observedStates |= outerStates;
                foreach (var handler in attempt.Catches)
                {
                    paths |= Scan(handler.Block, catchState, model);
                }

                if (attempt.Finally == null)
                {
                    return paths;
                }

                Result nextAfterFinally = Scan(attempt.Finally.Block, paths.Next, model);
                Result returnAfterFinally = Scan(attempt.Finally.Block, paths.Returned, model);
                return new Result(nextAfterFinally.Next,
                    nextAfterFinally.Returned | returnAfterFinally.Next | returnAfterFinally.Returned);
            case ReturnStatementSyntax returned:
                return new Result(0, Apply(returned.Expression, state, model));
            case ThrowStatementSyntax:
                return new Result(0);
            case EmptyStatementSyntax:
            case LocalFunctionStatementSyntax:
                return new Result(state);
            default:
                SawUnsupported = true;
                return new Result(Dirty, Dirty);
        }
    }

    private int Apply(ExpressionSyntax expression, int state, SemanticModel model)
    {
        if (state == 0 || expression == null ||
            expression is AnonymousFunctionExpressionSyntax or IdentifierNameSyntax or LiteralExpressionSyntax)
        {
            return state;
        }

        if (expression is AssignmentExpressionSyntax assignment)
        {
            state = Apply(assignment.Right, state, model);
            if (IsMember(assignment.Left, model) || IsForwardingProperty(assignment.Left, model))
            {
                return assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
                    (expectTrue ? model.GetConstantValue(assignment.Right) is { HasValue: true, Value: true }
                        : IsDefault(assignment.Right, model))
                    ? Clean : Dirty;
            }

            // A tuple/indexed/compound lvalue is not a direct clearing assignment.
            if (assignment.Left.DescendantNodes().OfType<ExpressionSyntax>().Any(node => IsMember(node, model)))
            {
                return Dirty;
            }

            return state;
        }

        if (expression is InvocationExpressionSyntax invocation)
        {
            bool escapes = false;
            foreach (ArgumentSyntax argument in invocation.ArgumentList.Arguments)
            {
                state = Apply(argument.Expression, state, model);
                escapes |= !argument.RefKindKeyword.IsKind(SyntaxKind.None) && IsMember(argument.Expression, model);
            }

            if (escapes)
            {
                return Dirty;
            }

            if (model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method)
            {
                if (beforeCall != null && method.Name == beforeCall &&
                    SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, beforeOwner))
                {
                    boundaryState |= state;
                    return state;
                }

                if (invocation.Expression is MemberAccessExpressionSyntax access &&
                    method.Name == "Clear" && invocation.ArgumentList.Arguments.Count == 0 &&
                    IsMember(access.Expression, model) && IsKnownCollection(method.ContainingType))
                {
                    return Clean;
                }

                bool explicitBase = invocation.Expression is MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax };
                bool ownReceiver = explicitBase || invocation.Expression is IdentifierNameSyntax ||
                    invocation.Expression is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax };
                bool fixedDispatch = explicitBase || method.DeclaredAccessibility == Accessibility.Private ||
                    (!method.IsVirtual && !method.IsOverride) || method.IsSealed;
                if (!method.IsStatic && !method.IsAsync && ownReceiver && fixedDispatch && IsInTypeChain(method.ContainingType) &&
                    method.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax())
                        .OfType<MethodDeclarationSyntax>().FirstOrDefault(node => node.Body != null || node.ExpressionBody != null)
                        is MethodDeclarationSyntax helper)
                {
                    return ExitState(helper, state);
                }
            }

            return state;
        }

        if (expression is ParenthesizedExpressionSyntax grouped)
        {
            return Apply(grouped.Expression, state, model);
        }

        if (expression is ConditionalExpressionSyntax conditional)
        {
            state = Apply(conditional.Condition, state, model);
            return Apply(conditional.WhenTrue, state, model) | Apply(conditional.WhenFalse, state, model);
        }

        if (expression is PrefixUnaryExpressionSyntax prefix &&
            (prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression)) &&
            IsMember(prefix.Operand, model))
        {
            return Dirty;
        }

        if (expression is PostfixUnaryExpressionSyntax postfix &&
            (postfix.IsKind(SyntaxKind.PostIncrementExpression) || postfix.IsKind(SyntaxKind.PostDecrementExpression)) &&
            IsMember(postfix.Operand, model))
        {
            return Dirty;
        }

        // Optional calls may not run; analyze the side effects without relying on them for a clear.
        if (expression is ConditionalAccessExpressionSyntax accessExpression)
        {
            int receiver = Apply(accessExpression.Expression, state, model);
            return receiver | Apply(accessExpression.WhenNotNull, receiver, model);
        }

        // Do not infer that a clear nested in a conditional expression or callback always runs.
        foreach (ExpressionSyntax nested in expression.DescendantNodes(descendIntoChildren: node =>
                     node is not AnonymousFunctionExpressionSyntax).OfType<ExpressionSyntax>())
        {
            if (nested is AssignmentExpressionSyntax or PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax or InvocationExpressionSyntax)
            {
                state |= Apply(nested, state, model);
            }
        }

        return state;
    }

    // Branches before setting a stack-local reentrancy flag do not own it.
    // Require exactly one true/false pair in the declaring type, surrounding one try/finally.
    internal static bool IsScopedFlag(CSharpCompilation compilation, MethodDeclarationSyntax method, IFieldSymbol field)
    {
        var model = compilation.GetSemanticModel(method.SyntaxTree);
        if (method.Body?.Statements is not [.., ExpressionStatementSyntax enter, TryStatementSyntax scope] ||
            scope.Finally?.Block.Statements is not [ExpressionStatementSyntax reset] ||
            enter.Expression is not AssignmentExpressionSyntax set ||
            reset.Expression is not AssignmentExpressionSyntax clear || field.DeclaringSyntaxReferences.Length != 1 ||
            field.DeclaringSyntaxReferences[0].GetSyntax() is not VariableDeclaratorSyntax { Initializer: null })
        {
            return false;
        }

        bool Assigns(AssignmentExpressionSyntax statement, bool value) =>
            statement.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
            statement.Left is (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }) &&
            SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(statement.Left).Symbol, field) &&
            model.GetConstantValue(statement.Right) is { HasValue: true, Value: bool actual } && actual == value;
        if (!Assigns(set, true) || !Assigns(clear, false))
        {
            return false;
        }

        // Reject any other write, escaping reference, or writes from another declaration.
        foreach (SyntaxReference reference in field.ContainingType.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax();
            var semantic = compilation.GetSemanticModel(syntax.SyntaxTree);
            foreach (var name in syntax.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (!SymbolEqualityComparer.Default.Equals(semantic.GetSymbolInfo(name).Symbol, field))
                {
                    continue;
                }

                if (name.SyntaxTree == method.SyntaxTree &&
                    (set.Left.Span.Contains(name.Span) || clear.Left.Span.Contains(name.Span)))
                {
                    continue;
                }

                ExpressionSyntax use = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;
                if (use.Parent is PrefixUnaryExpressionSyntax prefix && !prefix.IsKind(SyntaxKind.LogicalNotExpression) ||
                    use.Parent is PostfixUnaryExpressionSyntax || use.Ancestors().OfType<RefExpressionSyntax>().Any() ||
                    use.Ancestors().OfType<AssignmentExpressionSyntax>().Any(a => a.Left.Span.Contains(use.Span)) ||
                    use.Ancestors().OfType<ArgumentSyntax>().Any(a => !a.RefKindKeyword.IsKind(SyntaxKind.None)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    // A non-virtual setter may forward directly to this exact field and notify only
    // through a null-conditional call on that same field. Writing null cannot invoke it.
    private bool IsForwardingProperty(ExpressionSyntax left, SemanticModel model)
    {
        if (receiver != null || member is not IFieldSymbol { Type.IsReferenceType: true } field ||
            left is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }) ||
            model.GetSymbolInfo(left).Symbol is not IPropertySymbol { IsStatic: false, IsVirtual: false, IsOverride: false } property ||
            !SymbolEqualityComparer.Default.Equals(property.ContainingType, field.ContainingType) ||
            !SymbolEqualityComparer.Default.Equals(property.Type, field.Type) ||
            property.SetMethod is not { } setter ||
            setter.DeclaringSyntaxReferences.Select(x => x.GetSyntax()).OfType<AccessorDeclarationSyntax>()
                .SingleOrDefault() is not { Body.Statements: [ExpressionStatementSyntax first, ..] } syntax ||
            first.Expression is not AssignmentExpressionSyntax forwarded ||
            !forwarded.IsKind(SyntaxKind.SimpleAssignmentExpression))
        {
            return false;
        }

        var source = compilation.GetSemanticModel(syntax.SyntaxTree);
        if (!IsMember(forwarded.Left, source) || forwarded.Right is not IdentifierNameSyntax ||
            !SymbolEqualityComparer.Default.Equals(source.GetSymbolInfo(forwarded.Right).Symbol, setter.Parameters[0]))
        {
            return false;
        }

        foreach (var statement in syntax.Body.Statements.Skip(1))
        {
            if (statement is not IfStatementSyntax { Condition: IdentifierNameSyntax condition, Else: null,
                    Statement: BlockSyntax { Statements: [ExpressionStatementSyntax statementInside] } } ||
                source.GetSymbolInfo(condition).Symbol is not IFieldSymbol { IsStatic: false, Type.SpecialType: SpecialType.System_Boolean } flag ||
                !SymbolEqualityComparer.Default.Equals(flag.ContainingType, field.ContainingType) ||
                statementInside.Expression is not ConditionalAccessExpressionSyntax access ||
                !IsMember(access.Expression, source) || access.WhenNotNull is not InvocationExpressionSyntax
                    { Expression: MemberBindingExpressionSyntax })
            {
                return false;
            }
        }

        return true;
    }

    private bool IsMember(ExpressionSyntax expression, SemanticModel model)
    {
        bool isReceiver = receiver == null
            ? expression is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax }
            : expression is MemberAccessExpressionSyntax access &&
                SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(access.Expression).Symbol, receiver);
        return isReceiver && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(expression).Symbol, member);
    }

    private bool IsInTypeChain(INamedTypeSymbol containingType)
    {
        for (INamedTypeSymbol current = type; current != null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, containingType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDefault(ExpressionSyntax expression, SemanticModel model)
    {
        return expression.IsKind(SyntaxKind.DefaultLiteralExpression) ||
            (expression is DefaultExpressionSyntax typed && SymbolEqualityComparer.Default.Equals(
                model.GetTypeInfo(typed).Type, model.GetTypeInfo(typed).ConvertedType)) ||
            (model.GetConstantValue(expression) is { HasValue: true } constant &&
                (constant.Value is null or false or '\0' ||
                 constant.Value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal &&
                 Convert.ToDouble(constant.Value) == 0));
    }

    private static bool IsKnownCollection(INamedTypeSymbol type)
    {
        return type.ContainingNamespace.ToDisplayString() == "System.Collections.Generic" &&
            type.Name is "List" or "Dictionary" or "HashSet" or "Queue" or "Stack" or "SortedDictionary" or "SortedSet";
    }

    private readonly record struct Result(int Next, int Returned = 0)
    {
        public static Result operator |(Result left, Result right) =>
            new(left.Next | right.Next, left.Returned | right.Returned);
    }
}
