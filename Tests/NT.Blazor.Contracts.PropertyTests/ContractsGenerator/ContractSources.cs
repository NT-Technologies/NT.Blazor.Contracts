namespace NT.Blazor.Contracts.PropertyTests.ContractsGenerator;

/// <summary>
///     Generators of C# source: a contract with any mix of the shapes the generator supports, a class that serves it and a client that calls it.
/// </summary>
internal static class ContractSources {
    // Keywords, and the names the generated code itself uses
    private static readonly string[] _parameterNames = ["id", "@class", "@event", "request", "client", "query", "form", "json", "options", "value", "endpoint", "endpoints", "group", "groups", "api", "versioned", "services", "inner", "provider",
        "context", "next", "http", "app", "authorizer", "conventions", "_client", "_api", "_inner", "_authorizer", "_name", "access", "@await", "Name"];

    // Not the generated client's own members (Transport, CreateApi, CreateJsonOptions, ConfigureJson), which a method of the same name collides with
    private static readonly string[] _methodNames = ["Get", "SaveAsync", "Send", "Request", "Query", "@Delete", "@new", "Task", "System", "M0", "CanGet", "NT"];

    private static readonly string[] _namespaces = ["Demo", "Demo.@event.@class", "Demo.System", "NT.Blazor.Contracts.Demo", "System.Demo", "Demo.Microsoft.NT"];

    private static readonly string[] _simple = ["string", "int", "bool", "char", "decimal", "double", "global::System.Guid", "global::System.DateTimeOffset", "global::System.DateOnly", "global::System.TimeSpan", "global::System.Uri", "Kind"];

    private static readonly string[] _returns = ["Task", "Task<int>", "Task<string>", "Task<string?>", "Task<Item>", "Task<Item?>", "Task<Item[]>", "Task<List<Item>>", "Task<Dictionary<string, Item?>>", "ValueTask", "ValueTask<int?>", "ValueTask<Item>",
        "Task<IAsyncEnumerable<Item>>", "Task<Box<Item?>>", "Task<Outer.Nested>", "Task<(int A, string? B)>", "Task<Result<Item>>", "ValueTask<Result<Item[]>>"];

    /// <summary>A parameter's declaration, and its route placeholder when it has one.</summary>
    private sealed record Parameter(string Declaration, string Route = "", bool Optional = false);

    private static Gen<Parameter> ParameterNamed(string name) => Gen.Select(Gen.OneOf(_simple), Gen.Int[0, 11], (type, shape) => shape switch {
        0 or 1 => new Parameter($"{type} {name}", $"/{{{name.TrimStart('@')}}}"),
        2 or 3 => new Parameter($"{type} {name}"),
        4 => new Parameter($"{type}? {name} = null", Optional: true),
        5 => new Parameter($"{type}[] {name}"),
        6 => new Parameter($"IReadOnlyList<{type}>? {name}"),
        7 => new Parameter($"[NTHeader(\"X-Value-{name.Length}\")] {type} {name}"),
        8 => new Parameter($"[NTAliasAs(\"other-{name.TrimStart('@')}\")] {type} {name}"),
        9 => new Parameter($"[NTQuery] Filter {name}"),
        10 => new Parameter($"Kind {name} = Kind.@default", Optional: true),
        _ => new Parameter($"string {name} = \"a\\\"{{b}}\\n\\\\\"", Optional: true),
    });

    private static readonly Gen<string[]> _attributes = Gen.OneOf("", "[NTAuthorize]", "[NTAuthorize(Policy = \"a\\\"b\")]", "[NTApiVersion(1.0)]", "[NTApiVersion(\"2024-01-01-beta\", Deprecated = true)]",
        "[NTHeaders(\"X-Fixed: a\\\"b\", \"nothing\")]").Array[0, 2];

    private static readonly Gen<string> _docs = Gen.OneOf("", "/// <summary>Quotes \" and {braces} \\ and <see cref=\"Item\"/>.</summary>", "/// <summary>Unclosed <b>.</summary>", "/// <response code=\"404\">Not */ found.</response>");

