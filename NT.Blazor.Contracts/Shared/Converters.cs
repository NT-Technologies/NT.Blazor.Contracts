using Microsoft.CodeAnalysis;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

/// <summary>
///     Finds the static methods registered with <c>[assembly: ContractConverters(typeof(...))]</c> that convert a contract method's results. Converters are matched by signature: their types are
///     unified with the contract's return type.
/// </summary>
internal static class Converters {
    private const string _registrationAttribute = "NT.Blazor.Contracts.ContractConvertersAttribute";

    /// <summary>
    ///     Client: <c>R Convert(IApiResponse&lt;X&gt;)</c> or <c>Task&lt;R&gt; Convert(Task&lt;IApiResponse&lt;X&gt;&gt;)</c>, where the contract method returns <c>Task&lt;R&gt;</c>/
    ///             <c>ValueTask&lt;R&gt;</c> (or <c>Task</c>/ <c>ValueTask</c> and the converter returns void/Task).
    /// </summary>
    public static Match? FindClient(ImmutableArray<IMethodSymbol> converters, ITypeSymbol? result, out bool ambiguous) =>
        Best(converters.SelectMany(m => new[] { false, true }.Select(takesTask => (m, takesTask)))
            // A converter taking the task must return one too: its result is the client method's task
            .Where(c => IsContractResponse(Input(c.m, c.takesTask)) && (!c.takesTask || GetAwaitKind(c.m.ReturnType) is AwaitKind.Task or AwaitKind.TaskOfT))
            .Select(c => Construct(c.m, c.takesTask, ResultOf(c.m, c.takesTask), result)), out ambiguous);

    /// <summary>
    ///     Server decorator: <c>R Failure(ContractAccess)</c> or <c>R Failure(Exception)</c>, used to return a failed result instead of throwing when the user may not call the method.
    /// </summary>
    public static Match? FindFailure(ImmutableArray<IMethodSymbol> converters, ITypeSymbol result, out bool ambiguous) =>
        Best(converters
            .Where(m => m.Parameters[0].Type.ToDisplayString() is "System.Exception" or "NT.Blazor.Contracts.ContractAccess")
            .Select(m => Construct(m, m.Parameters[0].Type.ToDisplayString() == "NT.Blazor.Contracts.ContractAccess", m.ReturnType, result)), out ambiguous);

    /// <summary>
    ///     Server: a method returning <c>IResult</c> (or a task of one) that takes the contract method's result, or its task.
    /// </summary>
    public static Match? FindServer(ImmutableArray<IMethodSymbol> converters, ITypeSymbol returnType, ITypeSymbol? result, out bool ambiguous) =>
        Best(converters
            .Where(m => IsHttpResult(m.ReturnType))
            .SelectMany(m => new[]
            {
                Construct(m, true, m.Parameters[0].Type, returnType),
                result is null ? null : Construct(m, false, m.Parameters[0].Type, result),
            }), out ambiguous);

    public static bool IsContractResponse(ITypeSymbol? type) =>
                type?.OriginalDefinition.ToDisplayString() is "NT.Blazor.Contracts.IContractResponse" or "NT.Blazor.Contracts.IContractResponse<T>";

    /// <summary>
    ///     Every public static method of the registered classes that can be called with a single argument.
    /// </summary>
    public static ImmutableArray<IMethodSymbol> Registered(Compilation compilation) =>
        compilation.Assembly.GetAttributes()
            .Where(a => a.AttributeClass?.ToDisplayString() == _registrationAttribute)
            .SelectMany(a => a.ConstructorArguments)
            .SelectMany(c => c.Kind == TypedConstantKind.Array ? c.Values : ImmutableArray.Create(c))
            .Select(c => c.Value)
            .OfType<INamedTypeSymbol>()
            .SelectMany(t => t.GetMembers().OfType<IMethodSymbol>())
            .Where(m => m is { IsStatic: true, MethodKind: MethodKind.Ordinary, Parameters.Length: >= 1 }
                && compilation.IsSymbolAccessibleWithin(m, compilation.Assembly)
                && m.Parameters.Skip(1).All(p => p.IsOptional || p.IsParams))
            .ToImmutableArray();

    /// <summary>
    ///     Task-shaped converters first, then the most specific parameter (Task&lt;IContractResponse&lt;IAsyncEnumerable&lt;T&gt;&gt;&gt; over Task&lt;IContractResponse&lt;T&gt;&gt;), then the least
    ///     generic. A tie between different methods is ambiguous.
    /// </summary>
    private static Match? Best(IEnumerable<Match?> candidates, out bool ambiguous) {
        var ranked = candidates.OfType<Match>()
            .GroupBy(m => (m.TakesTask ? 0 : 1, -Concreteness(m.Method.OriginalDefinition.Parameters[0].Type), m.Method.TypeArguments.Length))
            .OrderBy(g => g.Key)
            .FirstOrDefault()?
            .ToList();
        ambiguous = ranked is { Count: > 1 };
        return ranked?.FirstOrDefault();
    }

