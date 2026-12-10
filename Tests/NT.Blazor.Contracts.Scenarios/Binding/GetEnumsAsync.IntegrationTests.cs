using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetEnumsAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Values_BindsEachCollection() {
        // Arrange
        Category[] categories = [Category.First, Category.Third];
        Category[] tagged = [Category.Second];
        HashSet<string> names = ["b", "a"];

        // Act
        var result = await _client.GetEnumsAsync(categories, tagged, names, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("[First,Third]|[Second]|[a,b]");
    }

    [Fact]
    public async Task CollectionsLeftOut_BindsEmptyCollections() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetEnumsAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("[]|[]|[]");
    }

    [Fact]
    public async Task AliasedCollection_BindsFromItsAlias() {
        // Arrange
        using var http = _server.Client("user");

        // Act: [NTAliasAs("Tag")] on the parameter named tagged
        var result = await http.GetStringAsync("/api/v1.0/binding/query/enums?Tag=Second&Tag=Third", TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("[]|[Second,Third]|[]");
    }
}