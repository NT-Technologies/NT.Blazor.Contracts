using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UnguardedCallAnalyzer;

/// <summary>
///     NTBC0010: an [Authorize] page, or one inheriting it, covers a call only when it asks for the same policy and roles the contract method does.
/// </summary>
public class AuthorizeRulesTests {
    private const string _things = """
        namespace Demo.Things
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [NTAuthorize]
            public interface IThings
            {
                [NTHttpGet("/api/things/manage"), NTAuthorize(Roles = "Manager")]
                Task<int> ManageAsync();

                [NTHttpGet("/api/things/admin"), NTAuthorize("Admin")]
                Task<int> AdminAsync();

                [NTHttpGet("/api/things")]
                Task<int> ListAsync();
            }

            [GenerateHttpClient]
            public partial class Things : IThings
            {
            }
        }
        """;

    [Theory]
    [InlineData("[Authorize(Roles = \"Manager\")]", "ManageAsync")]
    [InlineData("[Authorize(Policy = \"Admin\")]", "AdminAsync")]
    [InlineData("[Authorize(\"Admin\")]", "AdminAsync")]                                    // the policy as the constructor argument
    [InlineData("[Authorize]", "ListAsync")]                                               // any signed-in user
    [InlineData("[Authorize(\"Admin\")]", "ListAsync")]                                    // a stricter page covers a plainer method
    public async Task PageAsksForWhatTheMethodRequires_ReportsNothing(string attribute, string method) {
        // Arrange & Act
        var diagnostics = await AnalyzeAsync(attribute, method);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("[Authorize(Roles = \"Other\")]", "ManageAsync")]
    [InlineData("[Authorize]", "ManageAsync")]                                             // signed in isn't a manager
    [InlineData("[Authorize(\"Other\")]", "AdminAsync")]
    [InlineData("[Authorize]", "AdminAsync")]
    [InlineData("", "ListAsync")]                                                          // no attribute at all
    public async Task PageAsksForSomethingElse_ReportsNTBC0010(string attribute, string method) {
        // Arrange & Act
        var diagnostics = await AnalyzeAsync(attribute, method);

        // Assert
        diagnostics.Should().ContainSingle().Which.GetMessage().Should().Contain($"'IThings.{method}'");
    }

    [Fact]
    public async Task PageInheritsTheAttribute_ReportsNothing() {
        // Arrange
        const string Pages = """
            namespace Demo.Pages
            {
                using System.Threading.Tasks;
                using Demo.Things;
                using Microsoft.AspNetCore.Components;

                [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Manager")]
                public abstract class ManagerPage : ComponentBase
                {
                }

                public class Page : ManagerPage
                {
                    [Inject] public IThings Things { get; set; } = default!;

                    protected override Task OnInitializedAsync() => Things.ManageAsync();
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(new Generator.UnguardedCallAnalyzer(), _things, Pages);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task PageInheritsAnotherAttribute_ReportsNTBC0010() {
        // Arrange
        const string Pages = """
            namespace Demo.Pages
            {
                using System.Threading.Tasks;
                using Demo.Things;
                using Microsoft.AspNetCore.Components;

                [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Clerk")]
                public abstract class ClerkPage : ComponentBase
                {
                }

                public class Page : ClerkPage
                {
                    [Inject] public IThings Things { get; set; } = default!;

                    protected override Task OnInitializedAsync() => Things.ManageAsync();
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(new Generator.UnguardedCallAnalyzer(), _things, Pages);

        // Assert
        diagnostics.Should().ContainSingle().Which.GetMessage().Should().Contain("'IThings.ManageAsync'");
    }

    private static async Task<System.Collections.Immutable.ImmutableArray<Microsoft.CodeAnalysis.Diagnostic>> AnalyzeAsync(string attribute, string method) =>
        await GeneratorHarness.AnalyzeAsync(new Generator.UnguardedCallAnalyzer(), _things, $$"""
            namespace Demo.Pages
            {
                using System.Threading.Tasks;
                using Demo.Things;
                using Microsoft.AspNetCore.Authorization;
                using Microsoft.AspNetCore.Components;

                {{attribute}}
                public class Page : ComponentBase
                {
                    [Inject] public IThings Things { get; set; } = default!;

                    protected override Task OnInitializedAsync() => Things.{{method}}();
                }
            }
            """);
}