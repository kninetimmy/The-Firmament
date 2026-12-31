namespace Firmament.Core;

public sealed partial class World
{
    private Sighting?[] recentSightings = [];

    // Selection never spends resources or queues work. Unless explicitly independent,
    // execution waits for all earlier residents, including in other settlements.
    private delegate (Person Person, int? Claim) Decision();

    private readonly record struct Choice(Decision Execute, bool Independent = false);

    private int SummerThirst => CurrentSeason == Season.Summer ? 1 : 0;

    private int HourlyThirst(char terrainHere) => Frontier.ThirstCost(terrainHere) + SummerThirst;

    private (Person Person, int? Claim)? Decide(Person previous, Person? partner, Person? guardian,
        List<(int Id, int Patch)> packers, List<int> requests, int summerThirst, bool independentOnly)
    {
        if (previous.Dead) return (previous, null);
        // A march can claim a site. A returning builder can claim the same ground.
        if (independentOnly && (previous.Trek?.March != null || previous.Rebuild != null)) return null;

        int thirstCost = Frontier.ThirstCost(frontier?.Terrain(previous.At) ?? '.') + summerThirst;
        var (person, observations) = Perceive(previous, guardian, thirstCost);
        void PublishObservations()
        {
            if (observations != null) events.AddRange(observations);
        }

        Goal? endedSearch = null;
        if (rules.HasReclamationExpeditions && person.Rebuild is { } trip &&
            (partner != null || person.Goal.Since == tick || !CanKeepRebuilding(person, trip)))
        {
            // A new commitment can end the trip, but the builder keeps any pole already cut.
            string why = $"I can't spare another hour for the ruin at {BoatPoint(trip.Site)}.";
            (observations ??= []).Add(new Incident(tick, person.Id, Act.AbandonedRebuild, why) { CampSite = trip.Site });
            if (person.Goal.Since != tick && person.Goal.Code is Act.SeekWood or Act.Discover)
                endedSearch = new(Act.AbandonedRebuild, why, tick);
            person = person with { Rebuild = null };
        }

        if (person.Trek is { March: { } march } forming)
        {
            PublishObservations();
            return (TravelToSettle(person, forming, march), null);
        }

        // These hours are already decided. Keep them out of the closures for
        // travel and work, but record what the child saw before following.
        var arranged = ArrangedHour(person, guardian);
        if (arranged != null || guardian != null)
        {
            PublishObservations();
            return (arranged ?? Accompany(person, guardian!, partner), null);
        }

        if ((person.Goal.Code is Act.SavedShare or Act.StoredShare or Act.CampShare || HasAnimalShare(person)) &&
            ChildOf(person.Id, tick) is { } child)
        {
            PublishObservations();
            return (SetGoal(person, Act.Feed, Feeding(child), person.Goal.PatchId), null);
        }
        if (person.Goal.Code is Act.Offer or Act.WaitForShare && person.Goal.MealPartnerId is int id &&
            !people[id].Dead)
        {
            PublishObservations();
            return (HandOver(person, people[id]), null);
        }

        // A caravan can reach shared work partway through its turn. Crossings
        // and deliveries still take precedence; PackForHome excludes caravans.
        if (person.Trek is { Caravan: { } caravan } journey && person.Crossing == null &&
            !(rules.HasHomeProvisions && journey.BringingFood))
        {
            PublishObservations();
            return TravelOverland(person, journey, caravan, packers, independentOnly);
        }

        // Only packing after a meal can start a trip in TravelDecision.
        bool travelling = person.Crossing != null || person.Trek != null || person.Voyage != null ||
            person.Trip != null || person.Expedition != null ||
            rules.HasHomeProvisions && person.Goal.Code is Act.Ate or Act.TrailMeal;
        var travel = travelling ? TravelDecision(person, partner, thirstCost, packers) : null;
        var choice = travel ?? ChooseAction(person, partner, thirstCost, packers, requests, endedSearch);
        if (independentOnly && !choice.Independent) return null;
        PublishObservations();
        return choice.Execute();
    }

