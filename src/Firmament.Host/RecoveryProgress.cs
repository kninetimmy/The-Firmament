using System.Diagnostics;

namespace Firmament.Host;

// The observer stays offline until the complete audit passes. Keep the launch
// terminal useful without writing one line for every hour of a long history.
internal sealed class RecoveryProgress(TextWriter output, TimeProvider time)
{
    private readonly long start = time.GetTimestamp();
    private TimeSpan lastReport;
    private TimeSpan phaseStart;
    private string? phase;
    private int? verified;
    private int? total;

    public Stopwatch Advancing { get; } = new();
    public Stopwatch Matching { get; } = new();

    public void Begin(string next)
    {
        var elapsed = time.GetElapsedTime(start);
        var duration = phase == null ? "" : $" (previous phase: {elapsed - phaseStart:c})";
        phase = next;
        phaseStart = elapsed;
        Report(elapsed, duration);
    }

    public void Replay(int checkpoint, int committed, int? cached = null)
    {
        total = committed;
        if (cached < committed) verified = cached;
        Begin(cached == null
            ? $"Replaying history to checkpoint {checkpoint} ({committed - checkpoint} hours behind)"
            : $"Replaying saved hours after cached hour {cached}");
    }

    public void Checked(int tick)
    {
        // The last batch alone cannot prove that the journal ends here.
        if (tick == total) return;
        verified = tick;
        var elapsed = time.GetElapsedTime(start);
        if (elapsed - lastReport >= TimeSpan.FromSeconds(5)) Report(elapsed);
    }

    public void Complete(int tick)
    {
        verified = tick;
        Begin("Recovery complete");
        output.WriteLine($"Time advancing hours: {Advancing.Elapsed:c}; matching incident batches: {Matching.Elapsed:c}.");
    }

    private void Report(TimeSpan elapsed, string duration = "")
    {
        lastReport = elapsed;
        var hours = total == null ? "" : $"; verified hour {verified?.ToString() ?? "-"}/{total}";
        output.WriteLine($"[{elapsed:c}] {phase}{hours}{duration}");
    }
}
