using AwesomeAssertions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UnguardedCallAnalyzer;

/// <summary>
///     NTBC0010: which contract a check belongs to, how calls through a constrained type parameter are seen, and how guards carry over to helper methods and exception handlers.
/// </summary>
public class MethodGuardsTests {
    private const string _save = ComponentPage.SaveCall;

    [Fact]
    public async Task CheckOfAnotherContractWithTheSameMethodName_ReportsNTBC0010() {
        // Arrange & Act
        var diagnostics = await ComponentPage.AnalyzeAsync("if (await OtherPermissions.CanSaveAsync()) " + _save);

        // Assert
        diagnostics.Should().ContainSingle().Which.GetMessage().Should().Contain("'IMyRepository.SaveAsync'");
    }

    [Fact]
    public async Task ChecksOfEachContract_GuardTheirOwnCalls() {
        // Arrange
        const string Body = "if (await Permissions.CanSaveAsync() && await OtherPermissions.CanSaveAsync()) { " + _save + " await Others.SaveAsync(\"x\"); }";

        // Act
        var diagnostics = await ComponentPage.AnalyzeAsync(Body);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task CallThroughConstrainedTypeParameter_ReportsNTBC0010AtTheCall() {
        // Arrange
        const string Members = "private static Task<MyDto> Call<T>(T repository) where T : IMyRepository => repository.SaveAsync(new MyDto(1, \"x\"));";

        // Act
        var diagnostics = await ComponentPage.AnalyzeAsync("await Task.CompletedTask;", Members);

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle().Subject;
        diagnostic.GetMessage().Should().Contain("'IMyRepository.SaveAsync'");
        diagnostic.Location.SourceTree!.ToString().Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length).Should().Be("repository.SaveAsync(new MyDto(1, \"x\"))");
    }

    [Fact]
    public async Task CallThroughConstrainedTypeParameter_IsGuardedWhenEveryCallerChecks() {
        // Arrange
        const string Members = "private static Task<MyDto> Call<T>(T repository) where T : IMyRepository => repository.SaveAsync(new MyDto(1, \"x\"));";

        // Act
        var diagnostics = await ComponentPage.AnalyzeAsync("if (await Permissions.CanSaveAsync()) await Call(Repository);", Members);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("try { " + _save + " } catch (UnauthorizedAccessException) { }")]                    // the page handles a denied call
    [InlineData("try { " + _save + " } catch (Exception) { }")]                                      // a base type handles it too
    [InlineData("try { " + _save + " } catch (InvalidOperationException) { } catch (UnauthorizedAccessException) { }")]
    public async Task CallInTryThatHandlesUnauthorizedAccess_ReportsNothing(string body) {
        // Arrange & Act
        var diagnostics = await ComponentPage.AnalyzeAsync(body);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("try { " + _save + " } catch (InvalidOperationException) { }")]                                                // another exception
    [InlineData("try { " + _save + " } catch (UnauthorizedAccessException) when (Dto.Id > 0) { }")]                            // a filter may let it through
    [InlineData("try { } catch (UnauthorizedAccessException) { " + _save + " }")]                                              // the handler isn't covered by itself
    [InlineData("try { } finally { " + _save + " }")]
    public async Task CallNotProtectedByAnUnauthorizedAccessHandler_ReportsNTBC0010(string body) {
        // Arrange & Act
        var diagnostics = await ComponentPage.AnalyzeAsync(body);

        // Assert
        diagnostics.Should().ContainSingle().Which.Id.Should().Be("NTBC0010");
    }

    [Theory]
    [InlineData("if (await Permissions.CanSaveAsync()) await SaveAsync();", 0)]
    [InlineData("await SaveAsync();", 1)]
    [InlineData("if (await Permissions.CanSaveAsync()) await SaveAsync(); await SaveAsync();", 1)]                                  // one unguarded caller is enough
    public async Task HelperMethod_IsGuardedOnlyWhenEveryCallerIs(string body, int expected) {
        // Arrange
        const string Members = "private Task<MyDto> SaveAsync() => Repository.SaveAsync(Dto);";

        // Act
        var diagnostics = await ComponentPage.AnalyzeAsync(body, Members);

        // Assert
        diagnostics.Should().HaveCount(expected);
    }
}