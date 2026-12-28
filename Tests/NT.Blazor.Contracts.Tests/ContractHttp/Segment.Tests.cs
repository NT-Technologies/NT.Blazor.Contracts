using AwesomeAssertions;
using System.Globalization;
using Xunit;
using Http = NT.Blazor.Contracts.ContractHttp;

namespace NT.Blazor.Contracts.Tests.ContractHttp;

public class SegmentTests {

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    public void UnroutableText_ThrowsArgumentException(string? value) {
        // Arrange / Act
        var act = () => Http.Segment(value);

        // Assert
        act.Should().Throw<ArgumentException>().WithParameterName("value");
    }

    [Fact]
    public void Uri_KeepsItsEscapes() {
        // Arrange (Uri.ToString() would unescape the space, and drop it at the end)
        var uri = new Uri("https://example.test/a%20");

        // Act
        var segment = Http.Segment(uri);

        // Assert
        Uri.UnescapeDataString(segment).Should().Be("https://example.test/a%20");
    }

    [Fact]
    public void NullableValueType_Null_ThrowsArgumentException() {
        // Arrange / Act
        var act = () => Http.Segment<int?>(null);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void TextWithSlash_StaysOneEscapedSegment() {
        // Arrange / Act
        var segment = Http.Segment("a/b");

        // Assert
        segment.Should().Be("a%2Fb");
    }

    [Fact]
    public void ThreeDots_IsAllowed() {
        // Arrange / Act
        var segment = Http.Segment("...");

        // Assert
        segment.Should().Be("...");
    }

    [Fact]
    public void TextWithSpaceAndQuery_IsEscaped() {
        // Arrange / Act
        var segment = Http.Segment("a b?c");

        // Assert
        segment.Should().Be("a%20b%3Fc");
    }

    [Fact]
    public void Decimal_UsesInvariantCultureWhateverTheCurrentCulture() {
        // Arrange (CurrentCulture is per async flow, so this can't leak into parallel tests; restored regardless)
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try {
            // Act
            var segment = Http.Segment(1234.5m);

            // Assert
            segment.Should().Be("1234.5");
        }
        finally {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void DateTimeOffset_IsRoundTripFormatUnderAnyCulture() {
        // Arrange
        var value = new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.FromHours(2));
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
        try {
            // Act
            var segment = Http.Segment(value);

            // Assert
            DateTimeOffset.ParseExact(Uri.UnescapeDataString(segment), "O", CultureInfo.InvariantCulture).Should().Be(value);
            Uri.UnescapeDataString(segment).Should().Be("2024-01-02T03:04:05.0000000+02:00");
        }
        finally {
            CultureInfo.CurrentCulture = original;
        }
    }
}