using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractRequest;

/// <summary>
///     How each contract method's attributes put its parameters on the wire, and every reason a method can't be expressed. The client reports a reason as NTBC0004, the server as NTBC0005.
/// </summary>
public class ReadTests {

    // The arguments are the method's attributes, its parameter list and the fragment the reason must contain (README: "Unsupported cases")
    public static TheoryData<string, string, string> UnsupportedMethods => new() {
        { "", "", "no HTTP attribute" },
        { "[NTHttpGet(\"/q?x=1\")]", "", "query strings in the route template are not supported" },
        { "[NTHttpGet(\"/o/{obj.Id}\")]", "Dto obj", "{obj.Property}" },
        { "[NTHttpGet(\"/i/{id?}\")]", "int? id", "optional route values like {id?} are not supported" },
        { "[NTHttpGet(\"/i/{id:int?}\")]", "int? id", "optional route values like {id?} are not supported" },
        { "[NTHttpGet(\"/v{v:apiVersion?}/i\")]", "", "optional route values like {id?} are not supported" },
        { "[NTHttpGet(\"/f\")]", "[NTFile(ContentType = nameof(type))] Stream file, string type", "file parameters need POST, PUT or PATCH" },
        { "[NTHttpPost(\"/f\")]", "Stream file", "file parameter 'file' needs [NTFile(ContentType = nameof(...))]" },
        { "[NTHttpPost(\"/f\")]", "[NTFile(ContentType = nameof(type))] Stream file, int type", "must name string parameters" },
        { "[NTHttpPost(\"/f\")]", "[NTFile(ContentType = nameof(type))] Stream[] files, string type", "collections of strings, one item per stream" },
        { "[NTHttpPost(\"/f\")]", "StreamHolder holder", "'holder' holds a Stream, which can't be bound" },
        { "[NTHttpGet(\"/c\")]", "List<Dto> items", "collection parameter 'items' must hold simple values" },
        { "[NTHttpGet(\"/n\")]", "NestedQuery query", "property 'Inner' of query object 'query' must be a simple value or an array of them (or give the type a BindAsync method)" },
        { "[NTHttpGet(\"/n\")]", "BoundQuery query", "property 'Inner' of query object 'query' must be a simple value, a key/value pair of them, or a collection of either" },
        { "[NTHttpGet(\"/r/{ids}\")]", "List<int> ids", "route parameter 'ids' must be a simple value" },
        { "[NTHttpGet(\"/h\")]", "[NTHeader(\"X-Tags\")] string[] tags", "header parameter 'tags' must be a simple value" },
        { "[NTHttpPost(\"/b\")]", "[NTBody] Dto first, [NTBody] Dto second", "only one parameter can be the body" },
    };

