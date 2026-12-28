using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Collections.Generic;
using System.Linq;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

/// <summary>Per-contract output shared by client and server: authorization metadata and CanXAsync() checks.</summary>
internal static class ContractGeneration {
    public static ContractModel Build(INamedTypeSymbol contract, Location location) {
        var methods = ContractMethods(contract).Select(method => {
            // Interface-level first, then method-level: the order MVC uses for controller + action
            var attributes = contract.GetAttributes().Concat(method.GetAttributes()).Where(IsAuthorizationAttribute).ToList();
            return new PermissionInfo(
                method.Name,
                $"new object[] {{ {string.Join(", ", attributes.Select(AttributeSource))} }}",
                attributes.Any(IsAuthorizeData) && !attributes.Any(IsAllowAnonymous));
        });

        var permissions = methods.ToList();
        var diagnostics = permissions.Where(m => m.RequiresAuthorization).GroupBy(m => m.MethodName)
            .Where(overloads => overloads.Select(m => m.Metadata).Distinct().Count() > 1)
            .Select(overloads => DiagnosticInfo.Create(Diagnostics.OverloadPermissionsDiffer, location, $"{contract.Name}.{overloads.Key}", CheckName(overloads.Key)))
            .Concat(ApiVersions.Invalid(contract)
                .Select(v => DiagnosticInfo.Create(Diagnostics.InvalidApiVersion, v.Attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? location, v.Version, v.Target)));

        return new ContractModel(Namespace(contract), UniqueName(contract), Fqn(contract),
            new EquatableArray<PermissionInfo>([.. permissions]), new EquatableArray<DiagnosticInfo>([.. diagnostics]));
    }

    /// <summary>Fully qualified name of the generated class holding the contract's metadata arrays (M0, M1...).</summary>
    public static string PermissionsClass(ContractModel contract) => Qualified(contract.Namespace, PermissionsName(contract.Name));

    /// <summary>Each contract once, even when both a client and a server class in the project use it.</summary>
    public static IEnumerable<ContractModel> Distinct(IEnumerable<ContractModel> contracts) => contracts.GroupBy(c => c.ContractType).Select(g => g.First());

    public static void Emit(SourceProductionContext context, ContractModel contract) {
        var w = new CodeWriter().Header(contract.Namespace);
        w.Line($"/// <summary>Authorization rules of {contract.Name}, and checks for whether the current user may call its methods.</summary>");
        w.Open($"internal static class {PermissionsName(contract.Name)}");
        for (var i = 0; i < contract.Methods.Count; i++) {
            w.Line($"/// <summary>Authorization attributes of {contract.Name}.{contract.Methods[i].MethodName}.</summary>");
            w.Line("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
            w.Line($"internal static readonly object[] M{i} = {contract.Methods[i].Metadata};");
        }

        var authorizer = $"global::NT.Blazor.Contracts.IContractAuthorizer<{contract.ContractType}>";
        var checks = contract.Methods.Select((m, i) => (Method: m, Index: i)).Where(x => x.Method.RequiresAuthorization).GroupBy(x => x.Method.MethodName);
        foreach (var overloads in checks) {
            var name = CheckName(overloads.Key);
            // Reported as OverloadPermissionsDiffer by Build
            if (overloads.Select(x => x.Method.Metadata).Distinct().Count() > 1) {
                continue;
            }

            w.Line();
            w.Line($"/// <summary>Whether the current user may call {contract.Name}.{overloads.Key}.</summary>");
            w.Line($"[global::NT.Blazor.Contracts.ContractPermission(typeof({contract.ContractType}), {Literal(overloads.Key)})]");
            w.Line($"public static async global::System.Threading.Tasks.Task<bool> {name}(this {authorizer} authorizer) =>");
            w.Line($"    await authorizer.AuthorizeAsync(M{overloads.First().Index}).ConfigureAwait(false) == global::NT.Blazor.Contracts.ContractAccess.Allowed;");
        }

        context.AddSource(HintName(contract.Namespace, contract.Name, "Permissions"), w.ToString());
    }

    /// <summary>IUserRepository -> UserRepositoryPermissions.</summary>
    private static string PermissionsName(string contractName) =>
        (contractName.Length > 1 && contractName[0] == 'I' && char.IsUpper(contractName[1]) ? contractName.Substring(1) : contractName) + "Permissions";

    /// <summary>SaveAsync -> CanSaveAsync, Save -> CanSaveAsync.</summary>
    public static string CheckName(string methodName) =>
        "Can" + methodName + (methodName.EndsWith("Async", System.StringComparison.Ordinal) ? "" : "Async");

    public static string AttributeSource(AttributeData attribute) {
        var arguments = string.Join(", ", attribute.ConstructorArguments.Select(ConstantSource));
        var named = attribute.NamedArguments.Select(a => $"{Id(a.Key)} = {ConstantSource(a.Value)}").ToList();
        return $"new {Erased(attribute.AttributeClass!)}({arguments})" + (named.Count == 0 ? "" : $" {{ {string.Join(", ", named)} }}");
    }

    private static string ConstantSource(TypedConstant constant) =>
        constant.IsNull ? "null"
        : constant.Kind == TypedConstantKind.Array ? $"new {Erased(constant.Type!)} {{ {string.Join(", ", constant.Values.Select(ConstantSource))} }}"
        : constant.Kind == TypedConstantKind.Type ? $"typeof({Erased((ITypeSymbol)constant.Value!)})"
        : constant.Value is string text ? Literal(text)
        : $"({Erased(constant.Type!)})({Primitive(constant.Value!)})";
}