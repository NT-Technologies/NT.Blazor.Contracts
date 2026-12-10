using AwesomeAssertions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ApiVersions;

/// <summary>
///     Where the version goes in the request: the route's version segment when it has one, otherwise the query string.
/// </summary>
public class ApplyTests {

    [Fact]
    public async Task RouteWithVersionSegment_FillsTheSegmentAndAddsNoQueryVersion() {
        // Arrange
        var url = await HighestTests.RequestUrlAsync("[NTApiVersion(\"1.0\"), NTApiVersion(\"2.0\")]", "", "/api/v{version:apiVersion}/things");

        // Act & Assert
        url.Should().Be("/api/v2.0/things?q=abc");
    }

    [Fact]
    public async Task RouteWithoutVersionSegmentAndQueryParameter_JoinsVersionAndParameterWithOneQuestionMark() {
        // Arrange
        var url = await HighestTests.RequestUrlAsync("[NTApiVersion(\"2.0\")]", "", "/api/things");

        // Act & Assert
        url.Should().Be("/api/things?api-version=2.0&q=abc");
        url.Count(c => c == '?').Should().Be(1);
    }
}