using System.Text.Json;
using Firmament.Core;

int seed = World.DemoSeed;
int? ticks = null;
bool paused = false;
bool regrowth = true;
bool firstWeek = false;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--first-week":
            firstWeek = true;
            break;
        case "--paused":
            paused = true;
            break;
        case "--no-regrowth":
            regrowth = false;
            break;
        case "--seed" or "--ticks" when i + 1 < args.Length && int.TryParse(args[i + 1], out int n) && n >= 0:
            if (args[i] == "--seed") seed = n;
            else ticks = n;
            i++;
            break;
        default:
            Console.Error.WriteLine("Usage: Firmament.Host [--seed N] [--ticks N | --paused] [--first-week] [--no-regrowth] (nonnegative integers)");
            return 2;
    }
}

var world = new World(seed, regrowth, firstWeek);
if (ticks is int count)
{
    for (int i = 0; i < count; i++)
        world.Advance();
    Console.WriteLine(JsonSerializer.Serialize(world.Observe(), JsonSerializerOptions.Web));
    return 0;
}

const int tickMs = 2500;
var gate = new Lock();
var builder = WebApplication.CreateBuilder();
builder.WebHost.UseUrls("http://127.0.0.1:5080");
builder.Configuration["AllowedHosts"] = "127.0.0.1;localhost";
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/world", () =>
{
    lock (gate)
        return new { paused, tickMs, world = world.Observe() };
});

app.MapPost("/api/paused/{value:bool}", (bool value, HttpRequest request) =>
{
    // A cross-origin form cannot supply the observer's custom header.
    if (request.Headers["X-Observer"] != "clock")
        return Results.BadRequest();
    lock (gate)
        paused = value;
    return Results.NoContent();
});

await app.StartAsync();
using var clock = new PeriodicTimer(TimeSpan.FromMilliseconds(tickMs));
using var stop = app.Lifetime.ApplicationStopping.Register(clock.Dispose);
while (await clock.WaitForNextTickAsync())
{
    lock (gate)
        if (!paused)
            world.Advance();
}
await app.StopAsync();
return 0;
