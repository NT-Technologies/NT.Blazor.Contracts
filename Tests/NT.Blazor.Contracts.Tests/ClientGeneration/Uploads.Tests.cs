using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using System.Text;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     Methods taking Stream parameters are sent as multipart/form-data: files with their content type and name, simple values and collections as form fields, other values as JSON fields.
/// </summary>
public class UploadsTests {
    private const string _source = """
        namespace Demo.Uploads
        {
            using System.Collections.Generic;
            using System.IO;
            using System.Linq;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public record Meta(int Id);

            public interface IUploads
            {
                [NTHttpPost("/one")]
                Task<string> OneAsync([NTFile(ContentType = nameof(type), FileName = nameof(name))] Stream file, string type, string name, string note, List<int> ranks, Meta meta);

                [NTHttpPost("/many")]
                Task<string> ManyAsync([NTFile(ContentType = nameof(types), FileName = nameof(names))] List<Stream> files, List<string> types, List<string> names);

                [NTHttpPost("/unnamed")]
                Task<string> UnnamedAsync([NTFile(ContentType = nameof(type))] Stream file, string type);
            }

            [GenerateEndpoints]
            public class UploadService : IUploads
            {
                public async Task<string> OneAsync(Stream file, string type, string name, string note, List<int> ranks, Meta meta) =>
                    $"{await new StreamReader(file).ReadToEndAsync()}|{type}|{name}|{note}|{string.Join(",", ranks)}|{meta.Id}";

                public async Task<string> ManyAsync(List<Stream> files, List<string> types, List<string> names)
                {
                    var contents = new List<string>();
                    foreach (var file in files)
                    {
                        contents.Add(await new StreamReader(file).ReadToEndAsync());
                    }

                    return $"{string.Join(",", contents)}|{string.Join(",", types)}|{string.Join(",", names)}";
                }

                public async Task<string> UnnamedAsync(Stream file, string type) => $"{await new StreamReader(file).ReadToEndAsync()}|{type}";
            }

            [GenerateHttpClient]
            public partial class UploadClient : IUploads { }
        }
        """;

    private static readonly Lazy<Assembly> _assembly = new(() => GeneratedCode.Load(GeneratorHarness.Run(_source)));

    [Fact]
    public async Task FileWithFormFieldsAndJsonField_ReachesTheEndpoint() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.Uploads.UploadClient", throwOnError: true)!, TestHost.Client(app))!;
        var meta = Activator.CreateInstance(_assembly.Value.GetType("Demo.Uploads.Meta", throwOnError: true)!, 9)!;

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "OneAsync", Stream("hello"), "text/plain", "a.txt", "a note", new List<int> { 4, 9 }, meta);

        // Assert
        echoed.Should().Be("hello|text/plain|a.txt|a note|4,9|9");
    }

    [Fact]
    public async Task SeveralFiles_ReachTheEndpointWithTheirContentTypesAndNames() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.Uploads.UploadClient", throwOnError: true)!, TestHost.Client(app))!;

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "ManyAsync", new List<Stream> { Stream("one"), Stream("two") }, new List<string> { "text/plain", "text/csv" }, new List<string> { "1.txt", "2.csv" });

        // Assert
        echoed.Should().Be("one,two|text/plain,text/csv|1.txt,2.csv");
    }

    [Fact]
    public async Task FileWithoutAFileNameParameter_StillReachesTheEndpoint() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.Uploads.UploadClient", throwOnError: true)!, TestHost.Client(app))!;

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "UnnamedAsync", Stream("hello"), "text/plain");

        // Assert
        echoed.Should().Be("hello|text/plain");
    }

    [Fact]
    public void FileWithoutAFileNameParameter_ReportsNTBC0014NamingTheParameter() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0014").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().Should().Contain("IUploads.UnnamedAsync").And.Contain("'file'");
    }

    private static MemoryStream Stream(string content) => new(Encoding.UTF8.GetBytes(content));
}