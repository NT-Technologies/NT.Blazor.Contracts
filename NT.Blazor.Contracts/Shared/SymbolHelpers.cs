using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NT.Blazor.Contracts.Generator;

internal static class SymbolHelpers {

    private static readonly SymbolDisplayFormat _fullyQualifiedNullable =
        SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    // Collections a query parameter can be: the server binds an array (repeated keys) and converts to these
    private static readonly HashSet<string> _queryCollections = [
        "System.Collections.Generic.IEnumerable<T>", "System.Collections.Generic.IReadOnlyCollection<T>", "System.Collections.Generic.IReadOnlyList<T>",
        "System.Collections.Generic.ICollection<T>", "System.Collections.Generic.IList<T>", "System.Collections.Generic.List<T>",
        "System.Collections.Generic.ISet<T>", "System.Collections.Generic.IReadOnlySet<T>", "System.Collections.Generic.HashSet<T>",
    ];

    /// <summary>
    ///     T for IAsyncEnumerable&lt;T&gt;, the items of a server-sent event stream; null for anything else.
    /// </summary>
    public static ITypeSymbol? AsyncItem(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeArguments.Length: 1 } named && named.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.IAsyncEnumerable<T>" ? named.TypeArguments[0] : null;

    /// <summary>
    ///     The element type of an array or of a collection that binds from repeated query keys; null for anything else.
    /// </summary>
    public static ITypeSymbol? CollectionElement(ITypeSymbol type) => type switch {
        IArrayTypeSymbol { Rank: 1 } array => array.ElementType,
        INamedTypeSymbol { TypeArguments.Length: 1 } named when _queryCollections.Contains(named.OriginalDefinition.ToDisplayString()) => named.TypeArguments[0],
        _ => null,
    };

    /// <summary>
    ///     All abstract instance methods on the contract, including inherited interfaces.
    /// </summary>
    public static IEnumerable<IMethodSymbol> ContractMethods(INamedTypeSymbol contract) {
        foreach (var iface in new[] { contract }.Concat(contract.AllInterfaces)) {
            foreach (var member in iface.GetMembers()) {
                if (member is IMethodSymbol { MethodKind: MethodKind.Ordinary, IsStatic: false, IsAbstract: true } method) {
                    yield return method;
                }
            }
        }
    }

    /// <summary>
    ///     Fully qualified type name without reference nullability (valid inside typeof()).
    /// </summary>
    public static string Erased(ITypeSymbol type) =>
        type.TypeKind == TypeKind.Dynamic
            ? "object"
            : type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>
    ///     Fully qualified type name including nullable reference annotations (for declarations).
    /// </summary>
    public static string Fqn(ITypeSymbol type) => type.ToDisplayString(_fullyQualifiedNullable);

