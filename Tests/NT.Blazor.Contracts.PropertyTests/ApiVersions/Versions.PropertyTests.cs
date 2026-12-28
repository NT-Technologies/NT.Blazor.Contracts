using Asp.Versioning;
using Microsoft.CodeAnalysis.CSharp;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NT.Blazor.Contracts.PropertyTests.ApiVersions;

/// <summary>
///     The generator reads and orders versions as Asp.Versioning does. It can't reference Asp.Versioning itself, so it has rules of its own to keep the same.
/// </summary>
public partial class VersionsPropertyTests {
    private static readonly Gen<string> _status = Gen.OneOf("alpha", "beta", "Beta", "beta1", "rc.1", "z");

    // Few numbers and dates, so versions that differ only in their status or minor meet often; 10 sorts before 2 as text
    private static readonly Gen<string> _number = Gen.Select(Gen.OneOf(1, 2, 10), Gen.OneOf(0, 1, 2, 10), Gen.Bool, (major, minor, whole) => whole ? $"{major}" : $"{major}.{minor}");

    private static readonly Gen<string> _date = Gen.OneOf("2023-12-31", "2024-01-01", "2024-02-29");

    private static readonly Gen<string> _valid = Gen.Select(Gen.Int[0, 5], _number, _date, _status, Gen.Int[0, 2], (shape, number, date, status, withStatus) =>
        (shape switch { 0 => date, 1 => $"{date}.{number}", _ => number }) + (withStatus > 0 ? $"-{status}" : ""));

    private static readonly Gen<string> _piece = Gen.OneOf("0", "1", "01", "10", "2024", "-", ".", "-02-29", "-02-30", "2024-02-29", "2147483647", "2147483648", "beta", "\u00e9", "\u0663", "_", " ", "\n", "+");

    // A valid version with a piece put in, at the end half the time: many are only just invalid
    private static readonly Gen<string> _nearlyValid = Gen.Select(_valid, _piece, Gen.Int[0, 40]).Select((version, piece, at) => version.Insert(Math.Min(at, version.Length), piece));

    [Fact]
    public void ContractWithSeveralVersions_SendsTheOneAspVersioningOrdersHighest() =>
        _valid.Array[1, 8].Sample(versions => {
            // Act
            var url = Url(GeneratorHarness.Run(Contract(0, versions)));

            // Assert: two spellings of the highest version, such as 2 and 2.0, are both right
            var sent = Uri.UnescapeDataString(url.Split("?api-version=")[1]);
            ApiVersionParser.Default.Parse(sent).Should().Be(versions.Select(v => ApiVersionParser.Default.Parse(v)).Max()!);
        });

    [Fact]
    public void AnyText_ReportsNTBC0019ExactlyWhenAspVersioningRejectsIt() =>
        Gen.OneOf(_piece.Array[0, 6].Select(string.Concat), _nearlyValid, _valid).Array[25].Sample(versions => {
            // Arrange: several contracts in one compilation, which is what takes the time
            var source = string.Join('\n', versions.Select((version, i) => Contract(i, version)));

            // Act
            var result = GeneratorHarness.Run(source);

            // Assert
            var rejected = result.GeneratorDiagnostics.Select(d => (d.Id, d.GetMessage(CultureInfo.InvariantCulture).Contains($"'IThings", StringComparison.Ordinal))).ToList();
            rejected.Should().OnlyContain(d => d.Id == "NTBC0019" && d.Item2);
            rejected.Should().HaveCount(versions.Count(v => !ApiVersionParser.Default.TryParse(v, out _)));
        });

    private static string Contract(int index, params string[] versions) => $$"""
        namespace Demo{{index}} {
            [{{string.Join(", ", versions.Select(v => $"NT.Blazor.Contracts.NTApiVersion({SymbolDisplay.FormatLiteral(v, true)})"))}}]
            public interface IThings { [NT.Blazor.Contracts.NTHttpGet("/api/things")] System.Threading.Tasks.Task<int> CountAsync(); }
            [NT.Blazor.Contracts.GenerateHttpClient] public partial class Things : IThings { }
        }
        """;

    private static string Url(GeneratorResult result) => RequestUrl().Match(result.Source("Things.HttpClient.g.cs")).Value;

    [GeneratedRegex(@"/api/things[^""]*")]
    private static partial Regex RequestUrl();
}