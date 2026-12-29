using System.Globalization;
using System.Reflection;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Firmament.Tests;

public sealed partial class BackgroundCheckpointTests
{
    [Fact]
    public void AnUnavailableKeyDirectoryCostsAnAuditButNoHours()
    {
        using (var session = Found(1407, RuleSet.Branches))
        {
            session.Run(24);
            session.Store.Settle(session.World);
            Assert.Equal(24, Assert.Single(session.Store.Receipts()).Hour);
        }

        // Block both reading a seal and creating a replacement in this disposable save.
        string keys = Path.Combine(Folder, "keys");
        string saved = Path.Combine(Folder, "saved-keys");
        Directory.Move(keys, saved);
        File.WriteAllText(keys, "unavailable");
        using (var session = Reopen())
        {
            Assert.Null(session.Replayed);
            session.Run(2);
            Assert.Contains("journal is safe", session.Clock.StorageWarning);
            Assert.Equal(26, session.Clock.Published.Tick);
        }

        File.Delete(keys);
        Directory.Move(saved, keys);
        var control = DeepState.Control(1407, RuleSet.Branches, 26);
        using (var restored = Reopen())
        {
            Assert.Null(restored.Store.KeyframeWarning);
            DeepState.Same(control, restored.World);
        }
        using var next = Reopen();
        Assert.Equal(0, next.Replayed);
        DeepState.SameAhead(control, next.World, 12);
    }

    [Fact]
    public void ReplayChecksActionsAndPrivateMemoriesWhileTheFileChecksEveryWord()
    {
        var state = DeepState.Control(1407, RuleSet.Branches, 24).CaptureKeyframe();
        var p = state.People[0];
        var encounter = new Encounter(1, 12, Act.Ate, false);
        var trek = new Trek(24, p.At, p.Id, null, null, 0) { Caravan = new("Looking for food.", [p.At], []) };
        p = p with { Encounters = [encounter], Trek = trek };
        var entry = state.Events[0];
        Snapshot Account(Person person, Incident incident) => state with
        {
            People = [person, .. state.People.Skip(1)],
            Events = [incident, .. state.Events.Skip(1)]
        };
        var first = Account(p, entry);
        var retold = Account(p with
        {
            Goal = p.Goal with { Action = "Had pears", Reason = "Stopped to eat." },
            Encounters = [encounter with { Action = "Had pears" }],
            Trek = trek with { Caravan = trek.Caravan with { Reason = "Seeking a meal." } }
        }, entry with { Kind = "Notice", Detail = "Noticed food." });
        var cancellation = TestContext.Current.CancellationToken;
        byte[] Proof(Snapshot s) => KeyframeCodec.ReplayDigest(s, [s.Events[0]], 1, cancellation);
        var proof = Proof(first);
        Assert.Equal(proof, Proof(retold));
        Assert.NotEqual(KeyframeCodec.Encode(first, [], 1, null, cancellation),
            KeyframeCodec.Encode(retold, [], 1, null, cancellation));
        Assert.NotEqual(proof, Proof(Account(p with { SawHomeRoof = !p.SawHomeRoof }, entry)));
        Assert.NotEqual(proof, Proof(Account(p with { Encounters = [encounter with { Refused = true }] }, entry)));
        Assert.NotEqual(proof, Proof(Account(p, new(entry.Tick, entry.PersonId, Act.Drank, entry.Detail, entry.PatchId))));
    }

    [Fact]
    public void RewordingOneGoalDoesNotInvalidateAnAudit()
    {
        var control = DeepState.Control(1407, RuleSet.Branches, 24);
        using (var session = Found(1407, RuleSet.Branches))
        {
            session.Run(24);
            // Simulate an earlier build that told the same decision differently.
            var people = (Person[])typeof(World).GetField("people", BindingFlags.NonPublic | BindingFlags.Instance)!
                .GetValue(session.World)!;
            var person = people[0];
            people[0] = person with { Goal = person.Goal with { Reason = person.Goal.Reason + "!" } };
            session.Clock.Set(ClockMode.Suspended);
        }
        using (var audited = Reopen(audit: true)) DeepState.Same(control, audited.World);
        using var next = Reopen();
        Assert.Equal(0, next.Replayed);
        DeepState.SameAhead(control, next.World, 12);
    }

