using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

/// <summary>
///     Reports calls from Blazor components to contract methods that require authorization when nothing guards them. Razor compiles .razor files to C# (with #line mappings back to the .razor file),
///     and the .razor.cs part is the same partial class, so guards are followed across both.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnguardedCallAnalyzer : DiagnosticAnalyzer {
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Diagnostics.UnguardedCall);

    public override void Initialize(AnalysisContext context) {
        // Razor output is generated code, so it has to be analyzed and reported on explicitly
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start => {
            var types = new KnownTypes(start.Compilation);
            if (types.Component is null) {
                return;
            }

            start.RegisterSymbolStartAction(symbolStart => {
                var type = (INamedTypeSymbol)symbolStart.Symbol;
                if (!type.AllInterfaces.Contains(types.Component, SymbolEqualityComparer.Default)) {
                    return;
                }

                var component = new Component(type, types);
                symbolStart.RegisterOperationAction(
                    operation => component.Add(operation.Operation, operation.ContainingSymbol),
                    OperationKind.Invocation, OperationKind.MethodReference, OperationKind.Return,
                    OperationKind.SimpleAssignment, OperationKind.CompoundAssignment, OperationKind.Increment, OperationKind.Decrement,
                    OperationKind.FieldInitializer, OperationKind.PropertyInitializer, OperationKind.VariableDeclarator);
                symbolStart.RegisterSymbolEndAction(component.Report);
            }, SymbolKind.NamedType);
        });
    }

    /// <summary>
    ///     Everything collected from one component type (all partial parts), evaluated once the type is done.
    /// </summary>
    private sealed class Component(INamedTypeSymbol _type, KnownTypes _types) {
        private readonly Dictionary<ISymbol, List<IOperation?>> _assignments = new(SymbolEqualityComparer.Default);
        private readonly List<(IInvocationOperation Call, ISymbol Owner, Requirement Requirement)> _calls = [];
        private readonly object _gate = new();
        private readonly Dictionary<ISymbol, List<(IOperation Reference, ISymbol Owner)>> _references = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<ISymbol, List<IOperation?>> _returns = new(SymbolEqualityComparer.Default);

        public void Add(IOperation operation, ISymbol owner) {
            lock (_gate) {
                switch (operation) {
                    case IInvocationOperation invocation:
                        if (IsOwnMethod(invocation.TargetMethod)) {
                            Append(_references, invocation.TargetMethod.OriginalDefinition, (operation, owner));
                        }

                        if (GetRequirement(invocation) is { } requirement) {
                            _calls.Add((invocation, owner, requirement));
                        }

                        break;

                    case IMethodReferenceOperation reference when IsOwnMethod(reference.Method):
                        Append(_references, reference.Method.OriginalDefinition, (operation, owner));
                        break;

                    case IReturnOperation { ReturnedValue: { } value } when !IsInsideFunction(operation):
                        Append(_returns, owner, value);
                        break;

                    case ISimpleAssignmentOperation assignment when AssignedSymbol(assignment.Target) is { } target:
                        Append(_assignments, target, assignment.Value);
                        break;

                    case ICompoundAssignmentOperation compound when AssignedSymbol(compound.Target) is { } target:
                        Append(_assignments, target, null); // unknown value: never trusted as a guard
                        break;

                    case IIncrementOrDecrementOperation step when AssignedSymbol(step.Target) is { } target:
                        Append(_assignments, target, null);
                        break;

                    case IFieldInitializerOperation field:
                        foreach (var symbol in field.InitializedFields) {
                            Append(_assignments, symbol, field.Value);
                        }

                        break;

                    case IPropertyInitializerOperation property:
                        foreach (var symbol in property.InitializedProperties) {
                            Append(_assignments, symbol, property.Value);
                        }

                        break;

                    case IVariableDeclaratorOperation declarator when declarator.GetVariableInitializer() is { } initializer:
                        Append(_assignments, declarator.Symbol, initializer.Value);
                        break;
                }
            }
        }

        public void Report(SymbolAnalysisContext context) {
            foreach (var (call, owner, requirement) in _calls) {
                if (!IsGuarded(call, owner, requirement, new(SymbolEqualityComparer.Default))) {
                    context.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnguardedCall, call.Syntax.GetLocation(),
                        $"{requirement.Contract.Name}.{requirement.Method.Name}", ContractGeneration.CheckName(requirement.Method.Name) + "()"));
                }
            }
        }

        private static void Append<T>(Dictionary<ISymbol, List<T>> map, ISymbol key, T value) {
            if (!map.TryGetValue(key, out var list)) {
                map[key] = list = [];
            }

            list.Add(value);
        }

        private static Requirement? GetRequirement(IInvocationOperation invocation) {
            var method = invocation.TargetMethod;
            var contract = invocation.Instance?.Type as INamedTypeSymbol;
            if (contract?.TypeKind != TypeKind.Interface) {
                contract = method.ContainingType.TypeKind == TypeKind.Interface ? method.ContainingType : null;
            }

            if (contract is null) {
                return null;
            }

            // Same rule as the generator: the contract's type-level attributes, then the method's
            var attributes = contract.GetAttributes().Concat(method.GetAttributes()).ToList();
            return !attributes.Any(IsAuthorizeData) || attributes.Any(IsAllowAnonymous)
                ? null
                : new Requirement(contract, method, [.. attributes.Where(IsAuthorizeData).Select(Rule)]);
        }

        /// <summary>
        ///     Returns inside lambdas and local functions belong to those, not to the member.
        /// </summary>
        private static bool IsInsideFunction(IOperation operation) {
            for (var parent = operation.Parent; parent is not null; parent = parent.Parent) {
                if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation) {
                    return true;
                }
            }
            return false;
        }

        private static (string? Policy, string? Roles) Rule(AttributeData attribute) {
            string? Named(string name) => attribute.NamedArguments.FirstOrDefault(a => a.Key == name).Value.Value as string;

            // [Authorize("Admin")] passes the policy to the constructor
            var policy = Named("Policy") ?? (attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as string : null);
            return (policy, Named("Roles"));
        }

        /// <summary>
        ///     Looks through conversions, await and ConfigureAwait(...).
        /// </summary>
        private static IOperation Unwrap(IOperation operation) {
            while (true) {
                switch (operation) {
                    case IConversionOperation conversion:
                        operation = conversion.Operand;
                        break;

                    case IAwaitOperation awaited:
                        operation = awaited.Operation;
                        break;

                    case IInvocationOperation { TargetMethod.Name: "ConfigureAwait", Instance: { } task }:
                        operation = task;
                        break;

                    default:
                        return operation;
                }
            }
        }

        /// <summary>
        ///     Fields and properties of this component, and locals, are the only state trusted as guards.
        /// </summary>
        private ISymbol? AssignedSymbol(IOperation target) => target switch {
            IFieldReferenceOperation field when SymbolEqualityComparer.Default.Equals(field.Field.ContainingType.OriginalDefinition, _type.OriginalDefinition) => field.Field.OriginalDefinition,
            IPropertyReferenceOperation property when SymbolEqualityComparer.Default.Equals(property.Property.ContainingType.OriginalDefinition, _type.OriginalDefinition) => property.Property.OriginalDefinition,
            ILocalReferenceOperation local => local.Local,
            _ => null,
        };

        /// <summary>
        ///     <c>x == true</c>, <c>x != false</c> and their mirror images.
        /// </summary>
        private bool CompareWithBool(IBinaryOperation comparison, Requirement requirement, HashSet<ISymbol> visiting, bool whenTrue) {
            var (value, constant) = Unwrap(comparison.RightOperand).ConstantValue.Value is bool right ? (comparison.LeftOperand, right)
                : Unwrap(comparison.LeftOperand).ConstantValue.Value is bool left ? (comparison.RightOperand, left)
                : (null, false);
            return value is not null && (constant == whenTrue ? Implies(value, requirement, visiting) : ImpliesWhenFalse(value, requirement, visiting));
        }

        private bool HandlesUnauthorized(ICatchClauseOperation clause) {
            return clause.Filter is null && DerivesFrom(_types.UnauthorizedAccess, clause.ExceptionType);
        }

        /// <summary>
        ///     Whether the condition being true means the user may call the method.
        /// </summary>
        private bool Implies(IOperation condition, Requirement requirement, HashSet<ISymbol> visiting) {
            condition = Unwrap(condition);
            return condition switch {
                IInvocationOperation invocation when IsCheckFor(invocation.TargetMethod, requirement) => true,
                IInvocationOperation invocation when IsOwnMethod(invocation.TargetMethod) => ValuesImply(_returns, invocation.TargetMethod.OriginalDefinition, requirement, visiting),
                IFieldReferenceOperation field => ValuesImply(_assignments, field.Field.OriginalDefinition, requirement, visiting),
                IPropertyReferenceOperation property => ValuesImply(_assignments, property.Property.OriginalDefinition, requirement, visiting)
                                            || (property.Property.GetMethod is { } getter && ValuesImply(_returns, getter.OriginalDefinition, requirement, visiting)),
                ILocalReferenceOperation local => ValuesImply(_assignments, local.Local, requirement, visiting),
                IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd } andAlso => Implies(andAlso.LeftOperand, requirement, visiting) || Implies(andAlso.RightOperand, requirement, visiting),
                IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalOr } orElse => Implies(orElse.LeftOperand, requirement, visiting) && Implies(orElse.RightOperand, requirement, visiting),
                IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals } equals => CompareWithBool(equals, requirement, visiting, whenTrue: true),
                IBinaryOperation { OperatorKind: BinaryOperatorKind.NotEquals } notEquals => CompareWithBool(notEquals, requirement, visiting, whenTrue: false),
                IUnaryOperation { OperatorKind: UnaryOperatorKind.Not } not => ImpliesWhenFalse(not.Operand, requirement, visiting),
                IIsPatternOperation { Pattern: IConstantPatternOperation { Value.ConstantValue.Value: bool expected } } pattern => expected ? Implies(pattern.Value, requirement, visiting) : ImpliesWhenFalse(pattern.Value, requirement, visiting),
                _ => false,
            };
        }

        /// <summary>
        ///     Whether the condition being false means the user may call the method (e.g. <c>!await CanSaveAsync()</c>).
        /// </summary>
        private bool ImpliesWhenFalse(IOperation condition, Requirement requirement, HashSet<ISymbol> visiting) {
            condition = Unwrap(condition);
            return condition switch {
                IUnaryOperation { OperatorKind: UnaryOperatorKind.Not } not => Implies(not.Operand, requirement, visiting),
                IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalOr } orElse => ImpliesWhenFalse(orElse.LeftOperand, requirement, visiting) || ImpliesWhenFalse(orElse.RightOperand, requirement, visiting),
                IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd } andAlso => ImpliesWhenFalse(andAlso.LeftOperand, requirement, visiting) && ImpliesWhenFalse(andAlso.RightOperand, requirement, visiting),
                IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals } equals => CompareWithBool(equals, requirement, visiting, whenTrue: false),
                IBinaryOperation { OperatorKind: BinaryOperatorKind.NotEquals } notEquals => CompareWithBool(notEquals, requirement, visiting, whenTrue: true),
                IIsPatternOperation { Pattern: IConstantPatternOperation { Value.ConstantValue.Value: bool expected } } pattern => expected ? ImpliesWhenFalse(pattern.Value, requirement, visiting) : Implies(pattern.Value, requirement, visiting),
                _ => false,
            };
        }

        /// <summary>
        ///     Inside the ChildContent or Authorized fragment of an &lt;AuthorizeView&gt; whose Policy/Roles cover the requirement. Razor emits <c>OpenComponent&lt;AuthorizeView&gt;</c>, then its
        ///     parameters, then the fragments, in one block.
        /// </summary>
        private bool IsAuthorizedContent(IInvocationOperation call, IOperation child, Requirement requirement) {
            if (!IsBuilderParameter(call, out var name) || name is not ("ChildContent" or "Authorized")) {
                return false;
            }

            if (child is not IArgumentOperation { Parameter.Name: "value" } || call.Parent is not IExpressionStatementOperation { Parent: IBlockOperation block } statement) {
                return false;
            }

            var rules = new List<(string? Policy, string? Roles)>();
            string? policy = null, roles = null;
            var depth = 0;
            for (var i = block.Operations.IndexOf(statement) - 1; i >= 0; i--) {
                if (block.Operations[i] is not IExpressionStatementOperation { Operation: IInvocationOperation previous } || !IsBuilder(previous)) {
                    continue;
                }

                var method = previous.TargetMethod.Name;
                if (method.StartsWith("Close", System.StringComparison.Ordinal)) {
                    depth++;
                }
                else if (method.StartsWith("Open", System.StringComparison.Ordinal)) {
                    if (depth-- > 0) {
                        continue;
                    }

                    if (method != "OpenComponent" || !previous.TargetMethod.IsGenericMethod || !DerivesFrom(previous.TargetMethod.TypeArguments[0], _types.AuthorizeViewCore)) {
                        return false;
                    }

                    rules.Add((policy, roles));
                    return requirement.IsCoveredBy(rules);
                }
                else if (depth == 0 && IsBuilderParameter(previous, out var parameter)) {
                    var value = previous.Arguments.FirstOrDefault(a => a.Parameter?.Name == "value") is { } argument ? Unwrap(argument.Value).ConstantValue.Value as string : null;
                    if (parameter == "Policy") {
                        policy = value;
                    }

                    if (parameter == "Roles") {
                        roles = value;
                    }
                }
            }
            return false;
        }

        private bool IsBuilder(IInvocationOperation call) =>
            SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, _types.RenderTreeBuilder);

        /// <summary>
        ///     AddAttribute / AddComponentParameter with a constant name.
        /// </summary>
        private bool IsBuilderParameter(IInvocationOperation call, out string? name) {
            name = null;
            if (!IsBuilder(call) || call.TargetMethod.Name is not ("AddAttribute" or "AddComponentParameter")) {
                return false;
            }

            name = call.Arguments.FirstOrDefault(a => a.Parameter?.Name == "name") is { } argument ? Unwrap(argument.Value).ConstantValue.Value as string : null;
            return name is not null;
        }

        /// <summary>
        ///     A generated CanXAsync() carries [ContractPermission(typeof(IContract), "Method")].
        /// </summary>
        private bool IsCheckFor(IMethodSymbol method, Requirement requirement) =>
            method.GetAttributes().Any(a =>
                SymbolEqualityComparer.Default.Equals(a.AttributeClass, _types.ContractPermission)
                && a.ConstructorArguments.Length == 2
                && SymbolEqualityComparer.Default.Equals(a.ConstructorArguments[0].Value as ITypeSymbol, requirement.Contract)
                && (a.ConstructorArguments[1].Value as string) == requirement.Method.Name);

        /// <summary>
        ///     <c>if (!await Permissions.CanSaveAsync()) return;</c> earlier in the same block.
        /// </summary>
        private bool IsEarlyExit(IOperation statement, Requirement requirement, HashSet<ISymbol> visiting) {
            if (statement is not IConditionalOperation { WhenFalse: null } conditional) {
                return false;
            }

            var exit = conditional.WhenTrue is IBlockOperation block ? block.Operations.LastOrDefault() : conditional.WhenTrue;
            return exit is IReturnOperation or IThrowOperation or IExpressionStatementOperation { Operation: IThrowOperation }
                && ImpliesWhenFalse(conditional.Condition, requirement, visiting);
        }

        private bool IsGuarded(IOperation operation, ISymbol owner, Requirement requirement, HashSet<ISymbol> visiting) {
            for (var (child, parent) = (operation, operation.Parent); parent is not null; (child, parent) = (parent, parent.Parent)) {
                switch (parent) {
                    case IConditionalOperation conditional when child == conditional.WhenTrue && Implies(conditional.Condition, requirement, visiting):
                    case IConditionalOperation conditional2 when child == conditional2.WhenFalse && ImpliesWhenFalse(conditional2.Condition, requirement, visiting):
                    case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd } andAlso when child == andAlso.RightOperand && Implies(andAlso.LeftOperand, requirement, visiting):
                    case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalOr } orElse when child == orElse.RightOperand && ImpliesWhenFalse(orElse.LeftOperand, requirement, visiting):
                    case IBlockOperation block when block.Operations.TakeWhile(o => o != child).Any(o => IsEarlyExit(o, requirement, visiting)):
                    case ITryOperation attempt when child == attempt.Body && attempt.Catches.Any(HandlesUnauthorized):
                    case IInvocationOperation builderCall when IsAuthorizedContent(builderCall, child, requirement):
                        return true;
                }
            }

            if (requirement.IsCoveredBy(PageRules())) {
                return true;
            }

            // Reached the top of a member: it's guarded if every place in the component that calls or references it is guarded. Members nothing in the component refers to (lifecycle methods,
            // BuildRenderTree) are called by the framework.
            return owner is IMethodSymbol method && _references.TryGetValue(method.OriginalDefinition, out var references) && visiting.Add(method) && references.All(r => IsGuarded(r.Reference, r.Owner, requirement, visiting));
        }

        private bool IsOwnMethod(IMethodSymbol method) => SymbolEqualityComparer.Default.Equals(method.ContainingType?.OriginalDefinition, _type.OriginalDefinition);

        /// <summary>
        ///     [Authorize] data on the component class, including inherited ones (from <c>@attribute [Authorize]</c>).
        /// </summary>
        private List<(string? Policy, string? Roles)> PageRules() {
            var rules = new List<(string? Policy, string? Roles)>();
            for (var type = _type; type is not null; type = type.BaseType) {
                rules.AddRange(type.GetAttributes().Where(IsAuthorizeData).Select(Rule));
            }
            return rules;
        }

        /// <summary>
        ///     A flag, property or helper method is a guard when every value it can hold implies the permission, or is <c> false</c>, and at least one implies it.
        /// </summary>
        private bool ValuesImply(Dictionary<ISymbol, List<IOperation?>> values, ISymbol symbol, Requirement requirement, HashSet<ISymbol> visiting) {
            if (!values.TryGetValue(symbol, out var candidates) || !visiting.Add(symbol)) {
                return false;
            }

            try {
                var implying = 0;
                foreach (var value in candidates) {
                    if (value is not null && Unwrap(value).ConstantValue.Value is false) {
                        continue;
                    }

                    if (value is null || !Implies(value, requirement, visiting)) {
                        return false;
                    }

                    implying++;
                }
                return implying > 0;
            }
            finally {
                visiting.Remove(symbol);
            }
        }
    }

    private sealed class KnownTypes(Compilation compilation) {
        public INamedTypeSymbol? AuthorizeViewCore { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.Authorization.AuthorizeViewCore");

        public INamedTypeSymbol? Component { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.IComponent");

        public INamedTypeSymbol? ContractPermission { get; } = compilation.GetTypeByMetadataName("NT.Blazor.Contracts.ContractPermissionAttribute");

        public INamedTypeSymbol? RenderTreeBuilder { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder");

        public INamedTypeSymbol? UnauthorizedAccess { get; } = compilation.GetTypeByMetadataName("System.UnauthorizedAccessException");
    }

    /// <summary>
    ///     A contract method that requires authorization, and the [Authorize] data it requires.
    /// </summary>
    private sealed class Requirement(INamedTypeSymbol contract, IMethodSymbol method, List<(string? Policy, string? Roles)> rules) {
        public INamedTypeSymbol Contract { get; } = contract;

        public IMethodSymbol Method { get; } = method;

        public List<(string? Policy, string? Roles)> Rules { get; } = rules;

        /// <summary>
        ///     Whether [Authorize] data from a page or an &lt;AuthorizeView&gt; covers this requirement: a plain [Authorize] (any signed-in user) needs any rule at all; a policy or role rule needs
        ///     the same policy and roles.
        /// </summary>
        public bool IsCoveredBy(List<(string? Policy, string? Roles)> granted) =>
            granted.Count > 0 && Rules.All(rule => (rule.Policy is null && rule.Roles is null) || granted.Contains(rule));
    }
}