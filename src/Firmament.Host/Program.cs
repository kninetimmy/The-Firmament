using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;

try
{
    var options = Launch.Parse(args);
    if (options.Name != null) TemporaryStorage.RemoveAbandoned(TemporaryStorage.Folder);
    var budget = options.Name == null ? null : StorageBudget.FromEnvironment(Environment.GetEnvironmentVariable);
    var path = options.Name == null ? null : options.SavePath();
    if (path != null && budget!.Check(path, 0) is { Pause: true } status) throw new IOException(status.Message);
    using var archive = budget == null ? null : new IncidentArchive { Replay = new(diskBudget: budget.ReplayBytes) };
    using var store = path == null ? null : new WorldStore(path, options.Create)
    {
        Archive = archive,
        Budget = budget,
        Keyframes = Keyframes.ForWorld(options.Name!, budget!.ReplayBytes)
    };
    var mode = options.Paused ? ClockMode.Paused : ClockMode.Running;
    World world;
    if (store != null && !options.Create)
    {
        if (options.UpgradeCopy != null)
        {
            store.UpgradeCopy(options.UpgradePath(), options.Weekly, options.Compressed);
            Console.WriteLine($"Verified format {(options.Compressed ? 4 : options.Weekly ? 3 : 2)} copy: {options.UpgradeCopy}.");
            return 0;
        }
        if (store.IsKeyed())
        {
            if (options.RecoveryCache) Console.Error.WriteLine("This world opens from its own checkpoints. Ignoring --recovery-cache.");
            (world, mode, _) = store.Keyframes!.Open(store, Console.Error, options.FullAudit);
        }
        else if (options.RecoveryCache)
            (world, mode, _) = RecoveryCache.ForWorld(options.Name!).Open(store, Console.Error);
        else
            (world, mode) = store.Load(new RecoveryProgress(Console.Error, TimeProvider.System));
        if (options.Boot && mode == ClockMode.Suspended)
        {
            Console.WriteLine("World deliberately suspended. Use --open without --boot to relaunch.");
            return 0;
        }
    }
    else
    {
        world = new World(options.Seed ?? World.DemoSeed, options.Regrowth, options.Rules, options.PopulationLimit);
        store?.Initialize(world.Observe(), mode, legacy: false, weekly: options.Weekly, compressed: options.Compressed,
            keyed: options.BackgroundCheckpoints);
    }

    if ((options.Ticks ?? options.WatchFrom) is int count)
    {
        for (int i = 0; i < count; i++)
        {
            store?.RequireStorage();
            world.Advance();
            store?.Save(world);
        }
        if (options.Ticks != null)
        {
            store?.Settle(world);
            using var output = Console.OpenStandardOutput();
            JsonSerializer.Serialize(output, world.Observe(), JsonSerializerOptions.Web);
            Console.WriteLine();
            return 0;
        }
    }

    var clock = new ValleyClock(world, store, mode);
    await Run(options, clock);
    // After a failed save the working world is ahead of its journal.
    store?.Settle(clock.Failure == null ? world : null);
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
    var gate = clock.Gate;
    PeriodicTimer? timer = null;
    void Schedule()
    {
        var period = clock.TimerPeriod;
        if (period == (timer?.Period ?? TimeSpan.Zero)) return;
        var previous = timer;
        timer = period == TimeSpan.Zero ? null : new PeriodicTimer(period);
        // Wake a pending wait immediately, even when switching from pause.
        previous?.Dispose();
    }
    var builder = WebApplication.CreateBuilder();
    builder.Services.AddResponseCompression();
    builder.WebHost.UseUrls($"http://127.0.0.1:{options.Port}");
    builder.Configuration["AllowedHosts"] = "127.0.0.1;localhost";
    builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
    await using var app = builder.Build();
    app.UseDefaultFiles();
    app.UseStaticFiles();
    app.UseResponseCompression();

    if (clock.Published.Level.IsFrontier)
    {
        // Browsing the immutable landscape never runs discovery or updates the save.
        var land = new Frontier(clock.Published.Seed, clock.Published.Level.Wraps, clock.Published.Level.HasWaterways);
        bool timber = clock.Published.Level.HasTimberRules;
        app.MapGet("/api/regions/{x:int}/{y:int}", (int x, int y, int step = 1, bool stems = false) =>
        {
            if (!Frontier.HasRegion(x, y, step, land.Wraps)) return Results.NotFound();
            var rows = land.Region(x, y, step);
            if (stems && timber && step == 1) return Results.Ok(new { rows, stems = land.TimberSites(x, y) });
            return Results.Ok(rows);
        });
    }

    var map = new MapFeed();
    app.MapGet("/api/map", (HttpContext context, string? from, int? person, Guid? viewer) =>
        Program.ReadMap(context, clock, map, options.Name, from, person, viewer));
    app.MapGet("/api/world", (HttpContext context, bool recent = false, bool compact = false) =>
        Program.ReadWorld(context, clock, options.Name, recent, compact));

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
        var events = state.Events is PagedJournal journal
            ? journal.ForPerson(id) : state.Events.Where(e => e.PersonId == id);
        return Results.Ok(new { state.Tick, events });
    });

    app.MapGet("/api/people/{id:int}/food-memory/{hour:int}", (int id, int hour, CancellationToken cancellation) =>
    {
        var state = Published();
        if (id < 0 || id >= state.People.Length || hour < 1 || hour > state.Tick) return Results.NotFound();
        try
        {
            return Results.Ok(World.CompareFoodMemory(state, id, hour, cancellation));
        }
        catch (InvalidDataException error)
        {
            return Results.Conflict(error.Message);
        }
    });

    app.MapGet("/api/camps/{x:int}/{y:int}/events", (int x, int y, int through) =>
    {
        var history = ValleyClock.CampHistory(Published(), new(x, y), through);
        return history == null ? Results.NotFound() : Results.Ok(history);
    });

    app.MapGet("/api/ports", (int through, CancellationToken cancellation) =>
    {
        var state = Published();
        if (through < 0 || through > state.Tick) return Results.NotFound();
        return Results.Ok(PortHistory.Read(state, through, cancellation));
    });

    app.MapGet("/api/migrations", () =>
    {
        var state = Published();
        return Results.Ok(state.Events.Where(e => e.Code is Act.Adopt or Act.Leave ||
            World.IsHouseholdEvent(e) || World.IsRiverEvent(e.Code) || World.IsCampFoodEvent(e.Code) ||
            World.IsExpansionEvent(e.Code) || e.Code != Act.Paddled && World.IsBoatEvent(e) ||
            state.Level.HasExpeditions && World.IsExpeditionEvent(e.Code) ||
            state.Level.HasSettlements && World.IsSettlementEvent(e)));
    });

    if (clock.Published.Level.HasCouncils)
        app.MapGet("/api/councils", () =>
            Results.Ok(Published().Events.Where(e => World.IsCouncilEvent(e.Code))));

    app.MapGet("/api/fire", () =>
        Results.Ok(Published().Events.Where(e => World.IsFireEvent(e.Code))));

    app.MapGet("/api/history/{hour:int}", (int hour, CancellationToken cancellation) =>
    {
        var state = Published();
        if (hour < 0 || hour > state.Tick) return Results.NotFound();
        try
        {
            var past = World.Revisit(state, hour, cancellation, out var recent);
            return Results.Ok(ValleyClock.Recent(past, recent, cancellation));
        }
        catch (InvalidDataException error)
        {
            return Results.Conflict(error.Message);
        }
    });

    IResult ChangeClock(HttpRequest request, ClockMode? next = null, int? secondsPerDay = null)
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

            Schedule();
            if (clock.Failure != null) return Results.Problem(clock.Failure);
            if (next == ClockMode.Running && clock.Mode != ClockMode.Running)
                return Results.Conflict(clock.StorageWarning);
            if (next != ClockMode.Suspended) return Results.NoContent();

            app.Lifetime.StopApplication();
            return Results.Ok(new { tick = clock.Published.Tick });
        }
    }

    if (clock.Published.Level.HasAges)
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
    app.MapPost("/api/pace/geological", (HttpRequest request) => ChangeClock(request, secondsPerDay: null));
    if (options.Name != null)
        app.MapPost("/api/suspend", (HttpRequest request) => ChangeClock(request, ClockMode.Suspended));

    await app.StartAsync();
    // A failed bind must not clear a deliberate suspension.
    lock (gate)
    {
        if (options.Paused) clock.Set(ClockMode.Paused);
        else if (clock.Mode == ClockMode.Suspended) clock.Set(ClockMode.Running);
        Schedule();
        if (options.Name != null && !options.Create && clock.Failure == null)
        {
            var state = clock.Published;
            int living = state.People.Count(p => p.Goal.Code is not (Act.Died or Act.Starved));
            Console.Error.WriteLine($"Observer ready: seed {state.Seed}, {state.Rules}, hour {state.Tick}, " +
                $"{living} living, {state.IncidentCount} incidents.");
        }
    }
    using var stop = app.Lifetime.ApplicationStopping.Register(() =>
    {
        lock (gate) timer?.Dispose();
    });
    while (true)
    {
        PeriodicTimer? scheduled;
        lock (gate)
        {
            if (app.Lifetime.ApplicationStopping.IsCancellationRequested) break;
            scheduled = timer;
        }
        if (scheduled == null) await Task.Yield();
        else if (!await scheduled.WaitForNextTickAsync()) continue;

        lock (gate)
        {
            if (app.Lifetime.ApplicationStopping.IsCancellationRequested) break;
            if (scheduled != timer) continue;
            clock.Advance();
            if (clock.Failure != null || clock.Mode != ClockMode.Running) Schedule();
        }
    }
    await app.StopAsync();
}

