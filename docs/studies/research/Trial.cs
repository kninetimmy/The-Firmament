#:project ../../../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Text.Json;
using Firmament.Core;

// An offline timing fixture. A real world has to earn computing and power first.
// Here the laboratory has one unit of energy per hour of computation.
int calls = 0;
var live = Trial(null, 1);
Require(calls == 4, "Each accepted request must start exactly once.");
var tape = JsonSerializer.Serialize(live.Deliveries);
var replay = Trial(JsonSerializer.Deserialize<Delivery[]>(tape)!, 24);
Require(calls == 4 && tape == JsonSerializer.Serialize(replay.Deliveries), "Delivery changed on replay.");
Require(live.History.SequenceEqual(replay.History), "The journal changed with observation pace.");
Console.WriteLine(tape);

(Delivery[] Deliveries, IReadOnlyList<Incident> History) Trial(Delivery[]? recording, int hoursPerFrame)
{
    var world = new World(1407);
    var founder = world.Observe().People[0];
    var sight = founder.Memory.Single(s => s.PatchId == 3);
    int energy = 1002;
    List<Delivery> delivered = [];
    List<(Question Query, Reply? Answer)> pending = [];

    void Ask(int revision, int responseHours)
    {
        int duration = revision switch { 1 => 700, 2 => 300, 3 => 1, _ => throw new ArgumentOutOfRangeException() };
        if (duration > energy) return;
        energy -= duration;
        var query = new Question(pending.Count, revision, founder.Id, founder.At, sight,
            "What will my latest count of this fruit be when I read the answer?", world.ReadJournal().Tick, duration);
        // The fixture predicts the last reported count. Only the supplied sighting
        // reaches the predictor. The second fast request misses its deadline.
        Reply? answer = null;
        if (recording == null)
        {
            calls++;
            answer = new(query.Sent + responseHours, query.Evidence.Portions);
        }
        pending.Add((query, answer));
    }

    Ask(1, 2);
    Ask(2, 300);
    Ask(3, 0);
    Ask(3, 2);
    Ask(3, 0);
    Require(energy == 0 && pending.Count == 4, "The machine borrowed power.");

    for (int frame = 0; frame < 700; frame += hoursPerFrame)
    {
        for (int step = 0; step < hoursPerFrame && frame + step < 700; step++)
        {
            world.Advance();
            int now = world.ReadJournal().Tick;
            foreach (var (query, answer) in pending.Where(job => job.Query.Due == now))
            {
                int? prediction;
                if (recording == null) prediction = answer?.Ready <= now ? answer.Prediction : null;
                else
                {
                    var entry = recording[delivered.Count];
                    Require(entry.Query == query && entry.Hour == now, "Unexpected recorded question or hour.");
                    prediction = entry.Prediction;
                }

                // A posted result is available only to those at the laboratory now.
                var readers = world.Observe().People.Where(p => p.At == query.Site).ToArray();
                var newer = readers.SelectMany(p => p.Memory)
                    .Where(s => s.PatchId == query.Evidence.PatchId && s.Tick > query.Evidence.Tick)
                    .OrderByDescending(s => s.Tick).FirstOrDefault();
                delivered.Add(new(query, now, readers.Select(p => p.Id).ToArray(), prediction, newer,
                    prediction == null ? "timeout" : newer == null ? "untested" :
                    newer.Portions == prediction ? "agrees" : "contradicted"));
            }
        }
    }
    Require(delivered.Select(d => d.Hour).SequenceEqual([1, 1, 300, 700]), "Answer outside its delivery hour.");
    Require(delivered.Single(d => d.Query.Id == 3).Result == "timeout" &&
        delivered.Count(d => d.Prediction != null) == 3, "An on-time reply was lost or a late one escaped.");
    Require(delivered[0].Readers.Length == 0 && delivered[2] is
        { Readers: [0], Prediction: 6, NewerEvidence: { Tick: 285, Portions: 3 }, Result: "contradicted" },
        "The answer must reach whoever is present and be tested against their own observations.");
    return (delivered.ToArray(), world.ReadJournal().Events);
}

static void Require(bool ok, string reason)
{
    if (!ok) throw new InvalidDataException(reason);
}

record Question(int Id, int Revision, int Author, Cell Site, Sighting Evidence, string Text, int Sent, int Cost)
{
    public int Due => Sent + Cost;
}
record Reply(int Ready, int Prediction);
record Delivery(Question Query, int Hour, int[] Readers, int? Prediction, Sighting? NewerEvidence, string Result);
