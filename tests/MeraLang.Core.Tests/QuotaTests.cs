using MeraLang.Core;
using Xunit;

namespace MeraLang.Core.Tests;

public sealed class QuotaTests
{
    [Fact]
    public void Stops_after_25_and_starts_again_the_next_day()
    {
        var now = new DateTime(2027, 1, 5, 9, 0, 0);
        var quota = new DailyQuota(clock: () => now);
        for (var i = 0; i < DailyQuota.Limit; i++)
        {
            Assert.Equal((true, true), quota.Allowance(switchOnly: false));
            quota.Use(true, true);
        }

        Assert.Equal((false, false), quota.Allowance(false));
        Assert.True(quota.LimitReached);
        now = now.AddDays(1);
        Assert.Equal((true, true), quota.Allowance(false));
        Assert.False(quota.LimitReached);
    }

    [Fact]
    public void Switch_only_mode_spends_switches_and_keeps_corrections()
    {
        var quota = new DailyQuota();
        for (var i = 0; i < DailyQuota.Limit; i++) quota.Use(false, true);
        Assert.Equal((false, false), quota.Allowance(switchOnly: true));
        // Text can still be corrected, without switching.
        Assert.Equal((true, false), quota.Allowance(switchOnly: false));
    }

    [Fact]
    public void Revert_gives_the_use_back_and_usage_survives_a_restart()
    {
        var quota = new DailyQuota();
        quota.Use(true, true);
        quota.Use(true, true);
        quota.Refund(true, true);
        var again = new DailyQuota(quota.Snapshot());
        Assert.Equal(1, again.Snapshot().Corrections);
        Assert.Equal(1, again.Snapshot().Switches);
    }
}
