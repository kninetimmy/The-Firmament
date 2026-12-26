using System.Collections.Immutable;

namespace Firmament.Core;

public sealed partial class World
{
    // Lay out a single load of fresh portions. Re-drying never resets the
    // harvest clock, including for fruit that ripened before it was picked.
    private bool DryGranaryBatch(int index, Camp camp, IEnumerable<Person> residents, Func<Person, bool> free)
    {
        var bin = camp.Granary!;
        var batch = bin.Stock.Where(s => s.Food.DriedAt == null).Take(4).ToArray();
        if (batch.Length < 2 || residents.FirstOrDefault(p => p.Drying != null && free(p)) is not { } worker)
            return false;

        var stock = bin.Stock;
        foreach (var portion in batch)
            stock = stock.Replace(portion, portion with { Food = portion.Food with { DriedAt = tick } });
        var skill = worker.Drying!;
        var pupil = skill.Proven ? residents.FirstOrDefault(p => p.Drying == null && free(p)) : null;
        var rack = camp.Rack!;
        bool broken = rack.Batches + 1 == RackBatches;
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with
        {
            Rack = broken ? null : rack with { Batches = rack.Batches + 1 },
            Granary = bin with { Stock = stock.OrderBy(s => s.Food.SpoilsAt).ToImmutableList() }
        };
        var sources = string.Join(", ", batch.Select(s => $"{people[s.GathererId].Name} at hour {s.Food.PackedAt}"));
        var first = batch[0].Food;
        people[worker.Id] = SetGoal(worker with
        {
            Drying = new(skill.Practice + 1, tick, skill.Lesson),
            Fatigue = worker.Fatigue + 1
        }, Act.DriedBatch, $"Dried {Portions(batch.Length)} from the granary on the rack built at hour {rack.BuiltAt}. " +
            $"Picked by {sources}. Each keeps for fourteen days from harvest.", first.PatchId, camp.Site, first.Crop);
        if (broken)
            Record(worker, Act.LostRack, $"The rack built at hour {rack.BuiltAt} cracked after its second load.",
                null, camp.Site);
        if (pupil != null)
            people[pupil.Id] = SetGoal(pupil with
            {
                Drying = new(0, null, new(worker.Id, tick, skill.PracticedAt!.Value)),
                Fatigue = pupil.Fatigue + 1
            }, Act.LearnedBatch, $"Spent an hour laying out {Portions(batch.Length)} with {worker.Name}. " +
                "I can dry a load myself now.", campSite: camp.Site);
        return true;
    }
}
