namespace MeraLang.Core;

/// <summary>What the Free edition has used on one day.</summary>
public sealed class DailyUsage
{
    public string Day { get; set; } = "";
    public int Corrections { get; set; }
    public int Switches { get; set; }
}

/// <summary>
/// The Free edition's daily limits: corrected texts and automatic layout switches, counted
/// separately. Thread-safe: the keyboard thread spends, the interface reads.
/// </summary>
public sealed class DailyQuota
{
    public const int Limit = 25;

    private readonly Lock _lock = new();
    private readonly Func<DateTime> _clock;
    private readonly DailyUsage _usage;

    public DailyQuota(DailyUsage? saved = null, Func<DateTime>? clock = null)
    {
        _clock = clock ?? (() => DateTime.Now);
        _usage = saved == null
            ? new DailyUsage()
            : new DailyUsage { Day = saved.Day, Corrections = saved.Corrections, Switches = saved.Switches };
    }

    public string Today => _clock().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>What a correction may still do now.</summary>
    public (bool Replace, bool Switch) Allowance(bool switchOnly)
    {
        lock (_lock)
        {
            NewDay();
            return (!switchOnly && _usage.Corrections < Limit, _usage.Switches < Limit);
        }
    }

    public void Use(bool replaced, bool switched) => Add(replaced ? 1 : 0, switched ? 1 : 0);

    /// <summary>A reverted correction does not count.</summary>
    public void Refund(bool replaced, bool switched) => Add(replaced ? -1 : 0, switched ? -1 : 0);

    public DailyUsage Snapshot()
    {
        lock (_lock)
        {
            NewDay();
            return new DailyUsage { Day = _usage.Day, Corrections = _usage.Corrections, Switches = _usage.Switches };
        }
    }

    public bool LimitReached
    {
        get
        {
            var usage = Snapshot();
            return usage.Corrections >= Limit || usage.Switches >= Limit;
        }
    }

    public void Reset()
    {
        lock (_lock) _usage.Corrections = _usage.Switches = 0;
    }

    private void Add(int corrections, int switches)
    {
        lock (_lock)
        {
            NewDay();
            _usage.Corrections = Math.Max(0, _usage.Corrections + corrections);
            _usage.Switches = Math.Max(0, _usage.Switches + switches);
        }
    }

    private void NewDay()
    {
        var today = Today;
        if (_usage.Day == today) return;
        _usage.Day = today;
        _usage.Corrections = _usage.Switches = 0;
    }
}
