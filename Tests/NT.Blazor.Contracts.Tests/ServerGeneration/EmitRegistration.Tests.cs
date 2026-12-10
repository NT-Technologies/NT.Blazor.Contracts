using AwesomeAssertions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Net;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     What MapNTContracts registers for body-less POST endpoints and for form fields beside uploaded files.
/// </summary>
public class EmitRegistrationTests {
    private const string _antiforgerySource = """
        namespace Demo.Antiforgery
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public record Dto(int Id);

            public interface IForms
            {
                [NTHttpPost("/bodiless")] Task<int> BodilessAsync(int id);
                [NTHttpPost("/with-body")] Task<int> WithBodyAsync([NTBody] Dto dto);
                [NTHttpPut("/put")] Task<int> PutAsync(int id);
                [NTHttpDelete("/delete")] Task<int> DeleteAsync(int id);
                [NTHttpGet("/get")] Task<int> GetAsync(int id);
            }

            [GenerateEndpoints]
            public class Forms : IForms
            {
                public Task<int> BodilessAsync(int id) => Task.FromResult(id);
                public Task<int> WithBodyAsync(Dto dto) => Task.FromResult(dto.Id);
                public Task<int> PutAsync(int id) => Task.FromResult(id);
                public Task<int> DeleteAsync(int id) => Task.FromResult(id);
                public Task<int> GetAsync(int id) => Task.FromResult(id);
            }
        }
        """;

    private const string _uploadSource = """
        namespace Demo.Uploads
        {
            using System.IO;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public record Meta(int Id);

            public interface IUploads
            {
                [NTHttpPost("/required")]
                Task<string> RequiredAsync([NTFile(ContentType = nameof(type), FileName = nameof(name))] Stream file, string type, string name, Meta meta);

                [NTHttpPost("/optional")]
                Task<string> OptionalAsync([NTFile(ContentType = nameof(type), FileName = nameof(name))] Stream file, string type, string name, Meta? meta);
            }

            [GenerateEndpoints]
            public class Uploads : IUploads
            {
                public Task<string> RequiredAsync(Stream file, string type, string name, Meta meta) => Task.FromResult(meta.Id.ToString());
                public Task<string> OptionalAsync(Stream file, string type, string name, Meta? meta) => Task.FromResult(meta is null ? "none" : meta.Id.ToString());
            }
        }
        """;

    [Fact]
    public async Task BodilessPostWithAntiforgeryRegistered_RequiresAntiforgeryValidation() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_antiforgerySource), services => services.AddAntiforgery());

        // Act
        var metadata = AntiforgeryOf(app, "Bodiless");

        // Assert
        metadata.Should().NotBeNull();
        metadata!.RequiresValidation.Should().BeTrue();
    }

    [Fact]
    public async Task BodilessPostWithoutAntiforgeryRegistered_DisablesAntiforgeryValidation() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_antiforgerySource));

        // Act
        var metadata = AntiforgeryOf(app, "Bodiless");

        // Assert
        metadata.Should().NotBeNull();
        metadata!.RequiresValidation.Should().BeFalse();
    }

    [Fact]
    public async Task PostWithJsonBody_HasNoAntiforgeryRequirement() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_antiforgerySource), services => services.AddAntiforgery());

        // Act
        var metadata = AntiforgeryOf(app, "With Body");

        // Assert
        metadata.Should().BeNull();
    }

    [Theory]
    [InlineData("Put")]
    [InlineData("Delete")]
    [InlineData("Get")]
    public async Task BodilessRequestOtherThanPost_HasNoAntiforgeryRequirement(string endpoint) {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_antiforgerySource), services => services.AddAntiforgery());

        // Act
        var metadata = AntiforgeryOf(app, endpoint);

        // Assert
        metadata.Should().BeNull();
    }

    [Fact]
    public async Task NonNullableFormJsonField_WithJsonNull_IsRejectedAsRequired() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_uploadSource));

        // Act
        var act = () => TestHost.Client(app).PostAsync("/required", Upload("null"), TestContext.Current.CancellationToken);

        // Assert (the TestServer surfaces the exception Kestrel turns into a 400)
        var exception = await act.Should().ThrowAsync<BadHttpRequestException>().WithMessage("*Form field 'meta' is required.*");
        exception.Which.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task NonNullableFormJsonField_WithJsonObject_IsBound() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_uploadSource));

        // Act
        var response = await TestHost.Client(app).PostAsync("/required", Upload("{\"id\":4}"), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be("4");
    }

    [Fact]
    public async Task NullableFormJsonField_WithJsonNull_IsAccepted() {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_uploadSource));

        // Act
        var response = await TestHost.Client(app).PostAsync("/optional", Upload("null"), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be("none");
    }

    private static IAntiforgeryMetadata? AntiforgeryOf(Microsoft.AspNetCore.Builder.WebApplication app, string endpointName) =>
        app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Single(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == endpointName)
            .Metadata.GetMetadata<IAntiforgeryMetadata>();

    private static MultipartFormDataContent Upload(string metaJson) {
        var file = new StringContent("hello");
        file.Headers.ContentType = new("text/plain");
        return new MultipartFormDataContent { { file, "file", "a.txt" }, { new StringContent(metaJson), "meta" } };
    }
}