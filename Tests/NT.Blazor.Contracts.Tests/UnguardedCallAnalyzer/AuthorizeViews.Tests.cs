using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Collections.Immutable;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UnguardedCallAnalyzer;

/// <summary>
///     NTBC0010: a call inside the fragments Razor emits for an &lt;AuthorizeView&gt; is guarded only when that view asks for the policy and roles the method requires. The render tree builder
///     calls below are what the Razor compiler writes for the markup.
/// </summary>
public class AuthorizeViewsTests {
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
            }

            [GenerateHttpClient]
            public partial class Things : IThings
            {
            }
        }
        """;

    private const string _manage = "(RenderFragment<AuthenticationState>)((context) => (__builder2) => { __builder2.AddContent(9, Things.ManageAsync()); })";

    [Theory]
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")]
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.AddAttribute(2, \"Authorized\", " + _manage + "); __builder.CloseComponent();")]
    [InlineData("__builder.OpenComponent<SignedInView>(0); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")]   // a view deriving from AuthorizeView
    // The content's own elements (and their attributes) sit between the view's parameters and its fragment, without changing what the view asks for
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.OpenElement(3, \"p\"); __builder.AddAttribute(4, \"title\", \"x\"); __builder.CloseElement(); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")]
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.OpenElement(3, \"p\"); __builder.AddComponentParameter(4, \"Roles\", \"Other\"); __builder.CloseElement(); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")] // a nested Roles isn't the view's
    public async Task ViewAsksForTheMethodsRoles_ReportsNothing(string statements) {
        // Arrange & Act
        var diagnostics = await AnalyzeAsync(statements);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.AddComponentParameter(1, \"Roles\", \"Other\"); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")]      // other roles
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.AddComponentParameter(1, \"Policy\", \"Admin\"); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")]    // a policy instead of roles
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")]                                                             // no requirements at all
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.AddAttribute(2, \"NotAuthorized\", " + _manage + "); __builder.CloseComponent();")] // the fragment for users who failed
    [InlineData("__builder.OpenComponent<Panel>(0); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")]        // not an AuthorizeView
    [InlineData("__builder.OpenComponent(0, typeof(AuthorizeView)); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseComponent();")] // a view the analyzer can't identify
    [InlineData("__builder.OpenElement(0, \"div\"); __builder.AddAttribute(2, \"ChildContent\", " + _manage + "); __builder.CloseElement();")]                                                                      // an element, not a component
    [InlineData("__builder.AddAttribute(2, \"ChildContent\", " + _manage + ");")]                                                                                                                                    // nothing opened it
    [InlineData("__builder.OpenComponent<AuthorizeView>(0); __builder.AddComponentParameter(1, \"Roles\", \"Manager\"); __builder.CloseComponent(); __builder.AddAttribute(2, \"ChildContent\", " + _manage + ");")] // the view was closed before
    public async Task ViewDoesNotGuardTheCall_ReportsNTBC0010(string statements) {
        // Arrange & Act
        var diagnostics = await AnalyzeAsync(statements);

        // Assert
        diagnostics.Should().ContainSingle().Which.GetMessage().Should().Contain("'IThings.ManageAsync'");
    }

    [Fact]
    public async Task ViewAsksForThePolicy_ReportsNothing() {
        // Arrange
        const string Statements = "__builder.OpenComponent<AuthorizeView>(0); __builder.AddComponentParameter(1, \"Policy\", \"Admin\"); __builder.AddAttribute(2, \"ChildContent\", (RenderFragment<AuthenticationState>)((context) => (__builder2) => { __builder2.AddContent(9, Things.AdminAsync()); })); __builder.CloseComponent();";

        // Act
        var diagnostics = await AnalyzeAsync(Statements);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string statements) =>
        await GeneratorHarness.AnalyzeAsync(new Generator.UnguardedCallAnalyzer(), _things, $$"""
            // <auto-generated/>
            namespace Demo.Pages
            {
                using Demo.Things;
                using Microsoft.AspNetCore.Components;
                using Microsoft.AspNetCore.Components.Authorization;
                using Microsoft.AspNetCore.Components.Rendering;

                public class Panel : ComponentBase
                {
                    [Parameter] public RenderFragment<AuthenticationState>? ChildContent { get; set; }
                    [Parameter] public string? Roles { get; set; }
                }

                public class SignedInView : AuthorizeView
                {
                }

                public partial class Page : ComponentBase
                {
                    [Inject] public IThings Things { get; set; } = default!;

                    protected override void BuildRenderTree(RenderTreeBuilder __builder)
                    {
                        {{statements}}
                    }
                }
            }
            """);
}