    [Theory]
    [InlineData("en-US", "sv-SE", 1407, RuleSet.Branches, 167)]
    [InlineData("sv-SE", "en-US", 2326, Newest, 168)]
    [InlineData("en-US", "ar-SA", 2326, Newest, 168)]
    public void RegionalSettingsDoNotChangeTheRecordedDecisions(string from, string to, int seed, RuleSet rules, int hours)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(from);
            using (var session = Found(seed, rules))
            {
                session.Run(hours);
                session.Clock.Set(ClockMode.Suspended);
                Assert.NotEmpty(session.Store.Receipts());
            }
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(to);
            var control = DeepState.Control(seed, rules, hours);
            using (var opened = Reopen())
            {
                DeepState.Same(control, opened.World);
                Assert.Equal(control.ReadJournal().Events, opened.World.ReadJournal().Events);
            }
            using (var audit = Reopen(audit: true)) DeepState.Same(control, audit.World);
            using var again = Reopen();
            Assert.Equal(0, again.Replayed);
            DeepState.SameAhead(control, again.World, 12);
        }
        finally { CultureInfo.CurrentCulture = original; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpgradeOldReceiptsOnlyAfterTheWholeHistoryPasses(bool damaged)
    {
        using (var session = Found(1407, RuleSet.Branches))
        {
            session.Run(167);
            session.Store.Settle(session.World);
            session.Run(2);
            session.Store.Settle(session.World);
        }
        // Original receipt from a7893a6, seed 1407, Branches, US English.
        Edit("""
            UPDATE keyframes SET codec = 1,
                digest = X'3BC37C32A652A910BE481DA1B60C98796D1626E8643C8A17A53B7019E02924DC' WHERE hour = 167
            """);
        Assert.Equal(1L, Edit("SELECT count(*) FROM keyframes WHERE codec = 1 AND hour = 167"));
        if (damaged)
        {
            Edit("UPDATE keyframes SET digest = zeroblob(32) WHERE hour = 168");
            Assert.Throws<InvalidDataException>(() => Reopen());
            Assert.Equal(1L, Edit("SELECT codec FROM keyframes WHERE hour = 167"));
            return;
        }
        using (var upgraded = Reopen())
        {
            Assert.Null(upgraded.Replayed);
            DeepState.Same(DeepState.Control(1407, RuleSet.Branches, 169), upgraded.World);
            Assert.All(upgraded.Store.Receipts(), receipt => Assert.Equal(3, receipt.Codec));
            Assert.Equal("9FEE150AA243B214CE3C11E39D0B4C271D6BDF4D6C62F3C4B726F207A0A4B5D8",
                Convert.ToHexString(upgraded.Store.Receipts().Single(r => r.Hour == 167).Digest));
        }
        using (var next = Reopen()) Assert.Equal(0, next.Replayed);
        using var audit = Reopen(audit: true);
        Assert.Equal(169, audit.Clock.Published.Tick);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADatabaseAloneMustProveTheOldWordingBeforeUpgrading(bool damaged)
    {
        using (var session = Found(1407, RuleSet.Branches))
        {
            session.Run(167);
            session.Store.Settle(session.World);
        }
        Directory.Delete(Folder, recursive: true);
        // Same fixture as above, written by the original build under Swedish regional settings.
        Edit("""
            UPDATE keyframes SET codec = 1,
                digest = X'4A8F6F81E532AFDFB05F1384D541B8BA36A38E92A36266DFEEEB6402B9F04C6D'
            """);
        if (damaged)
        {
            Edit("UPDATE keyframes SET digest = zeroblob(32)");
            var before = File.ReadAllBytes(Save);
            Assert.Throws<InvalidDataException>(() => Reopen());
            Assert.Equal(before, File.ReadAllBytes(Save));
            return;
        }
        using var upgraded = Reopen();
        Assert.Equal(3, Assert.Single(upgraded.Store.Receipts()).Codec);
        DeepState.Same(DeepState.Control(1407, RuleSet.Branches, 167), upgraded.World);
    }

    [Fact]
    public void AFailedSecondReceiptWriteRollsBackTheFirst()
    {
        using (var session = Found(2326, Newest))
        {
            session.Run(350);
            session.Store.Settle(null);
        }
        // Two weekly receipts from the same a7893a6 database.
        Edit("""
            UPDATE keyframes SET codec = 1, digest = CASE hour
                WHEN 168 THEN X'F72DC16980791095E0DF4F9B927BC41ACAB1026F2639341B8CA321CE7A557063'
                WHEN 336 THEN X'FBE1115EDA47EF3617BC5084FD0DC3AF0B3E4D9BCDDEB4ACF8BB03C8EB4F969D' END;
            CREATE TRIGGER reject_second BEFORE INSERT ON keyframes WHEN NEW.hour = 336
                BEGIN SELECT RAISE(ABORT, 'Second receipt refused'); END;
            """);
        Assert.Contains("Second receipt refused", Assert.Throws<SqliteException>(() => Reopen()).Message);
        Assert.Equal(2L, Edit("SELECT count(*) FROM keyframes WHERE codec = 1"));
        Edit("DROP TRIGGER reject_second");
        using var restored = Reopen();
        var receipt = restored.Store.Receipts().Single(r => r.Hour == 336);
        Assert.Equal(3, receipt.Codec);
        var visit = restored.Store.Keyframes!.Point(receipt).Read(restored.Clock.Published);
        Assert.Equal(336, Assert.IsType<Snapshot>(visit).Tick);
        Assert.Equal(350, restored.Clock.Published.Tick);
    }

    [Theory]
    [InlineData("en-US", "DDFCC9AA207AB1FF6EAF945FA0B0F7C53840502CB74BA45A461EEEC34464F593")]
    [InlineData("sv-SE", "64023BD3A4DEA76686A4BADBFE913697B6E37A158545CD5E92BA9286A2A99F75")]
    public void UpgradingEarlierReceiptsRestoresTheSealThatWasInEffectDuringSleep(string region, string original)
    {
        using var culture = new CheckpointCulture(region);
        using (var session = Found(2326, RuleSet.Construction))
        {
            session.Run(707);
            session.Clock.Set(ClockMode.Suspended);
        }
        // Both earlier projections were recorded at hour 707 before Goal carried the seal.
        var control = DeepState.Control(2326, RuleSet.Construction, 707);
        var state = control.CaptureKeyframe();
        Incident[] recent = [.. ValleyClock.Recent(control.Observe()).Events];
        Assert.Equal(original, Convert.ToHexString(KeyframeCodec.OriginalDigest(state, recent, 1)));
        Edit("""
            UPDATE keyframes SET codec = 2,
                digest = X'279980A98AA5CF392BBC4B263E260834AB4105B156FF1FCC88339F57B209EE4B' WHERE hour = 707
            """);
        using (var audit = Reopen())
        {
            Assert.Null(audit.Replayed);
            var upgraded = audit.Store.Receipts().Single(r => r.Hour == 707);
            Assert.Equal(3, upgraded.Codec);
            Assert.NotEqual(KeyframeCodec.Version2Digest(state, recent, 1), upgraded.Digest);
        }
        using var next = Reopen();
        Assert.Equal(0, next.Replayed);
        Assert.Equal(706, next.Clock.Published.People[89].Goal.GlazedAt);
        DeepState.SameAhead(control, next.World, 12);
    }
}
