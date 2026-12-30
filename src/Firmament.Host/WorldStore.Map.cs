using Firmament.Core;

namespace Firmament.Host;

public sealed partial class WorldStore
{
    // CaptureBatch can run ahead of a failed transaction, and snapshot-only
    // saves can leave the ring behind. Never serve either as published news.
    private bool HasPublishedRing(Snapshot published) =>
        keyed && hour == published.Tick && eventCount == published.IncidentCount && ring.Count == eventCount;

    internal Incident[]? MapNews(Snapshot published, int id) =>
        HasPublishedRing(published) ? ring.ForMap(id) : null;

    internal RecentRing.Copy? RecentNews(Snapshot published) =>
        HasPublishedRing(published) ? ring.Detach() : null;
}
