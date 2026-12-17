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
        world = new World(options.Seed ?? World.DemoSeed, options.Regrowth, options.FirstWeek,
            options.Explore, options.Seasons, options.Shelters, options.Planet, options.Migration,
            options.Riverbanks, options.SharedCamps, options.Teaching, options.Lifetimes, options.Timber, options.Families,
            options.SharedCare, options.FoodSharing, options.FoodStorage, options.FirstFire, options.RiverJourneys,
            options.RouteTeaching, options.Embers, options.CampStores, options.Ages, options.Reserves, options.Councils,
            options.CampFamilies, options.Inheritance, options.Expeditions, options.Settlements, options.TimberRegrowth,
            options.PoleSharing, options.FoodAndWater, options.Trust, options.Trade, options.Traditions);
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
    var gate = new Lock();
    using var timer = new PeriodicTimer(Timeout.InfiniteTimeSpan);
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
        var land = new Frontier(clock.Published.Seed, Frontier.IsPlanet(clock.Published.Rules));
        bool timber = Frontier.HasTimberRules(clock.Published.Rules);
        app.MapGet("/api/regions/{x:int}/{y:int}", (int x, int y, int step = 1, bool stems = false) =>
        {
            if (!Frontier.HasRegion(x, y, step, land.Wraps)) return Results.NotFound();
            var rows = land.Region(x, y, step);
            if (stems && timber && step == 1) return Results.Ok(new { rows, stems = land.TimberSites(x, y) });
            return Results.Ok(rows);
        });
    }

    app.MapGet("/api/world", (bool recent = false) =>
    {
        lock (gate)
            return new
            {
                paused = clock.Mode != ClockMode.Running || clock.Failure != null,
                clock.TickMs,
                clock.SecondsPerDay,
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

    app.MapGet("/api/people/{id:int}/food-memory/{hour:int}", (int id, int hour, CancellationToken cancellation) =>
    {
        var state = Published();
        if (id < 0 || id >= state.People.Length || hour < 1 || hour > state.Tick) return Results.NotFound();
        try
        {
            var comparison = World.CompareFoodMemory(state, id, hour, cancellation);
            return Results.Ok(new { comparison });
        }
        catch (InvalidDataException error)
        {
            return Results.Conflict(error.Message);
        }
    });

    app.MapGet("/api/camps/{x:int}/{y:int}/events", (int x, int y, int through) =>
    {
        var state = Published();
        var site = new Cell(x, y);
        if (through < 0 || through > state.Tick ||
            state.Camps?.Any(c => c.Site == site && c.Founded <= through) != true) return Results.NotFound();
        return Results.Ok(ValleyClock.CampEvents(state, site, through));
    });

    app.MapGet("/api/migrations", () =>
    {
        var state = Published();
        return Results.Ok(state.Events.Where(e => e.Kind is "Adopted camp" or "Left camp" ||
            World.IsHouseholdEvent(e) || World.IsRiverEvent(e.Kind) || World.IsCampFoodEvent(e.Kind) ||
            Frontier.HasExpeditions(state.Rules) && World.IsExpeditionEvent(e.Kind) ||
            Frontier.HasSettlements(state.Rules) && World.IsSettlementEvent(e)));
    });

    if (Frontier.HasCouncils(clock.Published.Rules))
        app.MapGet("/api/councils", () =>
            Results.Ok(Published().Events.Where(e => World.IsCouncilEvent(e.Kind))));

    app.MapGet("/api/fire", () =>
        Results.Ok(Published().Events.Where(e => World.IsFireEvent(e.Kind))));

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

    IResult ChangeClock(HttpRequest request, ClockMode? next = null, int secondsPerDay = 0)
    {
        // A cross-origin form cannot supply the observer's custom header.
        if (request.Headers["X-Observer"] != "clock") return Results.BadRequest();
        lock (gate)
        {
            if (clock.Mode == ClockMode.Suspended || app.Lifetime.ApplicationStopping.IsCancellationRequested)
                return Results.Conflict();
            if (clock.Failure != null) return Results.Problem(clock.Failure);
            if (next is ClockMode mode) clock.Set(mode);
            else if (!clock.TrySetPace(secondsPerDay)) return Results.BadRequest();

            if (timer.Period != clock.TimerPeriod) timer.Period = clock.TimerPeriod;
            if (clock.Failure != null) return Results.Problem(clock.Failure);
            if (next != ClockMode.Suspended) return Results.NoContent();

            app.Lifetime.StopApplication();
            return Results.Ok(new { tick = clock.Published.Tick });
        }
    }

    if (Frontier.HasAges(clock.Published.Rules))
        app.MapPost("/api/ages/{age:int}/begin", (int age, HttpRequest request) =>
        {
            if (request.Headers["X-Observer"] != "clock") return Results.BadRequest();
            lock (gate)
            {
                if (app.Lifetime.ApplicationStopping.IsCancellationRequested) return Results.Conflict();
                var reason = clock.BeginNewAge(age);
                if (clock.Failure != null) return Results.Problem(clock.Failure);
                return reason == null ? Results.NoContent() : Results.Conflict(reason);
            }
        });

    app.MapPost("/api/paused/{value:bool}", (bool value, HttpRequest request) =>
        ChangeClock(request, value ? ClockMode.Paused : ClockMode.Running));
    app.MapPost("/api/pace/{secondsPerDay:int}", (int secondsPerDay, HttpRequest request) =>
        ChangeClock(request, secondsPerDay: secondsPerDay));
    if (options.Name != null)
        app.MapPost("/api/suspend", (HttpRequest request) => ChangeClock(request, ClockMode.Suspended));

    await app.StartAsync();
    // A failed bind must not clear a deliberate suspension.
    lock (gate)
    {
        if (options.Paused) clock.Set(ClockMode.Paused);
        else if (clock.Mode == ClockMode.Suspended) clock.Set(ClockMode.Running);
        timer.Period = clock.TimerPeriod;
    }
    using var stop = app.Lifetime.ApplicationStopping.Register(() =>
    {
        lock (gate) timer.Dispose();
    });
    while (await timer.WaitForNextTickAsync())
    {
        lock (gate)
        {
            if (app.Lifetime.ApplicationStopping.IsCancellationRequested) break;
            clock.Advance();
            if (clock.Failure != null) timer.Period = clock.TimerPeriod;
        }
    }
    await app.StopAsync();
}
