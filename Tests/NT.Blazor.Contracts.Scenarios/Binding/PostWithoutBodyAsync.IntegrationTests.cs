using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Net;
using System.Text.Json;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PostWithoutBodyAsyncIntegrationTests(ScenarioServer _server, NoAntiforgeryServer _noAntiforgery, ForgottenAntiforgeryServer _forgotten) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task RouteOnly_PostsWithoutABody() {
        // Arrange
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = await _client.PostWithoutBodyAsync(id, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        _server.Log.Take(id).Should().Be("posted");
    }

    [Fact]
    public async Task Anonymous_FailsWithUnauthorizedAccess() {
        // Arrange
        var anonymous = new BindingScenariosClient(_server.Client());
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = await anonymous.PostWithoutBodyAsync(id, TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<UnauthorizedAccessException>();
        _server.Log.Take(id).Should().BeNull();
    }

    [Fact]
    public async Task WithoutAntiforgeryToken_IsRejectedBeforeRunning() {
        // Arrange: a plain HTML form on another site could send this POST with the user's cookies, but not the token
        var client = new BindingScenariosClient(_server.ClientWithoutToken("user"));
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = await client.PostWithoutBodyAsync(id, TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<ContractException>().Which.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _server.Log.Take(id).Should().BeNull();
    }

    [Fact]
    public async Task WithoutAntiforgeryToken_AnswersWithAProblemDetail() {
        // Arrange
        var client = new BindingScenariosClient(_server.ClientWithoutToken("user"));
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = await client.PostWithoutBodyAsync(id, TestContext.Current.CancellationToken);

        // Assert
        using var problem = JsonDocument.Parse(result.Error.Should().BeOfType<ContractException>().Which.Content!);
        problem.RootElement.GetProperty("detail").GetString().Should().Be("The antiforgery token is missing or invalid.");
    }

    [Fact]
    public async Task WithoutAntiforgeryToken_AnswersWithProblemJson() {
        // Arrange
        using var http = _server.ClientWithoutToken("user");
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        using var response = await http.PostAsync($"/api/v1.0/binding/routes/{id}/actions", null, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task AppWithoutAntiforgeryServices_PostsWithoutAToken() {
        // Arrange: on .NET 10 the endpoint's antiforgery metadata fails with a 500 when no middleware is registered, unless MapNTContracts disables the check
        var client = new BindingScenariosClient(_noAntiforgery.ClientWithoutToken("user"));
        var id = _noAntiforgery.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = await client.PostWithoutBodyAsync(id, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        _noAntiforgery.Log.Take(id).Should().Be("posted");
    }

    [Fact]
    public async Task AppThatNeverCallsUseAntiforgery_DoesNotRunWithoutAToken() {
        // Arrange: without the middleware nothing records a token check, which the endpoint's own filter would pass; ASP.NET fails the request first (TestServer rethrows it)
        using var http = _forgotten.ClientWithoutToken("user");
        var id = _forgotten.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var act = () => http.PostAsync($"/api/v1.0/binding/routes/{id}/actions", null, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*anti-forgery*");
        _forgotten.Log.Take(id).Should().BeNull();
    }
}