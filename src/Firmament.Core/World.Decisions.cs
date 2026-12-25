namespace Firmament.Core;

public sealed partial class World
{
    // Select without spending resources or queuing work. Execute immediately,
    // before the next person inspects the same fire, store or work slot.
    private delegate (Person Person, int? Claim) Decision();

    private int HourlyThirst(char terrainHere) =>
        Frontier.ThirstCost(terrainHere) + (CurrentSeason == Season.Summer ? 1 : 0);

    private (Person Person, int? Claim) Decide(Person previous, Person? partner, Person? guardian,
        List<(int Id, int Patch)> packers, List<int> requests)
    {
        if (previous.Dead) return (previous, null);
        int thirstCost = HourlyThirst(frontier?.Terrain(previous.At) ?? '.');
        var (person, observations) = Perceive(previous, guardian, thirstCost);
        var execute = Commitment(person, partner, guardian, thirstCost, packers)
            ?? ChooseAction(person, partner, thirstCost, packers, requests);
        if (observations != null) events.AddRange(observations);
        return execute();
    }

    private (Person Person, List<Incident>? Observations) Perceive(Person previous, Person? guardian, int thirstCost)
    {
        List<Incident>? observations = null;
        var person = previous with
        {
            Lead = previous.Lead is { } lead && tick - lead.Tick < RevisitHours ? lead : null,
            SawHomeRoof = rules.HasHomesteads && previous.At.Distance(Residence(previous), Wraps) <= 1
                ? shelters![previous.PlotId].Covered : previous.SawHomeRoof,
            Hunger = Math.Min(100, previous.Hunger + (guardian == null || (tick - previous.BornAt) % 3 == 0 ? 1 : 0)),
            Thirst = Math.Min(100, previous.Thirst + thirstCost),
            Fatigue = Math.Min(100, previous.Fatigue + 1)
        };
        if (rules.HasWeather) person = FeelWeather(person, ref observations);
        var visible = VisiblePatches(person.At, stackalloc int[5]);
        if (visible.Length == 1)
        {
            var patch = patches[visible[0]];
            person = RememberSight(person, patch, out var old);
            NoteSighting(person.Id, patch, old, ref observations);
        }
        else if (visible.Length > 1) person = RememberSights(person, visible, ref observations);

        if (fires.Count > 0 && NoticeFire(person) is { } fire)
        {
            (observations ??= []).Add(fire);
            person = person with { SawFireAt = tick };
        }
        if (person.Base is { } camp && ReconsiderCamp(person, camp) is { } leave)
        {
            (observations ??= []).Add(leave);
            person = person with { Base = null };
        }
        return (person, observations);
    }

    private Person RememberSights(Person person, ReadOnlySpan<int> ids, ref List<Incident>? observations)
    {
        // Visible IDs are distinct and sorted. Locate them all in the original
        // memory so an insertion never shifts the next lookup or its evidence.
        var known = person.Memory;
        Span<(int Index, bool Replace)> edits = stackalloc (int, bool)[5];
        int length = known.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            int index = SightIndex(known, ids[i]);
            bool replace = index < known.Length && known[index].PatchId == ids[i];
            edits[i] = (index, replace);
            if (!replace) length++;
        }

