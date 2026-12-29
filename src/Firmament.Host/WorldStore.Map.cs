using Firmament.Core;

namespace Firmament.Host;

public sealed partial class WorldStore
{
    // CaptureBatch can run ahead of a failed transaction, and snapshot-only
    // saves can leave the ring behind. Never serve either as published news.
    internal Incident[]? MapNews(Snapshot published, int id) =>
        keyed && hour == published.Tick && eventCount == published.IncidentCount && ring.Count == eventCount
            ? ring.ForMap(id) : null;
}