    [Theory]
    [MemberData(nameof(UnsupportedMethods))]
    public void ClientMethodThatCannotBeExpressed_ReportsNTBC0004WithReason(string attributes, string parameters, string reason) {
        // Arrange
        var source = Source(attributes, parameters, "[GenerateHttpClient] public partial class Fail : IFail { }");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostics = result.GeneratorDiagnostics.Where(d => d.Id == "NTBC0004").ToList();
        diagnostics.Should().ContainSingle();
        diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostics[0].GetMessage().Should().Contain("IFail.UnderTestAsync").And.Contain(reason);
        result.CompilationErrors.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(UnsupportedMethods))]
    public void ServerMethodThatCannotBeExpressed_ReportsNTBC0005WithReasonAndMapsNoEndpoint(string attributes, string parameters, string reason) {
        // Arrange
        var source = Source(attributes, parameters, $$"""
            [GenerateEndpoints]
            public class Fail : IFail
            {
                public Task<int> OkAsync() => Task.FromResult(1);
                public Task<int> UnderTestAsync({{parameters}}) => Task.FromResult(1);
            }
            """);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostics = result.GeneratorDiagnostics.Where(d => d.Id == "NTBC0005").ToList();
        diagnostics.Should().ContainSingle();
        diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostics[0].GetMessage().Should().Contain("IFail.UnderTestAsync").And.Contain(reason);
        var server = result.Source("NT.Blazor.Contracts.Server.g.cs");
        server.Should().Contain("\"Ok\"").And.NotContain("\"Under Test\"");
    }


    [Fact]
    public void ClientMethodWithRefParameter_ReportsNTBC0004WithReason() {
        // Arrange
        var source = Source("[NTHttpGet(\"/r\")]", "ref int x", "[GenerateHttpClient] public partial class Fail : IFail { }");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Single(d => d.Id == "NTBC0004");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().Should().Contain("IFail.UnderTestAsync").And.Contain("parameter 'x' is passed by reference");
    }

    [Fact]
    public void ServerMethodWithRefParameter_ReportsNTBC0005WithReason() {
        // Arrange
        var source = Source("[NTHttpGet(\"/r\")]", "ref int x", """
            [GenerateEndpoints]
            public class Fail : IFail
            {
                public Task<int> OkAsync() => Task.FromResult(1);
                public Task<int> UnderTestAsync(ref int x) => Task.FromResult(1);
            }
            """);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Single(d => d.Id == "NTBC0005");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().Should().Contain("IFail.UnderTestAsync").And.Contain("parameter 'x' is passed by reference");
    }

    [Fact]
    public void ClientMethodWithRefParameter_StillCompiles() {
        // Arrange
        var source = Source("[NTHttpGet(\"/r\")]", "ref int x", "[GenerateHttpClient] public partial class Fail : IFail { }");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void ServerMethodWithRefParameter_StillCompiles() {
        // Arrange
        var source = Source("[NTHttpGet(\"/r\")]", "ref int x", """
            [GenerateEndpoints]
            public class Fail : IFail
            {
                public Task<int> OkAsync() => Task.FromResult(1);
                public Task<int> UnderTestAsync(ref int x) => Task.FromResult(1);
            }
            """);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public async Task ClientMethodThatCannotBeExpressed_GeneratesForwarderThatThrowsNotSupported() {
        // Arrange
        var result = GeneratorHarness.Run(Source("[NTHttpGet(\"/q?x=1\")]", "", "[GenerateHttpClient] public partial class Fail : IFail { }"));
        var assembly = ClientGeneration.GeneratedCode.Load(result);
        var client = Activator.CreateInstance(assembly.GetType("Demo.Fail.Fail", throwOnError: true)!, new HttpClient(new ClientGeneration.RecordingHandler()))!;

        // Act
        var act = () => ClientGeneration.GeneratedCode.InvokeAsync(client, "UnderTestAsync");

        // Assert
        await act.Should().ThrowAsync<NotSupportedException>().WithMessage("*NTBC0004*");
    }

    [Theory]
    [InlineData("NTHttpQuery", true)]
    [InlineData("NTHttpPost", true)]
    [InlineData("NTHttpPut", true)]
    [InlineData("NTHttpPatch", true)]
    [InlineData("NTHttpGet", false)]
    [InlineData("NTHttpDelete", false)]
    public void ServerWithOneComplexParameter_BindsItFromBodyOnlyForVerbsThatCarryOne(string attribute, bool isBody) {
        // Arrange
        var source = Source($"[{attribute}(\"/find\")]", "Dto filter", """
            [GenerateEndpoints]
            public class Fail : IFail
            {
                public Task<int> OkAsync() => Task.FromResult(1);
                public Task<int> UnderTestAsync(Dto filter) => Task.FromResult(1);
            }
            """);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var server = result.Source("NT.Blazor.Contracts.Server.g.cs");
        result.CompilationErrors.Should().BeEmpty();
        server.Contains("[global::Microsoft.AspNetCore.Mvc.FromBody] global::Demo.Fail.Dto filter").Should().Be(isBody);
        server.Contains("[global::Microsoft.AspNetCore.Http.AsParameters] global::Demo.Fail.Dto filter").Should().Be(!isBody);
    }

    [Theory]
    [InlineData("NTHttpQuery", true)]
    [InlineData("NTHttpPost", true)]
    [InlineData("NTHttpPut", true)]
    [InlineData("NTHttpPatch", true)]
    [InlineData("NTHttpGet", false)]
    [InlineData("NTHttpDelete", false)]
    public void ClientWithOneComplexParameter_SendsItAsBodyOnlyForVerbsThatCarryOne(string attribute, bool isBody) {
        // Arrange
        var source = Source($"[{attribute}(\"/find\")]", "Dto filter", "[GenerateHttpClient] public partial class Fail : IFail { }");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var client = result.Source("Fail.HttpClient.g.cs");
        result.CompilationErrors.Should().BeEmpty();
        client.Contains("__request.Content = global::NT.Blazor.Contracts.ContractHttp.Body(filter, __json);").Should().Be(isBody);
        client.Contains("ContractHttp.Query(__query, \"Id\", __filter_.Id)").Should().Be(!isBody);
    }

    [Fact]
    public async Task ClientMethodWithAFile_SendsSimpleValuesAsFormFieldsAndNTQueryInTheUrl() {
        // Arrange
        var source = Source("[NTHttpPost(\"/upload\")]", "[NTFile(ContentType = nameof(type))] Stream file, string type, string note, int[] ranks, [NTQuery] int page",
            "[GenerateHttpClient] public partial class Fail : IFail { }");
        var assembly = ClientGeneration.GeneratedCode.Load(GeneratorHarness.Run(source));
        var handler = new ClientGeneration.RecordingHandler("1");
        var client = Activator.CreateInstance(assembly.GetType("Demo.Fail.Fail", throwOnError: true)!, new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") })!;

        // Act
        await ClientGeneration.GeneratedCode.InvokeAsync(client, "UnderTestAsync", new MemoryStream([1]), "text/plain", "secret note", new[] { 3, 4 }, 2);

        // Assert
        var request = handler.Requests.Should().ContainSingle().Subject;
        request.RequestUri!.Query.Should().Be("?page=2");
        var fields = new List<string>();
        foreach (var part in ((MultipartFormDataContent)request.Content!).Where(c => c.Headers.ContentDisposition?.FileName is null)) {
            fields.Add($"{part.Headers.ContentDisposition!.Name}={await part.ReadAsStringAsync(TestContext.Current.CancellationToken)}");
        }
        fields.Should().Equal("note=secret note", "ranks=3", "ranks=4");
    }

    private static string Source(string attributes, string parameters, string implementation) => $$"""
        namespace Demo.Fail
        {
            using System.Collections.Generic;
            using System.IO;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public record Dto(int Id);

            public record StreamHolder(Stream Content);

            public class NestedQuery
            {
                public int A { get; set; }
                public Dto? Inner { get; set; }
            }

            public class BoundQuery
            {
                public int A { get; set; }
                public Dto? Inner { get; set; }
                public static ValueTask<BoundQuery?> BindAsync(Microsoft.AspNetCore.Http.HttpContext context) => default;
            }

            public interface IFail
            {
                [NTHttpGet("/ok")] Task<int> OkAsync();

                {{attributes}}
                Task<int> UnderTestAsync({{parameters}});
            }

            {{implementation}}
        }
        """;
}