    /// <summary>
    ///     Unifies <paramref name="pattern" /> (in terms of the method's type parameters) with <paramref name="actual" /> .
    /// </summary>
    private static Match? Construct(IMethodSymbol method, bool takesTask, ITypeSymbol? pattern, ITypeSymbol? actual) {
        if (pattern is null || actual is null) {
            return pattern is null && actual is null ? new Match(method, takesTask) : null;
        }

        var map = new Dictionary<ITypeParameterSymbol, ITypeSymbol>(SymbolEqualityComparer.Default);
        return !Unify(pattern, actual, method, map) || method.TypeParameters.Any(t => !map.ContainsKey(t))
            ? null
            : new Match(method.IsGenericMethod ? method.Construct(method.TypeParameters.Select(t => map[t]).ToArray()) : method, takesTask);
    }

    /// <summary>
    ///     How many of the type's nodes are fixed rather than the converter's type parameters.
    /// </summary>
    private static int Concreteness(ITypeSymbol type) => type switch {
        ITypeParameterSymbol => 0,
        INamedTypeSymbol named => 1 + named.TypeArguments.Sum(Concreteness),
        IArrayTypeSymbol array => 1 + Concreteness(array.ElementType),
        _ => 1,
    };

    private static ITypeSymbol? Input(IMethodSymbol method, bool takesTask) =>
                !takesTask ? method.Parameters[0].Type
                : GetAwaitKind(method.Parameters[0].Type) == AwaitKind.TaskOfT ? ((INamedTypeSymbol)method.Parameters[0].Type).TypeArguments[0]
                : null;

    private static bool IsHttpResult(ITypeSymbol type) {
        if (GetAwaitKind(type) is AwaitKind.TaskOfT or AwaitKind.ValueTaskOfT) {
            type = ((INamedTypeSymbol)type).TypeArguments[0];
        }

        return type.ToDisplayString() == "Microsoft.AspNetCore.Http.IResult";
    }

    /// <summary>
    ///     The value the converter produces: R for a value-shaped converter, the R in Task&lt;R&gt; for a task-shaped one, null for void/Task.
    /// </summary>
    private static ITypeSymbol? ResultOf(IMethodSymbol method, bool takesTask) {
        return !takesTask
            ? method.ReturnsVoid ? null : method.ReturnType
            : GetAwaitKind(method.ReturnType) == AwaitKind.TaskOfT ? ((INamedTypeSymbol)method.ReturnType).TypeArguments[0] : null;
    }

    private static bool Unify(ITypeSymbol pattern, ITypeSymbol actual, IMethodSymbol method, Dictionary<ITypeParameterSymbol, ITypeSymbol> map) {
        if (pattern is ITypeParameterSymbol parameter && SymbolEqualityComparer.Default.Equals(parameter.DeclaringMethod, method)) {
            if (map.TryGetValue(parameter, out var bound)) {
                return SymbolEqualityComparer.Default.Equals(bound, actual);
            }

            map[parameter] = actual;
            return true;
        }
        return pattern is INamedTypeSymbol named && actual is INamedTypeSymbol actualNamed
            ? SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, actualNamed.OriginalDefinition)
                && named.TypeArguments.Length == actualNamed.TypeArguments.Length
                && named.TypeArguments.Zip(actualNamed.TypeArguments, (p, a) => (p, a)).All(t => Unify(t.p, t.a, method, map))
            : pattern is IArrayTypeSymbol array && actual is IArrayTypeSymbol actualArray
            ? array.Rank == actualArray.Rank && Unify(array.ElementType, actualArray.ElementType, method, map)
            : SymbolEqualityComparer.Default.Equals(pattern, actual);
    }

    /// <summary>
    ///     A constructed converter method, and whether it takes the task rather than its result.
    /// </summary>
    public readonly struct Match(IMethodSymbol method, bool takesTask) {

        /// <summary>
        ///     <c>global::Ns.Type.Method&lt;TArgs&gt;</c>, ready to be called with one argument.
        /// </summary>
        public string Call => $"{Erased(Method.ContainingType)}.{Id(Method.Name)}"
            + (Method.IsGenericMethod ? "<" + string.Join(", ", Method.TypeArguments.Select(Fqn)) + ">" : "");

        public ITypeSymbol Input => TakesTask ? ((INamedTypeSymbol)Method.Parameters[0].Type).TypeArguments[0] : Method.Parameters[0].Type;

        public IMethodSymbol Method { get; } = method;

        public bool TakesTask { get; } = takesTask;
    }
}