        var updated = new Sighting[length];
        int read = 0, written = 0;
        for (int i = 0; i < ids.Length; i++)
        {
            var (index, replace) = edits[i];
            int keep = index - read;
            known.AsSpan(read, keep).CopyTo(updated.AsSpan(written));
            written += keep;

            var patch = patches[ids[i]];
            updated[written++] = new(patch.Id, patch.Portions, tick);
            NoteSighting(person.Id, patch, replace ? known[index] : null, ref observations);
            read = replace ? index + 1 : index;
        }
        known.AsSpan(read).CopyTo(updated.AsSpan(written));
        return person with { Memory = updated };
    }

    private void NoteSighting(int personId, Patch patch, Sighting? old, ref List<Incident>? observations)
    {
        bool revisited = old is { Portions: 0 } && tick - old.Tick >= RevisitHours;
        if (old?.Portions == patch.Portions && !revisited) return;
        string detail = patch.Portions == 0 && old is not null
            ? old.Portions == 0
                ? $"{patch.Name} is still empty. Last checked at hour {old.Tick}."
                : $"{patch.Name} is empty. Last sighting: {Portions(old.Portions)} at hour {old.Tick}."
            : Evidence(patch, new(patch.Id, patch.Portions, tick));
        (observations ??= []).Add(new(tick, personId, patch.Portions == 0 ? Act.Empty : Act.Saw, detail, patch.Id));
    }

    private Decision? Commitment(Person person, Person? partner, Person? guardian, int thirstCost,
        List<(int Id, int Patch)> packers)
    {
        if (person.Goal.Code == Act.SharedChart && person.Goal.Since == tick)
            return () => (person with { At = invitations.GetValueOrDefault(person.Id, person.At) }, null);
        if (person.Goal.Code == Act.WaitedForTrade && person.Goal.Since == tick)
            return () => (RestOnRoad(person), null);
        if (person.Goal.Code is Act.TaughtCustom or Act.LearnedCustom or Act.TaughtSkill or Act.LearnedSkill or
            Act.LearnedRoad or Act.TaughtRoad or Act.MissedTrade or Act.PreservedStock or Act.LearnedDrying or
            Act.SplitRackPole or Act.BuiltRack or Act.LearnedRack or Act.StudiedRack or
            Act.OpenedWorkshop or Act.DugClay or Act.ShapedPot or Act.FiredPot or Act.SealedPot or
            Act.SmeltedCopper or Act.FailedSmelt or Act.TaughtSmelting or Act.LearnedSmelting or
            Act.MadeBlade or Act.RepairedBlade or >= Act.MouldedBricks and <= Act.RefittedGlass &&
            person.Goal.Since == tick)
            return () => (person, null);
        if (guardian != null) return () => (Accompany(person, guardian, partner), null);
        if (person.Wage != null) return () => (person, null);
        if (person.Goal.Code == Act.Reclaimed && person.Goal.Since == tick)
            return () => (person with { At = Residence(person) }, null);
        if (person.Goal.Code is Act.TakeIn or Act.FedNeighbor or Act.Voted or Act.GavePole or Act.GotPole or Act.Bought or Act.Sold or Act.NoDeal &&
            person.Goal.Since == tick)
            return () => (person, null);
        if (person.Goal.Code is Act.ToldRoute or Act.HeardRoute && person.Goal.Since == tick)
            return () => (person with { Fatigue = person.Fatigue + 1 }, null);
        if ((person.Goal.Code is Act.SavedShare or Act.StoredShare or Act.CampShare || HasAnimalShare(person)) &&
            ChildOf(person.Id, tick) is { } child)
            return () => (SetGoal(person, Act.Feed, Feeding(child), person.Goal.PatchId), null);
        if (person.Goal.Code is Act.Offer or Act.WaitForShare && person.Goal.MealPartnerId is int id &&
            !people[id].Dead)
            return () => (HandOver(person, people[id]), null);

        if (person.Crossing != null) return () => TravelBySea(person);
        if (person.Trek is { Caravan: { } caravan } journey) return () => TravelOverland(person, journey, caravan, packers);
        if (person.Trek is { } trek) return () => TravelTogether(person, trek);
        if (person.Voyage != null) return () => Sail(person, packers);
        if (person.Trip is { EndedAt: null } trip) return () => TravelRiver(person, trip, thirstCost);
        if (person.Trip?.EndedAt == tick - 1 && person.Goal.Code == Act.Ate)
            return () => (MakeCamp(person, river: true), null);
        if (person.Expedition is { } expedition) return () => ContinueExpedition(person, expedition, thirstCost);
        return null;
    }

    private Decision ChooseAction(Person person, Person? partner, int thirstCost,
        List<(int Id, int Patch)> packers, List<int> requests)
    {
        if (person.Thirst >= Thirsty && person.Hunger < 100)
        {
            if (rules.HasFoodAndWater && person.Hunger >= Hungry && FruitInReach(person) is { } fruit)
                return ChooseFoodOrWater(person, fruit, thirstCost);
            return () => (SeekWater(person, thirstCost), null);
        }
        if (person.Hunger >= Hungry || ChildOf(person.Id, tick) is { Hunger: >= Hungry })
        {
            var meal = ChooseMeal(person, requests);
            if (person.Hunger != Hungry || person.Drying is not { Practice: > 0 } || person.Base?.Site != person.At ||
                RequiredCamp(person.At).Reserve is { Length: >= 2 }) return meal;
            return () =>
            {
                string where = rules.HasPottery ? "on the shelf" : "under this roof";
                Record(person, Act.NoDryingWork,
                    $"There aren't two portions {where}. I'll have to find a meal without drying fruit.", null, person.At);
                return meal();
            };
        }
        if (partner != null) return () => (TakeLesson(person, partner), null);
        if (person.Provision is { StoredAt: null } load) return () => (BringFood(person, load), null);
        if (person.Ember is { } ember) return () => (BringEmber(person, ember), null);
        if (person.Rock is { } rock) return () => (BringRock(person, rock), null);
        if (rules.HasWeather && ShelterFromWeather(person) is { } shelter) return shelter;
        if (rules.HasHouseholds && JoinFamilyCamp(person) is { } join) return join;
        if (rules.HasReclamation && ReclaimSite(person) is { } reclaim) return reclaim;
        if (rules.HasHomesteads && SettleAfterMeal(person) is { } settle) return settle;
        if (rules.HasFamilyDays && PlanFamilyDay(person, thirstCost) is { } family) return family;
        if (rules.HasBranches && CheckSupplies(person) is { } visit) return visit;
        if (fires.Count > 0 && ChooseFireWork(person) is { } tending) return tending;
        if (rules.HasCopper && Prospect(person) is { } prospect) return prospect;
        if (rules.HasTallies && TallyDecision(person) is { } tally) return tally;
        if (rules.HasBoats && BoatDecision(person) is { } boat) return boat;
        if (rules.HasAspirations && PursueAim(person) is { } aim) return aim;
        if (rules.HasFarming && FarmDecision(person, packers) is { } field) return field;
        if (rules.HasHusbandry && AnimalDecision(person) is { } animal) return animal;
        if (rules.HasJourneys && PlanDeparture(person) is { } departure) return departure;
        if (rules.HasFoodStorage && CanPack(person) ||
            rules.HasCampStores && CanStockCamp(person, packers))
            return () =>
            {
                int patch = person.Base?.PatchId ?? person.Goal.PatchId!.Value;
                packers.Add((person.Id, patch));
                return (rules.HasLivestock && person.Base != null ? LeadPackGoat(person, patch) : person, null);
            };
        if (rules.HasTimberRules && TimberDecision(person, packers) is { } timber) return timber;
        return () => (SeekCover(person), null);
    }

    private Decision ChooseMeal(Person person, List<int> requests)
    {
        if (person.Farming?.PickFirst == true && HarvestDecision(person) is { } fresh) return fresh;
        Encounter? refusal = null;
        if (rules.HasReserves && CanRequest(person, out refusal))
            return () =>
            {
                requests.Add(person.Id);
                return (person, null);
            };

        var meal = ChooseFoodSource(person);
        if (refusal == null) return meal;
        return () =>
        {
            Record(person, Act.PassedReserve, $"{Account(refusal)} I'll look elsewhere.", null, person.At);
            return meal();
        };
    }

    private Decision ChooseFoodSource(Person person)
    {
        if (rules.HasCampStores && CampMealDecision(person) is { } meal) return meal;
        if (rules.HasFarming && HarvestDecision(person) is { } harvest) return harvest;
        if (rules.HasHusbandry && HuntDecision(person) is { } hunt) return hunt;
        if (person.Provision is { StoredAt: not null } food && (person.At == Residence(person) || person.Hunger < 100))
            return () => (RetrieveFood(person, food), null);
        // A starving forager can eat within reach, but cannot start another trip.
        if (person.Hunger == 100 && !person.Memory.Any(m => m.Tick == tick && m.Portions > 0))
            return () => (SetGoal(person, Act.OutOfLeads, "Too hungry to walk. No food is within arm's reach."), null);
        return () => SeekFood(person);
    }
}
