using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

/// <summary>
///     Reports a call whose HttpResponseMessage is never disposed. Generated clients return it once the headers arrive, with the body still streaming over the connection, so the caller owns
///     it. The response, or the task that produces it, is followed until something visibly disposes it: through locals, <c>await</c> and <c>.Result</c>, into the methods it's passed to,
///     into the fields and properties it's stored in (their type has to dispose them), and back out through returns. A path that ends anywhere else is a leak, including a method whose body
///     isn't in this compilation. A method that returns a contract response becomes a source itself, so its callers are checked the same way.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UndisposedResponseAnalyzer : DiagnosticAnalyzer {
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Diagnostics.UndisposedResponse);

    public override void Initialize(AnalysisContext context) {
        // Razor output is generated code, so it has to be analyzed and reported on explicitly
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start => {
            if (start.Compilation.GetTypeByMetadataName("System.Net.Http.HttpResponseMessage") is not { } response) {
                return;
            }

            var wrappers = new ConcurrentDictionary<IMethodSymbol, bool>(SymbolEqualityComparer.Default);
            start.RegisterOperationAction(operation => {
                var invocation = (IInvocationOperation)operation.Operation;
                if (!Carries(response, invocation.TargetMethod.ReturnType)) {
                    return;
                }

                var ownership = new Ownership(response, operation.Compilation, wrappers);
                if (ownership.IsSource(invocation.TargetMethod) && !ownership.Handled(invocation)) {
                    operation.ReportDiagnostic(Diagnostic.Create(Diagnostics.UndisposedResponse, invocation.Syntax.GetLocation(),
                        $"{invocation.TargetMethod.ContainingType.Name}.{invocation.TargetMethod.Name}"));
                }
            }, OperationKind.Invocation);
        });
    }

    // OperationKind.CollectionExpression, which Roslyn 4.8 (what this builds against) doesn't define; null when the host compiler doesn't either
    private static readonly OperationKind? _collectionExpression = Enum.TryParse<OperationKind>("CollectionExpression", out var kind) ? kind : null;

    /// <summary>The response itself, or a type that holds one: <c>Task&lt;HttpResponseMessage&gt;</c>, its awaiter, a list or array of responses, a delegate returning one.</summary>
    private static bool Carries(ITypeSymbol response, ITypeSymbol? type) => type switch {
        IArrayTypeSymbol array => Carries(response, array.ElementType),
        INamedTypeSymbol named => SymbolEqualityComparer.Default.Equals(named, response) || named.TypeArguments.Any(argument => Carries(response, argument)),
        _ => false,
    };

    /// <summary>A method with [NTHttpGet] etc., or one implementing such an interface method (a generated client's).</summary>
    private static bool IsContractMethod(IMethodSymbol method) =>
        GetHttp(method) is not null || method.ContainingType.AllInterfaces.SelectMany(i => i.GetMembers().OfType<IMethodSymbol>())
            .Any(m => GetHttp(m) is not null && SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(m), method));

    /// <summary>Follows one response from the call that produced it until it's disposed.</summary>
    private sealed class Ownership(ITypeSymbol _response, Compilation _compilation, ConcurrentDictionary<IMethodSymbol, bool> _wrappers) {
        private readonly HashSet<ISymbol> _visited = new(SymbolEqualityComparer.Default);

        // The methods the response was passed into, each with the call that passed it, so a return from one leads back to that call
        private readonly Dictionary<IMethodSymbol, IOperation> _calls = new(SymbolEqualityComparer.Default);

        private bool Carries(ITypeSymbol? type) => UndisposedResponseAnalyzer.Carries(_response, type);

        /// <summary>A contract method, or a method of this compilation that returns what one of them returns.</summary>
        public bool IsSource(IMethodSymbol method) => IsContractMethod(method) || Wraps(method.OriginalDefinition);

        private bool Wraps(IMethodSymbol method) =>
            _wrappers.TryGetValue(method, out var known)
                ? known
                : _visited.Add(method) && Body(method) is { } body
                    && (_wrappers[method] = body.Descendants().OfType<IInvocationOperation>().Any(call => Carries(call.TargetMethod.ReturnType) && IsSource(call.TargetMethod)));

        public bool Handled(IOperation value) {
            var parent = value.Parent;
            switch (parent) {
                // The same value, passed through, or the task's result: the response
                case IConversionOperation or IConditionalOperation or ICoalesceOperation or ISwitchExpressionArmOperation or ISwitchExpressionOperation or IAwaitOperation or IDelegateCreationOperation:
                    return Handled(parent);
                // An element of an array (a params array argument), or of a collection expression, written or implicit (a params span argument: Task.WhenAll(a, b) on C# 13+).
                // Roslyn 4.8 has no operation kind for a collection expression, so there it's matched by syntax; later compilers by the kind's name
                case IArrayInitializerOperation { Parent: IArrayCreationOperation creation }:
                    return Handled(creation);
                case not null when parent.Syntax is CollectionExpressionSyntax || parent.Kind == _collectionExpression:
                    return Handled(parent);
                case IArrayElementReferenceOperation element when element.ArrayReference == value:
                    return Handled(element);
                // Dispose() on the response itself (disposing a task doesn't dispose its result), or a call that passes the response on: EnsureSuccessStatusCode(), GetAwaiter().GetResult()
                case IInvocationOperation call when call.Instance == value:
                    return (call.TargetMethod.Name is "Dispose" or "DisposeAsync" && IsResponse(value.Type)) || (Carries(call.Type) && Handled(call));
                // A task's Result, or a list's indexer, is the response; any other property only reads it
                case IPropertyReferenceOperation property when property.Instance == value:
                    return Carries(property.Type) && Handled(property);
                case IConditionalAccessOperation access when access.Operation == value:
                    return access.WhenNotNull.DescendantsAndSelf().OfType<IConditionalAccessInstanceOperation>().FirstOrDefault() is { } instance && Handled(instance);
                case IConditionalAccessOperation access when access.WhenNotNull == value:
                    return Handled(access);
                case IForEachLoopOperation loop when loop.Collection == value:
                    return loop.LoopControlVariable is IVariableDeclaratorOperation each && ReferencesHandled(each.Symbol, loop.Body);
                case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator }:
                    return (IsUsing(declarator) && IsResponse(declarator.Symbol.Type)) || ReferencesHandled(declarator.Symbol, Root(declarator));
                case IUsingOperation:
                    return IsResponse(value.Type);
                case ISimpleAssignmentOperation assignment when assignment.Value == value:
                    return Held(assignment.Target);
                case IArgumentOperation argument:
                    return Passed(argument);
                case IReturnOperation ret:
                    return Returned(ret);
                default:
                    return false;
            }
        }

        /// <summary>The response went into a local, field, property, array or collection: follow that.</summary>
        private bool Held(IOperation holder) {
            switch (holder) {
                case ILocalReferenceOperation local:
                    return ReferencesHandled(local.Local, Root(holder));
                case IPropertyReferenceOperation { Property.IsIndexer: true, Instance: { } owner }:
                    return Held(owner);
                case IArrayElementReferenceOperation element:
                    return Held(element.ArrayReference);
                // A field or property: its type has to dispose it, as CA2213 expects
                case IMemberReferenceOperation { Member: IFieldSymbol or IPropertySymbol } member:
                    return MemberHandled(member.Member.OriginalDefinition);
                // The list a collection initializer adds to: new List<HttpResponseMessage> { response }
                case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ImplicitReceiver }:
                    var initializer = holder.Parent;
                    while (initializer is not null and not IObjectOrCollectionInitializerOperation) {
                        initializer = initializer.Parent;
                    }

                    return initializer?.Parent is { } creation && Handled(creation);
                default:
                    return false; // a discard, or something that isn't tracked
            }
        }

        /// <summary>Passed to a method of this compilation: follow the parameter through its body. A method without one only passes on its result (Task.WhenAll) or adds it to a collection (List.Add).</summary>
        private bool Passed(IArgumentOperation argument) {
            if (argument.Parameter is not { } parameter || argument.Parent is not { } call) {
                return false;
            }

            if (parameter.ContainingSymbol is IMethodSymbol method && Body(method.OriginalDefinition) is { } body) {
                var callee = method.OriginalDefinition;
                _calls[callee] = call;
                var handled = ReferencesHandled(parameter.OriginalDefinition, body);
                _calls.Remove(callee);
                return handled;
            }

            return (Carries(call.Type) && Handled(call)) || (call is IInvocationOperation { Instance: { } owner } && Carries(owner.Type) && Held(owner));
        }

        /// <summary>
        ///     Returned from a method the response was passed into: back to that call. From the method that made the call: to its callers, which are checked as calls to a source. From a
        ///     lambda: to whatever calls the delegate, as long as the delegate returns the response (an event handler's Func&lt;Task&gt; drops it).
        /// </summary>
        private bool Returned(IReturnOperation ret) {
            for (var function = ret.Parent; function is not null; function = function.Parent) {
                if (function is IAnonymousFunctionOperation lambda) {
                    return Carries(lambda.Symbol.ReturnType) && Handled(lambda);
                }

                if (function is ILocalFunctionOperation local) {
                    return ReturnedFrom(local.Symbol);
                }
            }

            return _compilation.GetSemanticModel(ret.Syntax.SyntaxTree).GetEnclosingSymbol(ret.Syntax.SpanStart) is IMethodSymbol method && ReturnedFrom(method);
        }

        private bool ReturnedFrom(IMethodSymbol method) => _calls.TryGetValue(method.OriginalDefinition, out var call) ? Handled(call) : Carries(method.ReturnType);

        private bool ReferencesHandled(ISymbol symbol, IOperation root) =>
            _visited.Add(symbol) && root.Descendants().Any(reference => reference switch {
                ILocalReferenceOperation local => SymbolEqualityComparer.Default.Equals(local.Local, symbol),
                IParameterReferenceOperation parameter => SymbolEqualityComparer.Default.Equals(parameter.Parameter.OriginalDefinition, symbol),
                _ => false,
            } && Followed(reference));

        private bool MemberHandled(ISymbol member) =>
            _visited.Add(member) && member.ContainingType.DeclaringSyntaxReferences.Any(declaration => {
                var model = _compilation.GetSemanticModel(declaration.SyntaxTree);
                return declaration.GetSyntax().DescendantNodes().OfType<IdentifierNameSyntax>().Where(name => name.Identifier.ValueText == member.Name)
                    .Select(name => model.GetOperation(name.Parent is MemberAccessExpressionSyntax access && access.Name == name || name.Parent is MemberBindingExpressionSyntax ? name.Parent : name))
                    .Any(reference => reference is IMemberReferenceOperation found && SymbolEqualityComparer.Default.Equals(found.Member.OriginalDefinition, member) && Followed(reference));
            });

        // A reference that reads the value, not one that overwrites it
        private bool Followed(IOperation reference) => !(reference.Parent is ISimpleAssignmentOperation assignment && assignment.Target == reference) && Handled(reference);

        private IOperation? Body(IMethodSymbol method) =>
            (method.PartialImplementationPart ?? method).DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is { } syntax
                ? _compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax)
                : null;

        private bool IsResponse(ITypeSymbol? type) =>
            SymbolEqualityComparer.Default.Equals(type, _response) || type?.SpecialType == SpecialType.System_IDisposable || type?.ToDisplayString() == "System.IAsyncDisposable";

        private static bool IsUsing(IOperation declarator) =>
            declarator.Parent?.Parent is { } group && (group.Parent is IUsingDeclarationOperation or IUsingOperation);

        private static IOperation Root(IOperation operation) {
            while (operation.Parent is { } parent) {
                operation = parent;
            }

            return operation;
        }
    }
}