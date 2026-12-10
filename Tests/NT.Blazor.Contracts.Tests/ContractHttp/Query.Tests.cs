using AwesomeAssertions;
using System.Text;
using Xunit;
using Http = NT.Blazor.Contracts.ContractHttp;

namespace NT.Blazor.Contracts.Tests.ContractHttp;

public class QueryTests {

    [Fact]
    public void Value_AppendsEscapedNameAndValue() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.Query(query, "a b", "x&y=z");

        // Assert
        query.ToString().Should().Be("&a%20b=x%26y%3Dz");
    }

    [Fact]
    public void NullReference_AppendsNothing() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.Query<string?>(query, "name", null);

        // Assert
        query.Length.Should().Be(0);
    }

    [Fact]
    public void NullNullableValue_AppendsNothing() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.Query<int?>(query, "n", null);

        // Assert
        query.Length.Should().Be(0);
    }

    [Fact]
    public void DefaultValueType_StillAppends() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.Query(query, "n", 0);

        // Assert
        query.ToString().Should().Be("&n=0");
    }

    [Fact]
    public void KeyValuePair_AppendsKeyCommaValueAsOneParameter() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.Query(query, "sort", new KeyValuePair<string, string>("name", "asc"));

        // Assert
        query.ToString().Should().Be("&sort=name%2Casc");
        Uri.UnescapeDataString(query.ToString()).Should().Be("&sort=name,asc");
    }

    [Fact]
    public void QueryAll_RepeatsTheKeyPerValue() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.QueryAll(query, "id", new[] { 1, 2, 3 });

        // Assert
        query.ToString().Should().Be("&id=1&id=2&id=3");
    }

    [Fact]
    public void QueryAll_SkipsNullElements() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.QueryAll(query, "tag", new string?[] { "a", null, "b" });

        // Assert
        query.ToString().Should().Be("&tag=a&tag=b");
    }

    [Fact]
    public void QueryAll_NullCollection_AppendsNothing() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.QueryAll<int>(query, "id", null);

        // Assert
        query.Length.Should().Be(0);
    }

    [Fact]
    public void QueryAll_OfPairs_RepeatsTheKeyWithKeyCommaValue() {
        // Arrange
        var query = new StringBuilder();
        KeyValuePair<string, string>[] sorts = [new("name", "asc"), new("age", "desc")];

        // Act
        Http.QueryAll(query, "sort", sorts);

        // Assert
        Uri.UnescapeDataString(query.ToString()).Should().Be("&sort=name,asc&sort=age,desc");
    }

    [Fact]
    public void QueryAll_OfPairs_NullCollection_AppendsNothing() {
        // Arrange
        var query = new StringBuilder();

        // Act
        Http.QueryAll<string, string>(query, "sort", null);

        // Assert
        query.Length.Should().Be(0);
    }

    [Fact]
    public void QueryString_Empty_IsEmptyForEitherPrefix() {
        // Arrange
        var query = new StringBuilder();

        // Act / Assert
        Http.QueryString(query, '?').Should().BeEmpty();
        Http.QueryString(query, '&').Should().BeEmpty();
    }

    [Fact]
    public void QueryString_QuestionMark_ReplacesTheLeadingAmpersand() {
        // Arrange
        var query = new StringBuilder("&a=1&b=2");

        // Act
        var result = Http.QueryString(query, '?');

        // Assert
        result.Should().Be("?a=1&b=2");
    }

    [Fact]
    public void QueryString_Ampersand_ContinuesARoutesOwnQuery() {
        // Arrange
        var query = new StringBuilder("&a=1&b=2");

        // Act
        var result = Http.QueryString(query, '&');

        // Assert
        result.Should().Be("&a=1&b=2");
    }
}