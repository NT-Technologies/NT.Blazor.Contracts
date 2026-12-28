using AwesomeAssertions;
using Xunit;
using Http = NT.Blazor.Contracts.ContractHttp;

namespace NT.Blazor.Contracts.Tests.ContractHttp;

public class FileTests {

    private static string Disposition(HttpContent part) => part.Headers.ContentDisposition!.Name!.Trim('"');

    private static string? FileNameOf(HttpContent part) => part.Headers.ContentDisposition!.FileName?.Trim('"');

    [Fact]
    public void NullStream_AddsNothing() {
        // Arrange
        using var form = new MultipartFormDataContent();

        // Act
        Http.File(form, "file", null, "text/plain", "a.txt");

        // Assert
        form.Should().BeEmpty();
    }

    [Fact]
    public void Stream_AddsAPartWithNameFileNameAndContentType() {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var stream = new MemoryStream([1, 2]);

        // Act
        Http.File(form, "upload", stream, "image/png", "pic.png");

        // Assert
        var part = form.Should().ContainSingle().Subject;
        Disposition(part).Should().Be("upload");
        FileNameOf(part).Should().Be("pic.png");
        part.Headers.ContentType!.MediaType.Should().Be("image/png");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankFileName_FallsBackToThePartName(string? fileName) {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var stream = new MemoryStream();

        // Act
        Http.File(form, "upload", stream, "text/plain", fileName);

        // Assert
        FileNameOf(form.Single()).Should().Be("upload");
    }

    [Theory]
    [InlineData("a\"b.txt", "a_b.txt")]
    [InlineData("a\\", "a_")] // would escape the closing quote
    [InlineData("a\r\nb", "a__b")]
    public void FileNameAHeaderCannotQuote_IsSentWholeInTheExtendedParameter(string fileName, string fallback) {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var stream = new MemoryStream();

        // Act
        Http.File(form, "upload", stream, "text/plain", fileName);

        // Assert: servers read filename* first, and older ones get a usable filename
        var part = form.Single();
        part.Headers.ContentDisposition!.FileNameStar.Should().Be(fileName);
        FileNameOf(part).Should().Be(fallback);
    }

    [Fact]
    public void BlankContentType_LeavesTheContentTypeUnset() {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var stream = new MemoryStream();

        // Act
        Http.File(form, "upload", stream, " ", "a.bin");

        // Assert
        form.Single().Headers.ContentType.Should().BeNull();
    }

    [Fact]
    public void DisposingTheForm_DisposesTheStream() {
        // Arrange
        var form = new MultipartFormDataContent();
        var stream = new MemoryStream();
        Http.File(form, "upload", stream, null, null);

        // Act
        form.Dispose();

        // Assert
        stream.CanRead.Should().BeFalse();
    }

    [Fact]
    public void Files_AddsOnePartPerStreamWithTheMatchingContentTypeAndFileName() {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var first = new MemoryStream();
        using var second = new MemoryStream();

        // Act
        Http.Files(form, "docs", [first, second], ["text/plain", "image/gif"], ["a.txt", "b.gif"]);

        // Assert
        var parts = form.ToList();
        parts.Select(Disposition).Should().Equal("docs", "docs");
        parts.Select(FileNameOf).Should().Equal("a.txt", "b.gif");
        parts.Select(p => p.Headers.ContentType!.MediaType).Should().Equal("text/plain", "image/gif");
    }

    [Fact]
    public void Files_NullStreamsKeepTheirPositionForTheRemainingStreams() {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var first = new MemoryStream();
        using var third = new MemoryStream();

        // Act
        Http.Files(form, "docs", [first, null, third], ["text/plain", "text/html", "image/gif"], ["a.txt", "b.html", "c.gif"]);

        // Assert
        var parts = form.ToList();
        parts.Select(FileNameOf).Should().Equal("a.txt", "c.gif");
        parts.Select(p => p.Headers.ContentType!.MediaType).Should().Equal("text/plain", "image/gif");
    }

    [Fact]
    public void Files_WithoutFileNames_UsesThePartNameForEach() {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var stream = new MemoryStream();

        // Act
        Http.Files(form, "docs", [stream], ["text/plain"], null);

        // Assert
        FileNameOf(form.Single()).Should().Be("docs");
    }

    [Fact]
    public void Files_NullEverything_AddsNothing() {
        // Arrange
        using var form = new MultipartFormDataContent();

        // Act
        Http.Files(form, "docs", null, null, null);

        // Assert
        form.Should().BeEmpty();
    }

    [Fact]
    public void Files_ContentTypeCountMismatch_ThrowsNamingTheParameter() {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var first = new MemoryStream();
        using var second = new MemoryStream();

        // Act
        var act = () => Http.Files(form, "docs", [first, second], ["text/plain"], null);

        // Assert
        act.Should().Throw<ArgumentException>().WithParameterName("docs").WithMessage("*2 streams and 1 content types*");
        form.Should().BeEmpty();
    }

    [Fact]
    public void Files_MissingContentTypes_Throws() {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var stream = new MemoryStream();

        // Act
        var act = () => Http.Files(form, "docs", [stream], null, null);

        // Assert
        act.Should().Throw<ArgumentException>().WithParameterName("docs");
    }

    [Fact]
    public void Files_FileNameCountMismatch_ThrowsNamingTheParameterAndCounts() {
        // Arrange
        using var form = new MultipartFormDataContent();
        using var first = new MemoryStream();
        using var second = new MemoryStream();

        // Act
        var act = () => Http.Files(form, "docs", [first, second], ["text/plain", "text/plain"], ["a.txt"]);

        // Assert
        act.Should().Throw<ArgumentException>().WithParameterName("docs").WithMessage("*2 streams and 2 content types and 1 file names*");
        form.Should().BeEmpty();
    }
}