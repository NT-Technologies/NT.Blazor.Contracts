using AwesomeAssertions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UnguardedCallAnalyzer;

/// <summary>
///     NTBC0010: which boolean shapes around a call count as a permission check, and which only look like one.
/// </summary>
public class ConditionGuardsTests {
    private const string _save = ComponentPage.SaveCall;

    [Theory]
    [InlineData("if (await Permissions.CanSaveAsync() && Dto.Id > 0) " + _save)]                                   // the check is the left operand
    [InlineData("if (Dto.Id > 0 && await Permissions.CanSaveAsync()) " + _save)]                                   // ... or the right one
    [InlineData("if (await Permissions.CanSaveAsync() || await Permissions.CanSaveAsync()) " + _save)]              // every operand of || is a check
    [InlineData("if (await Permissions.CanSaveAsync() is true) " + _save)]
    [InlineData("if (await Permissions.CanSaveAsync() == true) " + _save)]
    [InlineData("if (true == await Permissions.CanSaveAsync()) " + _save)]                                         // the constant on the left
    [InlineData("if (await Permissions.CanSaveAsync() != false) " + _save)]
    [InlineData("if (false != await Permissions.CanSaveAsync()) " + _save)]
    [InlineData("if (await Permissions.CanSaveAsync() is false) return; " + _save)]                                // an early exit when the check says no
    [InlineData("if (await Permissions.CanSaveAsync() == false) return; " + _save)]
    [InlineData("if (await Permissions.CanSaveAsync() != true) return; " + _save)]
    [InlineData("if (!await Permissions.CanSaveAsync() || Dto.Id < 0) return; " + _save)]                          // either operand of || can be the exit
    [InlineData("if (Dto.Id < 0 || !await Permissions.CanSaveAsync()) return; " + _save)]
    [InlineData("if (!await Permissions.CanSaveAsync() && !await Permissions.CanSaveAsync()) return; " + _save)]    // every operand of && must say no
    [InlineData("if (!await Permissions.CanSaveAsync()) { } else { " + _save + " }")]                              // the else branch
    [InlineData("var saved = !await Permissions.CanSaveAsync() ? null : await Repository.SaveAsync(Dto);")]         // the false arm of ?:
    [InlineData("var saved = await Permissions.CanSaveAsync() ? await Repository.SaveAsync(Dto) : null;")]
    [InlineData("var saved = await Permissions.CanSaveAsync() && await Repository.SaveAsync(Dto) is not null;")]    // the right side of &&
    [InlineData("var skipped = !await Permissions.CanSaveAsync() || await Repository.SaveAsync(Dto) is null;")]     // the right side of ||
    public async Task CheckGuardsTheCall_ReportsNothing(string body) {
        // Arrange & Act
        var diagnostics = await ComponentPage.AnalyzeAsync(body);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("if (await Permissions.CanDeleteAsync() && Dto.Id > 0) " + _save)]                                  // another method's check
    [InlineData("if (await Permissions.CanSaveAsync() || Dto.Id > 0) " + _save)]                                   // || can be satisfied without the check
    [InlineData("if (Dto.Id > 0 || await Permissions.CanSaveAsync()) " + _save)]                                   // || satisfied by the other operand
    [InlineData("if (!await Permissions.CanDeleteAsync() && !await Permissions.CanSaveAsync()) return; " + _save)]   // && whose first operand exits for another method
    [InlineData("if (await Permissions.CanSaveAsync() is false) " + _save)]                                        // the check said no
    [InlineData("if (await Permissions.CanSaveAsync() == false) " + _save)]
    [InlineData("if (await Permissions.CanSaveAsync() != true) " + _save)]
    [InlineData("if (await Permissions.CanSaveAsync() is true) return; " + _save)]                                 // exits when the check says yes
    [InlineData("if (await Permissions.CanSaveAsync() == true) return; " + _save)]
    [InlineData("if (!await Permissions.CanSaveAsync() && Dto.Id < 0) return; " + _save)]                          // && exits for other reasons too
    [InlineData("if (Dto.Id < 0 || !await Permissions.CanDeleteAsync()) return; " + _save)]                        // exit on another method's check
    [InlineData("if (!await Permissions.CanSaveAsync()) { " + _save + " }")]                                       // negated, on the wrong side
    [InlineData("var saved = await Permissions.CanSaveAsync() ? null : await Repository.SaveAsync(Dto);")]          // the false arm of a positive check
    [InlineData("var saved = !await Permissions.CanSaveAsync() && await Repository.SaveAsync(Dto) is not null;")]   // && right side of a negative check
    [InlineData("var saved = await Permissions.CanSaveAsync() || await Repository.SaveAsync(Dto) is not null;")]    // || right side of a positive check
    [InlineData("if ((Dto.Id > 0) == true) " + _save)]                                                              // a comparison with a constant, but not of a check
    [InlineData("if (await Permissions.CanSaveAsync() == (Dto.Id > 0)) " + _save)]                                 // no constant to compare with
    public async Task ConditionDoesNotProveTheCheck_ReportsNTBC0010(string body) {
        // Arrange & Act
        var diagnostics = await ComponentPage.AnalyzeAsync(body);

        // Assert
        diagnostics.Should().ContainSingle().Which.Id.Should().Be("NTBC0010");
    }
}