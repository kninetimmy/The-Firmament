using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;

try
{
    var options = Launch.Parse(args);
    using var store = options.Name == null ? null : new WorldStore(options.SavePath(), options.Create);
    var mode = options.Paused ? ClockMode.Paused : ClockMode.Running;
    World world;
    if (store != null && !options.Create)
    {
        (world, mode) = store.Load();
        if (options.Boot && mode == ClockMode.Suspended)
        {
            Console.WriteLine("World deliberately suspended. Use --open without --boot to relaunch.");
            return 0;
        }
    }
    else
    {
        world = new World(options.Seed ?? World.DemoSeed, options.Regrowth, options.FirstWeek, options.Explore, options.Seasons);
        store?.Initialize(world.Observe(), mode);
    }

    if (options.Ticks is int count)
    {
        for (int i = 0; i < count; i++)
        {
            world.Advance();
            store?.Save(world.Observe());
        }
        Console.WriteLine(JsonSerializer.Serialize(world.Observe(), JsonSerializerOptions.Web));
        return 0;
    }

    await Run(options, new ValleyClock(world, store, mode));
    return 0;
}
catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6)
{
    Console.Error.WriteLine("The saved world is already in use. Close its other host before reopening.");
    return 1;
}
catch (Exception ex) when (ex is SqliteException or IOException or InvalidDataException or
    JsonException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine($"Cannot start Alder Vale: {ex.Message}");
    return 1;
}

static async Task Run(Launch options, ValleyClock clock)
{
    const int tickMs = 2500;
    var gate = new Lock();
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseUrls($"http://127.0.0.1:{options.Port}");
    builder.Configuration["AllowedHosts"] = "127.0.0.1;localhost";
    builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
    await using var app = builder.Build();
    app.UseDefaultFiles();
    app.UseStaticFiles();

    if (Frontier.IsFrontier(clock.Published.Rules))
    {
        // Browsing the immutable landscape never runs discovery or updates the save.
        var land = new Frontier(clock.Published.Seed);
        app.MapGet("/api/regions/{x:int}/{y:int}", (int x, int y) =>
        {
            if (!Frontier.HasRegion(x, y)) return Results.NotFound();
            return Results.Ok(land.Region(x, y));
        });
    }

    app.MapGet("/api/world", (bool recent = false) =>
    {
        lock (gate)
            return new
            {
                paused = clock.Mode != ClockMode.Running || clock.Failure != null,
                tickMs,
                saveName = options.Name,
                failure = clock.Failure,
                world = recent ? clock.Recent() : clock.Published
            };
    });

    // Take a stable reference under the clock lock; filtering and replay must
    // never hold up a tick or open a second connection to the save.
    Snapshot Published()
    {
        lock (gate) return clock.Published;
    }

    app.MapGet("/api/people/{id:int}/events", (int id) =>
    {
        var state = Published();
        if (id < 0 || id >= state.People.Length) return Results.NotFound();
        return Results.Ok(new { state.Tick, events = state.Events.Where(e => e.PersonId == id) });
    });

    app.MapGet("/api/history/{hour:int}", (int hour, CancellationToken cancellation) =>
    {
        var state = Published();
        if (hour < 0 || hour > state.Tick) return Results.NotFound();
        try
        {
            var past = World.Revisit(state, hour, cancellation);
            return Results.Ok(ValleyClock.Recent(past));
        }
        catch (InvalidDataException error)
        {
            return Results.Conflict(error.Message);
        }
    });

    IResult ChangeClock(HttpRequest request, ClockMode next)
    {
        // A cross-origin form cannot supply the observer's custom header.
        if (request.Headers["X-Observer"] != "clock") return Results.BadRequest();
        lock (gate)
        {
            if (clock.Mode == ClockMode.Suspended) return Results.Conflict();
            clock.Set(next);
            if (clock.Failure != null) return Results.Problem(clock.Failure);
            if (next != ClockMode.Suspended) return Results.NoContent();

            app.Lifetime.StopApplication();
            return Results.Ok(new { tick = clock.Published.Tick });
        }
    }

    app.MapPost("/api/paused/{value:bool}", (bool value, HttpRequest request) =>
        ChangeClock(request, value ? ClockMode.Paused : ClockMode.Running));
    if (options.Name != null)
        app.MapPost("/api/suspend", (HttpRequest request) => ChangeClock(request, ClockMode.Suspended));

    await app.StartAsync();
    // A failed bind must not clear a deliberate suspension.
    lock (gate)
    {
        if (options.Paused) clock.Set(ClockMode.Paused);
        else if (clock.Mode == ClockMode.Suspended) clock.Set(ClockMode.Running);
    }
    using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(tickMs));
    using var stop = app.Lifetime.ApplicationStopping.Register(timer.Dispose);
    while (await timer.WaitForNextTickAsync())
    {
        lock (gate) clock.Advance();
    }
    await app.StopAsync();
}
