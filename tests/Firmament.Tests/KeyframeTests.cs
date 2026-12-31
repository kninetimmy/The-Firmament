using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Serialization;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

// Exact file references include regional formatting. Replay receipts after
// version 1 must agree even when those bytes differ.
internal sealed class CheckpointCulture : IDisposable
{
    private readonly CultureInfo previous = CultureInfo.CurrentCulture;
    internal CheckpointCulture(string name) => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
    public void Dispose() => CultureInfo.CurrentCulture = previous;
}

public sealed class KeyframeTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("firmament-keyframes-");
    public void Dispose() => directory.Delete(recursive: true);

    private static Incident[] Recent(World world) => [.. ValleyClock.Recent(world.Observe()).Events];

    private static byte[] Encode(Snapshot state, Incident[] recent, int lanes = 1, Action<ReadOnlyMemory<byte>>? write = null) =>
        KeyframeCodec.Encode(state, recent, lanes, write, TestContext.Current.CancellationToken);

    private static (Snapshot State, int Pages, Incident[] Recent) Decode(string path, byte[] digest) =>
        KeyframeCodec.Decode(path, digest, 3, TestContext.Current.CancellationToken);

    private static string Digest(World world) => Convert.ToHexString(Encode(world.CaptureKeyframe(), Recent(world)));

    private (string Path, byte[] Digest) Write(Snapshot state, Incident[] recent)
    {
        string path = Path.Combine(directory.FullName, Guid.NewGuid().ToString("N"));
        using var file = File.Create(path);
        return (path, Encode(state, recent, 2, b => file.Write(b.Span)));
    }

    private World Through(World world)
    {
        var recent = Recent(world);
        var (path, digest) = Write(world.CaptureKeyframe(), recent);
        var (state, pages, trail) = Decode(path, digest);
        Assert.Equal(recent, trail);
        // These worlds keep the whole journal in memory. Supply the part a page log would.
        var events = world.ReadJournal().Events;
        var resumed = new World(state.Seed, state.Patches[0].RegrowHours != 0, state.Level, state.PopulationLimit);
        World.ReplayIndex.Resume(resumed, state with { Events = [.. events.Take(pages * PagedJournal.PageSize), .. state.Events] });
        if (state.Withdrawals is { } taken)
        {
            // Restored, not rebuilt later by reading the whole journal.
            var restored = resumed.CaptureBoatWithdrawals();
            Assert.Equal(taken.Materials, restored.Materials);
            Assert.Equal(taken.Fish, restored.Fish);
        }
        return resumed;
    }

    [Fact]
    public void ACheckpointKeepsThePopulationLimitBeforeTheFirstBirth()
    {
        var world = new World(2339, rules: RuleSet.LimitedPopulation, populationLimit: 245);
        for (int i = 0; i < 27; i++) world.Advance();
        var reopened = Through(world);
        Assert.Equal(245, reopened.Observe().PopulationLimit);
        DeepState.SameAhead(world, reopened, 2);
        Assert.Equal(245, reopened.Observe().People.Length);
    }

    [Fact]
    public void ABorderAndItsVotersSurviveReopeningBeforeANewPledge()
    {
        var world = new World(9006, rules: RuleSet.Territories) { DecisionWorkers = 3, CampSightingGroups = 3 };
        for (int i = 0; i < 264; i++) world.Advance();
        var first = Assert.Single(world.Observe().Camps!, c => c.Territory != null);
        Assert.Single(first.Territory!.Claims);
        var reopened = Through(world);
        Assert.Equal(Digest(world), Digest(reopened));
        DeepState.SameAhead(world, reopened, 24);
        var later = reopened.Observe();
        Assert.Equal(first.Site, later.People[106].Allegiance!.Seat);
        var seat = later.Camps!.Single(c => c.Site == first.Site);
        Assert.Equal(first.Territory.Name, seat.Territory!.Name);
        Assert.Contains(seat.Territory.Claims, m => m.MarkedAt == 288);
        Assert.DoesNotContain(World.Revisit(later, 263, TestContext.Current.CancellationToken).Camps!, c => c.Territory != null);
    }

    [Fact]
    public void ANewCoolingLessonSurvivesReopeningBetweenTheWorkAndTheDemonstration()
    {
        var world = new World(9006, rules: RuleSet.Wagonways) { DecisionWorkers = 3, CampSightingGroups = 3 };
        for (int i = 0; i < 208; i++) world.Advance();
        var work = world.Observe();
        Assert.Contains(work.Events, e => e.Code == Act.FoundSeedling && e.PersonId == 2 && e.Tick == 147);
        Assert.Contains(work.Events, e => e.Code == Act.CooledFruit && e.PersonId == 34 && e.Tick == 208);
        DeepState.SameAhead(world, Through(world), 1);
        var lesson = Assert.Single(world.Observe().People[75].Practices!, c => c.Method == Act.CooledFruit);
        Assert.Equal(new SkillLesson(34, 209, 208), lesson.Lesson);
        DeepState.SameAhead(world, Through(world), 1);
    }

    [Fact]
    public void ASoakedSeedAndItsFinderSurviveAKeyframeAndDifferentWorkerCounts()
    {
        var world = new World(9009, rules: RuleSet.SowingDiscovery) { DecisionWorkers = 3, CampSightingGroups = 3 };
        for (int hour = 0; hour < 98; hour++) world.Advance();
        var wet = world.Observe();
        Assert.Contains(wet.Camps!, c => c.SeedHeap?.WetAt == 95);
        Assert.All(wet.People, p => Assert.Null(p.Sowing));
        DeepState.SameAhead(world, Through(world), 1);
        var found = world.Observe();
        var entry = found.Events.First(e => e.Code == Act.FoundSeedling);
        Assert.Equal(99, entry.Tick);
        var heap = wet.Camps!.Single(c => c.Site == entry.CampSite).SeedHeap;
        Assert.Equal(heap, found.People[entry.PersonId].Sowing!.Find);
        Assert.Contains(wet.Events, e => e.Code == Act.CampLoss && e.CampSite == entry.CampSite &&
            e.PatchId == heap!.PatchId && e.Tick == heap.RottedAt);
        DeepState.SameAhead(world, Through(world), 1);
        Assert.Contains(world.ReadJournal().Events, e => e.Code == Act.Sowed && e.Tick == 100 &&
            e.Detail.Contains("sprout I found at hour 99"));
    }

    [Fact]
    public void BothFaintAndSharedTracksSurviveAKeyframeAndDifferentWorkerCounts()
    {
        var serial = new World(65795824, rules: RuleSet.SettlementStreets) { DecisionWorkers = 1 };
        var parallel = new World(65795824, rules: RuleSet.SettlementStreets) { DecisionWorkers = 4 };
        DeepState.SameAhead(serial, parallel, 36);
        var tracks = serial.Observe().Footpaths!;
        Assert.Contains(tracks, p => p.SharedAt != null);
        Assert.Contains(tracks, p => p.SharedAt == null);
        var resumed = Through(serial);
        Assert.Equal(tracks, resumed.Observe().Footpaths);
        DeepState.SameAhead(parallel, resumed, Footpath.FadeHours);
    }

    [Fact]
    public void TownWorkAndLandClaimsContinueAcrossWorkerCountsAndReopening()
    {
        var serial = new World(2339, rules: RuleSet.TownCenters) { DecisionWorkers = 1, CampSightingGroups = 1 };
        var parallel = new World(2339, rules: RuleSet.TownCenters) { DecisionWorkers = 4, CampSightingGroups = 4 };
        DeepState.SameAhead(serial, parallel, 130);
        var site = new Cell(-30920, -5695);
        var proposal = serial.Observe().Camps!.Single(c => c.Site == site).Hall!;
        Assert.Equal(130, proposal.RoadBackedAt);
        Assert.Null(proposal.RoadApprovedAt);
        var resumed = Through(serial);
        DeepState.SameAhead(parallel, resumed, 10);
        var state = resumed.Observe();
        Assert.Contains(state.Events, e => e.Code == Act.UsedMainRoad && e.CampSite == site);
        Assert.Contains(state.Events, e => e.Code == Act.GranaryMeal && e.CampSite == site &&
            e.Detail.Contains("sowed the plot at (-30919, -5695) at hour 69"));
        var claims = state.Camps!.SelectMany(c => c.Farmland ?? []).Select(f => f.Site).ToHashSet();
        Assert.Contains(new Cell(-30919, -5695), claims);
        Assert.Equal(state.Camps!.Sum(c => c.Farmland?.Count ?? 0), claims.Count);
        Assert.DoesNotContain(state.People, p => claims.Contains(p.Home));
        Assert.DoesNotContain(state.Camps!, c => claims.Contains(c.Site));
        Assert.DoesNotContain(state.Patches, patch => claims.Contains(patch.Site));
        DeepState.SameAhead(resumed, Through(resumed), 24);
    }

    [Fact]
    public void ARebuildingTripKeepsItsEvidencePastOrdinaryCampMemory()
    {
        var world = ReclamationExpeditionTests.AtCampMemoryBoundary();
        var reopened = Through(world);
        Assert.Equal(Digest(world), Digest(reopened));
        DeepState.SameAhead(world, reopened, 6);
        Assert.NotNull(Assert.Single(reopened.Observe().Camps!).LastClearance);
    }

    [Fact]
    public void AFoodTallySurvivesReopeningAwayFromTheGranary()
    {
        var world = DeepState.Control(2339, RuleSet.FoodTallies, 174);
        var reopened = Through(world);
        DeepState.SameAhead(world, reopened, 13);
        Assert.Contains(reopened.ReadJournal().Events, e => e.Code == Act.FoundEmptyBin);
    }

    [Fact]
    public void ACallForWorkSurvivesReopeningBeforeTheWalk()
    {
        var world = DeepState.Control(2339, RuleSet.TownWork, 153);
        var reopened = Through(world);
        DeepState.SameAhead(world, reopened, 4);
        Assert.Contains(reopened.ReadJournal().Events, e => e.Code == Act.MovedForWork);
    }

    public static TheoryData<RuleSet> EveryRuleset => [.. Enum.GetValues<RuleSet>()];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AShipUnderConstructionCanResumeWithoutPayingForTheTimberTwice(int hours)
    {
        var world = PortYardTests.AtYard();
        for (int i = 0; i < hours; i++) world.Advance();
        var reopened = Through(world);
        Assert.Equal(Digest(world), Digest(reopened));
        DeepState.SameAhead(world, reopened, 95);
        var events = reopened.Observe().Events;
        Assert.Single(events, e => e.Code == Act.StartedFreighter);
        Assert.Single(events, e => e.Code == Act.FittedHull);
        Assert.Contains(events, e => e.Code == Act.SuppliedPort);
    }

    [Fact]
    public void TheLandingRequestSurvivesReopening()
    {
        var world = PortWatchTests.OnWatch(neighbor: true);
        var reopened = Through(world);
        Assert.Equal(Digest(world), Digest(reopened));
        DeepState.SameAhead(world, reopened, 50);
        var events = reopened.Observe().Events;
        Assert.Single(events, e => e.Code == Act.TendedLanding);
        Assert.Contains(events, e => e.Code == Act.SuppliedPort);
    }

    [Fact]
    public void ALoadedShipFinishesTheSameVoyageAfterReopening()
    {
        var world = SeaRouteTests.LoadedFreighter();
        var reopened = Through(world);
        Assert.Equal(Digest(world), Digest(reopened));
        DeepState.SameAhead(world, reopened, 60);
        Assert.Contains(reopened.Observe().Events, e => e.Code == Act.SuppliedPort);
    }

    [Theory]
    [MemberData(nameof(EveryRuleset))]
    public void ResidentsContinueTheSameLivesFromAKeyframeUnderEveryRuleset(RuleSet rules)
    {
        foreach (int hour in new[] { 64, 217 })
        {
            var world = DeepState.Control(2326, rules, hour);
            var resumed = Through(world);
            Assert.Equal(Digest(world), Digest(resumed));
            DeepState.SameAhead(world, resumed, 48);
        }
    }

    [Theory]
    [InlineData(72486251)]
    [InlineData(2473)]
    [InlineData(68320491)]
    [InlineData(1422)]
    [InlineData(2573)]
    public void ManyHoursOfTheNewestRulesResumeExactly(int seed)
    {
        var world = new World(seed, rules: RuleSet.GrowerFirst);
        while (world.ReadJournal().Tick < 700)
        {
            for (int i = 0; i < 97; i++) world.Advance();
            DeepState.SameAhead(world, Through(world), 24);
        }
        Assert.True(KeyframeCodec.PagesBefore(world.ReadJournal().Events.Count) > 0);
    }

    [Fact]
    public void NobodyHoldsAValueThatAKeyframeForgets()
    {
        // Lazy copies made for observers. DeepState checks that a living resident never holds one.
        Assert.Equal(["Person.MemoryCopy", "Person.TrailCopy"],
            DeepState.Unsaved(KeyframeCodec.Json, DeepState.Records()));
        Assert.Equal(["Forgetful.Ignored", "Forgetful.Private", "Forgetful.Unreadable"],
            DeepState.Unsaved(KeyframeCodec.Json, typeof(Forgetful)));
        Assert.Throws<InvalidOperationException>(() => DeepState.RequireClassified(typeof(Forgetful), "Id", "Ignored", "Private"));
    }

    private sealed record Forgetful(int Id)
    {
        [JsonIgnore] public int Ignored { get; init; }
        internal int Private { get; init; }
        public int Unreadable { get; } = Id;
    }

    [Fact]
    public void AForgottenRoofChangesTheDigest()
    {
        var world = DeepState.Control(2326, RuleSet.GrowerFirst, 64);
        var state = world.CaptureKeyframe();
        Assert.True(state.People[35].SawHomeRoof);
        var people = state.People.ToArray();
        people[35] = people[35] with { SawHomeRoof = false };
        Assert.NotEqual(Digest(world), Convert.ToHexString(Encode(state with { People = people }, Recent(world))));
    }

    // A file layout change can raise KeyframeCodec.Version alone. Never update
    // the receipt references to fit a new encoding: keep the old verifier and
    // add a new Keyframes.ReceiptVersion with a verified upgrade path.
    [Theory]
    [InlineData(2326, RuleSet.GrowerFirst, 217,
        "CC29BD220F7EE440A35332EE3827711A0568ACB4080FF05E765F33CF5409AC0F",
        "03D43CA85F656F0C613BB8FFD8C8EFDCEBCD25DA23BF8A18CEA187B4406055B5",
        "450BFCC5D7D22798BA0A849212FCE76C82555EE8522901CB5E1B4AC7A7538FD2")]
    [InlineData(72486251, RuleSet.GrowerFirst, 672,
        "004B1E53B73C9BEE2EAB12F7EE0F90C0E7A3F9B394B4ACFA16DBEDE26A830BBE",
        "052C0D3A97281F7A017832504BC92306A3C8093D3F56D598ABDF2D14D8BFCCC6",
        "53D042FADCDE3E84A33920079A3ABA5A06199D32E8A4DB59CDF3419794686CF8")]
    [InlineData(1407, RuleSet.Camps, 336,
        "527B2934B6B57A368C9EA55F24CAFE0D9A3510E4FC4E3D49BF2FC4922790E808",
        "AE84AA1B1B7A3E919AC038CF5F1BE26A4C3F77A0D1E7F39DD4F1E9B6A75D65F4",
        "9939DA69D5A3863A3208F10A3B84FB1D61350A3EACE91766825BB43D370A9D75")]
    public void TheSameWorldAlwaysEncodesToTheSameDigest(int seed, RuleSet rules, int hours,
        string original, string decisions, string file)
    {
        using var culture = new CheckpointCulture("en-US");
        var world = DeepState.Control(seed, rules, hours);
        var state = world.CaptureKeyframe();
        var recent = Recent(world);
        Assert.Equal(original, Convert.ToHexString(KeyframeCodec.OriginalDigest(state, recent, 1)));
        Assert.Equal(decisions, Convert.ToHexString(KeyframeCodec.Version2Digest(state, recent, 1)));
        // None of these hours have a sleeper behind glass. Receipt 3 adds
        // that evidence without changing any other decision.
        Assert.Equal(decisions, Convert.ToHexString(KeyframeCodec.ReplayDigest(state, recent, 1, TestContext.Current.CancellationToken)));
        Assert.Equal(file, Digest(world));
    }

    [Fact]
    public void ACaptureStaysStillWhileTheWorldAndAnObserverMoveOn()
    {
        foreach (var (seed, hours) in new[] { (2326, 168), (2473, 336), (72486251, 504) })
        {
            var world = DeepState.Control(seed, RuleSet.GrowerFirst, hours);
            var captured = world.CaptureKeyframe();
            var recent = Recent(world);
            var before = Encode(captured, recent);
            var published = world.Observe();
            foreach (var p in published.People)
            {
                if (p.Trail is { Length: > 0 } trail) trail[0] = new(-9, -9);
                if (p.Memory.Length > 0) p.Memory[0] = new(-1, -1, -1);
                if (p.Sites is { Length: > 0 } sites) sites[0] = sites[0] with { Tick = -5 };
            }
            foreach (var plot in published.Shelters!)
                if (plot.Parts.Length > 0) plot.Parts[0] = plot.Parts[0] with { BuilderId = -1 };
            foreach (var camp in published.Camps!)
                if (camp.Shelter?.Parts.Length > 0) camp.Shelter.Parts[0] = camp.Shelter.Parts[0] with { BuilderId = -1 };
            published.Patches[0] = published.Patches[0] with { Portions = 999 };
            for (int i = 0; i < 200; i++) world.Advance();
            foreach (int lanes in new[] { 1, 2, 5, 16 })
                Assert.Equal(before, Encode(captured, recent, lanes));
        }
    }

    [Fact]
    public void MovingTheJournalToDiskDoesNotChangeTheDigest()
    {
        var world = DeepState.Control(2326, RuleSet.GrowerFirst, 217);
        var expected = Digest(world);
        using var archive = new IncidentArchive();
        archive.Trim(world);
        Assert.IsType<PagedJournal>(world.CaptureKeyframe().Events);
        Assert.Equal(expected, Digest(world));
    }

    [Fact]
    public void ColumnsKeepLongJumpsExtremeValuesAndMissingLists()
    {
        var state = new World(2326, rules: RuleSet.GrowerFirst).CaptureKeyframe();
        Cell[] edges = [new(0, 0), new(7, -7), new(15, 0), new(int.MinValue, int.MaxValue), new(int.MaxValue, int.MinValue), new(-1, 1)];
        Cell[] walk = [.. Enumerable.Range(0, 10_000).Select(i => new Cell(i, i / 3)), .. edges];
        Sighting[] sights = [new(int.MinValue, int.MaxValue, int.MinValue), new(3, 0, int.MaxValue), new(int.MaxValue, int.MinValue, 0)];
        Person[] people = [.. state.People];
        people[0] = people[0] with { Trail = walk, Memory = sights, KnownWells = [.. edges] };
        people[1] = people[1] with { Trail = [], Memory = [], KnownWells = [] };
        people[2] = people[2] with { Trail = null, KnownWells = default };
        var (path, digest) = Write(state with { People = people }, []);

        var read = Decode(path, digest).State.People;
        Assert.Equal(walk, read[0].Trail);
        Assert.Equal(sights, read[0].Memory);
        Assert.Equal(edges, read[0].KnownWells);
        Assert.Empty(read[1].Trail!);
        Assert.Empty(read[1].Memory);
        Assert.Equal(ImmutableArray<Cell>.Empty, read[1].KnownWells);
        Assert.Null(read[2].Trail);
        Assert.True(read[2].KnownWells.IsDefault);
    }

    [Fact]
    public void ADamagedKeyframeNeverYieldsADifferentWorld()
    {
        var world = DeepState.Control(2326, RuleSet.GrowerFirst, 64);
        var (path, digest) = Write(world.CaptureKeyframe(), Recent(world));
        var good = File.ReadAllBytes(path);
        Assert.Equal(digest, Reencoded(good));
        var random = new Random(76);
        for (int i = 0; i < 300; i++)
        {
            var bytes = good.ToArray();
            // Every byte before the first compressed chunk, then a sample of the rest.
            int at = i < 57 ? i : random.Next(57, bytes.Length);
            bytes[at] ^= (byte)(1 << random.Next(8));
            // A few compressor settings, such as the window size, can change without changing the contents.
            var read = Reencoded(bytes);
            Assert.True(read == null || at >= 57 && read.AsSpan().SequenceEqual(digest), $"Byte {at} changed the world.");
        }
        foreach (int length in new[] { 0, 5, 8, 60, good.Length / 2, good.Length - 1 }) Assert.Null(Reencoded(good[..length]));
        Assert.Null(Reencoded([.. good, 0]));
        // A sound file from another hour does not match this receipt.
        world.Advance();
        var (later, _) = Write(world.CaptureKeyframe(), Recent(world));
        Assert.Null(Reencoded(File.ReadAllBytes(later)));

        byte[]? Reencoded(byte[] bytes)
        {
            File.WriteAllBytes(path, bytes);
            try
            {
                var (state, pages, recent) = Decode(path, digest);
                Assert.Equal(0, pages);
                return Encode(state, recent);
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }
    }

    [Fact]
    public void AFailedOrCancelledWriteReturnsPromptlyWithItsOwnError()
    {
        var world = DeepState.Control(2326, RuleSet.GrowerFirst, 64);
        var (state, recent) = (world.CaptureKeyframe(), Recent(world));
        int writes = 0;
        var error = Assert.Throws<IOException>(() => Encode(state, recent, 4, _ =>
        {
            if (++writes == 4) throw new IOException("There is not enough space on the disk.");
        }));
        Assert.Equal("There is not enough space on the disk.", error.Message);
        using var stop = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() => KeyframeCodec.Encode(state, recent, 4, _ => stop.Cancel(), stop.Token));
    }
}