    private static Gen<(string Contract, string Implementation)> Method(string name, int index) =>
        from names in Gen.Shuffle(_parameterNames, 0, 4)
        from parameters in names.Aggregate(Gen.Const(new List<Parameter>()), (all, parameter) => Gen.Select(all, ParameterNamed(parameter), (list, next) => new List<Parameter>([.. list, next])))
        from returns in Gen.OneOf(_returns)
        from verb in Gen.OneOf("Get", "Post", "Put", "Patch", "Delete", "Query")
        from content in Gen.OneOf(Content.None, Content.Body, Content.File, Content.Files)
        from cancellation in Gen.Bool
        from attributes in _attributes
        from anonymous in Gen.OneOf("", "", "", "[global::Microsoft.AspNetCore.Authorization.AllowAnonymous]")
        from docs in _docs
        select Source(name, index, parameters, returns, verb, verb is "Get" or "Delete" || (verb == "Query" && content != Content.Body) ? Content.None : content, cancellation, [.. attributes, anonymous], docs);

    private static (string, string) Source(string name, int index, List<Parameter> parameters, string returns, string verb, Content content, bool cancellation, string[] attributes, string docs) {
        var route = $"/api/m{index}" + string.Concat(parameters.Select(p => p.Route));
        var declarations = parameters.Where(p => !p.Optional).Select(p => p.Declaration).Concat(content switch {
            Content.Body => ["[NTBody] Item? body"],
            Content.File => ["[NTFile(ContentType = nameof(uploadType), FileName = nameof(uploadName))] global::System.IO.Stream? upload", "string? uploadType", "string uploadName", "Item extra"],
            Content.Files => ["[NTFile(ContentType = nameof(uploadTypes), FileName = nameof(uploadNames))] IReadOnlyList<global::System.IO.Stream> uploads", "List<string> uploadTypes", "string[] uploadNames"],
            _ => Array.Empty<string>(),
        }).Concat(parameters.Where(p => p.Optional).Select(p => p.Declaration))
            .Concat(cancellation ? ["CancellationToken cancellationToken = default"] : Array.Empty<string>());
        var signature = $"{returns} {name}({string.Join(", ", declarations)})";
        return ($"{docs}\n[NTHttp{verb}(\"{route}\")] {string.Concat(attributes.Distinct())}\n{signature};", $"public {signature} => throw new global::System.NotImplementedException();");
    }

    private enum Content { None, Body, File, Files }

    /// <summary>A contract of one to four methods, some of them inherited, with everything around it.</summary>
    public static readonly Gen<string> Supported =
        from ns in Gen.OneOf(_namespaces)
        from name in Gen.OneOf("IThings", "Things", "I", "Ithings", "@interface")
        from access in Gen.OneOf("public", "internal")
        from names in Gen.Shuffle(_methodNames, 1, 4)
        from methods in names.Select((method, i) => (method, i)).Aggregate(Gen.Const(new List<(string Contract, string Implementation)>()), (all, next) => Gen.Select(all, Method(next.method, next.i), (list, method) => new List<(string, string)>([.. list, method])))
        from attributes in _attributes
        from inherited in Gen.Int[0, 3]
        from failure in Gen.OneOf("ContractAccess", "global::System.Exception")
        select $$"""
            #nullable enable
            [assembly: global::NT.Blazor.Contracts.ContractConverters(typeof({{ns}}.Converters))]
            namespace {{ns}} {
                using global::System.Collections.Generic;
                using global::System.Threading;
                using global::System.Threading.Tasks;
                using global::NT.Blazor.Contracts;

                public enum Kind { @default, Other = 5 }
                public record Item(int Id, string? Name);
                public record Box<T>(T Value);
                public class Filter { public string? Term { get; set; } public int[]? Pages { get; set; } public int Computed => 1; }
                public class Outer { public record Nested(int Id); }
                public class Result<T> { }
                public static class Converters {
                    public static Result<T> ToResult<T>(IContractResponse<T> response) => new();
                    public static global::Microsoft.AspNetCore.Http.IResult ToHttp<T>(Result<T> result) => global::Microsoft.AspNetCore.Http.Results.Ok();
                    public static Result<T> ToFailure<T>({{failure}} reason) => new();
                }

                {{string.Concat(attributes.Distinct())}}
                {{access}} interface {{name}} : IBase {
                    {{string.Join('\n', methods.Skip(inherited).Select(m => m.Contract))}}
                }

                {{access}} interface IBase {
                    {{string.Join('\n', methods.Take(inherited).Select(m => m.Contract))}}
                }

                [GenerateEndpoints] public class ServerSide : {{name}} {
                    {{string.Join('\n', methods.Select(m => m.Implementation))}}
                }

                [GenerateHttpClient] public partial class ClientSide : {{name}} { }
            }
            """;
}