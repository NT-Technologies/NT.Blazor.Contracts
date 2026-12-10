using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.Converters;

/// <summary>
///     A registered failure converter makes the authorization decorator return a failed result for a denied call, instead of throwing.
/// </summary>
public class FindFailureTests {
    private const string _source = """
        [assembly: NT.Blazor.Contracts.ContractConverters(typeof(Demo.Failures.Failures))]
        namespace Demo.Failures
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public static class Failures
            {
                // Takes the reason the call was denied
                public static string Denied(ContractAccess access) => "denied:" + access;
            }

            [NTAuthorize(Policy = "Admin")]
            public interface IGuarded
            {
                [NTHttpGet("/guarded")] Task<string> GetAsync();
            }

            [GenerateEndpoints]
            public class Guarded : IGuarded
            {
                public Task<string> GetAsync() => Task.FromResult("secret");
            }
        }
        """;

    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad(_source));

    [Theory]
    [InlineData(null, null, "denied:Unauthenticated")]
    [InlineData("member", null, "denied:Forbidden")]
    [InlineData("admin", "Admin", "secret")]
    public async Task DeniedCall_ReturnsTheConvertersResultForTheReason(string? user, string? role, string expected) {
        // Arrange
        await using var provider = TestHost.BuildServices(_assembly.Value, user is null ? TestHost.Anonymous : TestHost.CreateUser(user, role));
        await using var scope = provider.CreateAsyncScope();
        var guarded = scope.ServiceProvider.GetRequiredService(_assembly.Value.GetType("Demo.Failures.IGuarded", throwOnError: true)!);

        // Act
        var result = await GeneratedCode.InvokeAsync(guarded, "GetAsync");

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void TwoFailureConvertersOfTheSameShape_ReportNTBC0011NamingTheMethod() {
        // Arrange
        var source = _source.Replace("public static string Denied(ContractAccess access) => \"denied:\" + access;", "public static string Denied(ContractAccess access) => \"denied:\" + access;\n                public static string Refused(ContractAccess access) => \"refused:\" + access;");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0011").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("IGuarded.GetAsync").And.Contain("Failures.Denied");
    }
}