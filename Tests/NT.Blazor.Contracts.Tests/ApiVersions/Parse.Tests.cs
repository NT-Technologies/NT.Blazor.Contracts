using AwesomeAssertions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ApiVersions;

/// <summary>
///     Every way an [NTApiVersion] states its version, observed as the version the generated client sends when the contract declares several.
/// </summary>
public class ParseTests {

    [Theory]
    [InlineData("[NTApiVersion(\"1.0\"), NTApiVersion(\"2.0-beta\")]", "2.0-beta")]                       // a string with a status
    [InlineData("[NTApiVersion(\"1.0\"), NTApiVersion(\"2\")]", "2")]                                     // a major version alone is 2.0
    [InlineData("[NTApiVersion(\"1.0\"), NTApiVersion(2.5, \"rc\")]", "2.5-rc")]                          // a number with a status
    [InlineData("[NTApiVersion(2.0, \"alpha\"), NTApiVersion(2.0, \"beta\")]", "2.0-beta")]               // the same version: statuses compare as text
    [InlineData("[NTApiVersion(\"2.0-beta\"), NTApiVersion(\"2.0-alpha\")]", "2.0-beta")]
    [InlineData("[NTApiVersion(2024, 1, 1), NTApiVersion(2024, 1, 1, \"beta\")]", "2024-01-01")]          // a release beats its pre-release
    [InlineData("[NTApiVersion(2023, 12, 31, \"beta\"), NTApiVersion(2024, 1, 1, \"alpha\")]", "2024-01-01-alpha")] // the date comes first
    [InlineData("[NTApiVersion(2024, 3, 5, \"beta\")]", "2024-03-05-beta")]                               // a dated version with a status
    [InlineData("[NTApiVersion(\"2023-01-01.1.0\"), NTApiVersion(\"2023-01-01.1.5\")]", "2023-01-01.1.5")] // a dated string with major and minor
    [InlineData("[NTApiVersion(\"2023-01-01\"), NTApiVersion(\"2023-01-01-beta\")]", "2023-01-01")]
    [InlineData("[NTApiVersion(\"2023-01-01\"), NTApiVersion(\"9.0\")]", "2023-01-01")]                   // any group date beats an ungrouped version
    [InlineData("[NTApiVersion(\"1.0\"), NTApiVersion(\"not a version\")]", "1.0")]                       // a version that can't be read is left out
    public async Task InterfaceDeclaringVersionsInEveryShape_SendsTheHighest(string interfaceAttributes, string expected) {
        // Arrange
        var url = await HighestTests.RequestUrlAsync(interfaceAttributes, "", "/api/things");

        // Act & Assert
        url.Should().Be($"/api/things?api-version={expected}&q=abc");
    }
}