    public static AttributeData? GetAttribute(ISymbol symbol, string fullName) =>
        symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == fullName);

    public static AwaitKind GetAwaitKind(ITypeSymbol type) =>
        type is not INamedTypeSymbol named
            ? AwaitKind.None
            : named.OriginalDefinition.ToDisplayString() switch {
                "System.Threading.Tasks.Task" => AwaitKind.Task,
                "System.Threading.Tasks.Task<TResult>" => AwaitKind.TaskOfT,
                "System.Threading.Tasks.ValueTask" => AwaitKind.ValueTask,
                "System.Threading.Tasks.ValueTask<TResult>" => AwaitKind.ValueTaskOfT,
                _ => AwaitKind.None,
            };

    /// <summary>
    ///     Reads [NTHttpGet("/path")], [NTHttpPost(...)] etc.; the verb comes from the attribute's name. Null when the method has none.
    /// </summary>
    public static (string Verb, string Path)? GetHttp(IMethodSymbol method) {
        foreach (var attribute in method.GetAttributes()) {
            if (!InheritsFrom(attribute.AttributeClass, "NT.Blazor.Contracts.NTHttpMethodAttribute")
                || attribute.ConstructorArguments.Length == 0 || attribute.ConstructorArguments[0].Value is not string path) {
                continue;
            }

            // NTHttpGetAttribute -> GET
            var name = attribute.AttributeClass!.Name;
            if (name.EndsWith("Attribute", StringComparison.Ordinal)) {
                name = name.Substring(0, name.Length - "Attribute".Length);
            }

            if (name.StartsWith("NTHttp", StringComparison.Ordinal)) {
                name = name.Substring("NTHttp".Length);
            }

            return (name.ToUpperInvariant(), path);
        }
        return null;
    }

    public static bool HasAttribute(ISymbol symbol, string fullName) => GetAttribute(symbol, fullName) is not null;

    /// <summary>
    ///     Whether the interface declares a method with an HTTP attribute ([NTHttpGet] etc.), which makes it a contract.
    /// </summary>
    public static bool HasRoutes(INamedTypeSymbol type) => type.GetMembers().OfType<IMethodSymbol>().Any(m => GetHttp(m) is not null);

    /// <summary>
    ///     A file name AddSource accepts: anything but letters, digits, '.' and '_' (the '@' of an escaped keyword in a namespace, the brackets of a generic type) becomes '_'.
    /// </summary>
    public static string HintName(string? ns, string className, string suffix) =>
        string.Concat($"{(ns is null ? "" : ns + ".")}{className}.{suffix}.g.cs".Select(c => char.IsLetterOrDigit(c) || c is '.' or '_' ? c : '_'));

    /// <summary>
    ///     The contract's name within its namespace, as an identifier: IRepo&lt;int&gt; -> IRepo_System_Int32_, Outer.IC -> Outer_IC. A plain top-level contract keeps its name.
    /// </summary>
    public static string UniqueName(INamedTypeSymbol contract) {
        var name = contract.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted));
        var ns = Namespace(contract);
        if (ns is not null && name.StartsWith(ns + ".", StringComparison.Ordinal)) {
            name = name.Substring(ns.Length + 1);
        }

        return string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_'));
    }

    /// <summary>
    ///     ForAttributeWithMetadataName runs once for each part of a partial class that carries the attribute; only the first part generates.
    /// </summary>
    public static bool IsFirstAttributed(GeneratorAttributeSyntaxContext context) {
        var attribute = context.Attributes[0];
        var first = context.TargetSymbol.GetAttributes().First(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attribute.AttributeClass));
        return first.ApplicationSyntaxReference?.GetSyntax().Ancestors().FirstOrDefault(n => n is TypeDeclarationSyntax) == context.TargetNode;
    }

    /// <summary>
    ///     Whether code outside the assembly can name the type: public, in public types, with public type arguments.
    /// </summary>
    public static bool IsPublic(INamedTypeSymbol type) =>
        type.DeclaredAccessibility == Accessibility.Public && (type.ContainingType is null || IsPublic(type.ContainingType)) && type.TypeArguments.OfType<INamedTypeSymbol>().All(IsPublic);

    /// <summary>
    ///     The reason the authorization decorator can't implement the contract, or null: it can only implement instance methods, not properties, events or static abstract members.
    /// </summary>
    public static string? UnsupportedMember(INamedTypeSymbol contract) {
        foreach (var member in new[] { contract }.Concat(contract.AllInterfaces).SelectMany(i => i.GetMembers())) {
            if (!member.IsAbstract || member is IMethodSymbol { AssociatedSymbol: not null } || member is not (IMethodSymbol or IPropertySymbol or IEventSymbol)) {
                continue;
            }

            if (member is not IMethodSymbol { MethodKind: MethodKind.Ordinary, IsStatic: false }) {
                return $"'{member.Name}' is not an instance method, and the authorization decorator can only implement instance methods";
            }
        }

        return null;
    }

    /// <summary>
    ///     Escapes identifiers that are C# keywords, and <c>await</c>, which is one inside the async methods the generator writes.
    /// </summary>
    public static string Id(string name) =>
        SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None || name == "await" ? "@" + name : name;

    public static bool IsAllowAnonymous(AttributeData attribute) => Implements(attribute, "Microsoft.AspNetCore.Authorization.IAllowAnonymous");

    /// <summary>
    ///     [Authorize], [AllowAnonymous] and anything else implementing their interfaces.
    /// </summary>
    public static bool IsAuthorizationAttribute(AttributeData attribute) => IsAuthorizeData(attribute) || IsAllowAnonymous(attribute);

    public static bool IsAuthorizeData(AttributeData attribute) => Implements(attribute, "Microsoft.AspNetCore.Authorization.IAuthorizeData");

    /// <summary>
    ///     A public static BindAsync(HttpContext...): minimal APIs let the type bind itself.
    /// </summary>
    public static bool HasBindAsync(ITypeSymbol type) =>
        Unwrap(type).GetMembers("BindAsync").OfType<IMethodSymbol>().Any(m => m is { IsStatic: true, DeclaredAccessibility: Accessibility.Public, Parameters.Length: > 0 }
            && m.Parameters[0].Type.ToDisplayString() == "Microsoft.AspNetCore.Http.HttpContext");

    public static bool IsCancellationToken(ITypeSymbol type) =>
        type.ToDisplayString() == "System.Threading.CancellationToken";

    /// <summary>
    ///     KeyValuePair of simple values, sent as <c>key,value</c>.
    /// </summary>
    public static bool IsKeyValueOfSimple(ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeArguments.Length: 2 } named
        && named.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.KeyValuePair<TKey, TValue>"
        && IsSimple(named.TypeArguments[0]) && IsSimple(named.TypeArguments[1]);

    public static bool IsNonArrayCollection(ITypeSymbol type) =>
        type is not IArrayTypeSymbol
        && type.SpecialType != SpecialType.System_String
        && (type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T
            || type.AllInterfaces.Any(i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T));

    /// <summary>
    ///     Types minimal APIs can bind from a single route/query value.
    /// </summary>
    public static bool IsSimple(ITypeSymbol type) {
        type = Unwrap(type);
        return type.TypeKind == TypeKind.Enum
            || type.SpecialType switch {
                SpecialType.System_Object => false,
                SpecialType.None => type.ToDisplayString() is
                    "System.Guid" or "System.DateTimeOffset" or "System.TimeSpan" or
                    "System.DateOnly" or "System.TimeOnly" or "System.Uri" or
                    "System.Half" or "System.Int128" or "System.UInt128",
                _ => true,
            };
    }

    public static bool IsSimpleOrCollectionOfSimple(ITypeSymbol type) =>
        IsSimple(type) || (CollectionElement(type) is { } element && IsSimple(element));

    /// <summary>
    ///     T for Nullable&lt;T&gt;, otherwise the type itself.
    /// </summary>
    public static ITypeSymbol Unwrap(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;

    public static bool IsSupportedClass(INamedTypeSymbol type) =>
        type.ContainingType is null && !type.IsGenericType && !type.IsStatic && !type.IsAbstract;

    public static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

    public static string? Namespace(INamedTypeSymbol type) =>
        type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString();

    /// <summary>
    ///     Fully qualified name of a top-level type declared in this compilation.
    /// </summary>
    public static string Qualified(string? ns, string name) => $"global::{(ns is null ? "" : ns + ".")}{name}";

    /// <summary>
    ///     The contract is either passed explicitly ([GenerateX(typeof(IFoo))]) or is the single most-derived interface implemented by the class that carries HTTP attributes ([NTHttpGet] etc.).
    /// </summary>
    public static INamedTypeSymbol? ResolveContract(INamedTypeSymbol type, AttributeData attribute, out string error) {
        error = "";
        if (attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is INamedTypeSymbol explicitContract) {
            if (explicitContract.TypeKind != TypeKind.Interface) {
                error = $"'{explicitContract.Name}' is not an interface";
                return null;
            }
            if (!type.AllInterfaces.Contains(explicitContract, SymbolEqualityComparer.Default)) {
                error = $"the class does not implement '{explicitContract.Name}'";
                return null;
            }
            return explicitContract;
        }

        var candidates = type.AllInterfaces
            .Where(HasRoutes)
            .ToList();

        // Prefer the most-derived interface when contracts inherit from each other
        candidates = [.. candidates
            .Where(c => !candidates.Any(other =>
                !SymbolEqualityComparer.Default.Equals(other, c)
                && other.AllInterfaces.Contains(c, SymbolEqualityComparer.Default)))];

        if (candidates.Count == 1) {
            return candidates[0];
        }

        error = candidates.Count == 0
            ? "it implements no interface with HTTP attributes ([NTHttpGet] etc.)"
            : "it implements several interfaces with HTTP attributes; pass the contract explicitly, e.g. [GenerateEndpoints(typeof(IMyRepository))]";
        return null;
    }

    /// <summary>
    ///     " = value" for a parameter with a default, so callers of the generated class can leave it out as they can through the interface.
    /// </summary>
    public static string DefaultValue(IParameterSymbol parameter) =>
        !parameter.HasExplicitDefaultValue
            ? ""
            : " = " + parameter.ExplicitDefaultValue switch {
                null => "default",
                string text => Literal(text),
                bool flag => flag ? "true" : "false",
                var value => $"({Erased(parameter.Type)})({Primitive(value)})",
            };

    /// <summary>
    ///     A constant as source; FormatPrimitive writes NaN and the infinities as bare words.
    /// </summary>
    public static string Primitive(object value) => value switch {
        double d when double.IsNaN(d) || double.IsInfinity(d) => "double." + (double.IsNaN(d) ? "NaN" : d > 0 ? "PositiveInfinity" : "NegativeInfinity"),
        float f when float.IsNaN(f) || float.IsInfinity(f) => "float." + (float.IsNaN(f) ? "NaN" : f > 0 ? "PositiveInfinity" : "NegativeInfinity"),
        _ => SymbolDisplay.FormatPrimitive(value, quoteStrings: true, useHexadecimalNumbers: false),
    };

    /// <summary>
    ///     The declaration of the method's parameters, with their default values when asked.
    /// </summary>
    public static string Parameters(IMethodSymbol method, bool defaults) =>
        string.Join(", ", method.Parameters.Select(p => (p.IsParams ? "params " : "") + p.RefKind switch { RefKind.None => "", RefKind.Out => "out ", RefKind.In => "in ", _ => "ref " } + Fqn(p.Type) + " " + Id(p.Name) + (defaults ? DefaultValue(p) : "")));

    /// <summary>
    ///     Defaults are copied except onto generic methods, which are implemented explicitly, where C# ignores them (CS1066).
    /// </summary>
    public static MethodShape Shape(IMethodSymbol method) => new(
        Id(method.Name),
        Fqn(method.ReturnType),
        Parameters(method, !method.IsGenericMethod),
        string.Join(", ", method.Parameters.Select(p => Id(p.Name))),
        method.IsGenericMethod ? "<" + string.Join(", ", method.TypeParameters.Select(t => t.Name)) + ">" : "",
        method.IsGenericMethod,
        Fqn(method.ContainingType),
        GetAwaitKind(method.ReturnType),
        method.Parameters.Any(p => p.RefKind != RefKind.None));

    public static bool Implements(AttributeData attribute, string interfaceName) =>
        attribute.AttributeClass?.AllInterfaces.Any(i => i.ToDisplayString() == interfaceName) == true;

    /// <summary>
    ///     Whether the type is <paramref name="target" /> or derives from it; false when either is missing.
    /// </summary>
    public static bool DerivesFrom(ITypeSymbol? type, ISymbol? target) {
        for (; type is not null && target is not null; type = type.BaseType) {
            if (SymbolEqualityComparer.Default.Equals(type, target)) {
                return true;
            }
        }
        return false;
    }

    public static bool InheritsFrom(INamedTypeSymbol? type, string fullName) {
        for (var current = type; current is not null; current = current.BaseType) {
            if (current.ToDisplayString() == fullName) {
                return true;
            }
        }
        return false;
    }
}