namespace Firmament.Core;

public record CampPole(int SupplierId, Cell Tree, int StoredAt);

public sealed partial class World
{
    internal const int WoodpileCapacity = 2;

    private static void ValidateTownCenters(Snapshot state, bool allowLegacyHistory)
    {
        ValidateFarmland(state);
        ValidateMills(state);
        ValidateHerdMeat(state);
        ValidateTownHalls(state);
        ValidateMainRoads(state);
        ValidateFootpaths(state);
        ValidateKilns(state);
        ValidateHomes(state);
        ValidateReclamationExpeditions(state, allowLegacyHistory);
        ValidateSowing(state);
        ValidatePractices(state);
        ValidateCartCraft(state);
        ValidateSteam(state);
        ValidatePortCraft(state);
        ValidateCaravanReturns(state);
        ValidateTerritories(state, allowLegacyHistory);
    }

    private static bool IsTerritoryEvent(Act code) => code is >= Act.NamedTerritory and <= Act.LapsedTerritory;

    public static bool IsSettlementEvent(Incident e) =>
        e.Code is >= Act.LitHearth and <= Act.WallsDecayed ||
        e.Code is >= Act.MadePlough and <= Act.UsedStreet ||
        e.Code is >= Act.MarkedFoodTally and <= Act.PassedTown ||
        e.Code == Act.DeferredFamily && e.CampSite != null ||
        e.Code is Act.SoughtWork or Act.MovedForWork or Act.WorkedNextDoor ||
        e.Code is Act.RequestedUpkeep or Act.TendedLanding ||
        e.Code is >= Act.PavedLane and <= Act.StayedForStores ||
        e.Code is >= Act.BuiltGranary and <= Act.RepairedCart or >= Act.OpenedCommons and <= Act.AwaitedRepair ||
        e.Code is Act.PreservedStock or Act.LearnedDrying or Act.NoDryingWork || IsRackEvent(e.Code) || IsPotEvent(e.Code) ||
        IsCopperEvent(e.Code) || IsTextileEvent(e.Code) || IsConstructionEvent(e.Code) || IsIrrigationEvent(e.Code) ||
        IsSeedEvent(e.Code) || IsLivestockEvent(e.Code) || IsReclamationEvent(e.Code) || IsSoilEvent(e.Code) ||
        IsSowingEvent(e.Code) || IsPracticeEvent(e.Code) || IsTerritoryEvent(e.Code) ||
        e.Crop != null || e.Code is Act.Sowed or Act.TendedCrop or Act.Harvested or Act.LearnedFarming or Act.CropFailed or
            Act.CaughtGoat or Act.KidBorn or Act.LostHerd or Act.HerdMeal or Act.TamedHorse or Act.LearnedRiding ||
        e.Code is Act.StockRun or Act.StoredPole or Act.Renewed or Act.LostPole or Act.GavePole or Act.GotPole || e.Exchange != null ||
        e.Tree != null && e.CampSite != null && IsWork(e.Code);

    private bool RoofDue(ShelterPlot bed) => !bed.Covered || tick - bed.Parts[^1].Tick >= bed.RoofHours - 24;

    // Only the builder standing at the bed can inspect the stock. Reserve the
    // same work slot as a delivery, a fire or construction on the common frame.
    private Decision? SettlementWork(Person p, ShelterPlot bed, int index, List<(int Id, int Patch)> packers)
    {
        if (index < 0)
        {
            if (rules.HasReclamation && WeatheredBeam(p, bed) is { } beam)
                return () => (Dismantle(p, bed, beam), null);
            if (rules.HasDurableHomes && bed.Covered) return ImproveShelter(p, bed, index);
            if (bed.Covered || bed.Gathered || bed.Branches != 0 || p.Sites == null) return null;
            foreach (var sight in p.Sites)
            {
                if (sight.Site.Distance(p.At, Wraps) != 1) continue;
                int nearby = CampIndex(sight.Site);
                if (HasSpare(nearby))
                    return () => (BuildNextDoor(p, bed, sight.Site, RemoveSpare(nearby)), null);
            }
            return null;
        }

        var camp = camps[index];
        if (camp.IsRuin(tick) || campWork.ContainsKey(index)) return null;
        if (camp.Woodpile != null && !bed.Gathered && bed.Parts.Any(part => part.Kind == PartKind.Beam) && RoofDue(bed))
            return () => (RenewRoof(p, bed, index), null);

        if (rules.HasTextiles && CloakDecision(p, index, camp) is { } cloak) return cloak;
        if (rules.HasDurableHomes && ImproveShelter(p, bed, index) is { } improve) return improve;

        // A beach has no standing timber. Use the same stranded wood a boat
        // builder could have claimed, with the same recovery time.
        if (rules.HasCaravans && frontier!.Terrain(p.At) == 'b' &&
            frontier.Neighbors(p.At).Any(c => frontier.Terrain(c) is 'o' or 'O'))
        {
            if (bed.Gathered || bed.Branches > 0) return null;
            bool caulking = bed.Covered && camp.Woodpile != null;
            bool saveRig = false;
            if (caulking)
            {
                if (!rules.HasShoreCaulking || camp.Woodpile!.Length != 1 || HullToCaulk(camp, p) == null ||
                    p.Illness != null || p.Provision != null || MealDue(p)) return null;
                saveRig = PeopleAt(p.At).Any(q => !q.Dead && q.Base?.Site == p.At && q.Seamanship >= 3);
            }
            foreach (var site in frontier.Neighbors(p.At).Append(p.At))
            {
                if (frontier.Terrain(site) != 'b' || !BoatStockReady(BoatMaterials, site, ShoreRecoveryHours)) continue;
                // Only a neighboring beach can supply the rig. Leave one such site for the crew.
                if (saveRig && site != p.At && CaskTimber(p.At, except: site) == null) continue;
                string purpose = caulking ? "caulking the hull" : "the roof";
                return () =>
                {
                    BoatMaterials[site] = tick;
                    var supplied = BoatGoal(p with { Fatigue = p.Fatigue + 2 }, Act.TriedSkill,
                        $"Collected driftwood from {BoatPoint(site)} for {purpose} at {BoatPoint(p.At)}.", site);
                    if (bed.Covered) return (StorePole(supplied, index, site), null);
                    campWork.Add(index, Stock(bed));
                    return (supplied, null);
                };
            }
            return null;
        }

        // Take a supply trip after sleeping, while there is still a roof to
        // come back to. The trip can fail like any other search for a stem.
        if (!bed.Covered || (camp.Woodpile?.Length ?? 0) >= WoodpileCapacity ||
            p.Goal.Code != Act.Rested || p.Hunger >= Hungry / 2 || !Adult(p, tick) ||
            p.Provision != null || ChildOf(p.Id, tick) != null) return null;
        return () =>
        {
            campWork.Add(index, bed);
            return (StartExpedition(p, packers, camp), null);
        };
    }