    private (Person Person, List<Incident>? Observations) Perceive(Person previous, Person? guardian, int thirstCost)
    {
        List<Incident>? observations = null;
        // Weather notices precede fruit sightings. Apply both fatigue costs
        // before the resident acts and copy the new sightings with their needs.
        var weathered = rules.HasWeather ? FeelWeather(previous, ref observations) : previous;
        var person = weathered with
        {
            Lead = previous.Lead is { } lead && tick - lead.Tick < RevisitHours ? lead : null,
            SawHomeRoof = rules.HasHomesteads && previous.At.Distance(Residence(previous), Wraps) <= 1
                ? shelters![previous.PlotId].Covered : previous.SawHomeRoof,
            Hunger = Math.Min(100, previous.Hunger + (guardian == null || (tick - previous.BornAt) % 3 == 0 ? 1 : 0)),
            Thirst = Math.Min(100, previous.Thirst + thirstCost),
            Fatigue = Math.Min(100, weathered.Fatigue + FatigueCost(previous)),
            Memory = ObserveFruit(previous, ref observations)
        };

        if (fires.Count > 0 && NoticeFire(person) is { } fire)
        {
            (observations ??= []).Add(fire);
            person = person with { SawFireAt = tick };
        }
        if (rules.HasWellLifecycle && !person.KnownWells.IsDefault)
            person = ForgetDryWells(person, person.At, observations ??= []);
        if (person.Base is { } camp) person = ReconsiderCamp(person, camp, ref observations);
        return (person, observations);
    }

    private Sighting CurrentSighting(Patch patch)
    {
        // New orchards can appear during decisions. A shared slot is only a hint:
        // parallel readers may miss it, and a harvest can change the count in this hour.
        if (patch.Id >= recentSightings.Length) return new(patch.Id, patch.Portions, tick);
        ref var slot = ref recentSightings[patch.Id];
        var sight = Volatile.Read(ref slot);
        if (sight != null && sight.Tick == tick && sight.Portions == patch.Portions) return sight;
        sight = new(patch.Id, patch.Portions, tick);
        Volatile.Write(ref slot, sight);
        return sight;
    }

