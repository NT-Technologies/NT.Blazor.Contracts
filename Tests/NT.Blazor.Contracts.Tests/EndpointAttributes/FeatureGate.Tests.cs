using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.EndpointAttributes;

/// <summary>
///     [FeatureGate] on a [GenerateEndpoints] class or method: gated through Microsoft.FeatureManagement.AspNetCore when the app references it, otherwise reported as an MVC filter that is ignored.
/// </summary>
public class FeatureGateTests {

    // The parts of Microsoft.FeatureManagement the generator calls; the extension records what it was asked to gate
    private const string _featureManagement = """
        namespace Microsoft.FeatureManagement
        {
            public enum RequirementType { Any, All }
        }

        namespace Microsoft.FeatureManagement.Mvc
        {
            public class FeatureGateAttribute : Microsoft.AspNetCore.Mvc.Filters.ActionFilterAttribute
            {
                public FeatureGateAttribute(params string[] features) => Features = features;
                public FeatureGateAttribute(RequirementType requirementType, params string[] features) { RequirementType = requirementType; Features = features; }
                public string[] Features { get; }
                public RequirementType RequirementType { get; }
                public bool Negate { get; set; }
            }
        }
        """;

    private const string _extensions = """
        namespace Microsoft.FeatureManagement.AspNetCore
        {
            public static class FeatureGateEndpointFilterExtensions
            {
                public static readonly System.Collections.Generic.List<string> Gates = [];

                public static TBuilder WithFeatureGate<TBuilder>(this TBuilder builder, Microsoft.FeatureManagement.RequirementType requirementType, bool negate, params string[] features)
                    where TBuilder : Microsoft.AspNetCore.Builder.IEndpointConventionBuilder
                {
                    Gates.Add($"{requirementType}:{negate}:{string.Join(",", features)}");
                    return builder;
                }
            }
        }
        """;

    private const string _app = """
        namespace Demo.Gated
        {
            using System.Threading.Tasks;
            using Microsoft.FeatureManagement;
            using Microsoft.FeatureManagement.Mvc;
            using NT.Blazor.Contracts;

            public interface IGated
            {
                [NTHttpGet("/gated")] Task<int> GetAsync();
            }

            [GenerateEndpoints, FeatureGate("Beta")]
            public class Gated : IGated
            {
                [FeatureGate(RequirementType.All, "A", "B", Negate = true)]
                public Task<int> GetAsync() => Task.FromResult(1);
            }
        }
        """;

    [Fact]
    public async Task FeatureGateWithTheEndpointExtensions_GatesTheEndpointClassFirstThenMethod() {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad(_featureManagement, _extensions, _app);

        // Act
        await using var app = await TestHost.StartAsync(assembly);

        // Assert
        var gates = (IEnumerable<string>)assembly.GetType("Microsoft.FeatureManagement.AspNetCore.FeatureGateEndpointFilterExtensions", throwOnError: true)!.GetField("Gates")!.GetValue(null)!;
        gates.Should().Equal("Any:False:Beta", "All:True:A,B");
    }

    [Fact]
    public void FeatureGateWithoutTheEndpointExtensions_ReportsNTBC0016ForClassAndMethod() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_featureManagement, _app);

        // Assert
        var diagnostics = result.GeneratorDiagnostics.Where(d => d.Id == "NTBC0016").ToList();
        diagnostics.Should().HaveCount(2);
        diagnostics.Select(d => d.GetMessage()).Should().Contain(m => m.Contains("FeatureGateAttribute") && m.Contains("'Gated'")).And.Contain(m => m.Contains("FeatureGateAttribute") && m.Contains("'Gated.GetAsync'"));
        diagnostics.Should().OnlyContain(d => d.Severity == DiagnosticSeverity.Warning);
    }
}