    private Person StorePole(Person p, int index, Cell tree)
    {
        var camp = camps[index];
        var pole = new CampPole(p.Id, tree, tick);
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with { Woodpile = [.. camp.Woodpile ?? [], pole] };
        string detail = $"Left a pole from ({tree.X}, {tree.Y}) at ({p.At.X}, {p.At.Y}). " +
            "Keep one for the shared roof. A neighbor can use the spare.";
        return PoleWork(p with { TimberFrom = null }, Act.StoredPole, detail, camp.Site, pole);
    }

    private string Origin(CampPole pole) =>
        $"{people[pole.SupplierId].Name} brought it from ({pole.Tree.X}, {pole.Tree.Y}) at hour {pole.StoredAt}.";

    private Person RenewRoof(Person p, ShelterPlot bed, int index)
    {
        var camp = camps[index];
        var pile = camp.Woodpile!;
        var pole = pile[0];
        var frame = bed.Covered ? bed with { Parts = bed.Parts[..^1] } : bed;
        var work = frame.Work(p.Id, tick, shared: true, pole: pole)
            ?? throw new InvalidOperationException("Missing shared frame for a replacement roof.");
        campWork.Add(index, work.After);
        camps[index] = camp with { Woodpile = pile.Length == 1 ? null : pile[1..] };
        string when = bed.Covered ? "before the old covering wore out" : "after the old covering failed";
        return PoleWork(p, Act.Renewed,
            $"Used a pole at ({p.At.X}, {p.At.Y}) {when}. Kept the beam. {Origin(pole)}", camp.Site, pole);
    }

    private bool HasSpare(int index)
    {
        var camp = camps[index];
        return !camp.IsRuin(tick) && camp.Woodpile is { Length: > 1 } &&
            camp.Shelter!.Covered && !campWork.ContainsKey(index);
    }

    private CampPole? TakeSpare(int index) => HasSpare(index) ? RemoveSpare(index) : null;

    private CampPole RemoveSpare(int index)
    {
        var camp = camps[index];
        var pile = camp.Woodpile!;
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with { Woodpile = pile[..^1] };
        return pile[^1];
    }

    private Person BuildNextDoor(Person p, ShelterPlot bed, Cell site, CampPole pole)
    {
        var work = bed.Work(p.Id, tick, pole: pole)
            ?? throw new InvalidOperationException("Cannot use the spare pole at this home.");
        shelters![p.PlotId] = work.After;
        var part = work.After.Parts[^1].Kind.ToString().ToLowerInvariant();
        string detail = $"Used a shared pole from ({site.X}, {site.Y}) for a {part} at " +
            $"({bed.Site.X}, {bed.Site.Y}). {Origin(pole)}";
        return PoleWork(p, work.Action, detail, site, pole);
    }

    private Person PoleWork(Person p, Act action, string detail, Cell site, CampPole pole)
    {
        events.Add(new Incident(tick, p.Id, action, detail, null) { CampSite = site, Tree = pole.Tree });
        return p with { Goal = new(action, detail, tick), Fatigue = Math.Min(100, p.Fatigue + 1) };
    }

    private void LoseWoodpile(Camp camp)
    {
        foreach (var pole in camp.Woodpile!)
        {
            string detail = $"The bed at ({camp.Site.X}, {camp.Site.Y}) fell to ruin. Lost one pole. {Origin(pole)}";
            events.Add(new Incident(tick, pole.SupplierId, Act.LostPole, detail, null)
            {
                CampSite = camp.Site,
                Tree = pole.Tree
            });
        }
    }
}
