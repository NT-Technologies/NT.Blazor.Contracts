using AwesomeAssertions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UnguardedCallAnalyzer;

/// <summary>
///     NTBC0010: a field, property or local is a guard only when every value it can hold is a permission check or false.
/// </summary>
public class FlagGuardsTests {
    private const string _save = ComponentPage.SaveCall;

    [Theory]
    [InlineData("private bool _allowed = false; private async Task InitAsync() { _allowed = await Permissions.CanSaveAsync(); }", "if (_allowed) " + _save)]                    // starts false
    [InlineData("private bool Allowed { get; set; } private async Task InitAsync() { Allowed = await Permissions.CanSaveAsync(); }", "if (Allowed) " + _save)]                 // a property
    [InlineData("private bool Allowed { get; set; } = false; private async Task InitAsync() { Allowed = await Permissions.CanSaveAsync(); }", "if (Allowed) " + _save)]
    [InlineData("private bool _checked; private bool Allowed => _checked; private async Task InitAsync() { _checked = await Permissions.CanSaveAsync(); }", "if (Allowed) " + _save)] // a getter returning the flag
    [InlineData("", "bool allowed; allowed = await Permissions.CanSaveAsync(); if (allowed) " + _save)]                                                                          // a local assigned later
    [InlineData("[Obsolete] private async Task<bool> IsAllowedAsync() => await Permissions.CanSaveAsync();", "if (await IsAllowedAsync()) " + _save)]                            // a helper with an unrelated attribute
    public async Task EveryValueOfTheFlagIsTheCheck_ReportsNothing(string members, string body) {
        // Arrange & Act
        var diagnostics = await ComponentPage.AnalyzeAsync(body, members);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("private bool _allowed = true; private async Task InitAsync() { _allowed = await Permissions.CanSaveAsync(); }", "if (_allowed) " + _save)]                    // starts true
    [InlineData("private bool _allowed; private async Task InitAsync() { _allowed = await Permissions.CanSaveAsync(); _allowed &= Dto.Id > 0; }", "if (_allowed) " + _save)]    // a compound assignment is an unknown value
    [InlineData("private bool Allowed { get; set; } private async Task InitAsync() { Allowed = await Permissions.CanSaveAsync(); Allowed |= Dto.Id > 0; }", "if (Allowed) " + _save)]
    [InlineData("private bool _a, _b; private void InitAsync() { _a = _b; _b = _a; }", "if (_a) " + _save)]                                                                   // flags that only copy each other
    [InlineData("private bool _allowed; private async Task InitAsync() { _allowed = await Permissions.CanDeleteAsync(); }", "if (_allowed) " + _save)]                    // another method's check
    [InlineData("private bool _allowed; private void Init() { _allowed = Dto.Id > 0; }", "if (_allowed) " + _save)]                                                       // not a check at all
    [InlineData("private bool _allowed = false;", "if (_allowed) " + _save)]                                                                                               // never set to a check
    public async Task FlagCanHoldAValueThatIsNotTheCheck_ReportsNTBC0010(string members, string body) {
        // Arrange & Act
        var diagnostics = await ComponentPage.AnalyzeAsync(body, members);

        // Assert
        diagnostics.Should().ContainSingle().Which.Id.Should().Be("NTBC0010");
    }
}