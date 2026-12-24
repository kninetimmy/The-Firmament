namespace Firmament.Core;

internal sealed class WalkBuffers : IDisposable
{
    [ThreadStatic] private static WalkBuffers? spare;

    internal readonly Queue<(Cell Step, Cell Here, int Distance)> Frontier = new();
    internal readonly Dictionary<Cell, Cell> Previous = [];

    private WalkBuffers() { }

    internal static WalkBuffers Rent()
    {
        var buffers = spare ?? new WalkBuffers();
        spare = null;
        return buffers;
    }

    public void Dispose()
    {
        // One queue entry per discovered cell at most. Discard unusually large searches.
        if (Previous.Capacity > 4096) return;
        Frontier.Clear();
        Previous.Clear();
        spare = this;
    }
}
