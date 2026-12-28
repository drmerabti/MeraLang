using System.Collections.Concurrent;
using System.Windows.Automation;

namespace MeraLang.App.Platform;

/// <summary>
/// Knows whether the focused control is a password box. Asking UI Automation can be slow, so it
/// runs on its own thread; until the answer is in, nothing is corrected.
/// </summary>
internal sealed class FocusGuard : IDisposable
{
    private readonly BlockingCollection<int> _requests = new();
    private int _requested;
    private volatile int _answered;
    private volatile bool _password;

    public FocusGuard()
    {
        new Thread(Run) { IsBackground = true, Name = "MeraLang focus" }.Start();
        FocusChanged();
    }

    /// <summary>True only when the focused control is known and is not a password box.</summary>
    public bool IsSafe => _answered == Volatile.Read(ref _requested) && !_password;

    public void FocusChanged()
    {
        var request = Interlocked.Increment(ref _requested);
        if (!_requests.IsAddingCompleted) _requests.Add(request);
    }

    private void Run()
    {
        foreach (var request in _requests.GetConsumingEnumerable())
        {
            if (request != Volatile.Read(ref _requested)) continue;
            bool password;
            try
            {
                var element = AutomationElement.FocusedElement;
                password = element == null || element.Current.IsPassword;
            }
            catch (Exception e) when (e is ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException or TimeoutException)
            {
                password = true; // Unknown is treated as sensitive.
            }
            _password = password;
            _answered = request;
        }
    }

    public void Dispose() => _requests.CompleteAdding();
}
