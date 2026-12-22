using System.Runtime.ExceptionServices;

namespace ZollAusfuhr.Desktop.Tests;

/// <summary>Runs code on a single-threaded apartment thread, as WinForms requires.</summary>
internal static class Sta
{
    // A test waits for its window on a thread of the pool. On a computer with few cores all of them wait, and the background work of the
    // windows starts only seconds later. More threads from the start let it begin at once.
    static Sta()
    {
        ThreadPool.GetMinThreads(out var workers, out var completionPorts);
        ThreadPool.SetMinThreads(Math.Max(workers, 64), completionPorts);
    }

    public static void Run(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
#pragma warning disable CA1031 // Rethrown on the test thread below.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
