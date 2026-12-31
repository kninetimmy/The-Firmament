using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class PracticeTests
{
    private static Snapshot SummerShelf(int adults = 2)
    {
        var state = CampAt(RuleSet.Wagonways);
        var site = new Cell(15086, -7617);
        var home = state.Camps![0];
        // The council has already met. Otherwise the vote takes the last hour before spoilage.
        var vote = new Mandate(adults - 1, 200, adults, 0);
        home = home with
        {
            Site = site,
            Shelter = home.Shelter! with { Site = site },
            Reserve = [new(0, new(0, 179, 179))],
            Woodpile = null,
            LastUsed = 201,
            Mandate = vote,
            Tally = new(201, vote)
        };
        var worker = state.People[0] with
        {
            Hunger = 0,
            At = site,
            Home = site,
            Base = new(site, 0, 4),
            Trail = [site],
            LastPotFiredAt = null,
            Memory = [new(0, 1, 201)],
            Goal = new(Act.AtCamp, "By the shelf.", 201)
        };
        return state with
        {
            Tick = 201,
            Patches = [state.Patches[0] with { Site = site, Capacity = 1, Portions = 1 }],
            Camps = [home],
            People = [.. Enumerable.Range(0, adults).Select(i => worker with
            {
                Id = i,
                Name = $"Resident {i}",
                Farming = i == 0 ? new(1, 102, false) { SawSpoilageAt = 178 } : null
            })],
            Shelters = [.. Enumerable.Repeat(home.Shelter!, adults)]
        };
    }

    [Fact]
    public void AClayWrapKeepsOneRealPortionPastSummerExpiryAndItIsEatenOnce()
    {
        var before = SummerShelf(1);
        var home = before.Camps![0];
        var older = Next(before with { Rules = RuleSet.GranaryAccess.Label() });
        Assert.Null(older.People[0].Practices);
        Assert.DoesNotContain("Practices", JsonSerializer.Serialize(older.People[0]));
        Assert.Contains(Next(older).Events, e => e.Code == Act.CampLoss && e.Tick == 203);

        var cooled = Next(before);
        var find = Assert.Single(ValleyClock.CampEvents(cooled, home.Site, 202), e => e.Code == Act.CooledFruit);
        Assert.Contains("178", find.Detail);
        Assert.Equal(202, Assert.Single(cooled.People[0].Practices!).FirstUse);
        var portion = Assert.Single(cooled.Camps![0].Reserve!);
        Assert.Equal(new ClayWrap(0, 202, home.Site), portion.Food.Cooling);
        Assert.Equal((179, 227L), (portion.Food.PackedAt, portion.Food.SpoilsAt));
        cooled.People[0] = cooled.People[0] with { Hunger = World.Hungry - 1 };
        var ate = Next(cooled);
        Assert.Contains(ate.Events, e => e.Code == Act.CampMeal && e.Tick == 203 && e.Detail.Contains("cooled"));
        Assert.Null(ate.Camps![0].Reserve);
        Assert.Equal(0, ate.People[0].Hunger);
    }

    [Fact]
    public void AResidentNeedsACueAndCannotDelayAMealOrCoolTheSamePortionTwice()
    {
        var state = SummerShelf();
        var worker = state.People[0];
        var untrained = Next(state with { People = [worker with { Farming = null }, state.People[1]] });
        Assert.All(untrained.People, p => Assert.Null(p.Practices));
        var hungry = Next(state with { People = [worker, state.People[1] with { Hunger = World.Hungry - 1 }] });
        Assert.DoesNotContain(hungry.Events, e => e.Code == Act.CooledFruit);
        var cooled = Next(SummerShelf(1));
        var last = Next(cooled with
        {
            Tick = 226,
            People = [cooled.People[0] with { Goal = new(Act.SleepUnderRoof, "Sleeping.", 226), Fatigue = 40 }]
        });
        Assert.Null(last.Camps![0].Reserve);
        Assert.Single(last.Events, e => e.Code == Act.CooledFruit);
        Assert.Contains(last.Events, e => e.Tick == 227 && e.Code == Act.CampLoss);
    }

    [Fact]
    public void OnlyAnUnclaimedWrapInItsLastHourCanBringSupperForward()
    {
        var cooled = Next(SummerShelf(1));
        var resident = cooled.People[0] with { Hunger = World.Hungry - 2 };
        var waiting = cooled with { Tick = 225, People = [resident], Rules = RuleSet.LastServing.Label() };
        var old = Next(waiting with { Rules = RuleSet.CommonGround.Label() });
        Assert.Single(old.Camps![0].Reserve!);
        Assert.Contains(Next(old).Events, e => e.Code == Act.CampLoss && e.Tick == 227);

        var served = Next(waiting);
        Assert.Null(served.Camps![0].Reserve);
        var meal = Assert.Single(served.Events, e => e.Code == Act.CampMeal && e.Tick == 226);
        Assert.Contains("227", meal.Detail);
        Assert.Equal(0, served.People[0].Hunger);
        Assert.Single(Next(waiting with { Tick = 224 }).Camps![0].Reserve!);
        Assert.Single(Next(waiting with { People = [resident with { Hunger = 0 }] }).Camps![0].Reserve!);
    }

    [Fact]
    public void AnEarlyRequestDoesNotTakeFreshFoodBehindTheLastWrap()
    {
        var cooled = Next(SummerShelf());
        var home = cooled.Camps![0];
        var stock = new CampPortion[] { home.Reserve![0], new(1, new(0, 222, 222)) };
        var waiting = cooled with
        {
            Tick = 225,
            Rules = RuleSet.LastServing.Label(),
            Camps = [home with { Reserve = stock }],
            People = [.. cooled.People.Select(p => p with { Hunger = World.Hungry - 5 })]
        };
        var one = Next(waiting);
        Assert.Single(one.Events, e => e.Code == Act.CampMeal && e.Tick == 226);
        Assert.Equal(222, Assert.Single(one.Camps![0].Reserve!).Food.PackedAt);
    }

    [Fact]
    public void TheContributorCanUseTheLastWrapBeforeAnEarlyRequestWouldBeRefused()
    {
        var state = Next(SummerShelf());
        var home = state.Camps![0];
        var wrap = Assert.Single(home.Reserve!) with { GathererId = 1 };
        var vote = new Mandate(1, 200, 0, 2);
        var waiting = state with
        {
            Tick = 225,
            Rules = RuleSet.LastServing.Label(),
            Camps = [home with { Reserve = [wrap], Mandate = vote, Tally = new(201, vote) }],
            People = [.. state.People.Select(p => p with { Hunger = World.Hungry - 3 })]
        };
        var after = Next(waiting);
        Assert.Equal(1, Assert.Single(after.Events, e => e.Tick == 226 && e.Code == Act.CampMeal).PersonId);
        Assert.DoesNotContain(after.Events, e => e.Tick == 226 && e.Code is Act.Refused or Act.Protected);
        Assert.Null(after.Camps![0].Reserve);
    }

    [Fact]
    public void AnEarlySupperCannotDisplaceAHungryNeighbor()
    {
        var cooled = Next(SummerShelf());
        var waiting = cooled with
        {
            Tick = 225,
            Rules = RuleSet.LastServing.Label(),
            People = [cooled.People[0] with { Hunger = World.Hungry - 2 }, cooled.People[1] with { Hunger = 50 }]
        };
        var after = Next(waiting);
        var meal = Assert.Single(after.Events, e => e.Code == Act.CampMeal && e.Tick == 226);
        Assert.Equal(1, meal.PersonId);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.Refused && e.Tick == 226);
    }

    [Fact]
    public void OnlyThePupilAtTheDemonstrationCanUseItWithoutAnEarlierLoss()
    {
        var find = Next(SummerShelf(3));
        var taught = Next(find);
        var site = taught.Camps![0].Site;
        Assert.Equal(Act.TaughtPractice, taught.People[0].Goal.Code);
        Assert.Equal(Act.LearnedPractice, taught.People[1].Goal.Code);
        var knowledge = Assert.Single(taught.People[1].Practices!);
        Assert.Equal(new CraftPractice(Act.CooledFruit, site, 203, null, new(0, 203, 202)), knowledge);
        Assert.Null(taught.People[2].Practices);
        Assert.DoesNotContain(Next(taught).Events, e => e.Tick == 204 && e.Code == Act.TaughtPractice);

        var absent = taught.People[0] with { Base = null };
        var another = taught.Camps[0] with { Reserve = [new(1, new(0, 181, 181))] };
        var used = Next(taught with { Camps = [another], People = [absent, taught.People[1], taught.People[2]] });
        Assert.Equal(204, Assert.Single(used.People[1].Practices!).FirstUse);
        Assert.Contains("Resident 0 taught me at hour 203", used.People[1].Goal.Reason);
        // The third adult comes back in time to see the pupil's first batch.
        used.People[2] = taught.People[2] with { At = site, Base = new(site, 0, 4), Goal = new(Act.AtCamp, "Back.", 204) };
        var secondLesson = Next(used);
        Assert.Equal(new SkillLesson(1, 205, 204), Assert.Single(secondLesson.People[2].Practices!).Lesson);
    }

    [Fact]
    public void AnUntaughtMethodDiesWithItsOnlyPractitioner()
    {
        var found = Next(SummerShelf());
        var elder = found.People[0] with { BornAt = -90 * Frontier.HoursPerYear };
        var lost = Next(found with { People = [elder, found.People[1]] });
        Assert.True(lost.People[0].Dead);
        Assert.Single(lost.Events, e => e.Code == Act.LostPractice);
        Assert.Null(lost.People[1].Practices);
        var again = Next(lost with
        {
            Camps = [lost.Camps![0] with { Reserve = [new(1, new(0, 181, 181))] }],
            People = [lost.People[0], lost.People[1] with { Farming = new(1, 99, false) { SawSpoilageAt = 201 } }]
        });
        Assert.Null(Assert.Single(again.People[1].Practices!).Lesson);
    }

    [Fact]
    public void ACheckpointBetweenWorkAndTeachingKeepsTheSamePupilAndRejectsForgedLessons()
    {
        var found = Next(SummerShelf(3));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(found);
        var reopened = JsonSerializer.Deserialize<Snapshot>(bytes)!;
        var taught = Next(reopened);
        Assert.Equal(JsonSerializer.Serialize(Next(found)), JsonSerializer.Serialize(taught));
        var pupil = taught.People[1];
        var method = Assert.Single(pupil.Practices!);
        void Reject(CraftPractice craft) => Assert.Throws<InvalidDataException>(() =>
            Next(taught with { People = [taught.People[0], pupil with { Practices = [craft] }, taught.People[2]] }));
        Reject(method with { Method = Act.Ate });
        Reject(method with { Lesson = new(1, 203, 202) });
        Reject(method with { Lesson = new(2, 203, 202) });
        Reject(method with { FirstUse = 203 });
        Reject(method with { Lesson = new(0, 203, 204) });
        Assert.Throws<InvalidDataException>(() => Next(found with { Rules = RuleSet.GranaryAccess.Label() }));
        var portion = found.Camps![0].Reserve![0];
        var bad = portion with { Food = portion.Food with { Cooling = new(1, 202, found.Camps[0].Site) } };
        Assert.Throws<InvalidDataException>(() => Next(found with { Camps = [found.Camps[0] with { Reserve = [bad] }] }));
    }
}
