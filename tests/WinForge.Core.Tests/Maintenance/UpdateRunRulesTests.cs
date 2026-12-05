using WinForge.Core.Maintenance;

namespace WinForge.Core.Tests.Maintenance;

public sealed class UpdateRunRulesTests
{
    private static UpdateRunState Round(int round) => UpdateRunState.Start(DateTime.UtcNow, false) with { Round = round };

    [Fact]
    public void Next_NothingFound_Done() => Assert.Equal(UpdateNext.Done, UpdateRunRules.Next(Round(1), 0, 0, 0, false));

    [Fact]
    public void Next_RebootRequired_Reboot() => Assert.Equal(UpdateNext.Reboot, UpdateRunRules.Next(Round(1), 3, 3, 0, true));

    [Fact]
    public void Next_InstalledWithoutReboot_SearchAgain() => Assert.Equal(UpdateNext.SearchAgain, UpdateRunRules.Next(Round(1), 2, 2, 0, false));

    [Fact]
    public void Next_OnlyFailures_Stop() => Assert.Equal(UpdateNext.Stop, UpdateRunRules.Next(Round(1), 2, 0, 2, false));

    [Fact]
    public void Next_RoundLimit_Stop()
    {
        Assert.Equal(UpdateNext.Stop, UpdateRunRules.Next(Round(UpdateRunRules.MaxRounds), 1, 1, 0, true));
        Assert.Equal(UpdateNext.Stop, UpdateRunRules.Next(Round(UpdateRunRules.MaxRounds), 1, 1, 0, false));
    }

    [Fact]
    public void After_AddsTotals()
    {
        var state = UpdateRunRules.After(UpdateRunRules.After(Round(0), 3, 1), 2, 0);

        Assert.Equal((2, 5, 1), (state.Round, state.InstalledTotal, state.FailedTotal));
    }

    [Fact]
    public void Serialize_RoundTrip()
    {
        var state = new UpdateRunState(2, 7, 1, new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc), true);

        Assert.Equal(state, UpdateRunRules.Deserialize(UpdateRunRules.Serialize(state)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("""{"Round":-1,"InstalledTotal":0,"FailedTotal":0,"StartedUtc":"2026-12-04T10:00:00Z","AutoReboot":false}""")]
    [InlineData("""{"Round":99,"InstalledTotal":0,"FailedTotal":0,"StartedUtc":"2026-12-04T10:00:00Z","AutoReboot":false}""")]
    public void Deserialize_Invalid_Null(string json) => Assert.Null(UpdateRunRules.Deserialize(json));

    [Fact]
    public void Describe_DoneWithInstalls_Counts() =>
        Assert.Equal("Concluído: 5 atualizações instaladas em 2 rodadas", UpdateRunRules.Describe(UpdateNext.Done, Round(2) with { InstalledTotal = 5 }));
}
