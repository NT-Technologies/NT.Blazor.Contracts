using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     Uploads bound by the endpoints: optional files, the content type and file name described by other parameters, collections of files, and form fields that are collections.
/// </summary>
public class FileParametersTests {
    private const string _source = """
        namespace Demo.Uploads
        {
            using System.Collections.Generic;
            using System.IO;
            using System.Linq;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IUploads
            {
                [NTHttpPost("/optional")]
                Task<string> OptionalAsync([NTFile(ContentType = nameof(type), FileName = nameof(name))] Stream? file, string? type = null, string? name = null);

                [NTHttpPost("/required-details")]
                Task<string> RequiredDetailsAsync([NTFile(ContentType = nameof(type), FileName = nameof(name))] Stream? file, string type, string name);

                [NTHttpPost("/many")]
                Task<string> ManyAsync([NTFile(ContentType = nameof(types), FileName = nameof(names))] List<Stream> files, List<string> types, List<string> names, List<int>? ranks = null);
            }

            [GenerateEndpoints]
            public class Uploads : IUploads
            {
                public async Task<string> OptionalAsync(Stream? file, string? type = null, string? name = null) => await Describe(file) + $"|{type}|{name}";

                public async Task<string> RequiredDetailsAsync(Stream? file, string type, string name) => await Describe(file) + $"|{type ?? "null"}|{name ?? "null"}";

                public async Task<string> ManyAsync(List<Stream> files, List<string> types, List<string> names, List<int>? ranks = null)
                {
                    var contents = new List<string>();
                    foreach (var file in files)
                    {
                        contents.Add(await Describe(file));
                    }

                    return $"{string.Join(",", contents)}|{string.Join(",", types)}|{string.Join(",", names)}|{files.GetType().Name}|{string.Join(",", ranks ?? [])}";
                }

                private static async Task<string> Describe(Stream? file) => file is null ? "none" : await new StreamReader(file).ReadToEndAsync();
            }
        }
        """;

    private const string _stringFieldsSource = """
        namespace Demo.StringFields
        {
            using System.Collections.Generic;
            using System.IO;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface ITagged
            {
                [NTHttpPost("/tags-array")]
                Task<string> ArrayAsync([NTFile(ContentType = nameof(type))] Stream file, string type, string[] tags);

                [NTHttpPost("/tags-list")]
                Task<string> ListAsync([NTFile(ContentType = nameof(type))] Stream file, string type, List<string> tags);

                [NTHttpPost("/tags-optional")]
                Task<string> OptionalAsync([NTFile(ContentType = nameof(type))] Stream file, string type, List<string>? tags = null);
            }

            [GenerateEndpoints]
            public class Tagged : ITagged
            {
                public Task<string> ArrayAsync(Stream file, string type, string[] tags) => Describe(tags);

                public Task<string> ListAsync(Stream file, string type, List<string> tags) => Describe(tags);

                public Task<string> OptionalAsync(Stream file, string type, List<string>? tags = null) => Describe(tags);

                private static Task<string> Describe(IEnumerable<string>? tags) => Task.FromResult(tags is null ? "null" : tags.GetType().Name + ":" + string.Join("|", tags));
            }
        }
        """;

    [Theory]
    [InlineData("/tags-array", true, "String[]:a|b c")]
    [InlineData("/tags-list", true, "List`1:a|b c")]
    [InlineData("/tags-optional", true, "List`1:a|b c")]
    [InlineData("/tags-optional", false, "null")]
    public async Task StringCollectionFormField_ReachesTheImplementationAsTheDeclaredType(string url, bool sendTags, string expected) {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_stringFieldsSource));
        var parts = new List<(string, string, string?, string?)> { ("file", "hello", "text/plain", "a.txt") };
        if (sendTags) {
            parts.AddRange([("tags", "a", null, null), ("tags", "b c", null, null)]);
        }
        using var form = Form([.. parts]);

        // Act
        var result = await Post(app, url, form);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public async Task OptionalFileSent_ReachesTheImplementationWithItsContentTypeAndName() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_source));
        using var form = Form(("file", "hello", "text/plain", "a.txt"));

        // Act
        var result = await Post(app, "/optional", form);

        // Assert
        result.Should().Be("hello|text/plain|a.txt");
    }

    [Fact]
    public async Task OptionalFileLeftOut_ReachesTheImplementationAsNullWithNullDetails() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_source));
        using var form = Form(("unrelated", "x", null, null));

        // Act
        var result = await Post(app, "/optional", form);

        // Assert
        result.Should().Be("none||");
    }

    [Fact]
    public async Task OptionalFileLeftOut_PassesNullDetailsToNonNullableParameters() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_source));
        using var form = Form(("unrelated", "x", null, null));

        // Act
        var result = await Post(app, "/required-details", form);

        // Assert: the details of a file that was not sent are null, not an exception
        result.Should().Be("none|null|null");
    }

    [Fact]
    public async Task SeveralFiles_ReachTheImplementationAsAListWithOneContentTypeAndNameEach() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_source));
        using var form = Form(("files", "one", "text/plain", "1.txt"), ("files", "two", "text/csv", "2.csv"), ("ranks", "4", null, null), ("ranks", "9", null, null));

        // Act
        var result = await Post(app, "/many", form);

        // Assert
        result.Should().Be("one,two|text/plain,text/csv|1.txt,2.csv|List`1|4,9");
    }

    [Fact]
    public async Task SeveralFilesWithoutTheOptionalFormFields_ReachTheImplementationWithAnEmptyList() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_source));
        using var form = Form(("files", "one", "text/plain", "1.txt"));

        // Act
        var result = await Post(app, "/many", form);

        // Assert
        result.Should().Be("one|text/plain|1.txt|List`1|");
    }

    private static MultipartFormDataContent Form(params (string Field, string Content, string? ContentType, string? FileName)[] parts) {
        var form = new MultipartFormDataContent();
        foreach (var (field, content, contentType, fileName) in parts) {
            var part = new StringContent(content);
            if (fileName is null) {
                form.Add(part, field);
                continue;
            }

            part.Headers.ContentType = new(contentType!);
            form.Add(part, field, fileName);
        }

        return form;
    }

    private static async Task<string> Post(Microsoft.AspNetCore.Builder.WebApplication app, string url, MultipartFormDataContent form) {
        using var response = await TestHost.Client(app).PostAsync(url, form, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}