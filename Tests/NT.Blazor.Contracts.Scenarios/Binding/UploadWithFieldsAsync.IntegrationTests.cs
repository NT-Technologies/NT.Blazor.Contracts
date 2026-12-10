using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class UploadWithFieldsAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    private static MemoryStream Text(string content) => new(Encoding.UTF8.GetBytes(content));

    [Fact]
    public async Task SimpleValuesBesideAFile_BindFromTheirFormFields() {
        // Arrange
        var at = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2));
        var owner = Guid.Parse("8b6f3c1e-0d2a-4f6b-9c3e-5a7d1e2f4b6c");

        // Act
        var result = await _client.UploadWithFieldsAsync(Text("abc"), "text/plain", "a.txt", "a note & more", 1.5m, at, [3, 1, 2], owner, 4, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("a.txt|abc|a note & more|1.5|2026-03-04T05:06:07.0000000+02:00|[3,1,2]|8b6f3c1e-0d2a-4f6b-9c3e-5a7d1e2f4b6c|4");
    }

    [Fact]
    public async Task OptionalFieldsLeftOut_BindDefaults() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.UploadWithFieldsAsync(Text("abc"), "text/plain", "a.txt", "n", 0m, DateTimeOffset.UnixEpoch, [], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("a.txt|abc|n|0|1970-01-01T00:00:00.0000000+00:00|[]|null|1");
    }

    [Fact]
    public async Task SimpleValuesInTheQueryInsteadOfTheForm_AreABadRequest() {
        // Arrange: the server reads simple values from the form only, so query values don't satisfy them
        using var http = _server.Client("user");
        using var form = new MultipartFormDataContent { { new StreamContent(Text("abc")) { Headers = { ContentType = new MediaTypeHeaderValue("text/plain") } }, "file", "a.txt" } };

        // Act
        using var response = await http.PostAsync("/api/v1.0/binding/uploads/fields?page=1&note=n&price=1.5&at=2026-03-04T05%3A06%3A07%2B02%3A00", form, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}