internal partial class Program
{
    internal static IResult ReadMap(HttpContext context, ValleyClock clock, MapFeed map, string? saveName,
        string? from, int? person, Guid? viewer)
    {
        MapView view;
        string revision;
        bool paused;
        int tickMs;
        int? secondsPerDay;
        double? hoursPerSecond;
        string? failure, storageWarning;
        lock (clock.Gate)
        {
            revision = clock.RecentTag;
            var tag = $"{revision[..^1]}-map-{person}\"";
            context.Response.Headers.ETag = tag;
            context.Response.Headers.CacheControl = "no-store";
            if (context.Request.Headers.IfNoneMatch == tag)
                return Results.StatusCode(StatusCodes.Status304NotModified);
            view = clock.ForMap(person);
            failure = clock.Failure;
            storageWarning = clock.StorageWarning;
            paused = clock.Mode != ClockMode.Running || failure != null;
            tickMs = clock.TickMs;
            secondsPerDay = clock.SecondsPerDay;
            hoursPerSecond = clock.HoursPerSecond;
        }
        var update = map.Read(view, revision, from, viewer);
        return Results.Json(new { paused, tickMs, secondsPerDay, hoursPerSecond, saveName, failure, storageWarning, update },
            MapFeed.Options);
    }

    internal static IResult ReadWorld(HttpContext context, ValleyClock clock, string? saveName, bool recent, bool compact)
    {
        Snapshot state;
        ValleyClock.RecentRead read = default;
        bool paused;
        int tickMs;
        int? secondsPerDay;
        double? hoursPerSecond;
        string? failure, storageWarning;
        lock (clock.Gate)
        {
            if (recent)
            {
                var tag = clock.RecentTag;
                context.Response.Headers.ETag = tag;
                context.Response.Headers.CacheControl = "no-store";
                if (context.Request.Headers.IfNoneMatch == tag)
                    return Results.StatusCode(StatusCodes.Status304NotModified);
                read = clock.CaptureRecent();
            }
            state = clock.Published;
            failure = clock.Failure;
            storageWarning = clock.StorageWarning;
            paused = clock.Mode != ClockMode.Running || failure != null;
            tickMs = clock.TickMs;
            secondsPerDay = clock.SecondsPerDay;
            hoursPerSecond = clock.HoursPerSecond;
        }
        var frame = new
        {
            paused,
            tickMs,
            secondsPerDay,
            hoursPerSecond,
            saveName,
            failure,
            storageWarning,
            world = recent ? clock.ReadRecent(read) : state
        };
        return recent && compact ? Results.Json(frame, MapJson.Options) : Results.Ok(frame);
    }
}
