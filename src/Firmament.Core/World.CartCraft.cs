namespace Firmament.Core;

public sealed partial class World
{
    private bool TryTendAxle(int index, Camp camp, Person worker)
    {
        if (camp.Freight is not { BuiltAt: not null, Loads: CartLife - 1, TendedAt: null } yard ||
            camp.Herd is not { } herd || tick - herd.FedAt >= HerdFeedHours ||
            tick - herd.MilkedAt < (herd.Count >= 3 ? MilkHours / 2 : MilkHours) ||
            camp.Reserve is not { Length: >= 2 } || RoofDue(camp.Shelter!)) return false;
        bool known = KnowsPractice(worker, Act.TendedAxle);
        if (!known && (worker.Goal.Code != Act.HauledFreight || worker.Goal.Since != tick - 1) ||
            PeopleAt(camp.Site).Any(p => !p.Dead && p.Base?.Site == camp.Site && MealDue(p))) return false;

        camps[index] = camp with
        {
            Herd = herd with { MilkedAt = tick },
            Freight = yard with { Loads = 0, TendedAt = tick }
        };
        string cue = known ? "" : $"I hauled the last load at hour {worker.Goal.Since}. ";
        FinishPractice(index, worker, Act.TendedAxle,
            $"{cue}After {yard.Loads} loads I turned the axle fitted at hour {yard.RepairedAt ?? yard.BuiltAt} " +
            $"and greased the unworn face with fat from one portion of goat milk. It can take {CartLife} more loads.");
        return true;
    }

    private bool TryBraceBridge(int index, Camp camp, Person worker)
    {
        if (camp.Roadworks is not { Bridge: { BracedAt: null } span } road || span.BuiltAt >= tick ||
            RoofDue(camp.Shelter!)) return false;
        bool known = KnowsPractice(worker, Act.BracedBridge);
        if (!known && (worker.KnownBridges.IsDefaultOrEmpty ||
            !worker.KnownBridges.Contains(new(camp.Site, span.Deck, span.Landing)))) return false;
        if (TakeSpare(index) is not { } pole) return false;

        camps[index] = camps[index] with { Roadworks = road with { Bridge = span with { BracedAt = tick } } };
        string cue = known ? "" : "I've been on this deck. ";
        FinishPractice(index, worker, Act.BracedBridge,
            $"{cue}I split a spare pole to brace the bridge built at hour {span.BuiltAt} over {BoatPoint(span.Deck)}. " +
            $"A laden traveler can cross with one less fatigue. {Origin(pole)}");
        return true;
    }

    private bool TryLayWagonway(int index, Camp camp, Person worker)
    {
        if (camp.Roadworks is not { WagonwayAt: null } road ||
            camp.Freight is not { BuiltAt: not null, Loads: < CartLife } ||
            camp.Street is not { PavedAt: int paved, RunoffAt: null } lane || paved >= tick ||
            lane.LastTripAt <= paved && !KnowsPractice(worker, Act.LaidWagonway) ||
            RoofDue(camp.Shelter!) || BlockingWall(camp.Site, lane) != null) return false;
        string cue = "";
        if (rules.HasFreightDemand)
        {
            if (CartTree(worker.At) is not { Portions: >= FullCartStock } tree || tree.Site != lane.Approach)
                return false;
            cue = $"I see {Portions(tree.Portions)} at {tree.Name}. We can leave one on the tree. ";
        }
        if (TakeSpare(index) is not { } pole) return false;

        camps[index] = camps[index] with { Roadworks = road with { WagonwayAt = tick } };
        FinishPractice(index, worker, Act.LaidWagonway,
            $"After {lane.Trips} deliveries, the last at hour {lane.LastTripAt}, I split a spare pole into wooden rails " +
            $"along the lane paved at hour {paved} from {BoatPoint(lane.Approach)}. " +
            $"{cue}One person can pull three portions to the shelf without a horse. {Origin(pole)}");
        return true;
    }

    internal static void ValidateCartCraft(Snapshot state)
    {
        var level = state.Level;
        Frontier? land = null;
        void CheckAxle(FreightYard? yard)
        {
            if (yard?.TendedAt is not int tended) return;
            if (!level.HasAxleCare || yard.BuiltAt is not int built || built < 0 || yard.RepairedAt <= built ||
                (long)(yard.RepairedAt ?? built) + CartLife > tended || yard.Loads is < 0 or > CartLife ||
                (long)tended + yard.Loads > state.Tick)
                throw new InvalidDataException($"Invalid axle service at hour {tended}.");
        }

        // A founding party carries its axle to another camp. Rails and braces stay behind.
        foreach (var p in state.PersonRows) CheckAxle(p?.Trek?.March?.Cart?.Yard);
        foreach (var camp in state.CampRows ?? [])
        {
            if (camp == null) continue;
            CheckAxle(camp.Freight);
            if (camp.Roadworks is not { } road) continue;
            if (road.WagonwayAt is int laid && (!level.HasWagonways ||
                camp.Street?.PavedAt is not int paved || laid <= paved || laid > camp.LastUsed || laid > state.Tick))
                throw new InvalidDataException($"Invalid wagonway at {BoatPoint(camp.Site)} at hour {laid}.");
            if (road.Bridge is not { BracedAt: int braced } span) continue;
            if (!level.HasBridgeBracing || state.Seed < 0 || road.GradedAt < camp.Founded ||
                span.BuiltAt <= road.GradedAt || braced <= span.BuiltAt || braced > camp.LastUsed || braced > state.Tick ||
                !Frontier.Contains(camp.Site, level.Wraps) || !Frontier.Contains(span.Deck, level.Wraps) ||
                !Frontier.Contains(span.Landing, level.Wraps) || camp.Site == span.Landing ||
                camp.Site.Distance(span.Deck, level.Wraps) != 1 || span.Landing.Distance(span.Deck, level.Wraps) != 1 ||
                !Frontier.Fresh((land ??= new(state.Seed, level.Wraps, level.HasWaterways)).Terrain(span.Deck)) ||
                Frontier.Water(land.Terrain(camp.Site)) || Frontier.Water(land.Terrain(span.Landing)))
                throw new InvalidDataException($"Invalid bridge bracing at {BoatPoint(camp.Site)} at hour {braced}.");
        }
    }
}
