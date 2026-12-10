using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NT.Blazor.Contracts.Tests.UnguardedCallAnalyzer;

/// <summary>
///     Runs the analyzer over one component whose members and RunAsync body come from the test.
/// </summary>
internal static class ComponentPage {
    public const string SaveCall = "await Repository.SaveAsync(Dto);";

    public static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string body, string members = "") =>
        await GeneratorHarness.AnalyzeAsync(new Generator.UnguardedCallAnalyzer(), TestSources.Shared, TestSources.Client, OtherContract, $$"""
            namespace Demo.Pages
            {
                using System;
                using System.Threading.Tasks;
                using Demo.Other;
                using Demo.Shared;
                using Microsoft.AspNetCore.Components;
                using NT.Blazor.Contracts;

                public class Page : ComponentBase
                {
                    [Inject] public IMyRepository Repository { get; set; } = default!;
                    [Inject] public IContractAuthorizer<IMyRepository> Permissions { get; set; } = default!;
                    [Inject] public IOtherRepository Others { get; set; } = default!;
                    [Inject] public IContractAuthorizer<IOtherRepository> OtherPermissions { get; set; } = default!;
                    private MyDto Dto { get; } = new(1, "one");
                    {{members}}

                    private async Task RunAsync()
                    {
                        {{body}}
                    }
                }
            }
            """);

    // A second contract with a method named like one of IMyRepository's: its check must not guard the other's
    private const string OtherContract = """
        namespace Demo.Other
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [NTAuthorize]
            public interface IOtherRepository
            {
                [NTHttpPost("/api/other")]
                Task SaveAsync([NTBody] string name);
            }

            [GenerateHttpClient]
            public partial class OtherRepository : IOtherRepository
            {
            }
        }
        """;
}