    private Sighting[] ObserveFruit(Person person, ref List<Incident>? observations)
    {
        var ids = VisiblePatches(person.At, stackalloc int[5]);
        if (ids.Length == 0) return person.Memory;
        if (ids.Length == 1)
        {
            var patch = patches[ids[0]];
            var sight = CurrentSighting(patch);
            var memory = RememberSight(person, sight, out var old);
            NoteSighting(person.Id, patch, sight, old, ref observations);
            return memory;
        }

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
            var sight = CurrentSighting(patch);
            updated[written++] = sight;
            NoteSighting(person.Id, patch, sight, replace ? known[index] : null, ref observations);
            read = replace ? index + 1 : index;
        }
        known.AsSpan(read).CopyTo(updated.AsSpan(written));
        return updated;
    }

    private void NoteSighting(int personId, Patch patch, Sighting sight, Sighting? old, ref List<Incident>? observations)
    {
        bool revisited = old is { Portions: 0 } && tick - old.Tick >= RevisitHours;
        if (old?.Portions == patch.Portions && !revisited) return;
        string detail = patch.Portions == 0 && old is not null
            ? old.Portions == 0
                ? $"{patch.Name} is still empty. Last checked at hour {old.Tick}."
                : $"{patch.Name} is empty. Last sighting: {Portions(old.Portions)} at hour {old.Tick}."
            : Evidence(patch, sight);
        (observations ??= []).Add(new(tick, personId, patch.Portions == 0 ? Act.Empty : Act.Saw, detail, patch.Id));
    }

    private Person? ArrangedHour(Person person, Person? guardian)
    {
        if (person.Goal.Since == tick)
        {
            if (rules.HasModularHomes && person.Goal.Code == Act.PlannedHome && person.Claim?.Since == tick)
                return person with { At = Residence(person) };
            if (rules.HasGranaries && person.Goal.Code >= Act.BuiltGranary) return person;
            if (person.Goal.Code == Act.SharedChart)
                return person with { At = invitations.GetValueOrDefault(person.Id, person.At) };
            if (person.Goal.Code == Act.WaitedForTrade) return RestOnRoad(person);
            if (person.Goal.Code is Act.TaughtCustom or Act.LearnedCustom or Act.TaughtSkill or Act.LearnedSkill or
                Act.LearnedRoad or Act.TaughtRoad or Act.MissedTrade or Act.PreservedStock or Act.LearnedDrying or
                Act.SplitRackPole or Act.BuiltRack or Act.LearnedRack or Act.StudiedRack or
                Act.OpenedWorkshop or Act.DugClay or Act.ShapedPot or Act.FiredPot or Act.SealedPot or
                Act.SmeltedCopper or Act.FailedSmelt or Act.TaughtSmelting or Act.LearnedSmelting or
                Act.MadeBlade or Act.RepairedBlade or >= Act.MouldedBricks and <= Act.RefittedGlass)
                return person;
        }
        if (guardian != null) return null;
        if (person.Wage != null) return person;
        if (person.Goal.Since != tick) return null;
        if (person.Goal.Code == Act.Reclaimed) return person with { At = Residence(person) };
        if (person.Goal.Code is Act.TakeIn or Act.FedNeighbor or Act.Voted or Act.GavePole or Act.GotPole or Act.Bought or Act.Sold or Act.NoDeal)
            return person;
        if (person.Goal.Code is Act.ToldRoute or Act.HeardRoute)
            return person with { Fatigue = person.Fatigue + 1 };
        return null;
    }

    private Choice? TravelDecision(Person person, Person? partner, int thirstCost, List<(int Id, int Patch)> packers)
    {
        if (person.Crossing != null) return new(() => TravelBySea(person));
        if (rules.HasHomeProvisions)
        {
            if (person.Trek is { BringingFood: true } tripHome)
                return new(() => (CarryMeal(person, tripHome), null), true);
            if (partner == null && PackForHome(person, packers) is { } gather) return new(gather);
        }
        if (person.Trek is { } trek)
            return new(() => TravelTogether(person, trek), trek.Exploration != null && person.Hunger < 100);
        if (person.Voyage != null) return new(() => Sail(person, packers));
        if (person.Trip is { EndedAt: null } trip) return new(() => TravelRiver(person, trip, thirstCost), true);
        if (person.Trip?.EndedAt == tick - 1 && person.Goal.Code == Act.Ate)
            return new(() => (MakeCamp(person, river: true), null), true);
        if (person.Expedition is { } expedition)
        {
            bool canCut = CanCut(person, person.At);
            return new(() => ContinueExpedition(person, expedition, thirstCost, canCut), !canCut);
        }
        return null;
    }

    private Choice ChooseAction(Person person, Person? partner, int thirstCost,
        List<(int Id, int Patch)> packers, List<int> requests, Goal? endedSearch)
    {
        // Don't let a stale search turn a meal into a trail meal or start another timber walk.
        if (endedSearch != null) person = person with { Goal = endedSearch };
        if (person.Thirst >= Thirsty && person.Hunger < 100)
        {
            if (rules.HasWellLifecycle)
            {
                var water = WaterRoute(person);
                if (CanTryEmergencyWell(person, water, thirstCost)) return new(() => (DigWell(person), null));
                if (water == null)
                {
                    if (person.Hunger >= Hungry && FruitInReach(person) is { } meal)
                        return new(() => (person, meal.PatchId), true);
                    return new(() => (SeekWater(person, thirstCost), null), true);
                }
            }
            if (rules.HasFoodAndWater && person.Hunger >= Hungry && FruitInReach(person) is { } fruit)
                return new(ChooseFoodOrWater(person, fruit, thirstCost), true);
            return new(() => (SeekWater(person, thirstCost), null), true);
        }
        if (person.Hunger >= Hungry || ChildOf(person.Id, tick) is { Hunger: >= Hungry })
        {
            var meal = ChooseMeal(person, requests);
            if (person.Hunger != Hungry || person.Drying is not { Practice: > 0 } || person.Base?.Site != person.At ||
                RequiredCamp(person.At).Reserve is { Length: >= 2 }) return meal;
            return new(() =>
            {
                string where = rules.HasPottery ? "on the shelf" : "under this roof";
                Record(person, Act.NoDryingWork,
                    $"There aren't two portions {where}. I'll have to find a meal without drying fruit.", null, person.At);
                return meal.Execute();
            }, meal.Independent);
        }
        if (partner != null) return new(() => (TakeLesson(person, partner), null), true);
        if (person.Provision is { StoredAt: null } load) return new(() => (BringFood(person, load), null), true);
        if (person.Ember is { } ember) return new(() => (BringEmber(person, ember), null));
        if (person.Rock is { } rock) return new(() => (BringRock(person, rock), null));
        if (rules.HasWeather && ShelterFromWeather(person) is { } shelter) return new(shelter, true);
        if (endedSearch != null) return new(() => (person, null));
        if (rules.HasReclamationExpeditions && person.Rebuild is { } trip)
            return new(() => (ContinueRebuild(person, trip), null));
        if (rules.HasLastServing && CanEatWrapEarly(person) &&
            !requests.Any(id => people[id].At == person.At))
            return new(() =>
            {
                requests.Add(person.Id);
                return (person, null);
            });
        if (rules.HasWellLifecycle && WellWork(person) is { } wellWork) return new(wellWork);
        if (rules.HasTownWork && SeekTownWork(person, thirstCost) is { } work) return new(work, true);
        if (rules.HasTowns && JoinTown(person) is { } town) return new(town, true);
        if (rules.HasHouseholds && JoinFamilyCamp(person) is { } join) return new(join, true);
        if (rules.HasReclamation && ReclaimSite(person) is { } reclaim) return new(reclaim);
        if (rules.HasHomesteads && SettleAfterMeal(person) is { } settle) return new(settle, true);
        if (rules.HasFamilyDays && PlanFamilyDay(person, thirstCost) is { } family) return new(family, true);
        if (rules.HasBranches && CheckSupplies(person) is { } visit) return new(visit, true);
        if (fires.Count > 0 && ChooseFireWork(person) is { } tending) return new(tending);
        if (rules.HasCopper && Prospect(person) is { } prospect) return new(prospect);
        if (rules.HasTallies && TallyDecision(person) is { } tally) return new(tally);
        if (rules.HasBoats && BoatDecision(person) is { } boat) return new(boat);
        if (rules.HasAspirations && PursueAim(person) is { } aim) return new(aim);
        if (rules.HasFarming && FarmDecision(person, packers) is { } field) return new(field);
        if (rules.HasHusbandry && AnimalDecision(person) is { } animal) return new(animal);
        if (rules.HasJourneys && PlanDeparture(person) is { } departure) return new(departure, true);
        int? source = rules.HasFoodStorage && CanPack(person) ? person.Goal.PatchId :
            rules.HasCampStores ? CampSurplus(person, packers) : null;
        if (source is int patch)
            return new(() =>
            {
                packers.Add((person.Id, patch));
                return (rules.HasLivestock && person.Base != null ? LeadPackGoat(person, patch) : person, null);
            });
        if (rules.HasTimberRules && TimberDecision(person, packers) is { } timber) return timber;
        // Walking and resting are private. A builder at the bed can reserve
        // materials or change the frame before the next person looks.
        bool independent = person.Base is { } home
            ? person.At != home.Site || !rules.HasSharedCamps || RequiredCamp(home.Site).Shelter?.CanWork != true
            : person.At != Residence(person) || !MayWorkOnShelter(person);
        return new(() => (SeekCover(person), null), independent);
    }

    private Choice ChooseMeal(Person person, List<int> requests)
    {
        if (person.Farming?.PickFirst == true && HarvestDecision(person) is { } fresh) return new(fresh);
        Encounter? refusal = null;
        if (rules.HasReserves && CanRequest(person, out refusal))
            return new(() =>
            {
                requests.Add(person.Id);
                return (person, null);
            });

        var meal = ChooseFoodSource(person);
        if (refusal == null) return meal;
        return new(() =>
        {
            Record(person, Act.PassedReserve, $"{Account(refusal)} I'll look elsewhere.", null, person.At);
            return meal.Execute();
        }, meal.Independent);
    }

    private Choice ChooseFoodSource(Person person)
    {
        if (rules.HasCampStores && CampMealDecision(person) is { } meal) return new(meal);
        if (rules.HasGranaries && GranaryMealDecision(person) is { } granary) return new(granary);
        if (rules.HasFarming && HarvestDecision(person) is { } harvest) return new(harvest);
        if (rules.HasHusbandry && HuntDecision(person) is { } hunt) return new(hunt);
        if (person.Provision is { StoredAt: not null } food && (person.At == Residence(person) || person.Hunger < 100))
            return new(() => (RetrieveFood(person, food), null), true);
        if (rules.HasFoodTallies && SeekGranary(person) is { } walk) return new(walk, true);
        // A starving forager can eat within reach, but cannot start another trip.
        if (person.Hunger == 100 && !person.Memory.Any(m => m.Tick == tick && m.Portions > 0))
            return new(() => (SetGoal(person, Act.OutOfLeads, "Too hungry to walk. No food is within arm's reach."), null), true);
        return new(() => SeekFood(person), true);
    }
}
