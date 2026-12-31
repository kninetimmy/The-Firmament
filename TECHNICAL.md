# The Firmament · Technical design

[Creative brief](README.md) · [Build order and release criteria](ROADMAP.md) · [Contributor handoff](AGENTS.md)

**Design baseline.** The disposable valley can [survive a restart](#save-and-resume) and [extend beyond its borders](#beyond-alder-vale). The [roadmap](ROADMAP.md#the-first-expedition) records what has been demonstrated; later systems below are design targets.

## Run Alder Vale

From the repository root in PowerShell, use the .NET 10 SDK and Node 24 with npm. Restore from both lockfiles, then build in this order: Vite replaces the generated `wwwroot` that ASP.NET Core reads during its build.

```powershell
dotnet restore --locked-mode
npm --prefix src/observer ci --ignore-scripts --no-fund
npm --prefix src/observer run build
dotnet build --no-restore -warnaserror
dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --paused
```

Open <http://127.0.0.1:5080/>, [choose a pace](#change-pace) and press **Resume**. Select a forager or use the journal arrows. **Follow** keeps them in view. Drag or use the arrow keys to pan, use the wheel or `+`/`-` to zoom, `Home` to fit the valley and `J` to toggle the journal. [Switch the fruit map](#fruit-on-the-map) between actual stock and the selected person's memory. Closing the tab leaves the clock running. Stop the host with Ctrl+C. Without `--new` or `--open` this is a temporary run.

Choose one set of rules when starting a world. `--rules frontier-31` and `--food-and-water` select the same version. `--frontier` still selects `frontier-3`; omitting the selector starts `valley-3`. The host rejects unknown labels and multiple selectors. Opening a save always uses the rules it recorded.

**Limit a new world's population.** Choose `--limited-population` (`frontier-133`) for a ceiling of 15,000 living people, or set a smaller ceiling with `--population-limit N`. The number must accommodate the seed's founders and cannot exceed 15,000. With no other rules selected, `--population-limit` selects `frontier-133`. Use the setting at creation. Saves and checkpoints keep it, and `--open` rejects overrides. Earlier rules keep their original behavior.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --seed 2339 --population-limit 251 --watch-from 175
```

At H59 two families have room for a child and the world has one place left. Births resolve in resident order. Deaths free places before births in the same hour. At H175 this world has 253 personal histories and 251 living people. The observer can read `world.populationLimit` in `/api/world`; residents have no access to a global census.

Run checks from the same directory. The headless command prints one JSON snapshot and exits; it needs no web assets.

```powershell
dotnet test --no-build
dotnet test --no-build --filter-method '*LastPortionGoesToOnePersonAndTheOtherReplans'
dotnet format --verify-no-changes --no-restore
npm --prefix src/observer run format
npm --prefix src/observer run lint
npm --prefix src/observer run typecheck
node --test tests/*.test.mjs
dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --ticks 21
```

To check that watching has no effect, follow a person, zoom, then pause. Compare the complete `world` object, including the ordered event trail, with the headless run at that exact hour. In a second PowerShell terminal:

```powershell
$view = Invoke-RestMethod http://127.0.0.1:5080/api/world
$replay = dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --ticks $view.world.tick
($view.world | ConvertTo-Json -Depth 20 -Compress) -ceq ($replay | ConvertFrom-Json | ConvertTo-Json -Depth 20 -Compress)
```

### Change pace

Use the selector beside **Pause** or **Resume**. **Intimate** targets one simulated day per minute, **Observation** one per ten seconds and **Historical** one per second. **Geological · Max** starts the next hour as soon as the host is ready. It can use a full CPU core and grow a save quickly. Changing pace while paused leaves the hour where it is. All tabs share the host's pace. Restarting the host selects Intimate.

The **h/s** reading under the hour measures simulated hours completed per real second, including time spent saving. The host starts a fresh sample on resume or a change of pace. The reading appears after at least one second and a completed hour. Historical targets 24 h/s. If the simulation already takes longer than 42 ms per hour, Geological may run at the same speed.

Try the [seasonal fixture](#a-year-in-alder-vale). Follow Pia at hour 167, choose Observation and resume. At 172 she turns for water. Switch to Historical, let a few days pass, then pause. Revisit 172 in Pia's journal. **Return** brings you back to the live clock. For the [replay comparison](#run-alder-vale), add `--seasons` to the headless command and compare at the paused live hour.

`POST /api/pace/{secondsPerDay}` accepts `60`, `10` or `1`. Use `POST /api/pace/geological` for uncapped play. Both require `X-Observer: clock`. `GET /api/world` and `GET /api/map` report `secondsPerDay`, the rounded `tickMs` interval and the measured `hoursPerSecond` alongside the simulation data. Geological reports `secondsPerDay: null` and `tickMs: 0`. Each tick still advances one hour and named worlds save each hour. The map can skip intermediate frames; the journal retains every incident.

#### A street at two scales

[Compare the same hours before and after the art pass](docs/field-guide-comparison.png). Run `dotnet run --project src/Firmament.Host --no-build -- --town-centers --seed 2339 --watch-from 104`, then [follow Cai Hill](http://127.0.0.1:5080/?person=177). Switch between **Town** and **Person**. Look for the different rooflines along the river and the open passage on the east side of Cai’s unfinished home. The shape and colour of a roof stay with the plot and beam. The journal records what went into it.

For [Kira’s fire](docs/kira-firelight.gif), use `--first-fire --seed 1429 --watch-from 40` and [follow Kira](http://127.0.0.1:5080/?person=10). Resume at **Intimate**. Sparks and smoke move between recorded hours. The last two hours of fuel show embers; after burnout only ash remains.

The local light follows the hour, starting at dawn. Historical and Geological playback hold daylight steady. Pause or revisit an hour to see the light at that time. The system’s reduced motion preference keeps playback in daylight, disables ambient motion and shows people at their recorded positions. **Town plan** keeps a clear view of the streets at any hour.

#### Measure the live map

Open [the observer with timings](http://127.0.0.1:5080/?perf=1) or append `&perf=1` to a link that already selects a person. Remove the parameter to hide the panel. Measurements stay in the tab. For a useful comparison, zoom in while paused, return to the same view, then follow someone at Historical speed.

- **FPS** counts map drawing callbacks, capped at 30 per second. **Longest gap** covers the latest half-second sample. **Terrain** counts outstanding region requests and tiles reused since opening the map.
- **Full** or **Delta** identifies the latest map payload, its size and the simulated hours between arrivals. KiB is the encoded body size when the browser reports it. The fallback counts thousands of decoded characters. An unchanged poll keeps the previous payload timings visible.
- **Now** times the current request stage: **Waiting for headers** or **Downloading body**. If the map goes stale, read this line alongside the timings for the last completed update.
- **Headers** includes waiting for the host and the connection. **Body** includes receiving and decoding text. **JSON**, **merge** and **View** time parsing, assembling the map and updating the interface. GPU rendering happens separately. These measurements alone cannot isolate network latency.

Each page load gives `/api/map` a temporary `viewer` ID. The host keeps the two latest map revisions and a reference to the last one sent to each of the four most recently updated tabs. This lets a slow tab catch up after several desktop updates. A missing revision still triggers a full map. The stale warning still appears after five seconds without confirmation.

During zoom, the previous terrain stays underneath the incoming tiles. The tab retains up to 24 additional tiles for return visits. Moving figures ease between observed positions for gaps up to 12 simulated hours and four real seconds. These positions are visual estimates. Pause or revisit an hour to see its recorded state.

### Save and resume

After the build above, publish once to a stable folder outside the checkout. Stop the temporary host first or use a different `--port`. These are still test worlds.

```powershell
$install = Join-Path $env:LOCALAPPDATA 'The Firmament\Host'
dotnet publish src/Firmament.Host -c Release --no-restore -warnaserror --output $install
Set-Location $install
.\Firmament.Host.exe --new alder --seed 1407 --paused
```

**Pause** holds the hour and leaves the observer available. **Save & exit** commits a deliberate suspension and stops the host. Close the browser tab to release the viewer too. From the published folder, relaunch with `.\Firmament.Host.exe --open alder` and reopen <http://127.0.0.1:5080/>. Add `--paused` to inspect the restored hour before time advances.

During `--open`, the launch terminal shows elapsed time and the current recovery phase on standard error. A world with [background checkpoints](#checkpoints-in-the-background) opens from its newest verified checkpoint. For older formats the host checks the database, checkpoint header and clock inputs, then replays from founding. It reports the last verified hour against the committed hour about every five seconds as batches pass. A dash means no hour has passed yet. A weekly save can have more hours to replay after the checkpoint. The final hour appears as verified only after the journal totals and age archives agree. Wait for **Observer ready** before opening the map.

| Last state | Manual `--open alder` | Windows `--open alder --boot` |
|---|---|---|
| Running | Continue | Continue |
| Paused | Stay paused | Stay paused |
| Save & exit | Continue | Exit without starting the clock |

The host never invents elapsed hours while offline. A normal shutdown or sudden interruption preserves the last committed hour and clock setting. `--new` refuses an existing name. `--open` never creates a replacement or accepts different simulation settings. Names use 1–48 ASCII letters, digits or hyphens, starting with a letter or digit. `alder` lives at `%LOCALAPPDATA%\The Firmament\Worlds\world-alder.sqlite3`.

To carry a **temporary** valley into a save, pause it and record its exact seed, rules, regrowth setting and hour. For example, `.\Firmament.Host.exe --new trial --seed 1407 --ticks 92 --paused` replays a renewing `valley-3` to hour 92, saves it paused, prints the snapshot and exits. Add `--first-week` for `valley-2` or `--no-regrowth` for the finite control. Compare the snapshot with the original `/api/world` response's `world` before closing the temporary host. This works because these rules have no outside simulation inputs.

#### Temporary disk space during play

For a named world the host keeps recent incidents in memory and writes older ones in pages of 4,096 to a private file in `%LOCALAPPDATA%\The Firmament\Temp`, on the same drive as the saves. The host compresses each page and its list of people separately. It can check who appears on a page without decoding the full text. Each page preserves the wording and order used by the observer. Historical views share those pages. Reading a long history takes disk I/O, and the temporary file can grow larger than the SQLite save. A world with [background checkpoints](#checkpoints-in-the-background) keeps these pages in its own folder instead, and its checkpoints replace the replay snapshots below.

Named worlds also keep private, compressed replay snapshots there. When you revisit an hour, the host checks the nearest snapshot and replays the remaining hours against the journal. The snapshots share archived incident pages. Recent compressed snapshots up to 32 MiB each can stay in memory, together using at most 512 MiB or one eighth of the available managed heap, whichever is smaller. Larger snapshots stream from disk. This budget covers cached bytes; the living world, journal index and active reads need additional memory.

The host spaces snapshots farther apart as the world ages and removes the files it no longer needs. If a snapshot cannot be written or verified, the host reports it and can replay from earlier history. An old visit may take longer.

Format 3 stages one weekly checkpoint at a time there, then copies it into SQLite inside the hour's transaction. Format 4 streams its blocks directly into the transaction. Leave space for the journal, snapshots and checkpoint. If an essential write fails, the clock stops at the last published hour. Free space and reopen the world. The temporary files close and disappear on exit. After a power cut, the next host to start with a named world clears abandoned files named `firmament-replay-<32 hex digits>.tmp`. It leaves older, unmarked files alone. Only the [closed SQLite save](#restore-a-separate-backup) is needed for recovery.

#### Storage limits for named worlds

The host checks the save volume before advancing. At a limit it records a pause at the last published hour, leaves the map available, and shows the reason. Free space and press **Resume**, or use **Save & exit** and reopen with a larger budget. If the drive cannot be checked, the clock also pauses. Opening, converting or advancing a named save with `--ticks` stops with an error if the storage check fails.

Set these environment variables in the shell that starts the host. Values are whole decimal gigabytes (1 GB = 1,000,000,000 bytes).

| Variable | Default | What it controls |
|---|---:|---|
| `FIRMAMENT_WORLD_GB` | 200 | Pause when the database, SQLite sidecars, readable journal pages, replay files, checkpoints and active recovery cache reach this total. |
| `FIRMAMENT_RESERVE_GB` | 50 | Pause when the drive containing the save has this much free space left. |
| `FIRMAMENT_REPLAY_GB` | 4 | Retire the oldest replay shortcuts to make room for new ones. Zero disables shortcuts on disk. |

The first two limits must be positive. The observer warns at 90% of the world budget or when free space falls within 10% above the reserve. Other worlds, separate backups and inactive caches still consume free space. These are checks between hours, not filesystem quotas: a write in progress, a file still open for a historical read or another process can use more space. Leave headroom for the largest checkpoint and for conversion. Large format 4 writes also check storage during the transaction. If an essential write fails, reopen after resolving the error.

The host never deletes saved history to meet a budget. The total journal and living state can keep growing. Full journal consumers should use `Snapshot.IncidentCount` and `IncidentsFrom(long)` for positions beyond the 32-bit list limit.

#### Opt in to cached recovery

This applies to save formats 1 to 4. Worlds with [background checkpoints](#checkpoints-in-the-background) don't need it. From the published host folder, add `--recovery-cache` each time you open a named world:

```powershell
.\Firmament.Host.exe --open alder --recovery-cache --paused
```

The first open audits from founding and writes a local snapshot before serving the map. On later opens, **Verified cache at hour …** reports where replay started and how many hours ran. The host still checks the earlier journal, archived ages and clock inputs against the authenticated record. It reads the latest clock setting from the save. The host refreshes the snapshot on an open at least 168 simulated hours after the cached hour. A pause or suspension alone needs no replay.

- **Full audit:** omit the flag to bypass the cache entirely. `--boot` can use it and still respects a deliberate suspension. `--new` and `--upgrade-copy` cannot use it.
- **Fallback:** a missing, incompatible or unverifiable cache triggers a full audit. Only a successful recovery can replace the snapshot. A failed cache write reports a warning and the verified world can still open. A failed save audit stops startup.
- **History:** the host verifies the entire cache before using it. Each complete page holds 4,096 incidents and a separate list of people on that page. Both blocks are compressed and checked again when read. The first map starts with the cached six most recent entries per person and incorporates any later incidents. The terminal reports the page count and cached hour before checking the save.
- **Decisions after reopening:** private snapshots preserve whether each resident last saw their home roof covered. The recovery cache also keeps the last withdrawal hour at each site for boat materials and fish. Replay applies later withdrawals before the clock resumes. The SQLite format and public snapshots stay unchanged.
- **Storage:** `%LOCALAPPDATA%\The Firmament\Recovery\world-alder` holds a readable snapshot and private authentication keys. Windows protects those keys for the current user. Keep the directory private and local. Never import or share it. Use the [closed SQLite save for backups](#restore-a-separate-backup). The cache is disposable and can exceed the size of the save. An open world reads old pages directly from the verified file. After a refresh those pages can keep the previous file on disk until the host closes. The storage budget counts both files during that time.

See [the recovery study](#test-a-local-recovery-cache) for the verification process, costs and limits.

#### Checkpoints in the background

**New worlds use save format 5.** The host writes the weekly checkpoint while the clock keeps going, and a later open starts from it. No option is needed:

```powershell
.\Firmament.Host.exe --new background-trial --grower-first --seed 2473 --paused
.\Firmament.Host.exe --open background-trial --paused
```

To create a world in an older format, add `--compressed-save` or `--weekly-checkpoints`. Existing worlds keep their format and behave as before.

Each hour, its incidents and the clock setting still commit to the save before anyone sees them. Once a week the host holds that hour still, writes it to a separate file and records a receipt in the save with a later hour. If the next checkpoint falls due first, the clock waits for the earlier one. **Save & exit** and Ctrl+C leave a checkpoint at the last hour, so the next open has nothing to replay.

- **Opening:** the host checks the newest checkpoint, all earlier history and the page index. It then decides every later hour again and compares it with the journal. The terminal reports **Verified checkpoint at hour …** and how many hours ran. If that checkpoint fails, the host tries the one before it, then audits from founding.
- **After a host update:** checkpoints still require the exact Core and Host module IDs and the same culture. Documentation and viewer-only updates no longer invalidate them just by changing the Git revision. When either module ID changes, the first open audits from founding and leaves a new checkpoint before it serves the map. Upgrading from a build that embedded its Git revision requires this audit once. Allow for this in an old world: a large one can take more than an hour.
- **First open of an older format 5 save:** keep a [closed backup](#restore-a-separate-backup). The host replays from founding and checks each receipt using its original version. The earliest receipts check wording too. The host can reproduce regional differences in minus signs. Only after the entire history passes does it replace the receipts in one transaction. The world stays in format 5. If verification fails, keep the backup and the original host.
- **Historical visits:** an audit rebuilds retained shortcuts whose wording or file layout has changed. Allow temporary space for the replacements alongside the old files. The host installs them after the receipt transaction succeeds. If a shortcut is unavailable, a visit can replay from founding.
- **Full audit:** add `--full-audit` to `--open` to decide every hour again from founding, check every receipt and rebuild the readable journal pages. Use it when you want fresh proof, or if the host reports a changed journal page. A quick open checks the index of old pages but not their text.
- **Files:** `%LOCALAPPDATA%\The Firmament\Keyframes\world-background-trial` holds the checkpoints, the readable pages and private keys. Windows protects the keys for the current user. Keep the folder private and local. The pages stay between sessions and grow with the journal; they can be larger than the save.
- **Failures:** if a checkpoint cannot be written, the observer shows a warning and the clock continues. The next week tries again. If the save itself cannot be written, the clock stops as it does in other formats.
- **Backups:** the [closed SQLite save](#restore-a-separate-backup) is a complete backup. Opened without its folder, it needs one full audit.
- **Older builds and worlds:** older hosts refuse format 5. An existing world cannot be converted to it yet.

The host always keeps the two newest checkpoints for recovery. When a new checkpoint is recorded, it counts those files against `FIRMAMENT_REPLAY_GB` (4 GB by default). Zero keeps just those two. Within the remaining space it favors weekly checkpoints from the last simulated year (four weeks), newest first. For older visits, it keeps weeks divisible by larger powers of two first, breaking ties in favor of the newer week. An extra checkpoint from closing the host can give way to a weekly one. All receipts stay in the save for audit. A change of policy cannot recover files already discarded.

To stop a historical visit, close the journal or select another hour. The observer cancels the request. The host checks cancellation while reading the checkpoint index, between chunks of the saved state, between hours and while checking and collecting incidents. Work already inside a chunk or simulation step can finish first. [Measure a checkpoint visit](#measure-a-checkpoint-visit) to compare the response with uninterrupted play.

#### Check checkpoint compatibility across published builds

Builds and publishes include `Firmament.Host.revision` next to `Firmament.Host.dll`. It records the source checkout's Git revision (or `unavailable` when the SDK has no revision), not whether the worktree was clean. A publish with `--no-build` reuses the stamp of the earlier build. Core and Host omit both the revision in the assembly's informational version and Source Link's commit-specific debugger URLs; either can change the compiled module ID on a documentation-only commit. Debug symbols still build. The stamp is for provenance only: authentication, exact module IDs, culture binding, and the full-audit fallback are unchanged. The same build identity applies to the optional cache for formats 1 to 4.

1. In a disposable checkout, build the observer, then publish with `dotnet publish src/Firmament.Host -c Release --no-restore -o <output-A>`. Run the published host from its output folder with `--new <unused-name> --seed 2326 --ticks 24 --paused`. Open that same disposable save with `--open <unused-name> --paused` and choose **Save & exit**.
2. Commit a documentation-only edit and publish into `<output-B>` without cleaning or rebuilding the observer. Compare `Firmament.Host.revision` with `git rev-parse HEAD` at each build: the revisions must differ even though the Core and Host module IDs match. Open the save with B: expect `Verified checkpoint at hour 24; replayed 0 hours.` Repeat with a viewer-only edit, rebuilding the observer before publishing.
3. Publish again after a one-line compiled change (for example, edit the text of an error unrelated to this seed). Change Core and Host in separate trials if checking both. In the same culture, open a copy of the closed save and its checkpoint folder with the new build, or do this last: the terminal must report an audit from founding and still recover hour 24. An audit replaces the recovery checkpoint, so keep the original closed fixture when comparing more than one build.

#### Restore a separate backup

Start with a **closed** named world. Wait for the host to exit cleanly. If a `-journal`, `-wal` or `-shm` file is present, reopen the original with its sidecars and close it cleanly before copying. Don't copy a running database. For a disposable trial from the published folder:

```powershell
$ErrorActionPreference = 'Stop'
.\Firmament.Host.exe --new recovery-source --route-teaching --seed 1430 --ticks 1024 --paused | Out-Null
if ($LASTEXITCODE) { throw 'Use a fresh world name.' }
$worlds = Join-Path $env:LOCALAPPDATA 'The Firmament\Worlds'
$source = Join-Path $worlds 'world-recovery-source.sqlite3'
$backup = Join-Path $env:LOCALAPPDATA 'The Firmament\recovery-backup.sqlite3'
$restored = Join-Path $worlds 'world-recovery-check.sqlite3'
if (Get-ChildItem -Path "$source-*","$restored-*" -ErrorAction Stop) { throw 'Check SQLite sidecars first.' }
[IO.File]::Copy($source, $backup, $false)
[IO.File]::Copy($backup, $restored, $false)
.\Firmament.Host.exe --open recovery-check --boot --port 51158
```

The copies refuse to overwrite existing files. Expect a paused world at hour 1,024. [Compare the complete state](#run-alder-vale) on port `51158` with `--route-teaching --seed 1430`, resume past hour 1,153, pause and compare again. **Save & exit** on the restored copy should make the same boot command exit without starting. Keep the original and the backup closed during the trial. A second folder tests restoration; use independent storage for protection against drive failure.

#### Optional Windows startup

Use an elevated PowerShell window **under the account that owns the save**. Run the preview, then register once:

```powershell
Set-Location (Join-Path $env:LOCALAPPDATA 'The Firmament\Host')
.\Enable-Boot.ps1 -World alder -WhatIf
.\Enable-Boot.ps1 -World alder
```

Task Scheduler launches the published host at boot, before sign-in, under that user's limited token without storing a password. The task needs local storage and permission to log on as a batch job. It has no time limit. Add `-Port 51094` to use a different loopback port; pass `--port 51094` on manual launches too. A second host cannot own the same save.

Check **The Firmament - Alder Vale** in Task Scheduler. If startup fails, run `.\Firmament.Host.exe --open alder --boot` in the published folder to see the error. To disable automatic startup, use `Disable-ScheduledTask -TaskName 'The Firmament - Alder Vale'`. This does not end an active session.

**If the checkpoint keys are unavailable.** The [recovery test](tests/Firmament.Tests/BackgroundCheckpointTests.Receipts.cs) blocks access to the key directory in a disposable save at hour 24. The host audits from founding, warns that the journal is safe and saves two more hours. After restoring access, the next audit leaves a checkpoint that opens without replay. This tests the fallback. Whether Task Scheduler can use the account's Windows-protected keys before sign-in remains unverified.

**Signed-in control.** With only the disposable host's data directory redirected to the study drive, `--new boot-check --seed 1407 --ticks 168` produced a checkpoint. Opening it with `--open boot-check --boot` replayed zero hours. The running observer’s `/api/world` matched the complete headless `world` at hour 168. `POST /api/suspend` returned hour 168 and the next boot honored the suspension.

To test that separately, use an isolated Windows account with no existing Alder Vale task and a disposable format 5 world. Establish a successful manual checkpoint open first. Leave the clock running when stopping the host; a deliberately suspended world stays asleep at boot. Register the task as above, restart and allow time for at least one weekly boundary before signing in. Record the task start time, the checkpoint hours written before sign-in, the observer's storage warning and the last saved hour. After a clean stop, compare the reopened journal and state with a full audit of a separate copy. A running host alone cannot establish that checkpoints worked.

#### Recovery contract

New worlds use **[save format 5](#checkpoints-in-the-background)**. Formats 1 to 4 remain readable and writable. From format 2 on, each incident, goal and remembered encounter has a permanent numeric `Act` code. The database keeps IDs, hours and recorded data such as `MealChoice`. Replay reconstructs the journal wording and checks every recorded batch and the final checkpoint. The observer receives both the action code and the human-readable account.

**Format 1 stays readable and writable.** Its original wording must still match replay. To upgrade, close the world, keep a [separate backup](#restore-a-separate-backup), and choose an unused name. From the published host folder:

```powershell
.\Firmament.Host.exe --open alder --upgrade-copy alder-v2
.\Firmament.Host.exe --open alder-v2 --paused
```

The first command verifies the source from founding, writes a temporary copy, reopens it for verification and publishes the new file only on success. It preserves the world ID, rules, clock inputs and age archives. The source remains in format 1. Older builds can continue to read the original; they cannot open format 2. Keep one active copy so the histories do not diverge.

Formats 1 and 2 write a full checkpoint every simulated hour. **Format 3 is opt-in.** It commits the hour, incident count and ordered events together each hour. It writes the full state at creation, on every multiple of 168 hours, and when founding a new age. A verified copy starts with a full checkpoint at the conversion hour. A checkpoint can still cause a visible pause in a large world.

```powershell
# Use an unused name for a disposable trial.
.\Firmament.Host.exe --new weekly-trial --pottery --seed 2326 --weekly-checkpoints --paused
# For an existing format 1 or 2 world: close it, back it up, then use a different unused name.
.\Firmament.Host.exe --open alder --upgrade-copy alder-weekly --weekly-checkpoints
.\Firmament.Host.exe --open alder-weekly --paused
```

Opening a world detects its format. The copy procedure keeps the original intact and verifies both histories. Older hosts cannot open a format 3 copy. Conversion replays the entire history twice and can take a long time; keep the source and its backup closed during verification. Continue only one copy.

**Format 4 is opt-in.** It keeps the same weekly schedule as format 3. The host streams each checkpoint, pre-founding state and hourly incident batch into ordered Brotli blocks of up to 4 MiB before compression. All blocks for one hour commit together. Opening the copy verifies each block against replay, including its order and length. Earlier hosts cannot open format 4.

```powershell
.\Firmament.Host.exe --new compressed-trial --grower-first --seed 2473 --compressed-save --paused
# Close and back up the source first. Upgrade a format 1, 2 or 3 save to a fresh name.
.\Firmament.Host.exe --open alder --upgrade-copy alder-v4 --compressed-save
.\Firmament.Host.exe --open alder-v4 --paused
```

**Format 5 is the default.** It keeps format 4's hourly records and moves the weekly state into [background files](#checkpoints-in-the-background).

The SQLite save format, checkpoint files and receipts have separate versions. File version 2 carries the hour when a sleeper's window was sealed. Receipt version 3 checks that hour along with the actions, ordered incidents and private state verified by version 2. A change in the seal can start a new sleep entry. Editing the description alone leaves the entry in place.

New format 5 starting states and age archives omit generated fruit names. Replay reconstructs them from the world. Earlier records that stored names still require the original labels. The host checks the full contents of each checkpoint file, including every word, before using it. A historical visit can borrow the live journal; recovery also requires a verified record of the preceding journal.

When changing checkpoint files, preserve the receipt encodings and their reference digests. A change to the facts checked during replay needs its own receipt version and a verified upgrade from each supported predecessor.

Formats 1 to 4 check every recorded batch from founding. The optional [recovery cache](#opt-in-to-cached-recovery) can verify previously audited batches without repeating those decisions. Formats 3 and 4 check the full state at its recorded hour, then check each subsequent hour through the committed clock position. [New ages](#begin-a-new-age) preserve the state immediately before each founding request, even between weekly checkpoints. The clock journal records pause, resume and suspension at their actual hours. A failed write stops the clock at the last published state. A rejected save is preserved.

The first write enables SQLite's [write-ahead log](https://www.sqlite.org/wal.html). The host keeps exclusive ownership and `synchronous=FULL`: each hour reaches durable storage before the observer can see it. Opening an older world for inspection leaves its journal mode alone. After an interruption, keep the `-wal` and any `-shm` beside the database. The log may hold the newest committed hours. Reopen the original and close it cleanly before [copying a backup](#restore-a-separate-backup).

### Beyond Alder Vale

After building, run these from the repository root. The first command creates a separate save, advances to the moment Cai loses a contested meal and exits. Use only the second command to return to it.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new expedition --frontier --seed 1407 --ticks 188 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open expedition --port 51094
```

Open <http://127.0.0.1:51094/>. From Ana, press **Previous** three times to select Cai, then **Follow** and **Resume**. Use **R** or **Region** for the [regional view](#map-scales), drag to explore and press **Home** to return. The map reports terrain and coordinates under the pointer, or at the center when the pointer is away.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --frontier --seed 1407 --ticks 199
dotnet run --project src/Firmament.Host --no-build -- --frontier --seed 1413 --no-regrowth --ticks 62
dotnet test --no-build --filter-class '*FrontierTests'
```

- **Home and climate.** `--frontier` selects `frontier-3` for a fresh world. The original 28 × 18 valley anchors 32,768 × 32,768 cells. Absolute coordinates and the seed determine temperature and rainfall, with woodland, grassland, pine forest, uplands, scrub, badlands and river marsh. Hot scrub and badlands double hourly thirst. This fixture has a fixed climate; use [the seasonal run](#a-year-in-alder-vale) to vary conditions over time.
- **Why leave?** Bend pears renew every 12 hours instead of five. When all familiar patches were seen empty too recently to recheck, a hungry forager can scout outward. Only the current cell and four neighbors reveal fruit. Each person can use their own newly walked ground to get back. Wild pear patches hold two portions, or four in woodland, and gain one every 24 hours when regrowth is enabled.
- **Persistence.** The browser requests visible 32 × 32 regions at `/api/regions/{x}/{y}` (indices −512 through 511). Looking never creates a patch in the simulation. The first local sighting brings it into the shared stock records. The save retains those stocks and private trails; unloaded terrain is regenerated from `frontier-1` and the seed. Open a saved world without `--frontier`. The default valley and `--first-week` keep their own rules.

### The planet

After [building](#run-alder-vale), run a temporary planet alongside an older valley on a different port:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --planet --seed 1429 --paused --port 51142
```

Open <http://127.0.0.1:51142/>, press `J` to fold the journal and `W` for the [whole map](docs/planet.png). Double-click near the eastern edge, then pan east with the arrow key. The column wraps from `32767` to `-32768`. North and south stop at the poles. `Home` returns to Alder Vale.

`--planet` selects `frontier-6` with shelter and seasonal rules. The 65,536 × 32,768 cells share a seeded elevation grid spaced 128 cells apart. Runoff follows strictly lower neighbours into seas or inland basins. The starting valley retains its ford; its river and a second spring-fed channel drain into a lake. Latitude, elevation and proximity to low coastal ground influence climate. The simulation generates local detail on demand. This is a wrapping rectangular map, not a spherical distance model.

World view samples the same terrain in 32 regions at step 64. Zoom in for narrow streams. Rivers, springs and lakes are drinkable; coastal and deep ocean water are salty. Water blocks walking. Foragers can retrace their own steps to a bank they have visited. Browsing a distant shoreline gives them no knowledge of it.

To reproduce [Vale's trip](ROADMAP.md#the-eastern-spring), add `--no-regrowth` at creation. Run past hour 72, find Vale with `/`, then search the journal for `spring`. Compare the two histories headlessly:

```powershell
dotnet test --no-build --filter-class '*PlanetTests'
foreach ($rules in '--planet', '--shelters') {
    $run = dotnet run --project src/Firmament.Host --no-build -- $rules --seed 1429 --no-regrowth --ticks 92 | ConvertFrom-Json
    $vale = $run.people | Where-Object name -eq Vale
    $run.events | Where-Object { $_.personId -eq $vale.id -and $_.tick -ge 69 -and $_.kind -in 'Saw water', 'Seeking water', 'Drank' } | Select-Object tick, kind, detail
}
```

### The first migration

`--migration` selects `frontier-7` for a new world. It uses the [same planet](#the-planet) as `--planet`. After building, use an unused name for this disposable save:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new pear-camp --migration --seed 1430 --ticks 579 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open pear-camp --port 51143
```

Open <http://127.0.0.1:51143/>, press `/` and search for `Base` or `Wren`. **Locate camp** centers the bed. **Adopted H579** revisits Wren's decision. Return to the live world and resume past 595. Search Una's history for `H592` and then `H595` to [compare the map with her memory](ROADMAP.md#three-people-and-one-pear).

A tired forager camping after a meal can adopt the cleared bed if they see food left, can reach fresh water within four known steps and can make that round trip in fewer steps than walking home. Hunger and thirst still take priority. Sleep at camp restores up to eight fatigue per hour. The original roof stays where it was built. A forager gives up a base on seeing the food patch empty or the bed in ruins. Someone away fetching water can be the last to know.

```powershell
dotnet test --no-build --filter-class '*MigrationTests'
foreach ($rules in '--planet', '--migration') {
    $run = dotnet run --project src/Firmament.Host --no-build -- $rules --seed 1430 --ticks 375 | ConvertFrom-Json
    $vale = $run.people | Where-Object name -eq Vale
    $run.events | Where-Object { $_.personId -eq $vale.id -and $_.tick -ge 355 } | Select-Object tick, kind, detail
}
```

### The dry bank

`--riverbanks` selects `frontier-8`. Hot badlands and scrub touching a river, spring or lake along an edge get the marsh chance of wild pears (14 in 256). The ground stays hot. Salt water does not help. The same seeded draw still decides whether a tree grows, and only a forager's sight reveals it.

Compare [one year](ROADMAP.md#the-dry-bank) per seed. Count distinct wild trees seen within picking distance, meals actually eaten from them, sites ever cleared and decisions to adopt a base (including returns).

```powershell
dotnet test --no-build --filter-class '*RiverbankTests'
foreach ($seed in 1419..1434) {
    foreach ($rules in '--migration', '--riverbanks') {
        $run = dotnet run --project src/Firmament.Host --no-build -- $rules --seed $seed --ticks 672 | ConvertFrom-Json
        $wild = @($run.patches | Where-Object name -like 'Wild pears*')
        [pscustomobject]@{
            Seed = $seed; Rules = $run.rules; Trees = $wild.Count
            Meals = @($run.events | Where-Object { $_.kind -eq 'Ate' -and $_.patchId -in $wild.id }).Count
            Camps = $run.camps.Count
            Adoptions = @($run.events | Where-Object kind -eq 'Adopted camp').Count
        }
    }
}
```

| Seed | Trees | Meals | Camps | Adoptions |
|---|---:|---:|---:|---:|
| 1425 | 1 → 2 | 5 → 17 | 2 → 3 | 1 → 5 |
| 1426 | 0 → 1 | 0 → 1 | 0 → 0 | 0 → 0 |
| 1429 | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 |
| 1430 | 4 → 4 | 26 → 26 | 4 → 4 | 7 → 7 |
| All 16 seeds | 27 → 33 | 184 → 218 | 31 → 34 | 31 → 41 |

### The shared roof

`--shared-camps` selects `frontier-9` for a new world. It includes the [riverbanks](#the-dry-bank). Compare it with `--riverbanks` to see the same landscape with building restricted to home.

```powershell
dotnet test --no-build --filter-class '*SharedCampTests'
foreach ($rules in '--riverbanks', '--shared-camps') {
    $run = dotnet run --project src/Firmament.Host --no-build -- $rules --seed 1427 --ticks 686 | ConvertFrom-Json
    $rae = $run.people | Where-Object name -eq Rae
    $run.events | Where-Object { $_.personId -eq $rae.id -and $_.tick -in 596,622,623,674,680,681,686 } | Select-Object tick, kind, detail
}
```

To [follow Rae](ROADMAP.md#the-shared-roof) in the observer, use an unused disposable name and a free port:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new pear-roof --shared-camps --seed 1427 --ticks 686 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open pear-roof --port 51144
```

Open <http://127.0.0.1:51144/>, press `/` and find **Rae**. Under **Current base**, select the beam at **H594**. Return to the paused hour and select the roof at **H596**. Use **Search full history** to revisit **H674**. Compare the fruit on the map with the count Rae remembers.

- **Work.** After hunger and thirst, an awake resident who knows the method and has less than 48 fatigue can gather or place one bough. The first eligible resident in decision order gets the hour. Everyone sees the result after decisions. A second resident can finish the same frame. A nearby witness can learn by watching the roof go up.
- **Return.** The food and water tests for adopting a camp still apply. A resident who remembers a finished roof can keep the bed after seeing the tree empty. Food and water trips take precedence. Seeing ruins or forgetting the roof with no remembered fruit ends the commitment. A supported roof recovers up to twelve fatigue per hour instead of eight.
- **Decay.** Work counts as a use of the bed. When the camp falls to ruins, the frame and gathered wood are lost. The local supply does not refill. Reopening reconstructs the work from its journal and checks each remembered roof against what stood at the last sighting.

### A deliberate lesson

`--teaching` selects `frontier-10`. A builder at a roof they laid can spend an hour showing a novice within one step how the beam rests on its supports. Both have to be awake and below the thresholds for food, water and sleep that hour. Each gives up the hour and gains two fatigue. Pairs form in founding order before anyone moves. A student can teach in turn after building a roof.

```powershell
dotnet test --no-build --filter-class '*TeachingTests'
foreach ($rules in '--shared-camps', '--teaching') {
    $run = dotnet run --project src/Firmament.Host --no-build -- $rules --seed 1408 --ticks 59 | ConvertFrom-Json
    $cora = $run.people | Where-Object name -eq Cora
    $run.events | Where-Object { $_.personId -eq $cora.id -and $_.tick -in 37,59 } | Select-Object tick, kind, detail
    $run.shelters[$cora.id].covered
}
```

In the observer, find a student with `/`. Under **Shelter at home**, the lesson hour links to the demonstration. **Practiced shelter** records a deliberate exchange. **Learned shelter** means the person watched somebody finish a roof while going about their business. The journal checks both sides of a deliberate lesson on reopening.

### A lifetime in the valley

`--lifetimes` selects `frontier-11`, including [deliberate lessons](#a-deliberate-lesson). The two original generations are adults. A year is the four existing seven-day seasons. Each founder has a seeded birth hour before the first observation. The older cohort starts at ages 49–71; their adult children are 20–29 years younger. **Migrants** counts living people who currently use a camp as their base. Search for `Base` with `/` to find them.

- **Death.** Each person has a seeded final birthday between 72 and 84. A second cause is spending 72 consecutive hours **Out of leads**, too hungry to walk with no food in reach. A meal or a new opportunity breaks that streak. These are rules for a disposable fixture. Earlier rules still treat starvation as loss of mobility.
- **Order.** At the beginning of the hour, record deaths before anyone sees, teaches, travels or eats. End the person's claim on a base. Retain their identity, kin, work, lessons and last location. The map counts only living people. The clock, regrowth and camp decay continue after the last death.
- **History.** The birth hour is checked against the seed. Reopening checks the cause and hour against the previous goal, rejects later actions, and keeps the journal searchable. A finished roof does not teach the skill on its own.

Use a new disposable name to follow [Yara's lesson](ROADMAP.md#what-zev-remembered):

```powershell
dotnet test --no-build --filter-class '*LifetimeTests'
dotnet run --project src/Firmament.Host --no-build -- --lifetimes --new lesson-1488 --seed 1488 --ticks 470 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open lesson-1488 --port 51145
```

Open <http://127.0.0.1:51145/>, press `/` and find **Zev**. At **H470** he is teaching Bela. Under **Shelter at home**, select **H203** to see him learn from Yara. Return to the paused hour and find **Yara**. Use **Revisit the previous hour** to see her last living hour, **H447**.

For the loss comparison, remove regrowth from seed `1429`. Compare the living population with the people who still know how to build:

```powershell
foreach ($hour in 216,217,220) {
    $run = dotnet run --project src/Firmament.Host --no-build -- --lifetimes --no-regrowth --seed 1429 --ticks $hour | ConvertFrom-Json
    $living = @($run.people | Where-Object { $_.goal.action -ne 'Died' })
    [pscustomobject]@{ Hour = $hour; Alive = $living.Count; KnowRoofing = @($living | Where-Object lesson).Count }
}
```

### The timber trail

`--timber` selects `frontier-12` for a new world. It includes [lifetimes](#a-lifetime-in-the-valley). Use a fresh name and a free port:

```powershell
dotnet test --no-build --filter-class '*TimberTests'
dotnet run --project src/Firmament.Host --no-build -- --timber --new timber-1430 --seed 1430 --ticks 575 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open timber-1430 --port 51146
```

Open <http://127.0.0.1:51146/>. Choose **Migration journal**, then **Ari · Adopted camp** at **H157**. Return to the paused hour. In **Timber trail** choose **Wedge · H172** or **Last cut · H181**. In **Current base** choose the roof at **H191**. Each link shows the landscape at that hour, including the stumps. The journal searches all recorded adoptions and departures through the selected hour. **Migrants** counts current residents only.

- **Need.** A builder with an open bed, no gathered piece and no loose wood can search for timber. The leafy roof wears out after one year (672 hours); the frame survives unless the camp itself falls to ruins.
- **Travel.** A worker can spot a suitable stem one step away. Otherwise the worker walks along known ground toward an unexplored edge of their own trail. Hunger, thirst and the need for rest interrupt trips. A worker can take an early meal when fruit and nearby fresh water are known. An actual meal outside the valley can lead to a camp. Keeping it as a base still requires remaining food and a known round trip to water shorter than walking home.
- **Supply.** Straight young stems grow outside the founding valley in woodland, pine, grassland, marsh and scrub. Only a naturally split stem offers a first lesson. Discovery, cutting, carrying and delivery cost time. One stem supplies one load, with ties resolved in founding order. An interrupted haul can resume. Cut trees do not regrow in this fixture. Fruit trees, supporting forks and decorative canopies are separate.
- **Evidence.** The local map combines the seeded survey (`/api/regions/{x}/{y}?stems=true`) with the recorded cuts in the selected snapshot. The journal checks discovery, cut sites, tool ownership, loads and deliveries on reopening. Viewing a distant stand does not reveal it to the inhabitants.

#### The day 450 comparison

Run the [same four seeds](ROADMAP.md#the-timber-trail) with regrowth for 10,800 hours. Each pair is **lifetimes → timber**. A move is an adoption, including a return to an old base. Sites count distinct coordinates, and residents are living people with a base at the final hour.

| Seed | Moves | Sites | Distinct movers | Moves in final 100 days | Residents | Trees cut |
|---|---:|---:|---:|---:|---:|---:|
| 1427 | 4 → 27 | 2 → 17 | 4 → 15 | 0 → 0 | 0 → 6 | 101 |
| 1488 | 0 → 36 | 0 → 6 | 0 → 10 | 0 → 8 | 0 → 1 | 16 |
| 1429 | 0 → 15 | 0 → 2 | 0 → 5 | 0 → 0 | 0 → 0 | 0 |
| 1430 | 16 → 23 | 3 → 12 | 8 → 12 | 0 → 1 | 3 → 6 | 114 |

```powershell
foreach ($seed in 1427,1488,1429,1430) {
    foreach ($rules in '--lifetimes', '--timber') {
        $run = dotnet run --project src/Firmament.Host --no-build -- $rules --seed $seed --ticks 10800 | ConvertFrom-Json
        $moves = @($run.events | Where-Object kind -eq 'Adopted camp')
        [pscustomobject]@{
            Seed = $seed; Rules = $run.rules; Moves = $moves.Count
            Sites = @($moves | ForEach-Object { "$($_.campSite.x),$($_.campSite.y)" } | Sort-Object -Unique).Count
            Movers = @($moves | Select-Object -ExpandProperty personId -Unique).Count
            Late = @($moves | Where-Object tick -gt 8400).Count
            Residents = @($run.people | Where-Object base).Count
            Cuts = @($run.events | Where-Object kind -eq 'Cut timber').Count
        }
    }
}
```

### Families and care

`--families` selects `frontier-13` for a new world. It includes the [timber rules](#the-timber-trail). Existing worlds keep their own rules. The observer uses simple cloth wraps across all fixtures; it has no tailored clothing progression yet.

```powershell
dotnet test --no-build --filter-class '*FamilyTests'
dotnet run --project src/Firmament.Host --no-build -- --families --seed 1430 --ticks 3054
```

To [follow Kit](ROADMAP.md#a-third-of-a-pear) in a saved world, use a new name and a free port. Saving each hour takes several minutes. To watch births from the start instead, run `dotnet run --project src/Firmament.Host --no-build -- --families --seed 1430 --paused --port 51147` and choose Historical.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new family-1430 --families --seed 1430 --ticks 3054 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open family-1430 --port 51147
```

Open <http://127.0.0.1:51147/>, press `/` and find **Kit**. Choose **Born · H366** to visit the birth. Return to the paused hour, choose **Shared meals** and search for **H451**. Select **Parent · Bela** to see what that hour cost. From Bela's record, revisit the lesson at **H29** to see the world before Kit's birth.

- **Birth.** Each household has one seeded day per year after spring. An adult aged 20–39 can welcome a child while awake at a covered home with hunger below 30, thirst below 36, no current dependent and a free neighbouring plot. This is a household model with one recorded parent. Births occur after everyone's actions. Each new person gets a permanent ID and a separate future plot, starting without the parent's memories, roof or skills.
- **Care.** A dependent travels, drinks and rests with the parent. Hunger rises by one every three hours. A hungry child can prompt a food trip. If the child needs at least 20 hunger relief and the adult can get below the hunger threshold on two thirds, the adult reserves a third of a real portion. They spend the following hour feeding the child. Losing the food claim yields nothing. No replacement caregiver is assigned on death.
- **Learning.** From four, a child can watch roofing or practice with a parent who built a roof. At twelve, independent travel and work begin. The child can use their own sightings and lessons.
- **Replay.** Reopening reconstructs births in journal order and checks parentage, plots, lessons and paired feeding records. A historical frame shows only people already born. The journal retains the dead.

### Shared care

`--shared-care` selects `frontier-14` for a new world. It extends [families and care](#families-and-care). Existing saves keep their rules. Compare the same seed with `--families` to see what happens when nobody can take over.

```powershell
dotnet test --no-build --filter-class '*SharedCareTests'
dotnet run --project src/Firmament.Host --no-build -- --shared-care --seed 1430 --ticks 754
```

To revisit [Iris at the river](ROADMAP.md#one-step-from-iris), use a fresh save name and a free port. Saving through the roof lesson can take several minutes.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new shared-care-1430 --shared-care --seed 1430 --ticks 3833 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open shared-care-1430 --port 51148
```

Open <http://127.0.0.1:51148/>, press `/` and find **Iris**. Choose **Taken in · H748**, then **Caregiver · Yara** to read the other account. Follow **Caring for · Iris**, return to the paused hour and search **Shared meals** for **H754**. The family record still links to **Parent · Zev**.

- **Encounter.** After deaths and before lessons or movement, a dependent without a living caregiver can be noticed on the same or an adjacent cell. The nearest available adult aged 18 or older spends the hour taking the child in. They must be awake, have no other dependent or reserved meal and stay below the hunger, thirst and fatigue thresholds this hour. The first eligible person in roster order wins ties. A missed encounter can happen again.
- **Cost.** The child travels with the new caregiver. Picking them up supplies no food and buys no extra time against starvation. The same portion, feeding hour and teaching rules apply until independence at twelve.
- **History.** Parentage stays fixed. Reopening rebuilds changes of caregiver from paired journal entries, checking each feeding and practice against the caregiver at that hour. Earlier visits show the relationship as it was then.

### Sharing the last portion

`--food-sharing` selects `frontier-15` for a new world. It includes [shared care](#shared-care). Run with `--shared-care` instead to compare the same contest without adult sharing.

```powershell
dotnet test --no-build --filter-class '*FoodSharingTests'
dotnet run --project src/Firmament.Host --no-build -- --food-sharing --seed 1430 --ticks 351
```

To [read both accounts](ROADMAP.md#the-last-pear), use a fresh name and a free port:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new food-sharing-1430 --food-sharing --seed 1430 --ticks 900 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open food-sharing-1430 --port 51149
```

Open <http://127.0.0.1:51149/>, press `/` and find **Bela**. Search her history for **Offered a share** at H350. Choose **Read Zev’s account**. Search his history for **H351**, then **H494** to see who got the next contested share.

- **Offer.** The original claim order decides who eats. Only the last winner can offer a third to an adult who missed out. Two thirds must bring the winner below 40 hunger. A dependent who needs a share gets it first. Both adults must be at least 18. The first hungry claimant in reach (same cell or one step away) accepts.
- **Handoff.** The grove loses one portion at harvest. Both people spend the following hour together. Needs still rise; the recipient gets 20 hunger relief. If either dies first, the share is lost.
- **Replay.** Both accounts identify the other person and the patch. Reopening checks the offer against the acceptance and the following hour's handoff. A checkpoint between the two hours resumes with the third already reserved.

### Food under shelter

`--food-storage` selects `frontier-16` for a new world. Use [food sharing](#sharing-the-last-portion) for the same seed without storage.

```powershell
dotnet test --no-build --filter-class '*FoodStorageTests'
dotnet run --project src/Firmament.Host --no-build -- --food-storage --seed 1430 --ticks 94
```

To [follow the two portions](ROADMAP.md#three-steps-from-home), use a fresh name and a free port:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new food-storage-1430 --food-storage --seed 1430 --ticks 900 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open food-storage-1430 --port 51151
```

Open <http://127.0.0.1:51151/>. Press `/`, find **Mara** and search her full history for **H48**. Use **Packed · H39** to see where the fruit came from. Search for **H78** to see who ate it. Return to the paused hour, find **Bram** and compare **H90** with **H94**.

- **Surplus.** The hour after a full meal in the Vale, an adult with a roof at home, no camp base and free hands can gather one extra portion. Hungry claimants go first. In birth order, gatherers take only what leaves at least one portion on the tree. Even an unsuccessful attempt costs an hour.
- **Trip.** The adult carries the fruit home on familiar ground. A trip for water can interrupt the walk. Putting the portion under the roof takes an hour. Only the person who put it there can retrieve it, and they must return home to eat. The usual one-third share for a dependent comes out of that meal.
- **Spoilage.** Fruit lasts 24 hours in hand. A roof extends that to 48 hours from picking unless the fruit was picked in summer. Losing the roof ruins stored food. Spoilage happens before anyone eats that hour.
- **Recovery.** The checkpoint records the patch, picking hour and, once home, storage hour. Reopening follows the journal from harvest through storage to consumption or loss. A missing portion, a second meal from the same stock or a mismatched checkpoint fails validation.

### The first fire

`--first-fire` selects `frontier-17` for a new world. It extends [food storage](#food-under-shelter). Compare the [two strikes](ROADMAP.md#the-last-bough) with the same observer or run headlessly:

```powershell
dotnet test --no-build --filter-class '*FireTests'
dotnet run --project src/Firmament.Host --no-build -- --first-fire --seed 1430 --ticks 32
dotnet run --project src/Firmament.Host --no-build -- --new first-fire-1429 --first-fire --seed 1429 --ticks 54 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open first-fire-1429 --port 51153
```

Use a fresh save name and free port. Open <http://127.0.0.1:51153/>. Choose **Cold ashes** in the field journal. Select **H40** to see Kira feed the flame, then **First fire** to see what had happened by that hour. **Return to paused** restores the complete account. Choose **H53** for the ashes.

- **Strike.** One fallen limb catches fire at a founding plot during the first three days. The seed determines the site and hour. It burns for four hours whether anyone sees it or not.
- **Witness.** An awake person on the same or an adjacent cell can see the flame. Someone who has seen it can try tending it from the next hour onward. An unseen fire leaves ashes but nobody gains a memory of it.
- **Tending.** With one or two hours of fuel left, an adult in reach can spend an hour adding one of the plot's loose boughs. Urgent needs, caring for a child, commitments to others and carrying loads can get in the way. The first bough adds four hours, making a second attempt unnecessary. A bough already gathered for construction is unavailable.
- **Recovery.** The clock determines burnout before decisions. The journal reconstructs the strike, each person's first sighting and every bough spent, then checks the fire and shelter stock against the checkpoint. The observer records how much loose wood was left when the fire went out.

### River journeys

`--river-journeys` selects `frontier-18` for a new world, including [the first fire](#the-first-fire). To compare [Dara and Pia](ROADMAP.md#beyond-the-last-bed), use a fresh save name and a free port:

```powershell
dotnet test --no-build --filter-class '*RiverJourneyTests'
dotnet run --project src/Firmament.Host --no-build -- --new river-1429 --river-journeys --seed 1429 --ticks 151 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open river-1429 --port 51154
```

Open <http://127.0.0.1:51154/>. Choose **Migration journal**, search for **Dara** and revisit **H114**. Follow **Departed** or **Stored** back to the original portion. Return to the paused hour and compare **H117** with **Pia** at **H151**.

- **Leaving home.** Adults willing to take a detour can spend an hour withdrawing a real portion under their own roof. They must be rested, have no dependent, have at least twelve hours of freshness left and have gone a week since their last trip ended. The portion lasts at most another day, never beyond its original deadline.
- **Walking.** Reach known fresh water, keep the bank on one side and inspect neighbouring ground one step at a time. The course records actual steps. Drink along the way, eat the packed meal once and rest at stone rings outside the Vale. A long bank, a lost bank or dwindling food can end the trip.
- **Moving.** A rest stop is not a new home. After the carried meal, travelers who see surplus fruit beside fresh water can join the ordinary harvest contest. The winner considers a base only after the claims resolve. The usual remaining food, water distance and home distance tests still apply.
- **Reopening.** Restore the withdrawn portion from the storage record, rebuild each course from the journal, and check each riverside stop against the known trail and fresh water. Observation never supplies a path.

### Teaching a river route

`--route-teaching` selects `frontier-19` for a new world. It includes [river journeys](#river-journeys). Use a fresh name and a free port to compare [two accounts of one tree](ROADMAP.md#the-same-tree-twice):

```powershell
dotnet test --no-build --filter-class '*RouteTeachingTests'
dotnet run --project src/Firmament.Host --no-build -- --new routes-1430 --route-teaching --seed 1430 --ticks 1552 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open routes-1430 --port 51155
```

Open <http://127.0.0.1:51155/>. In **Migration journal**, search for **Lio**. Revisit **H1024** and choose **Mara’s journey**. Return to the paused hour, then compare **H1153 · Lio** with **H1552 · Finn**. At each arrival, look for the student's own sighting under **Last seen**.

- **Meeting.** After returning home, an adult can spend an hour teaching an available adult on the same or an adjacent cell. The teacher must have walked the course, seen the wild tree and found fresh water nearby. The student must know the starting bank. Both spend the hour and gain fatigue.
- **Report.** Directions record the teacher, original departure, lesson hour, course and destination. They grant no sightings, trail or food. A student can follow the report on a first provisioned trip, even if they normally favour the shortest walk.
- **Checking.** At the reported bank the student checks the tree for themselves. Only an actual harvest can lead to adopting the bed. Reopening pairs both accounts, reconstructs the route from the teacher's journey at that hour and checks each step the student took.

### Carrying fire

`--embers` selects `frontier-20` for new worlds and includes [route teaching](#teaching-a-river-route). Use a fresh name and a free port:

```powershell
dotnet test --no-build --filter-class '*EmberTests'
dotnet run --project src/Firmament.Host --no-build -- --new embers-1453 --embers --seed 1453 --ticks 33 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open embers-1453 --port 51159
```

Open <http://127.0.0.1:51159/>. Choose **Fire journal** and revisit **H20 · Hale**. The ember link goes back to the pickup. Return to the paused hour to [compare Hale at 25 with Lio at 26](ROADMAP.md#two-embers-at-the-ford). Earlier pages show only what had happened by then.

- **Taking a stick.** An awake adult within one step of a visible fire can spend an hour lifting an ember to take back to a different bed. The source loses one hour of fuel and must have at least one left. A newly lit bough becomes available to other people the following hour.
- **Getting there.** The carrier follows known ground toward home or an adopted camp. Hunger, thirst and care can interrupt the walk. The stick goes cold before decisions eight hours after pickup. Reaching the bed still leaves an hour of work: lighting one loose bough buys four hours of fire. The same wood could have gone into the roof.
- **Reopening.** The journal ties each pickup to a particular fire, even if the same bed burns twice. Restore checks the source, destination, deadline, local fuel, carried embers and resulting hearths. `GET /api/fire` returns the personal accounts; the viewer adds the strike and each burnout from the selected hour's snapshot.

### Shared camp food

`--camp-stores` selects `frontier-21` for a new world, including [carrying fire](#carrying-fire). Use a fresh name and a free port:

```powershell
dotnet test --no-build --filter-class '*CampStoreTests'
dotnet run --project src/Firmament.Host --no-build -- --new stores-1427 --camp-stores --seed 1427 --ticks 236 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open stores-1427 --port 51161
```

Open <http://127.0.0.1:51161/>. In **Migration journal**, search for **H232 · Gwen**. Inspect the shared portion under **Current base**. Return to the paused hour and look up **H236 · Jori** for [the meal](ROADMAP.md#a-meal-under-joris-roof). Search for **Camp food spoiled** to find losses. At 192 Yara replaced a spoiled portion that same hour.

- **Stocking.** An adult standing at a roofed base can spend an hour picking fruit from the nearby tree for a single shared space. Meal claims resolve first. Only surplus beyond the last portion can go under the roof.
- **Eating.** The first hungry resident at the bed in decision order can take the portion. A caregiver can reserve a third for the next hour. Other claimants reconsider using their own sightings.
- **Loss and recovery.** The same expiry as [home storage](#food-under-shelter) applies: 48 hours from picking, or 24 in summer. Roof loss spoils the food before decisions. The portion stays with the bed if its contributor leaves. Reopening checks the contributor, camp, tree, pickup hour and use or loss against the journal.

### Begin a New Age

`--ages` selects `frontier-22`, including [shared camp food](#shared-camp-food). For a short extinction fixture, switch off regrowth and stop at the last death. Use a fresh save name and a free port:

```powershell
dotnet test --no-build --filter-class 'Firmament.Tests.AgeTests'
dotnet run --project src/Firmament.Host --no-build -- --new ages-1427 --ages --no-regrowth --seed 1427 --ticks 368 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open ages-1427 --port 51927
```

At <http://127.0.0.1:51927/>, open the field journal. The world can stay empty or keep aging. **Begin a New Age** advances it 1,000 years from the hour of the request and selects Aster. **End of age 1** returns to Dina at her last hour. Return to the paused world and expand **Observer’s camp records** to locate the stone rings. [See the two ages](ROADMAP.md#the-stones-dina-left).

- **Placement.** Sample one location per 512 × 512 square on the existing planet. A fresh bank must be at least 1,024 steps from prior homes and camps, with no previously recorded fruit patch within eight steps. Look for 30 wooded plots and at least six wild fruit trees within eight walking steps. Prefer more trees, then greater separation. If the survey finds no suitable bank, report it and leave the clock available. Each adult starts with a route from home to water. They must discover food, ruins and methods for themselves.
- **Time.** A year is 672 hours. Through `frontier-37`, advance the first empty year normally. By then stores have spoiled, fires are cold, roofs have weathered and regrowing patches have filled. The rest of the interval changes only the clock. From `frontier-38` onward the host advances the entire interval because distant herds and weather can still change. Revisit any intervening hour through `/api/history/{hour}`.
- **Recovery.** `POST /api/ages/1/begin` with `X-Observer: clock` names the age that ended. A living population or stale age returns `409`. The new-age journal records extinction, request and founding hours, bank and first founder ID. Named worlds archive the prior checkpoint and both journal cursors in `age_checkpoints` in the same transaction as the new checkpoint. One history batch spans the interval, retaining the actual hour of each incident. Reopening replays the recorded transitions and checks the full state and history. This can take longer as inhabited history grows.

### Population across generations

Run the fixed cohort from the repository root with the .NET 10 SDK:

```powershell
dotnet run --file tests/MeasurePopulation.cs -c Release
```

For the [housing comparison](ROADMAP.md#housing-and-population), run the same command once per mode, adding `-- councils`, `-- camp-families` or `-- inheritance` after `Release`. Run them in sequence so the file-based app can reuse its output directory. The last columns count camp births, people who reclaimed a home, claims directly from a parent, and coverings replaced on reclaimed frames. One person may repair repeatedly.

The ten independent `frontier-22` worlds use seeds 1421 through 1430, 30 founders each, regrowth on, no observer inputs and no new ages. Each runs 200 years (134,400 hours) in memory. The runner observes once at the end, then counts people alive at the closing hours of years 25, 50, 100 and 200 from recorded births and deaths. It reports the first camp adoption, distinct migrants, the last hour a roofer died, and how many deposits went to the busiest camp. Every deposited portion must be eaten, spoiled or still in stock.

“20+” counts people born during the run who reached the minimum age for a family day. “Parents” counts how many of them had a child. Founding kinship does not count as a birth. For this cohort the [results](ROADMAP.md#ten-valleys) measure replacement separately from survival.

### Making time for a family

Start a fresh world. Opening an existing save always uses its original rules.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new finn-1427 --family-days --seed 1427 --ticks 328 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open finn-1427 --port 5086 --paused
```

At <http://127.0.0.1:5086/> follow Finn. Open his history at H325. He goes for water at thirst 36, drinks at H326 and walks home at H327. Fen is born at H328. Compare `--boats` on the same seed: nobody has been born by then.

- `--family-days` (`frontier-47`) gives an eligible adult without a dependent a reason to postpone optional work. Promised meals, journeys, urgent needs, lessons, deliveries and shelter from dangerous weather still come first. They can drink early, use a meal stored at home or compete for fruit in sight. They must walk a familiar route and have time left for a free hour under a roof. A failed search for a plot is remembered for the rest of the day.
- `--households` (`frontier-48`) keeps the adjacent plots first. If all fail, a parent can reserve a site two steps away along familiar ground. The birth record identifies the route. Outside the valley the child knows those steps, with no copy of the parent's food memories, lessons or supplies.

An adult born during the run can also join a parent or former caregiver at a covered camp. They need an uncovered home, no other base or dependent, and time to spare. They can visit after waking next door or stay after personally winning a meal at the camp. To settle, they must see their relative there, see fruit remaining and know a route to fresh water within four steps. They keep their own plot. Look for the visit and adoption in the migration journal.

For a short comparison, run `--family-days` and `--households` on seed `1425` through H601. Under both rules Zev sets aside the hour. In the second world Kit has a plot beyond the pears. Revisit H600 to see the same camp before the birth.

### Count family days

Run the [50-year household study](ROADMAP.md#family-days) independently of the older population comparisons. The study compiles alongside the simulation and reads the end of each hour. It adds nothing to the save or journal.

```powershell
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
dotnet run --project tests/TimberStudy -c Release --no-build -- --families | ConvertFrom-Json
dotnet run --project tests/TimberStudy -c Release --no-build -- --family-days | ConvertFrom-Json
dotnet run --project tests/TimberStudy -c Release --no-build -- --households | ConvertFrom-Json
```

Each seed from `1421` to `1430` starts with 30 founders, regrowth and no interventions or new ages. The three runs compare `--boats`, `--family-days` and `--households`. An adult aged 20–39 has one day per year tied to their original home. Count a day if they are alive and eligible for at least one hour. `eligibleFounders` counts distinct founders who had such a day. `parentsBornHere` counts distinct people born during the study who subsequently had a child. `familyHours` counts hours deliberately set aside, and `twoSteps` counts births with a plot two steps from the birthplace.

For each adult and day, keep the furthest point reached **in one hour** in this sequence:

| Output | What stopped progress that hour |
|---|---|
| `Caring` | The adult already had a dependent. |
| `Away` | They were away from both their residence and any adopted camp. |
| `Busy` | They were there but asleep, arriving or doing other work. |
| `Uncovered` | They had a free hour there but lacked a usable roof. |
| `Needs` | Hunger was at least 30 or thirst at least 36. |
| `NoPlot` | No eligible plot within the allowed distance remained for the child's future home. |
| `Birth` | A child was born. The study checks the parent, day, child ID and hour against the population and birth journal. |

The order assigns one result even when several conditions fail. A day counted as `Busy` gives no assurance that the roof was intact. No part of the census changes what the adult tries to do.

### Growth across generations

Start a fresh world with `--generations` (`frontier-49`) or `--homesteads` (`frontier-50`). Saves keep their original rules. Compare both with `--households` (`frontier-48`).

**Generations.** The two banks still have 30 founders, including 14 pairs of parents and adult children. The younger adults and the two unpaired founders start aged 20–31. Each linked parent is 20–29 years older. Birth hours also influence aspirations, so the same seed can produce different ambitions. From age 20 through 43, each person has their usual family day and another half a year away. Each opportunity still requires a free hour under a usable roof, low hunger and thirst, a future plot and no current dependent. Raising one child to independence takes twelve years.

**Homesteads.** A rested adult without a base or a dependent can settle after winning a meal beyond the valley. They must remember an uncovered home, see food left and know fresh water within four steps. The round trip for water must be shorter than the walk home. The site must have a roof or enough materials and a way to learn or use the method. Settling takes an hour. At an open camp a fed, hydrated resident can spend a separate hour studying paired forks or a surviving beam. They still have to gather or haul the wood and build.

To follow Sela, run these commands with an unused save name after [building the observer and host](#run-alder-vale):

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new sela-1424 --homesteads --seed 1424 --ticks 593 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open sela-1424 --port 51978 --paused
```

Open <http://127.0.0.1:51978/>. Find Sela and revisit her lesson at H584. The two forks are present. The beam goes up at H586. She stops for sleep and water before laying the roof at H593.

**Repeat the study.** Each run covers seeds `1421`–`1430` for 100 years with regrowth, no interventions and no new ages. The census includes extinct worlds. Allow time for long histories in growing valleys.

```powershell
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
foreach ($rules in 'frontier-48', 'frontier-49', 'frontier-50') {
    dotnet run --project tests/TimberStudy -c Release --no-build -- --growth $rules |
        ConvertFrom-Json | Sort-Object seed | ConvertTo-Json -Depth 5
}
```

- `peak` is the highest living population at any hour, including founding. The census gives current population at 20-year intervals and at years 25 and 50. Births, deaths, locally born parents and disaster losses of camp roofs are cumulative.
- Compare successive 20-year counts, starting at 30. Subtract the previous `adultDays` and `suppliedDays` totals. Each 24 hours, count each living adult (18+) seen during that period once. A supplied day requires at least one hour with hunger below 30 and thirst below 36 while under a roof at the adult's residence or adopted camp. Flag periods when more than half of adult-days qualify. This measures access to necessities; it cannot establish a lasting surplus or attribute a decline to a storm.
- `inhabited` counts usable camps with a living resident at that hour. `edge` is the greatest grid distance from the valley to one of them. `generations` counts distinct sites outside the valley that sustained continuous occupancy for at least 20 years with a birth under that roof during the same stay. The count includes sites lost later. Residents can hand off a bed; an empty hour or a ruin breaks the run.

### Founding journeys

`--branches` (`frontier-51`) includes the [household rules](#growth-across-generations). Start with an unused save name. This example saves every hour for nearly 15 years before opening the observer.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new ivo-1423 --branches --seed 1423 --ticks 9813 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open ivo-1423 --port 51979 --paused
```

Open <http://127.0.0.1:51979/>. In **Settlements**, search for `43, 10`. Under **Founding journeys** follow **Source camp** twice. Follow **Founded from here** back through `(51, 15)` to `(43, 10)`. Revisit **Departed** at H9793 to see Ivo leave. The links describe who founded each site. The resident list and the state of the roof describe the hour you're looking at.

- **Leaving.** Once a camp is a week old, a rested adult under its roof can organize a move if another adult resident is visible and staying. A builder waking nearby can walk over to check supplies. A household can take a well-fed dependent. Two free adults can travel together if they have enough food and neither remembers a refusal from the other. At least one traveller must know how to build a roof.
- **Packing.** Meal claims come first. Each adult needs a portion. Picking must leave fruit behind. The camp may contribute one stored portion if another remains. Packing it for the road ends the roof's protection; the original harvest hour still determines spoilage. Companions eat before the older ration spoils.
- **On foot.** A traveller looking for a new home can spend an hour filling a skin beside fresh water. It holds one drink. A party leaving camp follows the bank when possible and favours unfamiliar ground. It can still turn back for hunger, thirst, fatigue, blocked terrain or the 48-hour search limit.
- **Staying.** A new branch requires a fresh site at least ten grid steps from departure, outside the valley, clear of existing camps within sight. A traveller must win a meal, see food left and know a route to fresh water within four steps. A failed search creates no founding link. A camp that completes a roof gains a season between visits before falling to ruin. Residents remember their own roof for that long. A disaster can still destroy it.

Build `tests/TimberStudy` [as above](#growth-across-generations), then compare the same ten seeds. Omit `--years` for a century.

```powershell
foreach ($rules in 'frontier-50', 'frontier-51') {
    dotnet run --project tests/TimberStudy -c Release --no-build -- --growth $rules --years 50 |
        ConvertFrom-Json | Sort-Object seed | ConvertTo-Json -Depth 7
}
```

`branchesFounded` counts new sites with a recorded source. `branchesInhabited` counts those with residents now. For `chainNow` and `longestChain`, count sites, including the first settlement. Every link must be inhabited at the same hour. `firstThree` gives the earliest witness; `longestThreeHours` measures uninterrupted overlap for three linked sites. Reoccupation preserves the founding record but restarts the clock. Earlier rules recorded no such links, so compare overall occupancy, distance and births across versions.

### Exploring for curiosity

`--curiosity` (`frontier-52`) includes the [branching rules](#founding-journeys). To follow Mara on her way home, use an unused save name after [building the observer and host](#run-alder-vale).

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new mara-1421 --curiosity --seed 1421 --ticks 208 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open mara-1421 --port 51982 --paused
```

At <http://127.0.0.1:51982/>, find Mara. **Turned home** revisits H192 and **Departure** revisits H120. **Return to paused** brings you back to H208. Her journal records the first step beyond her own trail, the meals she won and the reason she turned. Someone else may already know every inch of the place.

- **Leaving.** An adult who wants to explore or remembers a question about a riverbank can go alone. They need a free hour, low hunger, thirst and fatigue, no dependent and no remembered shortage. They wait through family day. They can pack at their own bed, at a shared roof where they live or after a meal in the valley. Other meals and earlier packing claims come first. Picking one portion must leave at least one behind. The usual fourteen days between treks still apply.
- **Walking.** The explorer heads for known fresh water. A full skin can tip the choice toward an unfamiliar step away from a bank. Once on new ground they prefer to keep water close. They see only adjacent terrain, drink from the skin once per fill and rest beside fresh water. After eating the ration, they can compete for another meal when they see at least two portions. A contested meal can end the trip.
- **Returning or staying.** Food, water, fatigue, bad weather, a blocked path or three days out can turn them back. They follow known ground to the bed they left, even if they packed elsewhere. At least 24 grid steps from that bed, an outward meal can lead to a move under the [homestead rules](#growth-across-generations). A roof at home is still a reason to come back.

Build `tests/TimberStudy` as above. Compare the same seeds, including the valleys where few people leave.

```powershell
foreach ($rules in 'frontier-51', 'frontier-52') {
    dotnet run --project tests/TimberStudy -c Release --no-build -- --growth $rules --years 50 |
        ConvertFrom-Json | Sort-Object seed | ConvertTo-Json -Depth 7
}
```

`ground` counts distinct cells outside the valley in everyone's recorded trails, including those of people who died. `furthest` is the greatest grid distance of those cells from the valley. `edge` measures currently inhabited camps. For the share of time spent hungry, divide `hungryHours` by `livingHours` across all people, including children. `hunger` still counts deaths from hunger.

Under `exploration`, `departures` counts successful starts of solo curiosity trips. `discoveries` counts trips adding at least one new cell to the traveller's trail. `distant` counts trips reaching at least 24 grid steps from their bed. `meals` counts successful fruit claims along the way, in either direction. Each departure has one outcome at the census: `returns`, `settled`, `interrupted`, `died` or still `away`. [See the fifty-year comparison](ROADMAP.md#the-walk-mara-took).

### From the valley to the sea

After [building the observer and host](#run-alder-vale), join Lio and Rae on the water:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --ocean-passages --seed 1430 --watch-from 15750 --port 51991
```

Open <http://127.0.0.1:51991/?person=11>. **Planned crossing** revisits H15614. Return to the paused hour, choose **Historical** and resume. At H15978 the crew steps onto land. Look for `(2157, 7)` in **Settlements** after H15981. To open directly on the first harvest and vote, use `--watch-from 16010`.

**The Other Shore.** At H16010 open **Settlements → The Other Shore → Lio and Rae**. Follow **Boarded** to H15631. **Back to chapter** reopens the same account, even though the port doesn't exist yet at the hour you're visiting. Follow Rae to the first roof at H15985, then read the council vote at H16005. **Return to paused** brings you back to H16010 if the clock is still paused.

`GET /api/ports?through=16010` joins the navigator's decisions to the first recorded milestones at each landing through that hour. A port needs a `FoundedPort` record. A pair arriving overland or a crew turning back after landfall doesn't qualify. The resident count belongs to the hour you opened the chapter.

`--watch-from H` plays every hour of a temporary world from its seed before starting the paused observer. The history is available while the host runs. Closing the host discards this run. The option cannot be combined with `--new`, `--open` or `--ticks`. For a lasting world use `--new` and [save and resume](#save-and-resume). A `?person=ID` link selects and follows an existing person on this device. The link has no effect on the clock or anyone's decisions.

The six selectors are cumulative. Saved worlds keep the rules they started under.

| Selector | What changes |
|---|---|
| `--outposts` · 53 | A builder looking for a home can spend an hour digging near food when fresh water is too far away. A dry hole costs the same work. People remember wells they see. A standalone well has no residents and can outlast the bed beside it. |
| `--caravans` · 54 | People can dry a spare portion for fourteen days from harvest and carry three portions and three drinks. A trained horse raises each limit to five and lets a caregiver bring a dependent. A traveller can plant a portion at a wet stop, wait 24 hours for the first two portions, then compete to harvest them. Without regrowth there is no orchard. |
| `--trade-routes` · 55 | A traveller who adopts a bed records the steps walked. A pupil can learn that route without seeing its food or water. A resident can carry dried food back to a staffed source camp to barter for a spare pole. The seller can refuse. A return journey follows the same steps home. |
| `--seafaring` · 56 | An experienced navigator can recruit a second adult at a crowded salt shore. Two adults relying on one shared bed and a single patch are one reason to leave. The crew needs fresh water, a hull or local materials, two meals and planting seed. Other meal claims come first. A failed crossing can cost the supplies and send both people back. |
| `--homelands` · 57 | A departing resident can learn a local rule from a keeper's tally. People can bring it to a different camp, vote against the local majority and teach their children. A disputed claim during a witnessed shortage can make the keeper look for room elsewhere. |
| `--ocean-passages` · 58 | A navigator with three successful practice voyages, a crew with building knowledge and a second supply of driftwood can fit a larger rig. Filling the casks takes twelve more hours. Each sailor has 96 drinks. The crew can share a fish, shelter through storms, lose the sail in a hurricane and keep dry planting seed for two years. |

**Land routes.** The first bearing comes from a remembered journey or a personal choice. Each step considers adjacent land and the traveller's own trail. A caravan generally looks for a bed at least 100 grid steps from departure, 150 with a horse. A salt shore can end the search sooner. They can run short of food or water, or give up after three weeks. A child moving with a caregiver can have a new plot reserved beside the bed. The original home still determines family days and lifespan.

**Sea routes.** Ships hold a straight bearing. A larger rig can cross four water cells in an hour, checking each in order. A damaged hull can cover two. The crew keeps water for the return, takes no salt water aboard for drinking and checks the far shore for a source, food or a viable planting, and two free plots. A successful landing starts new walking trails. The sea never becomes a walking route. The old [solo boats](#families-on-the-move) still fish and carry cargo.

**Repeat the study.** Build `tests/TimberStudy` in Release as for [growth across generations](#growth-across-generations). Choose one seed, rules `frontier-52` or later and a duration from 1 to 500 years. The runner simulates 672 hours per year in memory, with regrowth and no interventions. It never starts a new age. Only this disposable census releases each hour's journal entries after counting them. It keeps the first witnesses and resource records. The regular host retains the full journal for replay. Growing populations still take longer to simulate.

```powershell
foreach ($rules in 'frontier-52', 'frontier-58') {
    dotnet run --project tests/TimberStudy -c Release --no-build -- --continent $rules --seed 1430 --years 50 |
        ConvertFrom-Json | ConvertTo-Json -Depth 8
}
```

`reach` is the greatest grid distance beyond the valley at which someone stood on land. `edge` uses occupied camps at the census. `coastalCamps` counts those beside salt water. `voyages` and `landings` count crews once, including failed attempts to settle. `ports` counts sites founded across the sea, `inhabitedPorts` counts those still occupied and `portBirths` counts births there. `first` gives the earliest witness to each recorded action. The [roadmap](ROADMAP.md#two-votes-across-the-sea) compares the outcomes.

### A village at the river mouth

After [building the observer and host](#run-alder-vale), open a disposable world with 250 founders:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --coastal-founders --seed 1551 --paused --port 51982
```

At <http://127.0.0.1:51982/> the map opens on the founding homes. Select a group or spread two fingers to see individual foragers. Pinch to zoom out. **Fit founding homes** or `Home` returns to the original plots even after people move away. A group count includes people where they are now. The founding view can leave distant travellers off screen.

`--coastal-founders` (`frontier-59`) keeps the ocean passage rules and changes the initial settlement. The seed determines the population (100–250) and the river mouth. The survey follows freshwater channels to the existing salt shore, preferring temperate latitudes. It requires a connected stretch of dry land, at least six shoreline homes, and a rectangle around the plots at least three times the area of the old 28 × 18 valley. The rectangle includes gaps and water.

Founders are independent adults aged 20–29. They start without parent links or completed roofs. Each knows a walk of at most ten steps to a drinking bank and at most seven to a pear grove. The village groves start with six portions and renew one every five hours before seasonal effects. `--no-regrowth` disables renewal. Later births and **Begin a New Age** keep their existing rules. Older saves keep their original founders.

For [the first-year comparison](ROADMAP.md#the-first-hundred-and-the-first-250), use seeds `1667`, `1432` and `1551` with regrowth and no interventions. Run this after building `tests/TimberStudy` in Release:

```powershell
foreach ($seed in 1667, 1432, 1551) {
    dotnet run --project tests/TimberStudy -c Release --no-build -- --continent frontier-59 --seed $seed --years 1 |
        ConvertFrom-Json | ForEach-Object { $_.census[-1] | Select-Object year, living, births, hunger }
}
```

The continental census still measures `reach` and `edge` relative to inland Alder Vale. A distant starting coast contributes to both distances before anyone has travelled far.

The browser requests `/api/map?person=ID`. Its first response includes the map tables, the selected account with up to six incidents, and the latest news. Each subsequent request includes `from` set to the URL-encoded `update.revision`. The host keeps two recent table revisions. A known revision gets changed rows and additions, including movement and needs. A missing or expired revision gets complete tables (`update.from` is `null`). Choosing someone else retrieves that person's current account, including their own sightings and routes.

The browser sends the last `ETag` in `If-None-Match` for the same selection. A matching tag returns `304` without a body. Changing the hour, pace, clock mode, failure state, selection or host invalidates it. A private proxy must forward query strings, `Accept-Encoding` and `If-None-Match`. `/api/world` retains the whole journal. `/api/world?recent=true&compact=true` remains available for comparisons.

The compact map sends each explorer's `trailLength`. Ordinary recent snapshots, history and saves retain the trail coordinates. The browser builds the camp list when opened and groups names by site in one pass. To compare transfers on the same frame, run `--rack-study --seed 2190 --watch-from 16220` and request `/api/world?recent=true` with and without `&compact=true`. With gzip, the 479-person frame fell from 2,079,624 to 795,076 bytes. In Chrome at a simulated 10 Mbps and 60 ms latency, the median time to fetch and parse the frame fell from 1.65 s to 0.84 s across three paired reads.

### A resident on the road

`--trade-stops` (`frontier-60`) keeps the coastal start. When leaving a roofed, active camp, a traveller can mark the last place on the road where they saw another adult resident at home. A lesson carries the mapper’s original sighting hour. The recipient learns the route without learning the present supply of food, water or timber.

For one year (672 hours) from the sighting, an eligible buyer can try the marked stop. Through `frontier-59`, buyers used the settlement’s recorded origin and walked to the far end. The new rule follows the mapped steps only as far as the sighting. The buyer still needs surplus food, a willing seller and a spare pole. A refusal or a missed visit starts the return trip.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --trade-stops --seed 1432 --watch-from 872 --port 51982
```

[Follow Bela Cove](http://127.0.0.1:51982/?person=56). **Trading caravan** shows two steps left. **Remembered road** links to the sighting at hour 407. Resume to see how long a two-step errand takes when there is fruit to dry along the way.

### An hour at the market

`--caregiver-trade` (`frontier-61`) keeps the dated report and the original walking route. A visitor who sees a sleeping adult resident under a sound roof and finds nobody free can rest there once. Hunger and thirst must allow a second attempt, and the first dried portion must keep through the offer. Rest uses the same hour and fatigue recovery as a stop on the trail. The visitor checks again after resting. A spoken refusal ends the visit.

Residents without a dependent get the first chance to answer. A caregiver can answer only at home, with the child present and both able to spare the hour. A promised feeding, an urgent need, a carried ember or reaching the fatigue limit during barter rules out that caregiver. A sale still requires a spare pole, room for the food and a willing resident. The visitor carries the pole home. Local timber expeditions and the rules for taking a child on a journey are unchanged.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --caregiver-trade --seed 2172 --watch-from 696 --port 51985
```

[Follow Kira Reed](http://127.0.0.1:51985/?person=10) and open **Waited for trade · H692**. The link jumps to the buyer’s account. For an unsuccessful visit, run the same command with `--seed 1432 --watch-from 889` on port `51986` and [follow Bela Cove](http://127.0.0.1:51986/?person=56). **Missed visit · H886** explains what she found. A visitor can see a damaged roof or an empty camp. The observer can separately inspect the resident’s plans and family. A seller’s explicit refusal stays in the two accounts of the offer.

### Compare trade and care

Build the separate headless census from the repository root. These commands reproduce the [recorded comparisons](ROADMAP.md#an-hour-before-the-offer) without opening a save.

```powershell
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
foreach ($years in 3, 10) {
    $seeds = @(1432, 1551, 1667, 2172)
    if ($years -eq 10) { $seeds += 1421..1430 }
    foreach ($seed in $seeds) {
        foreach ($rules in 'frontier-60', 'frontier-61') {
            dotnet run --project tests/TimberStudy -c Release --no-build -- --trade-care $rules --seed $seed --years $years
        }
    }
}
```

`--trade-care` accepts `frontier-60` or later and 1–500 years. Each line describes one run. A trade departure is the first packing hour. A missed visit ends without a bargain; an explicit refusal counts once on the buyer’s side. A sale and a return carrying the pole are separate events. `repeatTrips` counts further returns with a pole between the same ordered pair of camps. Local timber barter is excluded.

At the end of each hour the census counts living dependents under twelve and how many have hunger at least 40. Divide the sum of `hungryDependentHours` by the sum of `dependentHours` across the selected runs to obtain the fraction of time hungry. `feedings` counts hours adults spent feeding children. A child who starves contributes a death, with no further living hours. The same seed can produce different households once decisions diverge.

### Work for a meal

`--livelihoods` selects `frontier-62`. `--neighbor-meals` adds a way to feed a child who has lost a caregiver (`frontier-63`). `--return-markets` adds a buyer's memory of a successful purchase (`frontier-64`). `--travel-rations` includes all three and lets migrating households pack fruit preserved at camp (`frontier-65`). Use a disposable world. The default and the rules attached to earlier saves stay the same.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --travel-rations --seed 1551 --watch-from 461
```

Select Cora Reed. Under **Fruit drying**, follow her lesson at H348, Yara Reed's earlier work at H326 and Cora's job at H460. Follow the two portions back to Ana. Cora eats at H461. For the failed history, add `--no-regrowth`.

For a wage shared with a child, start `--return-markets --seed 1551 --watch-from 348`. Oren Brook learns from Bram Ash at H316, works at H346, eats at H347 and feeds Dev at H348. To see a neighbor help a child, start `--neighbor-meals --seed 1429 --watch-from 736` and follow Indra back to H731.

**The agreement.** A resident who has practiced provisioning enough to teach it can dry fruit for the camp. A drying lesson also qualifies a resident to try. After travel and other appointments are settled, an independent resident with hunger 20–38 can spend an hour working under a covered roof. Residents near the hunger threshold and their hungry dependents take priority. The worker takes the earliest-expiring portion as pay only if somebody else supplied it and it will last through the next hour. A different, fresh portion must remain to dry. The camp can use the work space once that hour.

Drying uses the caravan rule: the fruit keeps for fourteen days **from harvest**. The shelf is sorted again by expiry. The worker eats the wage during the next hour and can set aside a third for a dependent. The incident keeps both portions, their suppliers, and the teacher and pupil when present. A practiced preserver can take one free resident as an apprentice. Both spend the hour. A pupil needs one paid job of their own to teach; a self-taught preserver needs two. A worker reaching hunger 40 at the camp with fewer than two portions records the shortage and makes an ordinary meal decision.

**Neighbor meals.** A resident who wins an ordinary camp portion can set aside one third for a hungry child within one step whose caregiver has died. The resident's own dependent has first claim. The portion must last through the next hour. Each child can receive one promise per hour. Death and adoption are checked before delivery. A successful handoff spends the giver's hour and identifies both people. It leaves the child's caregiver record alone.

**Return markets.** A buyer remembers the hour of their last purchase on that road. For one year that visit can justify a return after the original report expires. A pupil inherits the map and the original sighting. Starting with `frontier-62`, a dependent can learn a road only from their caregiver so that both stay in place for the lesson. The buyer still needs time, supplies and space for timber. A seller may be absent, out of stock or unwilling to part with the last pole.

**Travel rations.** A traveler checks how long a portion will last outside the shelter. Fresh fruit loses the roof's protection. Dried fruit keeps its original harvest date and fourteen-day limit. Packing happens after meals and farm work. If a farmer sows the only spare portion, the traveler stays home.

After building `tests/TimberStudy` as above, run these checks without opening a save:

```powershell
$study = 'tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll'
foreach ($seed in 1422, 1551, 1667, 2172) {
    dotnet $study --livelihoods frontier-65 --seed $seed --years 2
}
foreach ($seed in (1421..1430) + @(1432, 1551, 1667, 2172)) {
    dotnet $study --trade-care frontier-65 --seed $seed --years 10
}
foreach ($seed in 1422, 1426) {
    dotnet $study --continent frontier-58 --seed $seed --years 151
}
dotnet $study --continent frontier-65 --seed 1667 --years 30
```

`--livelihoods` counts paid jobs and actual meals separately. `successors` counts distinct pupils who later did paid work. `handoff` is the first such job with the teacher away or dead. `learnedOnly` identifies a pupil who qualified through the lesson before becoming a practiced provisioner. `shortfalls` counts observed shortages at mealtime. The trade census also reports `storedAtHome` when the buyer puts the imported pole in the original camp's woodpile and `neighborMeals` when the child eats. `feedings` counts ordinary caregiver handoffs.

The continental census reports surviving founders and cumulative `localSuccessors`: people who turn eighteen while based at a usable camp where both they and their parent were born. The `successors` list gives the family's names, site and hours. A site can stand vacant between generations.

### Two portions on one pole

`--drying-racks` selects `frontier-66`. After [restoring and building the observer](#run-alder-vale), open a temporary replay:

```powershell
dotnet build -c Release --no-restore -warnaserror
dotnet run --project src/Firmament.Host -c Release --no-build -- --drying-racks --seed 2201 --watch-from 943
```

Select **Bela Cove**. In **Fruit drying**, follow the second portion back to Ana Briar's harvest at H937. In **Making drying racks**, compare Bram's lesson at H274 with Bela's own rack at H763. The migration journal records split poles, successful builds, lessons and losses. Try seed `2175` at H461 to see a second attempt.

After travel and paid drying are settled, a free adult resident below 20 hunger can spend an hour on a rack if two fresh portions and a spare pole are under the roof. An inventor needs a shelter lesson and paid drying experience. Someone who helped build a rack can use the method directly. A practiced builder braces the pole. A novice splits it and learns to brace the next one. Each attempt consumes the spare and leaves the roof pole alone. One free adult resident can spend the same hour helping on a successful build and carry that method to another camp.

The ordinary wage and meal priorities still apply. With two fresh portions left after payment, a rack dries both in one hour. Each keeps for fourteen days from its own harvest. A single portion dries by hand. A rack breaks after its second double load or is lost when the camp falls to ruin.

### The missing roof pole

Run the [paired comparison](ROADMAP.md#both-poles-went-to-the-roof) from the repository root:

```powershell
dotnet run -c Release --file tests/MeasureRackSupply.cs
```

The study follows Ari's camp on `2175` under `frontier-66` from the H1341 break through H6720. It restores a second world at H3558, checks Yara's location and the tree she cut, then clears only the pole she is carrying. The felling and return journey stand. Yara can choose another action at H3559 and all later deliveries are possible. Both worlds stay in memory. The altered history cannot be reopened as an ordinary save.

The uninterrupted run and a restored control agreed on 713,305 events. Two runs with the same omission agreed on 709,368. The roof came back 211 hours later without Yara's delivery. Neither camp history produced another spare.

### The brace Kira copied

After [building the observer](#run-alder-vale), start a temporary world paused just after the second rack breaks:

```powershell
dotnet build -c Release --no-restore -warnaserror
dotnet run --project src/Firmament.Host -c Release --no-build -- --rack-study --seed 2190 --watch-from 1488 --port 5687
```

Open [Kira Brook's journal](http://127.0.0.1:5687/?person=130). Under **Making drying racks**, visit **Studied the rack’s brace** at H283, then return to H1488. Try **My latest rack** at H687 and **Rack by Dara Brook** at H186. The last link selects Dara. The [two histories](ROADMAP.md#the-brace-kira-copied) differ by one rack at H282.

`--rack-study` selects `frontier-67`. A free adult resident who knows how a roof works and has hunger below 20 can spend an hour examining an intact rack at their own covered bed. Paid drying and construction take priority. Study occupies the shared frame and costs one extra fatigue point. It uses no wood, food or rack wear. The resident can then brace a spare pole under the usual conditions and teach a helper. The observer keeps the maker and build hour so the source remains traceable even after the rack disappears.

Run `dotnet test -c Release --no-build --filter-class '*DryingRackTests'` for the worked examples, including the replay with Dara's rack removed.

### The pear and the goat

After [building the observer](#run-alder-vale), replay the [first winter on seed 2326](ROADMAP.md#the-pear-and-the-goat):

```powershell
dotnet build -c Release --no-restore -warnaserror
dotnet test -c Release --no-build --filter-class '*PotteryTests'
dotnet run --project src/Firmament.Host -c Release --no-build -- --pottery --seed 2326 --watch-from 671 --port 5687
```

Open [Rae Pike's journal](http://127.0.0.1:5687/?person=77). On a phone, tap **Field journal**. In **Search full history**, search for `H445` and choose **Sealed food in a pot**. The camp shelf links to the clay, the firing, Una's delivery at H441 and Wren's harvest at H439. Return to H671. Under **Settlements**, find `15091, -7631`, open **Settlement history** and search for `H638`. Follow the vote and the break. In Alba 3's history, H639 records the share she received.

`--pottery` selects `frontier-68`. After paid drying and rack work, a free adult at a covered camp can shape clay from a local freshwater bank. Shaping, firing and sealing each take a work hour. The clay must dry for a full intervening hour. The maker lights shavings by friction and burns a spare pole in a pit. This firing leaves no lasting hearth. A roof due for renewal takes priority.

One vessel holds one fresh spare from the shelf. Its fourteen days run from harvest. The sealed food stays at camp, separate from wages, fodder, seed and travel supplies. When the shelf is empty, a hungry resident can request it. Outside winter, visible fruit within reach takes priority. The usual claim and council rules decide who may open the pot. A refusal leaves it intact. Opening, expiry or loss of cover breaks it. The paired test removes just the empty vessel in memory after H444.

### The potter's wage

After [building the observer](#run-alder-vale), replay [Tavi's working day](ROADMAP.md#the-potters-wage):

```powershell
dotnet build -c Release --no-restore -warnaserror
dotnet test -c Release --no-build --filter-class '*WorkshopTests'
dotnet run --project src/Firmament.Host -c Release --no-build -- --workshops --seed 2326 --watch-from 627 --port 5689
```

Open [Tavi Cove's journal](http://127.0.0.1:5689/?person=49). On a phone, tap **Field journal**. At H627 Tavi has just opened the pot. In **Search full history**, search for `H437` and choose **Sealed food in a pot**. The camp shelf links to the workshop, earlier firing, clay, wage, fuel and fruit. **Potter’s wage** takes you to the supplier. **Follow Tavi Cove’s wage** takes you to H429, when Tavi ate it.

`--workshops` selects `frontier-69`. A resident who has fired a pot can spend an hour preparing a bench and pit at a covered camp. Digging and carrying clay from a local freshwater bank takes another hour. The bench holds one load for any experienced resident. A ruined camp loses the workshop. Household pottery remains available.

After drying and rack work, a free potter at home with hunger 20–38 can start work if the camp has no pot, a spare pole and at least two portions on the shelf. A roof due for renewal or a resident or dependent due a meal takes priority. At each step the potter checks that someone else has contributed a portion that will keep through the next hour and that fresh fruit will remain. Shaping takes the clay and the earliest expiring eligible wage. The worker eats it the following hour while the pot dries. Firing and sealing still depend on the fuel and fruit available at the time.

### The bead and the unfired pot

`--copper` selects `frontier-71` for a new world. An existing save keeps its own rules. After [building the observer](#run-alder-vale), start a disposable, paused replay:

```powershell
dotnet build -c Release --no-restore -warnaserror
dotnet test -c Release --no-build --filter-class '*CopperTests'
dotnet run --project src/Firmament.Host -c Release --no-build -- --copper --seed 2326 --watch-from 1344 --port 5691
```

Open [Mara’s field journal](http://127.0.0.1:5691/?person=42). Under **At the firing pit**, follow **No metal** back to the streak at H1172, the dig at H1338, the delivery at H1343 or the tree cut at H1274. In [Dina’s journal](http://127.0.0.1:5691/?person=118), choose **My first bead** at H1254. Her lesson links to Cora’s first bead at H973. The camp shelf links to its latest firing. For an earlier one, search the maker’s full history for `smelted` or `no metal`.

**Local evidence.** Seed and cell determine the green streak, one to four loads and whether the rock yields a bead. A free adult with a camp can examine a streak underfoot within four steps of home, or one beside the workshop. Each person remembers one site. They can walk back from the workshop along a known route of at most four steps. Digging takes an hour, walking home costs one hour per step, and delivery takes another hour. Two workers can recall the same streak; the second may spend an hour discovering there is nothing left. A new age inherits the workings.

**Workshop time.** A successful pottery firing or a personal smelting lesson qualifies a maker. After drying, rack work and pottery, the pit can take one load and the spare pole for charcoal. A meal due or a roof due for renewal takes priority. Success leaves a bead, failure leaves no metal. Either costs the same hour and materials. A maker who has produced a bead can spend another hour with a free adult resident at the pit. Both give up the hour. The pupil needs a separate load and fuel to produce a bead.

**Matched pit activity.** The [scale study](#measure-population-scale) has a `copper` case. Run it from the repository root with `dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- copper 5`. For the [recorded comparison](ROADMAP.md#the-bead-and-the-unfired-pot), set `DOTNET_PROCESSOR_COUNT=2` and `DOTNET_TieredCompilation=0` for the process. Each case replays to H1342. For these synthetic timings only, both workshop roofs have the same maintenance date so repairs cannot take the second pole. Vary the loads ready for delivery: take Mara’s away, leave hers alone, or stage an additional load for Quin. The runner checks the delivery and firing counts, distinct pits and complete final snapshot against each case’s warm-up. These fixtures measure 24 simulation hours without persistence or rendering.

### The third portion

`--durable-tools` selects `frontier-72`. After [building the observer](#run-alder-vale), try a disposable world:

```powershell
dotnet build -c Release --no-restore -warnaserror
dotnet test -c Release --no-build --filter-class '*FieldBladeTests'
dotnet run --project src/Firmament.Host -c Release --no-build -- --durable-tools --seed 2326 --watch-from 2815 --port 5692
```

Open [Cora’s field journal](http://127.0.0.1:5692/?person=92). Under **Copper field blade**, follow the harvest to Kira’s work at H2777, the repair at H2313, the maker at H1444 and Dina’s bead at H1254. The camp shelf at `(15086, -7618)` links to the blade, its latest repair and its last use.

**Workshop and field.** Between sowing and the fourth hour, an adult who has smelted copper can spend a free workshop hour hammering one bead from the latest successful firing into a blade. The latest batch must have yielded metal at this workshop. Lessons, ready firings, urgent meals and roof maintenance have priority. A self-taught maker’s edge lasts two rows. A maker who learned smelting from someone else and then made a bead can work an edge that lasts four. When the edge dulls, a successful smelter can spend one hour reshaping it without new copper.

The grower uses one charge during the usual hour of tending. The row can ripen with one additional portion. Hand tending still works when nobody repairs the edge in time. The first frost, loss of cover and spoilage still cost the crop. Repairs do not change earlier harvest records.

**Matched field.** Run `dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- blade 3` with `DOTNET_PROCESSOR_COUNT=2` and `DOTNET_TieredCompilation=0`. One case removes the two loose beads at H1443; the other keeps them. Both time the next 24 hours and check ripe portions, blade use and an identical final snapshot including ordered incidents against each case’s warm-up.

### One more step in the snow

`--textiles` selects `frontier-73`. After the [Release build](#the-third-portion), run:

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --textiles --seed 2326 --watch-from 551 --port 5693
```

Open [Ari Pike’s journal](http://127.0.0.1:5693/?person=85). Under **Reed cloak**, follow the bank to the weaving hour and then to the timber trail. At H544, Ari has seven hours of insulation left. At H551 the last of the padding wears through.

A builder at a covered camp with an empty woodpile can cut reeds on a cool freshwater bank in winter. That costs one free hour and uses the same stand a boat builder needs. The bank takes a year to recover. Weaving and padding take another hour. The cloak cancels the extra fatigue of 24 hours of exposure to snow. Time under a roof preserves the padding. Ordinary exertion, thirst, hunger and the danger of frost to crops still apply.

### The pane that outlived three roofs

`--construction` selects `frontier-74`. Open [Tavi Cove’s journal](http://127.0.0.1:5694/?person=49), then **Settlements** and search for `15088, -7628`. Follow the two spare poles back to their trees. Revisit the pane at H694 and the seal at H716. For the broken pane, start at H2683.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --construction --seed 2326 --watch-from 716 --port 5694
```

A potter with a fired vessel at a riverside workshop moulds clay bricks and brings shells for lime. Firing the dry bricks costs a spare pole. One crushed brick and lime supply the cement. A roofer mixes it with gravel and fresh water, pours a footing and leaves it to set for 24 hours. The brick wall still has a gap under the eaves. Gathering sand and firing a pane costs another spare pole. The glass cools for 12 hours before fitting. The bank supplies local materials without tracking their depletion. Neither firing can consume the last pole reserved for the roof.

The seal improves sleep from twelve to sixteen fatigue recovered per hour starting the following hour. Renewal disturbs the seal. A roofer can refit the same pane; once the roof falls the glass must be made again. The wall survives until the camp falls to ruin.

### The last measure downstream

`--irrigation` selects `frontier-75`. Open [Mara Cove’s journal](http://127.0.0.1:5695/?person=42) and inspect `15088, -7628` in **Settlements**. Follow the water back to Tavi’s two hours of work upstream. Start at H235 and inspect `15088, -7627` for a canal that ran dry.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --irrigation --seed 2326 --watch-from 96 --port 5695
```

A resident can dig from a tended row to a nearby narrow river. Another worker can finish the bank. At noon the uppermost open canal draws first. A bend has two measures for fields, one in summer. Sand absorbs one. A watered row can yield one extra portion, and spare water can reach one tended row up to two plots downstream. Each cut serves one crop. A crop can still fail after the work is paid for.

### Three generations of seed

`--crop-selection` selects `frontier-76`. Open [Una Cove’s journal](http://127.0.0.1:5696/?person=50). In **Settlements** search for `30806, 4555`. Follow the seed kept at H409 and the canal opened at H439. Start at H504 to inspect the frost loss.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --crop-selection --seed 1430 --watch-from 457 --port 5696
```

One in eight ordinary sowings can produce paired fruit. After eating from their own row, a grower can spend an hour reserving one portion if at least two remain and nobody else at camp needs a meal. Another resident can plant that lot without spending a second portion. The trait adds one portion per crop. Keeping it again preserves the same advantage. Spacing, irrigation and blade work can each add their own yield. Frost or lost cover can destroy stored seed as well as a planted row. The camp retains its latest seed loss even when the observer follows someone else.

### A pear for the pack goat

`--livestock` selects `frontier-77`. Open [Bram Brook’s journal](http://127.0.0.1:5697/?person=121). In **Settlements** search for `15085, -7618`. The two portions arrived together. Follow the pack load back to the herd feeding. Start at H208 to see where the extra pear went.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --livestock --seed 2326 --watch-from 192 --port 5697
```

After a pair breeds, a fed herd of at least three can spare a buck to help with a trip to a neighboring fruit tree. The handler needs room for two portions and must see at least three on the tree. The trip costs one additional point of fatigue and one extra ration of browse. Meal claims settle first. If only two portions remain, the handler takes one and the buck comes back empty. If the region has no browse, the handler can still gather by hand.

### Back on the old foundations

`--reclamation` selects `frontier-78`. After the [Release build](#the-third-portion), open [Quin Pike’s journal](http://127.0.0.1:5698/?person=76). Search **Settlements** for `-30921, -5692`. The links show the original beam, collapse, clearance and new roof. On the local map a fallen frame shows timber among the stones. A visit alone cannot turn that timber into stock.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --reclamation --seed 2339 --watch-from 211 --port 5698
```

A camp’s posts, beam and unused gathered bough survive collapse as debris. Leaf coverings rot. A resident at the site can spend a free hour clearing it. A newcomer needs an uncovered home, nearby food and known water, a way to build and enough material to finish. A living owner or claimant, a burning hearth or someone already working there can prevent clearance. Clearing returns the wood once. The usual construction and repair hours still apply.

A waking adult without cover can also claim a vacant private hut within one step. A sound frame can be repaired. After at least a year vacant, an uncovered frame has to come down for fresh joints. A resident must know how to build before dismantling it. Family plots favor cleared former homes over fresh ground at the same distance of one step. The previous household keeps its place in the journal.

The scale check `work 1 frontier-78 2573 880 Born 2` spans Brin 5’s birth. The runner checks that the former holder died before a plot was reassigned. Its site and reuse counts cover all home assignments since founding. A camp clearance or a move into an inherited frame does not assign a new birth plot.

### The year of the clover

`--fertility` selects `frontier-79`, including reclamation. Open [Nell Hill’s journal](http://127.0.0.1:5699/?person=163). Search **Settlements** for `-30951, -5713`. Follow **Soil fertility** to the last ripe row, then revisit the clover sowing at H207 and the digging at H231. At `-30939, -5701`, trace the manure back to the herd feeding.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --fertility --seed 2339 --watch-from 267 --port 5699
```

Fertility belongs to the site. It starts at three and falls one point when a food crop ripens, even if the food later spoils. A row planted at one loses one potential portion. At zero, food planting waits. Crop selection, spacing, copper tools and irrigation still affect the harvest.

- **Fallow ground.** Each 72 hours without a crop restores one point, up to three. Count from the last picking or crop loss. Empty ground can recover while a home stands abandoned.
- **Manure.** A successful goat feeding supplies a single batch in the pen. After six hours a resident can spend an hour spreading it on thin or exhausted ground. A later feeding replaces any unused batch.
- **Rotation.** With a full shelf, no selected seed waiting and no ready manure, a resident can spend an hour sowing clover from one measure of regional forage. It occupies the row for at least 24 hours and produces no meals. A resident must spend a second hour digging it in. Frost, loss of cover or a destructive weather event can take the crop first.

Manure and clover each restore up to two points. To repeat the [timing comparison](ROADMAP.md#the-year-of-the-clover), use `work 3 frontier-79 2339 205 SowedClover 2` and `work 3 frontier-78 2339 205 SowedClover 0` in the [scale study](#measure-population-scale).

### Paired crop study

How much of the food grown in a row reaches a meal? Compare the [same ten coastal villages](docs/agriculture-census.jsonl) with and without sowing. The study starts two disposable `frontier-79` worlds per seed, with regrowth, no interventions and no new ages. It never opens a save. Only `TimberStudy` compiles the switch in `CanPlant`. The second run cannot start a row, so there is no field to tend, irrigate, rotate or select seed from. Boats and travellers’ orchards remain available. After the first different choice, residents can spend their time and food differently.

```powershell
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
node --test tests/TimberStudy/agriculture.test.mjs
$study = 'tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll'
$pairs = foreach ($seed in 9001..9010) {
    $pair = dotnet $study --agriculture frontier-79 --seed $seed --years 40
    if ($LASTEXITCODE -ne 0 -or $pair.Count -ne 2) { throw "Incomplete pair for $seed" }
    $pair | ConvertFrom-Json
}
$pairs | ForEach-Object {
    $c = $_.census[-1]
    [pscustomobject]@{
        Seed = $_.seed; Rows = $_.rows; Living = $c.living
        HungryPercent = 100 * $c.hungryHours / $c.personHours
        FromReserve = $c.sown; Ripe = $c.ripened; Eaten = $c.eaten; Lost = $c.lostRipe
    }
}
```

Choose a nonnegative seed and 1–500 years. Each line records one run (`rows: true` first). Read the final census or compare the same year in both runs. The study also samples years 4, 8, 12, 16, 25 and every 50 years up to the requested end. Counts accumulate from founding unless they describe the current population, occupied sites or food still on the row.

For [Nell’s harvest](ROADMAP.md#who-ate-the-harvest), use the command in [The year of the clover](#the-year-of-the-clover) with `--watch-from 304`. Follow Zev Marsh (person 234) at H124 and H267, then compare Nell’s loss at H304 with Ari’s and Rae’s meals at the same camp.

- **People.** Each person alive at the end of an hour adds one `personHours` and, at hunger 40 or above, one `hungryHours`. Divide within a world before averaging the ten percentages to weight seeds equally. `starved` counts deaths from hunger. `bornToNonFounders` counts births to a parent born during the run.
- **Work.** `seekingHours` counts time heading to a remembered fruit patch or checking it again. `pickingHours` covers direct meal claims, including contested ones, and picking extras for home, camp, a timber expedition or a boat. This excludes general scouting, packing for migration, hunting and the walk back. `fieldHours` covers sowing, tending, thinning, digging and opening canals, soil treatment, seed selection and harvest. It excludes toolmaking.
- **Rows.** `sown` spends one edible reserve portion per row. `replanted` spends a portion previously counted in `keptSeed`. A failed seedling produces nothing. Every ripe portion must be eaten, kept for seed, lost on the row or still standing. Loss includes frost and damage as well as spoilage. A child's share of a harvest is part of the same portion.
- **Other fruit.** Count one portion per recorded fruit meal, including stored fruit and rations, by its original patch: founding pear groves (`shoreFruit`), later wild patches (`wildFruit`) or planted orchards (`orchardFruit`). Animal foods are outside these counts. `storedLosses` counts personal provisions and ordinary camp stock lost, excluding sealed pots and travel rations.
- **Settlement.** `moves` counts a person's adoption of a different site since their last adoption. `sites` counts occupied camps at the census. `decadeSites` counts distinct sites that reached ten continuous years with a usable camp and at least one living resident naming it as home. Residents can change. A vacancy or ruin ends the stay. `longestStay` is in hours.

### A crop on the shelf

`--crop-storage` selects `frontier-80`. To follow [Dara and Dina](ROADMAP.md#the-portion-dina-earned), start a temporary world after building the observer and host:

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --crop-storage --seed 2339 --watch-from 650 --port 5700
```

Open [Dara Brook’s journal](http://127.0.0.1:5700/?person=124). In **Settlements**, find `-30935, -5694`, choose **Settlement history** and search for `Stored a crop`. The H149 entry links to the loss Dara witnessed, Dina’s sowing, the drying wage and the meal. Revisit H149 and check **Stores** at the same site. The link to the meal appears only once the meal has happened. Return to H650 to follow the portion stored at H413. For a loss, look at `-30931, -5695` and follow Pia’s H152 picking to H186.

- **Learning.** A grower present when a whole ripe row spoils remembers that hour. The same experience that prompts an earlier harvest now also lets that person store fruit at a covered camp where they live. They can pick from another grower's row. A missed loss, a frost or the sight of an empty field teaches nothing about storage.
- **Work.** One free hour moves one portion to the three-place shelf. Leave at least one portion on the row. A meal due at camp, a grower selecting paired seed, work already in progress, a full shelf or a pending gathering trip for this shelf takes priority. Storing a portion gives no meal or planting practice.
- **Age.** Fresh fruit keeps its ripening hour. On the shelf the limit is 48 hours from ripening, or 24 if picked in summer. Someone taking it on the road checks a 24-hour limit. A fresh portion must last through the next hour to be worth storing. Drying or sealing it extends the limit to 14 days from ripening. The journal identifies each portion by who stored it and when.

For the [paired comparison](ROADMAP.md#the-portion-dina-earned), build `TimberStudy` as in [Paired crop study](#paired-crop-study). Both runs can farm. The first uses `frontier-79`, the second `frontier-80`. Repeat with a different seed or 1–500 years.

```powershell
$study = 'tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll'
foreach ($seed in 9001..9010) {
    $pair = dotnet $study --crop-storage --seed $seed --years 40
    if ($LASTEXITCODE -ne 0 -or $pair.Count -ne 2) { throw "Incomplete pair for $seed" }
    $pair
}
```

Match `census` and `storage` entries by year. `eaten` counts portions eaten directly from the row. For the new rules, add `meals` and `trailMeals` from `storage` for all crop meals. `deposited` counts transfers, including portions later lost. Each one must end up in a meal, goat feed (`fodder`), another sowing (`resown`), a loss (`losses`) or the food still held (`pending`). A wage counts as food eaten only when the worker eats it. Count crop waste as `lostRipe` plus `losses`. The general `storedLosses` count already includes ordinary shelf losses, so adding it would count some portions twice. `fieldHours` includes the work of moving fruit to the shelf. The original seed patch stays on the record but receives no credit for feeding someone from a row.

For the seed comparison, follow Cora Cove (person 32) at `-30927, -5696`. The test `AnEarlierDepositCanLeaveTooLittleForSeedAfterTheFirstMeal` restores H280 and clears only Cora’s memory of the hour she witnessed spoilage. She keeps the habit of eating from the row first. For the winter comparison, restore H413 in memory and remove only the portion Dara stored at H413 from the reserve at `-30935, -5694`. Leave the labor spent, the rest of the shelf and the row unchanged. Advance both copies to H650 and compare Dara’s meal.

### Cai eats first

`--grower-first` selects `frontier-81`. To follow [Cai’s seed](ROADMAP.md#cai-eats-first), start a temporary world after [building the observer and host](#run-alder-vale):

```powershell
dotnet run --project src/Firmament.Host --no-build -- --grower-first --seed 2473 --watch-from 227 --port 5701
```

Open [Cai Reed’s journal](http://127.0.0.1:5701/?person=27). In **Settlements**, find `30468, -3430`, choose **Settlement history** and search for `off the shelf`. The H134 entry says why the row is waiting. Search for `paired` to follow the seed from H172 to the meals at H209, H211 and H227. For the same hours under the earlier rule, use `--crop-storage`.

- **Waiting.** Residents leave the last three portions off the shelf until the grower has eaten from the row. That covers one meal and the two portions needed to [keep seed](#three-generations-of-seed). With four portions, one can go on the shelf straight away. Anyone can still eat from the row.
- **When it ends.** Stop waiting once the grower has eaten, dies or moves away, once fewer than three portions remain or once the camp already has selected seed. There is no wait in winter, or in autumn for a grower who has learned not to sow then. A grower who doesn’t get hungry in time can lose the whole row.
- **Evidence.** The ripening entry names the grower if someone living there knows how to store crops. The rule adds no action code or save field.

For the [paired comparison](ROADMAP.md#cai-eats-first), build `TimberStudy` as in [Paired crop study](#paired-crop-study). The first run uses `frontier-80`, the second `frontier-81`.

```powershell
$study = 'tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll'
foreach ($seed in 9001..9020) {
    $pair = dotnet $study --grower-first --seed $seed --years 40
    if ($LASTEXITCODE -ne 0 -or $pair.Count -ne 2) { throw "Incomplete pair for $seed" }
    $pair
}
```

The fields and accounting are the same as in [A crop on the shelf](#a-crop-on-the-shelf). The [recorded censuses](docs/grower-first-census.jsonl) hold `frontier-81` for 9001–9010 and both rules for 9011–9020. The `frontier-80` runs for the first ten seeds are in the [earlier file](docs/crop-storage-census.jsonl).

For Cora Cove’s row on `2339`, see the test `CoraKeepsTheSeedThatAnEarlyDepositCostHer`. It restores H280 under `frontier-80` and changes only the rule. For a row that rots while it waits, see `AGrowerWhoNeverEatsFromTheRowCanLoseTheWholeCrop`.

### Founding parties and towns

After [building the observer and host](#run-alder-vale), start a temporary world:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --towns --seed 2339 --watch-from 1295
```

Open [Ari Pike’s journal](http://127.0.0.1:5080/?person=85). **Migration journal** records departures, setbacks and arrivals. **Settlements** links the source, the founders and the new address. Select a transport entry for the site’s own records, then select the worker to revisit the hour. On the local map, a stone apron marks the graded approach to a roof, timber spans mark actual crossings and a raised bin marks a granary.

Each selector includes the previous rows. The number is the saved rules version. A new world still has to discover, build and maintain its equipment. An existing save keeps its original rules.

| Selector | What people can do |
|---|---|
| `--granaries` · 83 | With a full shelf, a spare pole and provisioning experience, build a bin for twelve portions. Neighbors can contribute surplus and take meals. Food keeps its original age. Roof loss costs the contents. |
| `--bulk-preservation` · 84 | Spend an hour and one use of a drying rack on two to four portions. A practiced worker can teach another resident. Dried fruit lasts fourteen days from harvest. |
| `--freight` · 85 | Repeated deliveries give a practiced builder a reason to make wheels and fit an axle. A cart can bring two portions back from a nearby tree. A trained horse with feed can pull three. Hungry residents have first claim. The axle wears out after three loads. |
| `--roadworks` · 86 | Grade a busy approach, bridge a narrow channel with timber or build a sheltered waystation. A traveler crosses the deck and leaves it in separate hours. |
| `--founding-parties` · 87 | Report a bank reached on a known trail. At least three willing adults, including a builder, can pool dried food from neighboring bins. Leave a resident and a portion from each contributing bin behind. Caregivers bring dependents. Each newcomer walks the route and checks conditions on arrival. A party can disband, try a well or reclaim a vacant ruin. |
| `--towns` · 88 | Open meeting places, inspect nearby ruins, settle near stores, reserve plots along familiar paths and give neighbors time to repair a roof. Waste near a crowded drinking place can cost residents a day of extra fatigue. Clearing the site costs work and protects it for a week. |

**Reading the counts.** Residents belong to a particular shared bed. The nearby count estimates the population around a meeting place: assign each living person to the nearest active center within 24 grid steps of their home, breaking ties by founding date. Use the current base or claimed plot, and count dependents with a living caregiver. This is an observer convention. It gives nobody a census or a reason to migrate. Use the [recorded trials](ROADMAP.md#the-second-bank) to distinguish a founding journey from sustained town growth.

To repeat the founding-day measurement, run the following from the checkout. Replace `frontier-88` with `frontier-82` and the expected count `1` with `0` for the older rules. For the first day with twice as many synthetic founders, change `256` to `512`.

```powershell
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-88 2339 972 FoundedTown 1
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-88 2326 0 FoundedTown 0 256
```

### A wall between two homes

After the [Release build](#the-third-portion), start a disposable `frontier-89` world. Older worlds retain their recorded rules.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --modular-homes --seed 2339 --watch-from 104
```

Open [Cai Hill’s journal](http://127.0.0.1:5080/?person=177) and scroll to **Shelter at home**. Follow the shared wall back to H65. Ana Ash built it at the south edge of her plot. Return to H104 and follow the plan to H94. Cai had seen Ana finish the roof an hour earlier. Both residents spent H94 on the agreement. On Cai’s side the same wall runs along the north edge.

The builder needs a roofing lesson, an uncovered private plot and time free of care, hunger and other commitments. At home, compare finishing the existing frame or starting fresh, taking a nearby unclaimed frame, salvaging weathered timber on its old footing and extending against a willing neighbor’s wall. A live claim, a camp or a fire can rule out a vacant site. A shared wall keeps the original maker and hour. Neither household gives up a plot.

A plan includes the labor to gather or haul wood and to replace the roof a year later. It reserves no stock. Other builders can take the last pole. Compacting the footing, raising an earthen wall and leaving a doorway each take a working hour at the plot. A shared wall saves the second job. The usual posts, beam and leafy covering still require timber. With a sound roof and the three enclosure parts, rest at home recovers up to 14 fatigue an hour instead of 12. The covering wears out after a year; the earthen work stays. A builder favors a known road for the door and checks the far side of a newly claimed plot before laying a footing. Existing entrances rule out a wall on that edge. Walking routes across a town remain unchanged.

To measure the agreement and a first day with twice as many synthetic residents, run each workload after warm-up:

```powershell
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-89 2339 81 SharedWall 1
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-89 2326 0 PlannedHome 2 256
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-89 2326 0 PlannedHome 2 512
```

### After the roof wears out

`--aging-homes` selects `frontier-105`. An overnight stop still leaves a short-lived ring. Finishing a camp roof gives the frame three years from the last use, or five with a brace. Coverings last one year from installation, two with a brace and three with a door. Walls crumble after a further year beyond the corresponding roof lifespan, counted from the last use. Storms can still strip a roof early. Losing the walls also loses the door. Only the surviving timbers can be recovered at collapse.

Private plots count vacancy from the last occupant’s death or the release of a claim when settling overseas. A living claimant keeps the frame while travelling. A footing can outlast its walls. Earlier saves retain their original rules, including the one-season limit for a finished `frontier-104` camp.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --aging-homes --seed 1667 --watch-from 2784 --port 5699
```

Open [Vale Cove’s journal](http://127.0.0.1:5699/?person=51) and follow the site at `(-26842, 1084)`. Revisit hours 755, 2112 and 2784 for the exposed walls, bare frame and rubble. To see a repair, run `--aging-homes --seed 63460485 --watch-from 722` and visit `(12547, -916)` at hours 721 and 722.

At hour 755, a roofed private home shares Vale’s plot and takes precedence on the map. Select the camp in the journal to see its walls. The next camp west, `(-26843, 1084)`, lost its covering in the same hour and shows the open room directly on the map.

### One pole short

`--reclamation-expeditions` selects `frontier-106` and includes [staged deterioration](#after-the-roof-wears-out). A builder can go next door to inspect a remembered ruin after a meal or a drink. At the site, the builder counts the supports and recoverable wood. If the roof is one pole short, a builder without a base can seek a stem, cut it and carry it back. A sighting lasts 48 hours. Food, water, fatigue, weather and other commitments can interrupt the trip.

The journey reserves neither the tree nor the ground. On return the builder checks the fallen frame, food, water, access and competing claims again. Clearing the stones and delivering the new pole each take time. Only the surviving timber can be salvaged, and the roof still needs to be built.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --reclamation-expeditions --seed 2330 --watch-from 794 --port 5700
```

Open [Sela Brook’s journal](http://127.0.0.1:5700/?person=138). Search for `(22883, -1530)` and follow the site before and after clearance. Compare with `--aging-homes` at the same hour. Start a fresh world for each comparison; a saved world always reopens under its recorded rules.

To repeat the [housing counts](ROADMAP.md#one-pole-short), run `World.Advance()` from founding with regrowth, no interventions and one decision worker. Use seeds `1667`, `63460485`, `2330` and `2338` through hour 6720; continue `63460485` through hour 13440. For each `Observe()` snapshot, collect the distinct `Base.Site` values of living residents. Count camps at those sites with `Shelter.Covered`, and separately count all camps with `Debris`. Count `SoughtRebuildTimber` and `AbandonedRebuild` in the ordered journal. The [checkpoint test](tests/Firmament.Tests/BackgroundCheckpointTests.Housing.cs) follows the same pole through a save at hour 779.

### A remembered stem

`--remembered-timber` selects `frontier-107`. A walker remembers usable stems underfoot and one step away, with the hour of each sighting. A sighting is useful for five years, the usual regrowth interval. A distant cut or regrowth does not update the memory. Inspecting a ruin one pole short no longer starts a blind search. The builder chooses the nearest remembered stem within 20 walking steps, counting the last step off the trail if needed. Only a visit can reveal that somebody else got there first. A stump can send the builder to another remembered stem without resetting the clock.

The trip has 96 hours. Before leaving and on the way out, the builder budgets the known walk there and back, time for a wedge if needed, a cut and clearance, and stops for meals, drinks and rest. The estimate uses current needs and the local cost of thirst; detours or weather can still make it wrong. Other commitments still take precedence. The builder keeps the dated sighting of this ruin while away, even after ordinary camp memories expire at 48 hours. The builder still has to check the ground again on return.

Repeat the comparison at `3028cf6` from founding with regrowth and no interventions. The `frontier-106` counts also matched the original build at `f2fdc4f`. The [counter](tests/MeasureRebuildTrips.cs) reads only the public snapshot and journal. The number after the horizon classifies timeouts; it does not set the simulation's deadline.

```powershell
dotnet run -c Release --file tests/MeasureRebuildTrips.cs -- frontier-106 6720 48 2330
dotnet run -c Release --file tests/MeasureRebuildTrips.cs -- frontier-106 13440 48 1667 2326 2330 11608202 63460485
dotnet run -c Release --file tests/MeasureRebuildTrips.cs -- frontier-107 13440 96 1667 2326 2330 11608202 63460485
```

At hour 6,720 the `frontier-106` check on `2330` gives 62 occupied camps with a roof and 131 sites with debris. At hour 13,440 (20 years) the five seeds give these trip counts. Each pair reads `frontier-106` → `frontier-107`.

| Seed | Left | Cut | Cleared | Timed out | Other endings | Still out | Hours away |
|---|---:|---:|---:|---:|---:|---:|---:|
| `1667` | 12 → 2 | 3 → 1 | 2 → 1 | 9 → 0 | 1 → 1 | 0 → 0 | 463 → 83 |
| `2326` | 43 → 0 | 0 → 0 | 0 → 0 | 33 → 0 | 10 → 0 | 0 → 0 | 1,786 → 0 |
| `2330` | 11 → 7 | 4 → 5 | 3 → 4 | 5 → 1 | 3 → 2 | 0 → 0 | 311 → 321 |
| `11608202` | 48 → 4 | 0 → 2 | 0 → 2 | 36 → 0 | 10 → 2 | 2 → 0 | 1,913 → 192 |
| `63460485` | 38 → 3 | 2 → 2 | 1 → 1 | 29 → 0 | 8 → 2 | 0 → 0 | 1,570 → 153 |
| **Total** | **152 → 16** | **9 → 10** | **6 → 8** | **112 → 1** | **32 → 7** | **2 → 0** | **6,043 → 749** |

Count a trip from `SoughtRebuildTimber` until the same person clears the same site, abandons the trip or dies. Count at most one cut per trip. Hours sum the end hour minus the departure hour for finished trips only. Clearing does not mean the roof went up. Half the new trips cleared the ruin, but there were only 16 trips; `1667` had fewer clearances and `2326` had no departures. The five worlds ended with fewer occupied roofed camps overall (451 → 419) and more sites with debris (719 → 746). More efficient trips did not imply better housing across these histories.

On `2330`, Sela Brook left at hour 723, found stumps at 729 and 752 and cut a third stem at 756. The [save test](tests/Firmament.Tests/BackgroundCheckpointTests.Housing.cs) reopens at 772 without replay. Sela returned at 777 and cleared the original site at 778. A separate [keyframe test](tests/Firmament.Tests/KeyframeTests.cs) reopens exactly when the sighting of the ruin is 48 hours old.

### What the claim is worth

To enable all six changes, start a disposable world:

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --shore-caulking --seed 9006 --watch-from 1344
```

Follow [Ivo Reed](http://127.0.0.1:5080/?person=3) at hours 182 and 212. He turns back to save enough food for the return, then remembers the failed bearing when he reaches shore. At hour 544, [Bela Cove](http://127.0.0.1:5080/?person=56) seconds Vale Cove's proposal to mark the pear tree beside Valewells. At 545 the usual tree has no spare fruit. Bela picks for the shared shelf at the tree the two of them marked. The minutes of the meeting have become a shopping list.

Each row includes the earlier rules. Use the alias or `--rules frontier-N` with the number in the first column. Existing saves keep their recorded rules.

| N | Alias | Decision |
|---|---|---|
| 127 | `--passage-estimates` | If doubling the founding time reaches the 336-hour lifetime of dried fruit, the navigator uses the distance estimate. A shorter tally can still raise the allowance. Range and actual stores still matter. |
| 128 | `--crossing-memory` | Each returning settler avoids the same bearing from that launch for 672 hours. Either crew member can rule it out. Other directions, other sailors and supply runs remain possible. |
| 129 | `--freight-demand` | Before splitting a spare pole into rails, check that the cart would choose the tree on this approach and could bring back three portions while leaving one. Other claims still resolve first. |
| 130 | `--common-ground` | To extend a boundary, both voters need to remember a fruit source or covered camp on ground both walked. At the seat, a pledged resident short of surplus at the usual tree can stock the shelf from a marked tree within reach. The resident must see surplus this hour. |
| 131 | `--last-serving` | With a cooled, undried portion due to spoil next hour, a resident within four hunger points of a meal can ask early. Leave priority to hungry neighbors and children, and respect the contributor's claim and the council's vote. |
| 132 | `--shore-caulking` | A qualified worker at a beach yard with an idle hull can spend an hour gathering a second pole from nearby driftwood. The first pole stays for the roof. If a local ocean navigator is present, save the last neighboring source for rigging. Other jobs can still use the spare. |
| 133 | `--limited-population` | A new world has room for 15,000 living residents by default. Set a smaller ceiling at creation with `--population-limit N`. |
| 134 | `--dry-land-camps` | Travellers can rest on a bridge, but beds and territorial seats need dry land. A parent checks that the walk to a child's plot uses a legal bridge exit. The population ceiling from 133 still applies. |

**Existing bridge settlements.** Earlier worlds keep their recorded decisions. A verified checkpoint or a full replay can establish an old council seat on a bridge built before the camp. Further claims still require land. A resident who knows no way home rests where they are and can settle near food and fresh water. Learning a crossing never gives a walker a shortcut off the side of the deck.

The [technology study](docs/studies/technology/README.md) reports actual loads, the first change to each wrapped portion on the shelf, territorial decisions and sea provisions.

### Where Briarmouth ends

Start a disposable world with `--territories` (`frontier-126`). Earlier worlds keep their original rules.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --territories --seed 9006 --watch-from 2016
```

Open [Lio Briar’s journal](http://127.0.0.1:5080/?person=101) and turn on **Territories** (`B`). Pick a name to revisit its founding, or a plot to revisit the vote for that ground. Revisit hour 263, then 264. The two versions agree on all 29,427 incidents through hour 263. At 264, Lio spends a family hour and Nell stays at camp under `frontier-125`. Under `frontier-126` they name Briarmouth at `(-20185, 2137)`. Quin joins at 282 and seconds a claim one step east at 288. By 2016, seven territories have marked 282 distinct cells. Eighteen have two claims. Each of the 300 marks matches a proposal and a second in `/api/councils`. At `(-20170, 2109)`, Reedbend’s vote dates to 1175 and Valewells’ to 1276. Neither vote settles the other council’s claim. [See both claims on the regional map](docs/territories-2016.webp).

- **A seat and a name.** At a covered, usable meeting place, two adults who live there can spend an hour naming their territory. Meetings come up every six hours, staggered by the camp’s founding hour. A newcomer must have lived there for a day. Urgent needs, other commitments and remembered refusals can prevent a vote. The name draws on a speaker’s name and local geography. The map distinguishes collisions with the second voter’s name and, if needed, a number. A ruined seat keeps its name.
- **A personal decision.** A resident can pledge at the seat, carry that allegiance elsewhere, or change it by making a new pledge. A resident whose own food-sharing custom conflicts with a vote they can learn from the keeper or tally can refuse to join or leave. A passing traveller has no vote.
- **Moving boundaries.** The first mark claims the seat. Two members can extend the boundary by one adjoining dry cell that appears on both their trails. If neither voter knows the most recent addition after a season, they can withdraw it. Ruin ends all the seat’s claims. Rebuilding allows another vote. Each change appears in the council and settlement records. The observer draws the claims for the displayed hour. No government enforces them yet.

**Three years without intervention.** Each pair used the same seed, regrowth and 2,016 hours under `frontier-125` and `frontier-126`. Members are living residents with a pledge. A cell with several claims counts once in each of the last two columns.

| Seed | Living | Starvation deaths | Territories | Members | Claimed cells | Contested cells |
|---|---:|---:|---:|---:|---:|---:|
| 9006 | 237 → 237 | 6 → 9 | 7 | 24 | 282 | 18 |
| 65795824 | 305 → 300 | 63 → 63 | 1 | 6 | 74 | 0 |
| 2326 | 206 → 210 | 15 → 11 | 2 | 7 | 32 | 0 |

The meeting costs each voter an hour. To repeat a pair, use `--rules` with each label, the same `--seed`, and `--ticks 2016`. Count `Starved` goals, living people with `allegiance`, and distinct sites in the camps’ `territory.claims`. These short histories show different outcomes on different seeds. They cannot establish a general effect on survival.

### Ten techniques a neighbor can teach

For a disposable world with all ten advances, use `--rules frontier-125` or `--wagonways`. The [field notes](docs/learned-trades.md) give the earlier rules, costs, controls and census command. A saved world keeps its recorded rules.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --wagonways --seed 65795824 --watch-from 218
```

Open [Una Pike's journal](http://127.0.0.1:5080/?person=80). At H210 she wraps fruit in damp clay. At H211 she teaches [Wren Pike](http://127.0.0.1:5080/?person=82), who uses the method at H218. Follow the lesson in the other direction at H212: Wren explains the vote on sharing food.

### Water, provisions and the journey home

Use `--rules frontier-115` for the cumulative rules below. Starting a new world with the same seed repeats the founding conditions; each decision can change the history that follows. Opening a named world keeps its original rules.

| Rules | Alias | What to follow in the journal |
| --- | --- | --- |
| 110 | `--port-memories` | Both sailors start a new land trail when they found a port. They leave old timber sightings behind. Turning the ship around preserves those sightings. |
| 111 | `--caravan-returns` | A traveler can plan the way back to known water and keep unspoiled provisions on the return trip. Watch the dates on the fruit and the handoff to a dependent. |
| 112 | `--water-search` | A thirsty resident with no known route looks for unexplored ground along their own trail. Someone independent at twelve can try an emergency dig. Lining and tending wells still require an adult. |
| 113 | `--founding-reserves` | A party estimates walking, drinking, resting and feeding time before drawing food or taking a cart. Everyone waits through meals and handoffs. When food runs short they can break up early enough to walk for a remembered meal. A report never reserves a harvest. |
| 114 | `--child-relief` | A promised meal reaches an orphan before a new caregiver takes over. A free neighbor within one legal step can share their own fresh camp food if they have another portion behind it and their dependent can spare the hour. Each delivery names both participants. |
| 115 | `--granary-access` | In the last hour before the oldest fresh portion spoils, a resident who knows how to dry food can put it up by hand even without a proposed journey. A household meal due now comes first. Drying takes an hour and keeps the original harvest date. |

**Watch Wren turn back.** After a Release build, start this temporary world:

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --granary-access --seed 19368018 --watch-from 71
```

Open [Wren Briar’s journal](http://127.0.0.1:5080/?person=112). The nearest known water is 45 steps back. Wren turns with three portions, eats one at hour 88 (dried at hour 14), and drinks at hour 119 with two portions left.

**Forty years on three seeds.** Each pair starts with the same founders, regrowth and no outside inputs. The arrows compare `frontier-109` → `frontier-115` at hour 26,880. Hunger counts living person-hours at or above 40. Granary use counts portions eaten at the bin or confirmed eaten on the road, divided by deposits.

| Seed | Living | Starved | Hungry | Granary use |
| --- | ---: | ---: | ---: | ---: |
| 19368018 | 371 → 362 | 96 → 80 | 5.30% → 5.75% | 2.9% → 65.5% |
| 9002 | 336 → 585 | 269 → 53 | 3.28% → 3.64% | 20.8% → 42.8% |
| 9008 | 336 → 440 | 189 → 95 | 6.22% → 6.28% | 29.9% → 42.3% |

Starvation deaths fell on all three seeds. So did orchard plantings, while the share of time spent hungry rose in each pair. On 9008 the village ate a larger fraction of a much smaller stock: 148 of 350 deposits, down from 560 of 1,871. These histories combine all six changes and cannot isolate any one cause.

To repeat, use the [sowing census](docs/sowing-discovery.md#repeat-the-count) with the seeds and labels above, one decision worker per world. For example, after building the study in Release:

```powershell
dotnet tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll --sowing frontier-115 --seed 19368018 --years 40
```

**Visiting an older port.** Under rules 107–109 the sailors retained timber sightings from before the crossing even though the port replaced their walking trails. A verified checkpoint can keep these earlier sightings when the founding chart and crew account for the move. A rebuilding target must still lie on or beside the resident's trail. A public restore must match replay from founding. The first open after a compiled update can require a [full audit](#checkpoints-in-the-background).

**Observer reads.** A recent-world request uses the last committed batch when possible. After a gap, a matching format-5 incident ring supplies the latest six entries per person. Older formats and other fallback reads scan the published journal outside the clock lock. The response retains the hour and clock settings captured at the start of the request.

### Watering holes and maintained wells

`--well-lifecycle` selects `frontier-108`. Earlier rules keep their original wells and JSON. A successful dig still costs one hour and supplies fresh water for the road, a new bed or a shore landing. The unlined hole fills in after five days, enough for a caravan's four-day wait beside a planted row. A resident with no short known walk to water can dig again at home; a severely thirsty traveller can still risk a dig if the familiar way is too long. A failed dig leaves a personal memory of dry ground, not a mark on anyone else's map. It rules out another dig there, not clearing a silted well. A field can block the attempt without creating a memory that the ground is dry.

At a lived-in site without a fresh bank, a resident spends one hour collecting and sorting stones and another fitting them around the hole with a real pole. A worker can use carried timber, take an actual spare, cut a reachable stem with a wedge or spend the local supply of driftwood. Making a wedge takes its own logged hour and requires the existing timber lesson. Urgent food, water and rest come first. A lined well is usable for a week; an hour clearing it makes it reliable for two weeks. A neglected lining silts up and is unusable. Someone on site can clear it during the following week; after that the lining collapses. A collapsed standalone hole takes its map marker with it. A settled camp keeps its bed, history and site even after its well fails.

The map and checkpoints expose `camp.well.stage` as `hole`, `lined`, `maintained` or `silted` under the new rules; no well has no object. Changes to sources are observed locally. A remembered shallow hole has a known useful lifetime. Personal memories of water can inform a scout's report from the granary or a household's choice of plot, even if the real source has since disappeared unseen. Arriving at a dry hole or silted well does not fill a skin. A crew still at the launch checks its source again before loading water. The journal records collection, lining, clearing, silting and collapse against the site, even when no marker remains.

![Four sites at hour 433: a small water hole in the woods, a stone well by a house, a maintained well with a roof and a silted well beside a fallen frame.](docs/water-433.jpg)

These four sites coexist on seed `2339` at hour **433**. Run `dotnet run --project src/Firmament.Host -c Release --no-build -- --well-lifecycle --seed 2339 --watch-from 433`, open **Settlements** and search by coordinates. From left to right: Rae’s water hole `(-30921, -5682)`, Dina’s lined well `(-31056, -5711)`, Ena’s maintained well `(-30920, -5695)` and Esme’s silted well `(-30855, -5695)`. To see a hole disappear, revisit hour 303 at `(-30850, -5695)` and compare it with hour 433.

The paired check starts disposable `frontier-107` and `frontier-108` worlds at seeds `2339`, `2326`, `1432` and `94832131`. Use ordinary regrowth, one decision worker (`DOTNET_PROCESSOR_COUNT=1`) and no input through hour 2,688. Count visible watering places from the final camp directory, including silted sites; count live occupied beds by distinct `Base.Site`. Thirst rates count end-of-hour living person-hours at or above 48, and at the cap of 100. A dry dig spends time but does not add a marker. The figures are short, diverging histories, not estimates of a single feature's effect on later founding or deaths.

```powershell
$env:DOTNET_PROCESSOR_COUNT = '1'
dotnet run -c Release --file tests/MeasureWellLifecycle.cs -- frontier-107
dotnet run -c Release --file tests/MeasureWellLifecycle.cs -- frontier-108
```

| Seed | Markers | Without a bed | Thirst ≥48 | Thirst at 100 | Failed digs | Occupied beds |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `2339` | 110 → 60 | 32 → 3 | 10.21% → 10.23% | 0.39% → 0.10% | 30 → 59 | 134 → 127 |
| `2326` | 31 → 17 | 10 → 2 | 9.48% → 9.69% | 0.63% → 0.05% | 19 → 26 | 53 → 67 |
| `1432` | 49 → 25 | 6 → 0 | 9.35% → 9.89% | 0.16% → 0.09% | 8 → 20 | 100 → 111 |
| `94832131` | 53 → 27 | 20 → 2 | 13.99% → 13.21% | 1.34% → 0.51% | 28 → 44 | 74 → 77 |
| **Pooled** | 243 → 129 | 68 → 7 | 10.88% → 10.89% | 0.63% → 0.20% | 85 → 149 | 361 → 382 |

The revised runs ended with 52 holes, 2 lined wells, 69 maintained wells and 6 silted wells. Of 1,185 successful digs, 164 were caravan digs (down from 189) and 936 were emergency or household digs outside a travelling party. The journal recorded 1,056 collapses, 37 silting events, 1 reopening and 557 clearings before a lining went dry. Failed digs dropped from 324 in the first lifecycle implementation (`e0c2d65`) to 149 in this one. The first implementation had only 139 distinct person/site pairs; in the revised runs nobody dug twice at the same failed site.

Adopted beds rose from 665 to 724; group-founded towns numbered 3 in both rule sets, compared with zero in the first lifecycle trial. Thirst at 100 fell on every seed. Ordinary thirst rose slightly in the pooled count. None of the runs had a sea landfall, so the comparison says nothing about missed landings; controlled shore landing and expired-launch tests cover those behaviors. All four `frontier-107` runs matched the serialized snapshot, including the journal, from the original `b4cab2a` build. The [weekly-checkpoint test](tests/Firmament.Tests/BackgroundCheckpointTests.Wells.cs) reopens with shallow holes and dry dig memories, then compares the next 72 hours with uninterrupted play.

### From the household pit to a smelter

Start a disposable world at `--durable-homes` (`frontier-104`) for all three changes. A save stays on the rules it was born with. Follow **Ena Briar** from her pot at H374 to the draft channel at H388, then check whether she ever gets fuel for the rock.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --durable-homes --seed 1667 --watch-from 388
```

- **Household work** (`--household-crafts`, `frontier-102`). A potter with surplus fruit and a spare pole can prepare a bench. A full pot and more fresh fruit can also justify banking the old pit. The household pays in time. A hired potter still needs somebody else's food. A tired potter in winter can use friction and a loose bough or spare pole to light a hearth. Anyone sleeping under that roof can benefit from the warmth.
- **Kilns** (`--kilns`, `frontier-103`). A potter can line a working pit with local clay. Once the lining dries, a load of rock can prompt a draft channel. A helper gives up the hour and can carry the lighting method home. The kiln banks one extra charge of charcoal per fresh pole. The next pot or smelt can spend it once. Ore grade stays hidden until firing. A miner who has moved beyond walking range of a remembered streak can examine one near the new bed.
- **Homes** (`--durable-homes`, `frontier-104`). Cold or sharing a bed can justify mud walls. Repairs or sharing can justify timber bracing even without clay. A braced, walled home can take a door. A brace doubles the normal life of a covering to two years; a fitted door brings it to three. Severe weather can still strip the roof. Walls improve rest, and timber can be recovered from a collapse.

To repeat the [unattended comparisons](ROADMAP.md#what-the-household-kept), run the same starting populations on each set of rules. The study keeps the journal in memory and prints event counts and the first account of each kind. The longer run can take several minutes and several GB of memory.

```powershell
foreach ($rules in 'frontier-101', 'frontier-104') {
    dotnet run -c Release --file tests/MeasureCrafts.cs -- $rules 13440 2326 1667
    dotnet run -c Release --file tests/MeasureCrafts.cs -- $rules 49300 11608202
}
```

### Streets before a town hall

Start a temporary village with `--settlement-streets` (`frontier-101`). The same seed under `--street-access` (`frontier-100`) gives you the same founders and shoreline. Existing saves keep their recorded rules.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --settlement-streets --seed 65795824 --watch-from 672
```

[Follow Ari Brook](http://127.0.0.1:5080/?person=145) and switch to **Town** to see [the two banks](docs/settlement-streets.jpg). In **Town plan**, with fruit set to **Actual**, point at or tap a dirt path to see who walked it first. The warm stone paving also names the crew and the hour. Tap off the line to inspect a camp. Where a delivery lane or main road covers the path, the camp keeps the tap.

**Wear.** Three walks by at least two independent travelers leave a visible path between neighboring plots. Both directions count. A child following a caregiver adds no wear. A jump, a crossing on water or a detour around a closed wall cannot supply a missing step. After 72 hours without another walk, unpaved ground loses the track.

**Choosing a route.** Residents see the ground underfoot and the four neighboring plots. When two familiar routes cost the same effort and time, they prefer the one with more worn steps. A path teaches nobody the route beyond it. A usable paved lane or street saves one fatigue per step in either direction. Hours still pass, and the food still spoils.

**Leaving room.** A parent reserving a child's address looks for clear ground before a dead end or a through path. A remembered street or trail beside the plot counts in its favor. So do nearby homes, drinking water, fruit, a recent call for work and a current granary tally. A crowded household can still take the through plot if it has no better option. Builders can turn a new doorway toward a path; an existing paved delivery lane has priority. The birth and building records explain the choice.

**Laying stone.** Every six hours a resident at a roof with a paved approach can look at the junction next door. The crew needs a clear stretch with at least six walks and traffic in the past day. A second adult must be available at the roof or junction. Both give an hour and two extra fatigue. They can fill the gap to another lane. A field, building or closed wall can prevent the work. The new paving enters the next hour's survey. Unused paving stays on the map.

**A walk to follow.** On this seed, [Ivo Briar](http://127.0.0.1:5080/?person=93) and Hale extended the approach from `(5530, 5420)` to `(5531, 5420)` at H84. To see its first use, change `--watch-from` to `85` and [follow Tavi Briar](http://127.0.0.1:5080/?person=109). Tavi used the original lane at H84 and the new stretch at H85. The journal records the hour each was paved.

### Walking around a house

[See the illustrated town](docs/living-atlas.jpg) or [compare three plots in the earlier pixel art](docs/streets-up-close.png). When a home and a camp share a plot, the map shows one building. A shared roof takes priority, then a roofed home, then an active camp frame. Look to the left for fruit. A well occupies a third of a plot’s width. It sits beside the house when it has the yard to itself, or along the front with animals, crops, a mill or a grain bin. Only visible animals take up space. Turn on **Town plan** to see recorded approaches and main roads through the crowd. Separate paved approaches can end a step apart.

An unclaimed frame fades. A ring of stones with crossed timbers still has debris. Tap the yard to see what stands there and who lives there. If several people are under the pointer, choose **Inspect this plot** in their list. **Vacant** and **away** are different: a household can be out for the day. Fruit memory still shows only the selected resident’s sightings.

New worlds can use `--street-access` (`frontier-100`). Earlier saves keep their original rules. After [building the observer and host](#run-alder-vale), try:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --street-access --seed 73165888 --watch-from 320
```

[Follow Ena Reed](http://127.0.0.1:5080/?person=5). At H320 she has just left `(11408, -4728)` to find timber. At `(11408, -4729)` she walks along the edge of someone else’s house. Her journal reports the five extra points of fatigue. The observer places her outside. If several hours pass between views, a jump of more than one cell on land skips the animation so it cannot invent a walk through the intervening buildings.

**What a walker knows.** At the start of the hour a resident sees the current plot and its four neighbours. They remember up to 24 observations of structures, gates and roads. Returning to a cleared site updates that memory. A sighting never extends the trail they know how to walk. The hour’s survey comes from the buildings and camps; each person’s memory and position outside a roof travel with the save.

**What a walker pays.** A normal step counts one hour plus one point of effort in a route comparison. A usable main road saves one fatigue. An exposed stone ring adds one, a standing frame two, fallen timber three and the outside of a roof five. A closed side costs nine to skirt. An opening or gate permits direct access. The plot includes room outside the structure, so a narrow trail to water can stay usable. A traveller already outside pays once for going around that wall. Hunger and spoilage still use the number of hours walked.

**What a town can build.** A different arrival leaves an existing track visible to the hall until a day passes without a matching trip. Three matching visits nominate an approach. Both the walkers and the builder check that the two approach plots are free of frames, rubble and roofs and that walls do not cut the route. The hall still needs two votes and a builder. A nomination alone saves nobody any effort.

### From a path to a main road

After [building the observer and host](#run-alder-vale), open a paused temporary world:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --town-centers --seed 2339 --watch-from 140
```

Open [the observer](http://127.0.0.1:5080/), choose **Settlements**, search for `Main road` and open `-30920, -5695`. Choose **Locate on map**, then **Town plan**. The road bends into the hall from the north. Tap the planted ground immediately east to open the settlement again. Follow **Road vote** to H131 or **Main road** to H132. Town plan hides the people and dims the surrounding homes and fruit. Turn it off to watch the traffic.

`--town-centers` selects `frontier-99`. A meeting place needs a sound roof, enough food for those present, a builder, a willing helper and timber before it can have a hall. Each person gives an hour. A neighbor who walks over pays extra fatigue. The hall post holds decisions about shared work. Losing the covering suspends meetings. Ruin takes the hall and its marks.

The last two steps of a walk into a meeting place can wear a path. A different approach breaks the run until three visits agree. The first mark on the hall post proposes that route. A different resident must give another hour to approve it. A worker can then spend an hour leveling it. Each step along the finished road saves one fatigue in either direction. A road gives nobody a map of an unfamiliar route.

**Farmland.** A meeting place or granary can support up to two additional plots on neighboring ground. Sowing costs a worker's hour and a spare portion. Homes, other fields, nominated roads, water, timber and fruit compete for space. A plot yields two portions after 24 hours, or four if the grower clears weeds with a wooden plough. The point wears out after three uses. Frost, severe weather, an open roof or waiting too long can cost the crop. Each portion can be eaten in the field or carried to a shelf. It ages from ripening. Search for `Farmland` and follow the plot back to sowing.

**Milling.** Try `--seed 1407 --watch-from 77`. Search for `Hand mill` and visit `12558, -6770`. A practiced fruit dryer fits the mill on a timber bed. Each load costs another bough or spare pole for fuel. One portion becomes one dried cake. It keeps for fourteen days from ripening or picking. Milling destroys the seed. The bed splits after four loads.

**Herd meals.** Try `--seed 2326 --watch-from 553`. [Mara Reed](http://127.0.0.1:5080/?person=12) had no fruit in reach. The goats had been milked seven hours earlier. One of four goats fed Mara. The other three include the breeding pair. Another birth takes at least 72 hours. A caregiver can save a third of a portion for a child and spend the following hour feeding them.

For the [sixty-year comparison](docs/settlement-survival.md#from-a-path-to-a-main-road), build the [settlement study](#the-two-joris) and run:

```powershell
foreach ($level in 'frontier-98', 'frontier-99') {
    foreach ($seed in 1432, 2326, 2339, 94832131) {
        dotnet tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll --settlements $level --seed $seed --years 60
    }
}
```

`townHomes` reports populated meeting places, people whose homes are within 24 steps of one, and the largest such population. It uses the observer's nearest-center rule. `occupied` still counts exact founding addresses. `works.BuiltTownHall` counts both workers, `works.UsedMainRoad` counts individual steps, `works.HarvestedField` counts portions stored and `works.AteFieldCrop` counts portions eaten directly.

### Two notches on the stick

After [building the observer and host](#run-alder-vale), open a paused, temporary world:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --food-tallies --seed 2339 --watch-from 600
```

In **Settlements**, find `-30920, -5695`. **Food tally** links to the person and hour behind the last count. **Granary** gives the remaining stock. Revisit H186 to compare two marks with an empty bin. In the **Migration journal**, look for **Walked to the granary**. [Wren Hill](http://127.0.0.1:5080/?person=172) sets out at H175. [Lio Ash](http://127.0.0.1:5080/?person=191) arrives at H186. Follow [Tavi Hill](http://127.0.0.1:5080/?person=169) from **Postponed starting a family** at H264 to the birth at H600.

`--food-tallies` selects `frontier-98`. At a covered meeting place, a resident with a spare hour can count the communal bin. The marks expire at the first expected loss or after 24 hours, whichever comes first. People within one step can read them. A walker needs a familiar path to within one step of the bin and enough time, strength and water to make the trip. A meal takes another hour. Earlier claims can empty the bin. A household weighing a shortage can count one reachable report, checking the actual stock when close enough.

To join the meeting place, a visitor checks for one portion per person present, including visitors and children. A birth there needs one extra portion. These checks count the shelf, sealed food, granary, ripe row and fruit in sight. The birth check runs after meal claims and includes earlier births that hour. A paid hire at the meeting place also needs enough for the people present. The observer's nearby population estimate covers a much larger area and never enters these decisions. Older saves retain their rules.

For the [paired histories](docs/settlement-survival.md#two-notches-on-the-stick), use the [settlement study](#the-two-joris) with `frontier-97` and `frontier-98` on `1432`, `2326`, `2339` and `94832131`. `works.SoughtGranary` counts hours walking. `stores.meals` counts all portions eaten from bins, including meals that needed no walk.

### Working for a new home

After [building the observer and host](#run-alder-vale), open a temporary world:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --town-work --seed 2339 --watch-from 442
```

Open [Bela Briar's journal](http://127.0.0.1:5080/?person=116). Search **Migration journal** for `Moved for paid work`. At H155 Bela stands at the destination and still lives at the previous bed. At H156 the shelf has a dried portion and Bela has a wage and a new address. Follow the meal to H157. At H442, [Tavi Hill](http://127.0.0.1:5080/?person=169) changes address with a child in care.

`--town-work` selects `frontier-97`. A resident at a farm, a rack, a granary, a meeting place, a group settlement or a charted port can call for help drying surplus fruit. A workshop with clay on the bench and spare fuel can call for a potter. A skilled resident at the bed can cover the work locally. Calls reach people at the site and one step away. Workers remember the place, trade and hour for up to 48 hours. They can follow a familiar trail or take the last visible step, subject to hunger, fatigue and thirst.

A call reserves nothing. Local work goes first. The visitor checks the roof, water, fruit, shelf, people in need of a meal and room to feed the incoming household. Recent waste at the drinking place rules out a move. Shaping a pot consumes the clay; drying can wear out a rack. Either job pays one portion from another person's stock. A fruit worker with a sound base next door keeps it unless facing a shortage or a recent failed plot search. Search for `Worked next door` to follow Wren Hill at H84. A potter needs to return to fire the vessel. Accepting the wage and adopting the bed count as one use of the camp. Older saves keep their original rules.

Run `dotnet test --no-build --filter-class 'Firmament.Tests.TownWorkTests'` for the unassisted move, a controlled pottery job and cases where conditions change before hiring. For the [settlement census](#the-two-joris), compare `frontier-96` and `frontier-97`. `shiftsNextDoor` counts paid visits that left a neighboring base unchanged. The `employment` object counts moves separately from workers. `paidAgain` counts moves followed by another paid shift at the same uninterrupted base. `heldYear` counts workers still alive at that base one year later, among moves with a full year of follow-up (`observedYear`). `beyond24` measures separation between old and new addresses in grid steps. `homeP90` and `past100` measure living residents' addresses from the first founder's starting home, with dependents counted at their caregiver's address.

### Who stayed behind

Use `--port-watch` or `--rules frontier-96` for a new world. A supply crew marks the chart when boarding. In the last 24 hours before the landing falls to ruin, an available adult at the port can spend an hour clearing it. If nobody there can work, someone at a covered camp one step away can make the round trip in that hour. A meal due for the worker or a child takes priority. The work counts as one camp use. The roof still weathers normally. The latest request ends on that crew's return, on ruin or a year after provisioning.

Run the [settlement census](#the-two-joris) with `--settlements frontier-96 --seed 2339 --years 60`. Match `watches` to `unloading` by landing. Each request or visit includes the worker's hunger and fatigue and the IDs of adults home within one step at the end of that hour. The [controlled comparison](docs/settlement-survival.md#who-stayed-behind) uses `dotnet test --no-build --filter-class 'Firmament.Tests.PortWatchTests'`.

### The ship can wait

Build the observer and host as in [Run Alder Vale](#run-alder-vale). Open a temporary world at the founding of a port:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --port-yards --seed 2339 --watch-from 13731
```

Open [Mara Pike's journal](http://127.0.0.1:5080/?person=72). The reverse bearing covers 1,401 cells. Even with an ocean rig Mara allows 365 hours for the return, including rest. Dried fruit lasts 336 hours from picking. The chart remains useful, but she leaves the timber alone.

On a shorter route, a navigator at a covered port can frame a hold with a bough or spare pole. Another visit costs a local boat or a supply of shore wood. Search **Settlements** for **Shipyard**. **Hold framed** and **Hull fitted** link to the worker and hour for each stage. A finished ship waits for two sailors and two crew meals, with one portion left on the tree after competing claims. An abandoned yard falls to ruin with the camp.

`--port-yards` selects `frontier-95`. Earlier saved worlds retain their recorded rules. To find Ana Reed's shipyard on the same seed, use `--watch-from 27486` and search for `-30702, -5357`. Follow **Hold framed** back to H27474. This temporary run holds its history in memory and exceeded a 2.25 GiB managed heap limit in testing.

For a smaller memory footprint, run the [settlement census](#the-two-joris) with `--settlements frontier-95 --seed 2339 --years 60`. The [port comparison](docs/settlement-survival.md#the-first-unassisted-supply-voyage) reports `unloading` separately. It records the landing's last use, decay interval, roof and shelf contents at the end of the arrival hour. A delivery to a neighbor lists that address as `site`.

### Seven steps home

Build the observer and host as in [Run Alder Vale](#run-alder-vale). For a temporary world paused at the delivery:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --sea-routes --seed 2339 --watch-from 91
```

Open [Nell Ash's journal](http://127.0.0.1:5080/?person=193). Revisit H84 to see the source of the portion she brought back to `(-30945, -5706)`. At H95 the council votes. At H110 [Hale Ash](http://127.0.0.1:5080/?person=188) learns the rule. Under `frontier-91` Hale learned it at the same hour from a different teacher.

| New world | What changes |
|---|---|
| `--home-provisions` · 92 | Someone who ate away from camp can remember a roof or a promise to repair, check the known walk and water supply, and try for one spare portion. Meals have priority. The traveller can find a full shelf or a fallen roof on return. |
| `--settlement-pressure` · 93 | A failed search for a child's plot or visible waste at the drinking place can prompt a search for a new home. Illness, dirty water or a recent shortage that still outruns the food on hand can delay a birth. On `2326`, open the migration journal at H644 and follow Dara Reed back to the drinking place. |
| `--sea-routes` · 94 | A successful crossing leaves a return bearing at the new port. In **Settlements**, search for **Charted port** and open **Return chart** to revisit the founding. A navigator and a shipmate can spend timber, two crew meals and two extra hours fitting a larger hold. They sail to the original shore, wait for local claims and load up to six portions, leaving one. Drying takes one worker-hour per portion. Only covered shelves within reach can receive cargo. |

Every version includes the earlier decisions. Opening a save keeps its recorded rules. The [settlement study](docs/settlement-survival.md#seven-steps-home) distinguishes controlled voyages from unassisted settlement.

To see a chart, repeat the command with `--watch-from 13731` and open [Mara Pike's journal](http://127.0.0.1:5080/?person=72). Search **Settlements** for **Charted port**. The return bearing points south. In the [comparison below](#the-two-joris), `pressure` counts incidents across the whole world, `ports` reports each port separately, and `works` counts the later actions by name. A missing action count means zero.

### The two Joris

Build the observer and host as in [Run Alder Vale](#run-alder-vale). Use this temporary, paused world:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --daughter-towns --seed 2339 --watch-from 670
```

Open [Jori Brook's field journal](http://127.0.0.1:5080/?person=129). In **Settlements**, search for `-30936, -5698`. Select **Freight** to read the site's records. Follow **Cart detour** to H337, return to H670 and follow **Dug the drain** to H340. The driver and the builder are different people. The latest delivery shows who benefited. Search for `Paved lane`, `Drain` or `Mud` to compare other sites.

Search for `-30959, -5710` and open **After the founding**. The three original adults still use this bed. Follow **First birth** to Roan Cove at H541. **Founding journeys** links the party to its starting granary at `-30920, -5695`. A second-generation settlement means that a group arrived at a site and a later party left that same site and successfully settled elsewhere. **Born here, chose this base** separately identifies a child of the settlement who took up residence there.

| New world | What to look for |
|---|---|
| `--streets` · 90 | After three deliveries a builder can grade an approach. Two consecutive food deliveries from the same adjacent patch give a practiced resident a reason to pave that edge. A clear lane saves one fatigue per delivery. A cart forced around mud or a standing wall pays one extra fatigue. A gate costs timber. Later builders favor a dry lane, especially beside a well or meeting place, and keep it clear of new walls. |
| `--daughter-towns` · 91 | Residents at home can count granary food when judging a shortage. A stocked meeting place can keep a household from joining a speculative search. A sound roof lets residents risk the last repair pole or use a fallen bough for a bin or a founding cart. A reported bank gives a resident who knows drying a reason to preserve individual granary portions by hand. The food still ages from harvest. |

Both versions include the earlier rules. A save retains its own version. On the local map, paving points toward the delivery source. An undrained lane goes muddy on a stormy morning. A ditch takes one storm's silt before the next overtops it. A resident must spend another working hour to clear it. The blue strip turns ochre when silted. Two posts mark a gate. The cart pays the detour in effort; the simulation resolves the round trip in one hour.

To repeat the [settlement comparison](docs/settlement-survival.md), run the study from the repository root. Each invocation prints one JSON object. Use `--years 2` for a short check. `departures` records each guide's source, cart and roll size. Match its `id` and `tick` to `id` and `DepartedAt` in `journeys` for successful arrivals. `second` tests whether that source had an earlier group settlement. `exits` records why each original stay ended in a move.

```powershell
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
foreach ($level in 'frontier-89', 'frontier-90', 'frontier-91', 'frontier-92', 'frontier-93', 'frontier-94', 'frontier-95', 'frontier-96', 'frontier-97') {
    foreach ($seed in 1432, 2326, 2339) {
        dotnet tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll --settlements $level --seed $seed --years 60
    }
}
```

To repeat the [timing comparison](ROADMAP.md#room-for-a-lane), run the following in a fresh PowerShell. Repeat with `frontier-90` and `frontier-89`, changing the expected `DriedRation` count to `0` in both cases.

```powershell
$env:DOTNET_PROCESSOR_COUNT = '2'
$env:DOTNET_TieredCompilation = '0'
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-91 2326 0 PlannedHome 2 256
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-91 2326 0 PlannedHome 2 512
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-91 2339 336 DriedRation 3
```

### Local identities

Use `--rules frontier-82` or `--local-identities` for a new world. A resident's original plot and birth hour now determine the personal variation in ambitions, curiosity, caravan bearings, hunting, lashings on a first boat and the daily check for crowding. Claimants for an empty bed draw priority for the hour from the same information. The location of a tree sets the rotation for its last portion. A child draws a given name at the reserved plot and takes the parent's family name. Names may repeat. The observer, family links and journal still use numeric IDs.

After [building the observer and host](#run-alder-vale), open the village at the hour of the births:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --local-identities --seed 2326 --watch-from 72
```

On seed `2326` at hour 72, two families have children more than thirty steps apart. `LocalIdentityTests` makes the first parent too hungry to have a child that hour. On `frontier-81` the other child changes from Roan, who wants to explore, to Mina, who wants to build. On `frontier-82` the families have different histories, but Sela Briar's child is Dev Briar and wants to explore in both trials. The record number still changes. Opening an earlier world keeps its original rules.

### The last portion and the vote

`--reserves` selects `frontier-23`, including [new ages](#begin-a-new-age). `--councils` selects `frontier-24` and adds elected keepers. To compare the same hungry resident with and without a vote, use two new worlds. Keep regrowth on. Start the council run at the decision:

```powershell
dotnet test --no-build --filter-class 'Firmament.Tests.ReserveTests' 'Firmament.Tests.CouncilTests'
dotnet run --project src/Firmament.Host --no-build -- --new council-1427 --councils --seed 1427 --ticks 276 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open council-1427 --port 51928
```

In the field journal at <http://127.0.0.1:51928/>, open **Camp councils**. Choose **Released portion** to visit Gwen at hour 276. Under **Current base**, the keeper link returns to the vote. The portion there links to the deposit. **Return** brings you back to the paused world. Find Jori to check who ate. For the comparison, repeat with `--reserves`, a different save name and a free port. Search **Migration journal** for **Claim refused**.

- **Reserve.** A shared roof can hold three portions. Depositing still costs an hour and comes after meals. A deposit takes one portion from the real patch and leaves at least one on the tree. Each keeps its own expiry and contributor. The earliest expiry comes out first. A fallen roof spoils all remaining food.
- **Shortage.** Requests are resolved together before new deposits. Rotate equal claims by seed, hour and camp founding time. The last portion goes to its contributor first if they still live there and are present. If they don't ask, it stays put. A refusal costs an hour; the claimant tries another source before asking again.
- **Council.** At a stocked camp without a keeper, at least two resident adults on site must have an hour free. Each spends that hour voting. A contributor protects the sole portion if the nearby tree is down to one or fewer and hunger is due before spoilage. Otherwise they back sharing. Each side nominates a supporter with the most portions still on the shelf, rotating ties. A strict majority opens the reserve. A tie keeps contributor priority and elects that side's nominee.
- **Authority.** An awake, available keeper at the bed applies the vote. While absent, contributor priority applies. Death, departure from residence or loss of the roof ends the office. A new meeting can elect a successor. These are spoken decisions. `/api/councils` exposes the observer's record of ballots, rulings and office changes; people have no access to this archive.

### Camp births and reclaimed homes

`--camp-families` selects `frontier-25`, including [camp councils](#the-last-portion-and-the-vote). `--inheritance` selects `frontier-26` and adds claims and repairs. Use fresh names and a free port:

```powershell
dotnet test --no-build --filter-class 'Firmament.Tests.CampFamilyTests' 'Firmament.Tests.InheritanceTests'
dotnet run --project src/Firmament.Host --no-build -- --new camp-1427 --camp-families --seed 1427 --ticks 665 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open camp-1427 --port 51930
```

At <http://127.0.0.1:51930/>, open **Migration journal**, search for **H581 · Kit** and select the birth. **Return** takes you to Dina's first meal with Kit. The paired `--councils` run has no birth at that hour.

For the [repair](ROADMAP.md#the-beam-rae-left), start `--inheritance --seed 1430` in a temporary world. Choose **Historical** and run through hour 8712. In **Migration journal**, search for **H8712 · Uma**. Under **Shelter at home**, select **Reclaimed** for the move or **Previous resident** for Rae's last hour. Each part links to its builder and the hour of work.

- **Family day.** A resident at rest at their adopted, roofed camp can welcome a child. The existing age, hunger, thirst, care and family-day tests still apply. The child starts at the shared bed with a separate neighbouring land plot reserved for independence. A camp birth conveys no patches, tools, lessons, food claims or council office.
- **Vacancy.** From independence at twelve, someone born during the run with no camp base and no roof of their own can spend a free hour moving into a vacant bed within one step. The previous resident must have died. A remaining roof or an improvement from no beam to a beam makes the move worthwhile. Prefer a parent's or caregiver's former bed, then a covered one. Rotate the order of claims; only one person can occupy a plot. Each person can reclaim once.
- **Continuity.** The original plot anchors childhood geography, family day and lifespan. A claim redirects shelter work, rest, stored food, fire and births to the existing bed. Its parts, wood and builders stay on that plot. A novice can study the supports in person. Replacing a weathered covering takes material and time; the old beam survives.
- **Replay.** The host checks the entire history on reopening these worlds. For long runs, use a temporary world or the cohort runner to avoid writing a checkpoint every hour.

#### Reserving an abandoned plot

`--vacant-plots` selects `frontier-70`. A parent first tries the usual adjacent plots and familiar two-step walks. If those fail, the first bare former home on those walks can be reserved for a child. Living owners and claimants keep their sites. A camp, ruin, fruit patch, burning hearth, gathered building material or any surviving construction rules a site out. The remaining loose branches transfer once. A surviving frame still follows the adult inheritance rules.

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --vacant-plots --seed 2573 --watch-from 1848 --port 51270
```

Open [Nell Pike's journal](http://127.0.0.1:51270/?person=73). At hour 1848 she welcomes Mina 6 and reserves the plot at `(-9217, -4342)`. In **Migration journal**, revisit Alba 5's birth at hour 983 for a two-step example. Repeat with `--workshops` to see Nell Brook fail to find a plot at that earlier hour. Opening a saved world keeps its recorded rules.

### Timber expeditions

`--expeditions` selects `frontier-27`, including [reclaimed homes](#camp-births-and-reclaimed-homes). Use a fresh save name and a free port:

```powershell
dotnet test --no-build --filter-class 'Firmament.Tests.ExpeditionTests'
dotnet run --project src/Firmament.Host --no-build -- --new timber-trail-1430 --expeditions --seed 1430 --ticks 1200 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open timber-trail-1430 --port 51965
```

At <http://127.0.0.1:51965/>, open **Migration journal** and search for **H1126 · Rae**. Check the marked trail and the food deadline. The departure button goes back to the old bed. **Return to paused** before looking up **H1162 · Rae**. Compare the temporary stop with the new base and [the roof at hour 1200](ROADMAP.md#two-stops-and-a-new-home).

- **Leaving.** An adult builder with no dependent or provisions can set out from an uncovered bed with no wood. A spare portion within reach costs an hour and comes out of the patch after meal claims. Leave at least one portion. Without a surplus, go empty-handed.
- **On the trail.** An interruption for water or rest marks the current cell. Walk to known fresh water. A tired traveller outside the Vale can leave a stone ring there and recover eight fatigue per hour. Retrace known steps to the mark. The food lasts less than a day on the road; eat before spoilage or cutting a pole. Hunger without provisions ends the search.
- **Moving.** More than four cells from the starting bed, a traveller can compete for a meal at a newly sighted wild patch. Only a successful meal leads to a camp decision. The usual remaining-fruit, fresh-water and distance tests apply. A new base replaces the previous one; a rest stop alone does not. A cut pole still has to be carried back and delivered.

### Shared woodpiles

`--settlements` selects `frontier-28`, including [timber expeditions](#timber-expeditions). Use a fresh name and a free port. Writing an hourly checkpoint through Mina's first repair can take several minutes.

```powershell
dotnet test --no-build --filter-class 'Firmament.Tests.SettlementTests'
dotnet run --project src/Firmament.Host --no-build -- --new woodpile-1430 --settlements --seed 1430 --ticks 9621 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open woodpile-1430 --port 51966
```

At <http://127.0.0.1:51966/>, open **Migration journal** and search for **H9407 · Mina**. Under **Shelter at home**, follow **Pole from Mara · H9307**. The woodpile then held two poles. **Return to paused** to see where the other one went. [Read the two households' history](ROADMAP.md#the-pole-next-door).

- **Supply.** After sleeping at a covered camp, a fed adult builder with no dependent and free hands can set out for a spare pole. A remembered sound roof gives the traveller a reason to come back. The usual hunger, water, cutting and carrying costs apply. A delivery to a covered bed fills the two-place woodpile before adding to loose wood. Each pole records the tree, supplier and delivery hour.
- **Upkeep.** In the final day of a roof's year, a resident who knows how to build can use the oldest pole to replace the covering on the same beam. A late repair can cover an exposed beam, but cannot recover spoiled food. An abandoned bed loses its woodpile when it falls to ruin.
- **Neighbors.** An independent builder standing at their uncovered home, out of local wood, can use a spare from a covered camp exactly one step away. The oldest pole stays for camp repairs. The neighbor pays one hour and two fatigue for one part. Work at the shared bed, deliveries, and withdrawals compete for the same work slot. The part records the builder and links back to the supplier.

### Returning timber

`--timber-regrowth` selects `frontier-29`, including [shared woodpiles](#shared-woodpiles). Use a fresh name and a free port. On the development machine the Release host took about 6 minutes 40 seconds to save through Roan's birth. Without `--new` it printed the snapshot and exited in 17 seconds.

```powershell
dotnet test --no-build --filter-class 'Firmament.Tests.TimberRegrowthTests'
dotnet run --project src/Firmament.Host --no-build -- --new returning-1425 --timber-regrowth --seed 1425 --ticks 16504 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open returning-1425 --port 51969
```

At <http://127.0.0.1:51969/>, press `/` and find **Kit**. Under **Timber trail**, choose **Regrew · H15708** to see the stem at `(29, 8)`. Return to the paused hour. **Last cut · H16269** takes you to Kit. **Previous cut · Fen · H12348** goes back one harvest at that site. [Follow the pole home](ROADMAP.md#the-fifth-harvest).

- **Timing.** Each cut leaves a stump for five full years (3,360 hours). One stem is available at the beginning of the due hour. Waiting longer never banks extra poles. Cutting it starts the interval again. The usual wedge, travel and carrying rules apply. No one learns where the stem is by waiting.
- **History.** `fellings` retains every cut in order, including repeat visits to the same site. `timberRegrowHours` tells the observer when to reveal the underlying tree again. Its absence means stumps are permanent. Reopening a save replays the original rules and checks the entire cutting history, including earlier harvests at sites cut again.
- **Save timing.** In one local trial of these 16,504 hours, the [write-ahead log](#recovery-contract) reduced elapsed time from about 35 minutes 35 seconds (`3ce2816`) to 6 minutes 40 seconds (`a726ed7`). The reopened world matched the headless state and all 157,521 incidents. These timings include printing the final snapshot and depend on the drive. The host still commits every hour.
- **Controls.** To isolate timber, compare `--settlements` with `--timber-regrowth` on the same seed. Both renew fruit. `--no-regrowth` disables both kinds of renewal under the new rules.

### Timber across generations

Run both timber rules from the repository root. This is a long headless study, separate from the test suite. It can take hours.

```powershell
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
dotnet run --project tests/TimberStudy -c Release --no-build | ConvertFrom-Json | Sort-Object seed, rules
```

Each line is one world's census. The runner compiles alongside the simulation sources so it can count residents at the close of each hour without making a copy of the whole journal every hour. It runs up to four independent worlds at a time. Completion order varies; match by seed and rules.

- **Population.** Run `1421`–`1430` with 30 founders and renewing food, once under `--settlements` and once under `--timber-regrowth`. No new ages, saves or observer inputs. Count the living at years 25, 50, 100 and 200. Births and parents exclude founding kinship. `extinctAt` is the last death, even though the clock continues to year 200.
- **Settlement.** Count each site once per threshold. At least one living resident must name the usable camp as a base every hour. An empty hour or a ruin breaks the run. Handoffs and trips away are allowed. `longest` is in hours; `generation` counts sites reaching 20 years.
- **Knowledge.** `roofers` counts living people who know how to support a roof. `learned` counts those who learned it from another person, by watching or practicing. `gaps` counts intervals when everyone who knew the method was gone but someone was still alive. It excludes the time before the first discovery and after extinction. Knowing the method does not put a roof over anyone's head.

### Survival with pole sharing and meal decisions

After building [the census](#timber-across-generations), select the second comparison:

```powershell
dotnet run --project tests/TimberStudy -c Release --no-build -- --decisions | ConvertFrom-Json | Sort-Object seed, rules
```

Each seed from `1421` through `1430` starts twice with the same 30 founders, renewable fruit and five-year timber regrowth. `frontier-29` is the control. `frontier-31` adds [sharing a spare pole](#sharing-a-spare-pole) and [weighing a meal against the walk to water](#food-or-water) together. This measures their combined effect. Separating the two would require a third run per seed with `frontier-30`.

Match the 20 rows by seed and rules. Check the controls against [the timber study](ROADMAP.md#a-forest-for-the-grandchildren) before comparing individual seeds. Count inhabited worlds and living people separately: a large population in one valley can hide an extinction in another.

### Sharing a spare pole

`--pole-sharing` selects `frontier-30` with [timber regrowth](#returning-timber). Use a fresh save name and a free port.

```powershell
dotnet test --no-build --filter-class 'Firmament.Tests.PoleSharingTests'
dotnet run --project src/Firmament.Host --no-build -- --new pole-1427 --pole-sharing --seed 1427 --ticks 214 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open pole-1427 --port 51971
```

At <http://127.0.0.1:51971/>, open **Migration journal**, search **Received a pole** and select Jori at hour 208. **Timber trail** shows the load. **Return to paused** brings you back to [the finished roof](ROADMAP.md#a-pole-for-jori).

A timber seeker who remembers leaving an uncovered camp can ask a resident within one step. Both must be adult builders with free hands, time to spare and no dependent. The resident must stand at a different, covered camp with two poles. The handoff takes an hour from each person and reserves the camp's work slot. The older pole stays. The seeker carries the other home along familiar ground, subject to the usual needs. Both accounts record the original supplier, tree and deposit hour.

### Food or water

`--food-and-water` selects `frontier-31`, including [pole sharing](#sharing-a-spare-pole). Use a fresh save name and a free port.

```powershell
dotnet test --no-build --filter-class 'Firmament.Tests.FoodAndWaterTests'
dotnet run --project src/Firmament.Host --no-build -- --new bend-1427 --food-and-water --seed 1427 --ticks 26 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open bend-1427 --port 51972
```

At <http://127.0.0.1:51972/>, press `/`, find **Ari**, open **Search full history** and choose **H18 · Food or water**. **Why** shows what Ari saw and estimated before the harvest. The outcome shows who ate. **Return to paused** takes you to the drink at hour 26. [Compare the two histories](ROADMAP.md#ari-at-the-pears).

- **When.** After existing commitments, a forager with hunger 40–99 and thirst at least 48 weighs fruit seen within reach this hour against the walk to familiar fresh water. Among patches in reach, choose the one with the most fruit, breaking ties by patch ID.
- **Estimate.** Use familiar ground and the current season's heat for the walk. Trying for fruit costs one extra hour at the starting spot. The return distance is the walk from the bank back within reach of this patch. Weather, other needs and competing claims can change the outcome.
- **Choice.** Try for food if hunger would stop the walk to water and back. Otherwise, try for food when it saves a return walk and projected thirst stays below 100. Drink first in the remaining cases. The normal harvest queue still decides who eats.

### Compare food memories

Use a fresh save name and a free port. This example uses the same rules as [Ari's decision](#food-or-water).

```powershell
dotnet test --no-build --filter-class '*FoodMemoryTests'
dotnet run --project src/Firmament.Host --no-build -- --new bela-1427 --food-and-water --seed 1427 --ticks 64 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open bela-1427 --port 51973
```

Open <http://127.0.0.1:51973/>. In the **Field journal**, find **Bela** and tap **Compare food memories** under **Seeking Bend pears**. The links revisit the latest count (H25), the previous walk (H20) and the original count (H0). **Return to paused** brings back the decision at H64. For a [choice that stays the same](ROADMAP.md#bela-remembers-six), find **Cora**, open **Search full history** and select **H45 · Seeking Hill pears**.

`GET /api/people/{id}/food-memory/{hour}` takes the starting hour of a `SeekFood` walk. The host replays through the preceding hour, checks the journal and changes just the remembered portion count for the previous destination to the count used on that walk. It keeps the sighting time, runs one ordinary hour and discards the replay. The response contains `comparison` or a `reason` why the comparison is unavailable. The save and rules stay unchanged.

On seed `1427` with `--food-and-water`, Zev set out for Pear grove at H363 remembering one portion. He saw it empty at H368. At H409 he was close enough to count again before leaving for Bend pears. Changing his old memory cannot change what he sees that hour.

### Camp life

Each new rule includes the preceding ones. Open an existing save with its original rules. Use a fresh name and a free port to try [Mina's vote](ROADMAP.md#what-mina-took-with-her). Building the history can take several minutes.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new mina-vote --traditions --seed 1430 --ticks 12554 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open mina-vote --port 51975
```

Open <http://127.0.0.1:51975/>. Find **Mina**. Under **What I remember**, the lesson at H5862 leads to the original vote at H5861. **Return to paused** brings you back to H12554. In **Settlements**, search for `13, -10` and open **Settlement history**. Search `H12554` for the two votes and the result.

- **Trust** (`--trust`, `frontier-32`). Keep the latest encounter per person. A completed meal handoff, a camp meal with the contributor present or a gift of timber can replace a prior grievance. A hungry adult may bypass a lone stored portion if the keeper who denied them is present. When choosing among eligible claimants for a third of a meal, prefer a past helper and pass over someone who refused help. A lost harvest race creates no grievance.
- **Barter** (`--trade`, `frontier-33`). An eligible visitor on a timber expedition from an uncovered camp can offer one unspoiled trail portion to a builder at a different camp within one step. They need time for the exchange and a margin for hunger and spoilage. The seller keeps one pole for the roof and can refuse for lack of space or a past refusal by the buyer. Both spend an hour. After a refusal the visitor keeps the meal and cannot offer it again on that trip. A sale uses the original expiry and the buyer must carry the pole home.
- **Customs** (`--traditions`, `frontier-34`). From age four until independence at twelve, a child can spend an hour with their caregiver at the caregiver's covered camp. Both must be free. A keeper teaches the current rule. Other caregivers can pass on a rule they learned as children. The first lesson sticks: as an adult the learner votes for that practice even at a different camp. A child gets no automatic knowledge at birth.
- **Inspector.** Tap a camp on the Town or Person map, or open **Settlements** in the journal. The count includes living residents away from their base and dependent children in their care. Visitors do not count. The record stays at the displayed hour while the clock runs. Follow a resident, a vote, a stored portion or a pole to its source. `GET /api/camps/{x}/{y}/events?through={hour}` returns events tied to the site through that hour, including each camp's side of a trade. A future hour or a site not yet founded returns 404.

### Turning back for camp

`--timber-return` selects `frontier-35`, including [camp customs](#camp-life). [Compare Cora's two walks](ROADMAP.md#one-hour-to-spare) without creating a save:

```powershell
foreach ($rules in 'frontier-34', 'frontier-35') {
    $world = dotnet run --project src/Firmament.Host --no-build -- --rules $rules --seed 1421 --ticks 1674 | ConvertFrom-Json
    $cora = $world.people | Where-Object name -eq Cora
    $bed = $world.camps | Where-Object { $_.site.x -eq 10 -and $_.site.y -eq -5 }
    "$rules at H1674: last used H$($bed.lastUsed), decays after $($bed.decayHours) hours"
    $world.events | Where-Object { $_.personId -eq $cora.id -and $_.tick -ge 1626 -and $_.code -eq 'EndedSearch' } |
        Format-List tick, detail
}
```

On a trip for a **spare** pole, a builder who saw nobody else at the bed remembers how long it can go unused. The builder cannot see later arrivals from the trail. After urgent needs, if the original camp is still their base and there is no stem to cut here, they count the shortest familiar walk home. They allow two hours per step for walking and detours, plus one to end the search and one to use the bed. When the remaining time reaches that allowance or falls below it, the builder ends the search. Hunger, thirst and rest can still delay the return.

The **Ended timber search** entry records the estimate in the migration journal and the camp's history. Only actual use resets the camp's clock. A decision to return buys no time.

### Seasonal blackberries

`--blackberries` selects `frontier-36`, including [the walk back to camp](#turning-back-for-camp). About one in four woodland fruit sites now bears blackberries. The seed determines which sites change. Their locations and initial four portions stay the same. Each summer day a bush replaces one picked portion, up to four. Unpicked fruit stays on the bush through the other seasons. With `--no-regrowth`, the original four portions are all it will ever bear.

Use a fresh save name and a free port to see [Mara's winter walk](ROADMAP.md#four-berries-in-memory):

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new winter-berries --blackberries --seed 1422 --ticks 622 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open winter-berries --port 51976
```

Open <http://127.0.0.1:51976/>, press `/` and find **Mara**. At Town or Person scale, switch **Fruit** to **Mara's memory**. The bush at `(14, 23)` has four portions in her last sighting. Switch to **Actual** to see the empty bush and its growing season. Resume and follow her through hour 627. Only seeing the empty bush changes her count.

### Fields, herds and weather

Each selector includes the earlier rules. Older saves retain their recorded behavior. Use a fresh save name and free port to [revisit the summer storm](ROADMAP.md#the-storm-at-aris-field):

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new field-1422 --harvest-first --seed 1422 --ticks 312 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open field-1422 --port 51977
```

Open <http://127.0.0.1:51977/>. Press `/` and find **Ari**. In **Settlements**, search for `31, 7`. Select the field to see the sowing at H289, then **Return to paused**. The goat's entry leads to its last feeding. **Regional survey** shows the displayed hour, including regions nobody has visited. Tap a square, use the arrow keys or select a weather type to cycle through affected regions. **Revisit** goes back a day without changing the live clock.

- **Cultivation** (`--farming`, `frontier-37`). A free adult at a covered camp can spend an hour and one of their own spare reserve portions on a trial row. They leave at least one portion. The grower must tend it 4–17 hours later. At 24 hours it yields two portions. After harvesting from two distinct plantings the grower spaces the seeds farther apart for three portions. The crop spoils 48 hours after ripening. Loss of cover, neglect or winter frost can end it sooner. A grower who sees frost destroy an autumn planting avoids autumn next time.
- **Husbandry** (`--husbandry`, `frontier-38`). A hungry adult can stalk a goat for an hour and spend a second hour on the catch. It can escape or someone else can get there first. Residents can pen a pair at camp, feed it with their own spare food or cut local browse, and milk a fed herd. A pair can produce a kid after 72 hours, up to four goats. A ruined camp or 48 hours without feeding loses the herd. A free adult without a dependent can tame a horse and practice twice before riding two familiar steps per hour toward food. Horses stay with the rider; there is no separate horse breeding or feeding cycle.
- **Regional populations.** The planet has 32 × 16 ecological regions, each 2,048 cells square. Sixteen terrain samples set each region's carrying capacity. Every 24 hours, all regions grow forage by season, graze, lose hungry animals and check for births on seven-day boundaries. Under pressure, part of a herd can move once into a better adjacent region, including across the longitude seam. Wild animals are counted in groups. Local encounters depend on place, day and remaining animals. Catching one removes it from its region and closes that encounter for the day. `--no-regrowth` disables planting, pasture renewal and wild births. Checkpoints preserve the regional counts and that day's catches.
- **Weather** (`--weather`, `frontier-39`). Daily conditions vary by region. Storms bring grass growth and sheltering; winter snow increases grazing demand. Exposure adds fatigue. Hurricanes can strike coastal regions in summer and autumn; wildfires can hit summer pasture. Their paths through individual sites can strip roofs, destroy fields and empty fruit patches. One region experiences an impact per 32,768-day interval, about 1,170 years, at a seed-dependent time and location. These are regional events with local effects. People receive no report from distant regions.
- **Learning from waste** (`--harvest-first`, `frontier-40`). A grower who sees an entire ripe row spoil learns to pick ripe food before asking for stored food. Being absent, eating part of the crop or losing it to weather does not teach this lesson.

To compare the meal choices without writing a save, run both rules for each seed `1421`–`1430` through hour `6720` with default regrowth, no interventions and no new ages. Count `Sowed` and `Harvested` incidents separately; `SavedShare` may describe part of the same meal. Compare against [the 20 recorded results](docs/harvest-census.jsonl).

### Council tallies

`--tallies` selects `frontier-41`, including [farming, herds and weather](#fields-herds-and-weather). To [follow Una's tally](ROADMAP.md#the-marks-una-left), use an unused save name and port:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new tally-1508 --tallies --seed 1508 --ticks 971 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open tally-1508 --port 51981
```

At <http://127.0.0.1:51981/>, open **Settlements**, search for `12, -17` and select the camp. Choose **Keeper: Rae** to revisit the vote at H964. Open the same settlement again. Rae holds office, but the tally still belongs to Una. Select **Council tally** to visit Una at H274. **Return to paused** brings you back to H971. In **Camp councils**, search for `12, -17` to trace the reading, vote and release.

- **Marking.** An elected keeper at a covered camp can spend a free hour cutting the two counts on a stick. This takes the same work slot as tending a field. The old tally remains until the keeper marks a new one. Losing the roof ends the office; the tally survives until the camp falls to ruin.
- **Reading.** At the next election, a resident with a taught custom follows it. Other voters present follow the local tally if one survives. A tie favors the contributor. With no custom or tally they judge the shelf, the nearby tree and their own need as before. Reading happens during the voting hour. A keeper still has to be there to apply the new vote.
- **Evidence.** The observer can trace the author, date, voters and allocation. The marks convey only the counts. For a comparison, run the same seed through H971 with `--harvest-first` in a separate world.

### Families on the move

`--boats` selects `frontier-46` and includes the five steps below. Start a **fresh** world with an unused name and port. An older save keeps its original map and decisions.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new voyage-1422 --boats --seed 1422 --ticks 240 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open voyage-1422 --port 51984
```

Open <http://127.0.0.1:51984/>. Use **Region** to see the streams feeding the lake. A badge counts people at their current positions. **Home camps** have a living resident and a bed still in use. Other camps have no residents. **Ruins** are sites whose beds have decayed. Zoom in to see individual travellers.

In **Migration journal**, search for **Yara** and revisit her lesson at H33. Under **Skills and lessons**, follow **Zev’s own practice** to H25. **Return to paused** brings you back to H240. Look up **Una** at H55 to follow the boat, or **Rae** at H196 to find the expedition. The migration journal keeps departures, discoveries and outcomes. **Search full history** includes each paddle stroke.

| Selector | New decisions and costs |
|---|---|
| `--waterways` · 42 | Runoff joins thin tributaries to larger channels and lakes. Both sides of a region boundary use the same river bends. At survey steps 2 and 8, a narrow channel can color a whole sample square. Walking and drinking use the individual cells. |
| `--aspirations` · 43 | A person can aim to explore, build, provide or teach. Experience can change that aim. Explorers may set out with a fresh meal even if they always take the shortest walk to dinner. Builders can start before exhaustion; providers can use food before it spoils. |
| `--migration-pressure` · 44 | At their bed people can see nearby competition for food. A failed claim or a short supply can prompt a household to look for room. The memory lasts fourteen days. They need a free hour and enough fruit to take a portion and leave one. A dependent travels with their caregiver. |
| `--parties` · 45 | Two available adults without dependents can agree to go together. Ordinary meals and stores take priority. They need two rations plus fruit left on the tree. A remembered refusal can stop the partnership. Both walk, drink and rest. One tries for a meal while the other checks the site. Each must still find food left and a short, familiar walk to fresh water. |
| `--boats` · 46 | A builder can use a standing stem and a wedge, bundle bank reeds or lash driftwood. Each hull takes material and hours of work. Paddlers can fish, turn back or lose a damaged hull. A water route never turns into a walking trail. |

**How a lesson spreads.** A teacher and a pupil within one step each give up an hour. A pupil needs to be at least four years old; a dependent learns from their caregiver. A dedicated teacher can demonstrate after one practice. Others need two practices, or a lesson and a practice. The lesson can change a later decision. Passing it on requires actual work. A lesson about packing for a river trip gives no map. A report of a route still needs checking on foot.

**Rediscovery.** Between four and eighteen, some children remember the particular bank that sparked their curiosity. They can act on that question as adults even if their ambition changes and no instructor survives. They still have to find food, prepare it and rest. A caregiver waits until the child is independent.

**Crossing by boat.** A lone adult works on a moored boat for three hours after gathering reeds or driftwood, five after cutting timber. Fish take 48 hours to return to a site and bank material takes a year with regrowth enabled. Two successful trips of at least three outward steps permit open water and visits to a different bank. A sailor must see fruit from the water, go ashore, compete for a spare portion and reboard. A hungry picker gets priority. The return follows the actual strokes in reverse. Salt water cannot refill the traveller’s water supply. A storm can cost the cargo and the boat. This supports short crossings and supply runs; moving a whole family by sea is still ahead.

**How far did they get?** Run the same four seeds for 25 years under `--harvest-first`, `--tallies` and `--boats`, with regrowth and without interventions or new ages. The furthest site ever adopted can be an empty ruin by the census. The current edge counts only inhabited camps. Both numbers use the shortest grid distance to the original 28 × 18 valley.

```powershell
dotnet run -c Release --file tests/MeasureExpansion.cs
dotnet run -c Release --file tests/MeasureLocalSight.cs -- recent 5
dotnet run -c Release --file tests/MeasureLocalSight.cs -- scaled 5
```

The sighting benchmark discards two warm-ups. `recent` advances a real `frontier-41` history for 2,400 hours. `scaled` adds distant sites and repeated groups to exercise lookups under load. It is a synthetic performance fixture. Compare the printed snapshot digests before comparing time and allocated bytes.

### Measure capacity at each pace

The [capacity results](docs/engine-capacity.jsonl) use a disposable Release build of `f32dbe1` on a Ryzen 7 5700X3D, .NET 10.0.16, server garbage collection, `DOTNET_PROCESSOR_COUNT=8`, `DOTNET_GCHeapHardLimit=200000000` (hexadecimal, 8 GiB) and `DOTNET_TieredCompilation=0`. Each trial starts a new process. The first mature timing, phase profile, ascending population series and beginning of the descending series shared the machine with a settlement census. Use these as local estimates.

Use `ValleyClock` with a format 5 `WorldStore`, incident archive and background keyframes. Set Historical pace, read `Recent` and advance two warm-up hours. Force a full garbage collection before starting the timer. Advance without timer waits and read `Recent` every hour. Count living residents after each step. Include that count and the wait to finish outstanding checkpoint work in the total. Verify the final hour and receipt and reject a storage warning, failed save or stopped clock. Keep setup, network, drawing and replay checks outside the timer. Divide the timed hours by the total seconds. The [pace budgets](#change-pace) describe throughput; individual hours can take longer.

**Fresh population.** Start `2326` on `frontier-96`. Use the dispersed plots in [MeasureScale.cs](tests/MeasureScale.cs) with no former residents. Keep the 127 founders, detaching their snapshot arrays with `Copy(forSnapshot: false)` before adding residents. Time H3–50, then request and finish a checkpoint with `Settle(world)`. Charging one full checkpoint in 48 hours is conservative. The short interval keeps the starting population in play: in a pilot with 1,000 residents only 319 survived to H170. Run the listed populations in ascending and descending order. Compare private state via [DeepState](tests/Firmament.Tests/DeepState.cs), the full ordered journal and the recent trail at H50.

**Mature population.** On a disposable copy, use the audited H93913 state of `72486251` (`frontier-81`), including 219,219,703 incidents. Verify the original keyframe with its version 1 reader and the recorded digest. Check the recent trail and resident count. Prepare a current keyframe and receipt on the copy and require an open with zero hours replayed. Time H93916–94083, including the scheduled checkpoint at H94080. Call `Settle(null)` to finish it. Reopen and require three replayed hours. Compare private state, new ordered incidents and recent trails across the runs and reopens. Compare the latter two digests with the [earlier week](docs/engine-decisions-parallel.jsonl). Private field layouts have changed since then.

In a separate build, time successive sections of `AdvanceHour`: through care indexing, through `ArrangeDrying`, through the decision loop, through `FinishCrossings`, `VisitCamps`, and the remaining simulation. Then time journal maintenance, snapshot capture, saving through the checkpoint offer, and `Recent`. These elapsed times include overlapping background work. Use the uninstrumented trials for capacity.

#### Check repeated decisions and journal reads

Repeat the [mature capacity trial](#measure-capacity-at-each-pace) on `88b5efc` and `1832301` in both orders. Start a new process and use a fresh copy of the same checkpoint for each week. Record `Advance` plus `Recent`, the total including the outstanding write, and process CPU time. Reopen from H94080. Require the three replayed hours, private state, ordered incident digest and recent trail to agree with [the earlier capacity study](docs/engine-capacity.jsonl). Compare `hour`, `part`, `size` and `events` for all 170 new history rows and the digests in `keyframes`. The [fourth pair](docs/engine-clock.jsonl) ran with no concurrent builds or tests, candidate first.

Use separate instrumented builds to count decisions. In `SelectDecision`, count a second call for the same resident in the same hour as a retry. A parallel group can stop at a shared action and leave it for the serial pass. After both passes but before `WatchDepartures`, compare each living resident with their final plan. Count equal goals, equal cells and unchanged fruit-memory array references separately. `quiet` counts all three together. Even then, thirst, fatigue, weather and other people's claims may have changed.

Time the parallel and serial passes separately. `arrive` covers committing movements and recording discoveries. `RevealPatches` measures the survey before decisions. `ArrangeDrying` includes the later workshop passes through construction. The counters add work and the profiles shared the machine with other trials. Use only the uninstrumented weeks to compare throughput.

For the paging check, run `dotnet test -c Release --no-build --filter-method '*OnlyASkippedPollReadsBackAMultiPageHour'`. The test counts archive reads while saving a three-page hour and asking for the most recent incidents. It also checks that the compressed history matches the original numeric projection.

#### Time the repeated selections

Run the [mature capacity trial](#measure-capacity-at-each-pace) twice on `17c7207` with a separate profiling build. The [retry profile](docs/engine-retries.jsonl) counts only H93916–94083. In `SelectDecision`, start before `HourlyThirst`, split after `Perceive` and stop when `Commitment` or `ChooseAction` returns. Read `GC.GetAllocatedBytesForCurrentThread()` on either side of selection. Time `choice.Execute()` separately. Keep observation publication outside both timers.

Mark the parallel pass around `PlanIndependent`. Keep four sets of thread-local totals. Classify each worker selection as `independent` or `discarded`. For the latter, write the hour into an array indexed by resident ID. Each resident belongs to one group. After the workers join, a serial selection with a mark for this hour is `retried`; the others are `serialOnly`. Require one retry per stop and check the totals against the [earlier census](docs/engine-clock.jsonl). The categories describe where selection ran. They do not establish whether two choices were identical.

Record elapsed milliseconds and the change in `GC.GetTotalPauseDuration()` for each phase. `before` ends just before `PlanIndependent`; `indexAndGroup` ends after `DecisionGroups`. `parallel` runs from there until the workers join. `serial` ends before `WatchDepartures`; `after` covers the rest of the simulation up to the history capture. These phases exclude publication and saving. Per-selection times include pauses, which varied even in the serial phase (0.26 and 1.23 seconds). Compare throughput only on builds without probes. Use a separate pair of builds to count terrain hits and misses across all callers at the packed entry comparison in `PlanetMap.Terrain`. Scheduling can change the hit rate.

Use the [same checks for blocks, receipts and replay](#check-repeated-decisions-and-journal-reads) in all runs. The uninstrumented trial order was `base` (8,192 terrain slots), `terrain` (262,144 from construction), `candidate` (grow once after surveying at least 2,048 distinct positions outside the valley interior), then `control` (unchanged). The two larger tables were experiments.

#### Check the resident clock

Repeat the [capacity trial](#measure-capacity-at-each-pace) in the order `17c7207`, `12e17fa`, `12e17fa`, `17c7207`, one fresh process and copy per week. Include the time to finish the scheduled checkpoint and use process-wide allocation counts. The [results](docs/engine-resident-clock.jsonl) report decimal GB. `peakGB` is the process peak working set sampled after settlement, including setup. The terrain table starts at 64 KiB and grows once to 2 MiB before a survey with at least 2,048 people on the roster, including past residents. A separate map for region requests keeps the small table.

Use [the retry timers](#time-the-repeated-selections) in a separate build of `12e17fa`. A turn deferred beside a fire before selection counts as `serialOnly` if it reaches the serial pass with no earlier selection. For the phase rows, time consecutive intervals ending at these boundaries:

| Rows in execution order | End of each interval |
|---|---|
| `seasons`, `survey`, `lessonPairs`, `councils` | Field growth, patch discovery, lesson pairing, council meeting |
| `commerce`, `travel`, `before` | Crossing arrangements, trek arrangements, start of `PlanIndependent` |
| `indexAndGroup`, `parallel`, `serial` | Groups formed, workers joined, ordered plans complete |
| `arrive`, `claims`, `campVisits`, `after` | Movement, crossings finished, camp visits, start of history capture |
| `publish`, `journal`, `snapshot`, `commit`, `recent` | Start of save, archive trimmed, snapshot ready, checkpoint offered if due, `Recent` returned |

Within each saved hour, time archive trimming and snapshot capture after collecting the incident batch. In `WriteBlocks`, time serialization through `Finish`, splitting out compression and the SQLite insertion with its ordered hash. Time `transaction.Commit()` separately. Sum the smaller of (encoding + compression) and (trimming + capture) for each hour. This estimates the most time those two intervals could overlap at unchanged cost. It assumes no scheduling overhead. The clock still commits each hour before publishing it.

For fresh `frontier-96` controls, use 2,500 and 10,000 people for 48 timed hours on each build. Check H50 against [the earlier digests](docs/engine-capacity.jsonl). For the rules comparison, run seed `2326` for 72 hours with four decision workers requested, every `RuleSet` and both regrowth settings. Compare `DeepState.Read`, the full ordered journal, `ValleyClock.Recent(snapshot)` and the complete observation between builds. This short check covers the start of each history; the mature replay covers `frontier-81` only.

#### Compare large settlements

Use the [saved clock procedure](#measure-capacity-at-each-pace) on both builds. For the mature week keep the original `frontier-81` world and check the three hours replayed on reopen. For fresh populations use `frontier-101`, seed `2326`, and the same plot generator. Time hours 3–50 with a recent view after every hour and include the wait for the final checkpoint. Verify identical ordered incidents, recent trails and private state before comparing times.

Run the reference, candidate, candidate and reference in fresh processes for the mature week, 25,000 dispersed founders and 1,000 living with 100,000 former residents. Run these comparisons serially. At 15,000 and 100,000, repeat the fresh comparison in reverse order. Use single comparisons at the other sizes to check that histories still match. Timings at one population do not establish a speed limit for older settlements.

The saved clock excludes the first two hours, when many wild patches first enter the world. To measure those discoveries too, use the same version of `MeasureScale.cs` on both builds with `synthetic 1 100000 --rules frontier-101`. Its allocation counter covers the simulation thread; the saved clock counts allocations across the process. Neither figure measures retained memory.

#### Compare a saved town with and without map readers

Use the [saved clock settings](#measure-capacity-at-each-pace) and disposable directories on the study drive. Build the observer first. Keep each build paired with its own checkpoint directory. The Windows key, build identifiers and culture all participate in verifying a checkpoint. A full audit is a valid recovery, but it invalidates a timing trial that requires a particular starting point.

**An older town with streets.** Start seed `65795824` on `frontier-101` with regrowth. Use a running `ValleyClock` with a format 5 store, incident archive and background checkpoints from founding. Stop advancing at hour 4,357, call `Settle(world)` and close the store. Expect 336 living residents and 900,603 incidents. Reopen from that checkpoint with zero hours replayed. Warm up for two hours, then time hours 4,360–4,527 with `Recent()` after every advance and `Settle(null)` at the end. Require the receipt for hour 4,368. Close and reopen again. The remaining 159 hours must replay to the same [private state](tests/Firmament.Tests/DeepState.cs), whole ordered journal and recent trail. Check the three digests separately.

For attribution only, time `SurveyStreets()` and the section from the end of `ArrangeDrying` through the last individual decision in `World.AdvanceHour`. Accumulate wall time across the 168 measured hours. Parallel workers overlap. Keep these counters out of the before/after comparison.

**Live map cost.** Use the dispersed [synthetic plots](tests/MeasureScale.cs) on `frontier-101`, seed `2326`. Advance two warm-up hours and 24 measured hours. Run once without reading the map and once with four separate viewer IDs. In the latter, call the same clock selection and `MapFeed.Read` as `/api/map` for each viewer after every advance, passing back its previous revision. Select `(hour - 1 + 27 * viewerIndex) % startingPopulation`. Exclude HTTP and JSON encoding. Neither trial should enumerate the full population just to count residents during timing. Include `Settle(world)` and require the receipt at hour 26. Check private state, incidents and recent trails outside the timer. Compare the four-reader run with the unattended run as well as with the other build.

**Dense control.** With two logical processors, use `dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 1 2500 --rules frontier-101 --dense`. The thread allocation counter excludes work on other threads. The independent memory, decision and route experiments used the same starting state and matched all 16,436 incidents and the complete snapshot.

**Worker limits.** On 25,000 dispersed founders, compare eight and sixteen logical processors in both orders. Vary the group limit in a disposable build and then hold `DOTNET_PROCESSOR_COUNT=16` fixed while comparing the two limits. Changing the processor count alone also changes server garbage collection and checkpoint parallelism. In the exploratory run before decision group pooling, the second comparison took 11.44 seconds with eight groups and 11.20 with sixteen. The two sixteen-group runs differed by 0.48 seconds. Keep the current limit of eight.

**Replay across builds.** For each `RuleSet` with regrowth off and on, advance seed `2326` for 72 hours. Use one decision worker on the reference and force 2, 8 and 16 on separate candidates. Compare `DeepState.Read`, the entire ordered journal, `ValleyClock.Recent(snapshot)` and the published snapshot. For the longer headless checks, compare `--rules frontier-101 --seed 2339 --ticks 1344` and `--rules frontier-101 --seed 65795824 --ticks 672` byte for byte between one and eight logical processors.

#### Check the saved clock after AGY

Use the [saved clock settings](#measure-capacity-at-each-pace) and compare against `f30ecdb`. Keep the control and candidate in separate directories. Build the observer before the Release host. Run all four trials in fresh processes in this order: control, candidate, candidate, control. Finish builds and tests before starting the series. Each trial includes three workloads:

- On a new disposable copy of the audited `frontier-81` save, follow the mature procedure above from hour 93,913. Include checkpoint completion. Reopen at hour 94,083 and require three replayed hours. Compare the 170 `(hour, part, size, events)` rows in order, the checkpoint receipt digests, private state, recent trail and all 1,485,636 new incidents. Keep the separate replay encoder as the reference for the one-pass checkpoint writer.
- On `frontier-101` seed `2326`, time 48 saved hours after two warm-up hours with 25,000 dispersed founders. Finish the requested checkpoint at hour 50.
- Repeat with 1,000 living and 100,000 former residents. For both fresh runs compare the complete journal, recent trail and private state. Use the same `Recent()` call and living count in every build, including the mature run.

For the older street profiles, follow [the saved town procedure](#compare-a-saved-town-with-and-without-map-readers) with two starts: seed `65795824` at hour 12,011 and `2339` at hour 14,527. Require zero replayed hours on the initial open, then 85 and 81 respectively on the final open. In a separate build time the pre-decision passes, perception, commitments, other choices, execution, movement and camp visits. Both towns are below the default parallel decision threshold. Keep these instrumented timings separate from the comparison above.

For the walk check, compare each remaining step on a remembered course with a fresh search from that position. Include a closed door, a walker already outside, a new address, inherited access, a changed street observation and a newly known well. Compare both the next step and the remaining hours. Use the [worker and headless replay comparisons](#compare-a-saved-town-with-and-without-map-readers) for the complete decision loop.

To isolate repeated walks with an unchanged map, give each of 80 people a fresh two-row trail from x = 700 through 859, starting in the first row with home at its far end. For walker `i` (zero based), row one is `y = 100 + 3i`. Place 24 rubble sightings at `x = 700 + 6n + i % 5`, alternating rows from the first, with `n` starting at zero. Call `Valley.Route` with reach zero and wrapping on, changing only the person's position after each step. Use two logical processors, one warm-up and three measured passes per process, reversing the build order on the repeat. Verify the same step and distance sequence. This fixture does not survey new streets or run the rest of the town.

For the scale checks, start seed `2326` under `frontier-101` on both builds using the [synthetic plots](#measure-population-scale). Use 5,000 densely settled founders and 100,000 dispersed founders through hour 26, then 250,000 dispersed founders through hour 10. Include the first two hours in the history. Request and finish a checkpoint at the final hour. Compare the ordered incidents, recent trail and private state. These short trials check agreement across builds. They do not establish sustainable population limits.

For the one-million-founder case, require 25 GiB of free physical memory and 50 GiB of free disk space before starting. Set `DOTNET_GCHeapHardLimit=400000000` (hexadecimal, 16 GiB). Use dispersed plots and end at hour four, timing hours three and four plus the wait for the requested checkpoint. Exclude generation, warm-up and digest checks from that time. Only the mature and older-town trials above exercise reopening.

### Measure population scale

For the live journal, run `dotnet run -c Release --file tests/MeasureRecent.cs`. This advances a coastal village for three years, warms up the live view for one day and times another 168 updates. Each result is checked against a fresh scan. The timer excludes world advancement, serialization, storage and network traffic. To reproduce the [Phase 4 comparison](ROADMAP.md#phase-4-exit-evidence), use separate checkout directories for the two hosts with the same `MeasureRecent.cs` in each. In a fresh PowerShell session set `$env:DOTNET_TieredCompilation='0'` and `$env:DOTNET_PROCESSOR_COUNT='2'`. Use `--dense` on the 1,000- and 5,000-person scale commands.

Run the scale cases serially in one Release process. In a fresh PowerShell session, disable tiered compilation so the runtime uses optimized code from the first measured hour:

```powershell
$env:DOTNET_TieredCompilation = '0'
dotnet run -c Release --file tests/MeasureScale.cs -- smoke
```

`smoke` times each case once. For a longer comparison replace `smoke` with `matrix 3` for three timed runs per case. Neither mode opens a save.

- **Population and density.** Both start with 30 ordinary founders on `1422` (`frontier-46`). Smoke doubles 160 people to 320 on dispersed and crowded banks. The matrix doubles 1,000 to 2,000 at both densities, then tests 5,000 at both densities and 10,000 crowded. It also runs 1,800 and 5,000 crowded on `2326` (`frontier-68`) and checks three first-day births among 25,000 dispersed residents on `2326` (`frontier-81`). These larger populations are synthetic first-day loads. For each doubling, the ratio divides the larger population's median 24-hour total by the smaller one's. The slowest individual hour is reported separately.
- **Pottery in use.** Both time the unmodified coastal village on `2326` (`frontier-68`) at hours 1–24 and 79–102. The study checks that nobody seals a pot in the first window and that someone [seals one pot](ROADMAP.md#the-pear-and-the-goat) in the second. The first 78 hours of the latter run are untimed. Births and other work also change between windows, so the difference includes more than the cost of sealing one pot.

For a large disposable population, use `synthetic REPEATS POPULATION [--rules RULES] [--dense] [--deceased COUNT]`. The default is `frontier-81` for comparison with the original study. To exercise settlement streets, use `--rules frontier-101` on both layouts:

```powershell
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 2 25000 --rules frontier-101
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 2 25000 --rules frontier-101 --dense
```

`POPULATION` includes the 127 coastal founders on seed `2326` and must exceed 127. Choose a ruleset with coastal founders. The study adds adults directly at hour zero. It searches the original 1,024-by-1,024 square first, then expands outwards as needed. Dispersed households settle along fresh water. `--dense` also fills nearby plots inland and requires an average of at least two neighboring homes per resident. Use a larger population if the original village dominates that average.

Only the starting population is prescribed. The simulation runs its usual first day, including births and deaths. The study checks each birth against the child's ID, parent and birth hour, checks the plots, and compares each run's full snapshot and ordered incidents with a warm-up. No save is opened or created. Use this to measure population and density; use a [saved week](#measure-the-saved-clock) to measure the cost of accumulated memories, history and durable writes.

**Former residents.** Keep the same 1,000 living people and vary how many deceased people and empty plots the engine retains:

```powershell
foreach ($count in 100000, 10000, 0) {
    dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 3 1000 --deceased $count
}
```

`--deceased` defaults to zero. The study places former residents after the living, preserving the starting IDs, homes and trails of the living. Each former resident has a distinct plot with no standing structure. Their deaths predate the study, so there are no extra death incidents. Adjacent pairs count starting homes of the living; total home sites include former residents. This measures the cost of retaining people and plots. It generates no earlier generations of memories or journal entries.

Compare the starting digests with former residents and their plots excluded. On a day without births, compare the similarly filtered final digest with the zero-deceased run's full digest. Both include the ordered journal. `smoke` and `matrix` check the 1,000-person control day against 10,000 former residents. Other scenarios can differ: total headcount affects the order of home claims, and new children receive IDs after the last retained person. Every repeat still has to match the full digest for its own case.

To time a particular job, use `work REPEATS RULES SEED FROM ACT COUNT [FOUNDERS]` with a coastal village (`frontier-59` onward). The runner advances to `FROM` before starting the timer. The next 24 hours must contain exactly `COUNT` incidents with the named `Act` code. A zero count verifies that the selected action never occurred during that day. Supplying a larger founding population adds dispersed residents to the village for a synthetic load comparison. For example:

```powershell
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-72 2326 1443 ThinnedRow 1
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-72 2326 0 ThinnedRow 0 256
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-72 2326 0 ThinnedRow 0 512
```

The first case measures the day Quin uses a copper blade. The others double the founding population before any blade exists. Compare timing across the last two to study population cost. Differences between days include all the other work people did.

To repeat the [five workdays](ROADMAP.md#five-trades-in-one-village), run each command again with the previous rule number and a final count of `0`. Use `--no-cache` after changing the core so the file-based runner picks up the new action codes.

```powershell
$env:DOTNET_PROCESSOR_COUNT = '2'
$env:DOTNET_TieredCompilation = '0'
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-73 2326 503 WoveCloak 2
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-74 2326 693 CastGlass 1
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-75 2326 76 Irrigated 3
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-76 1430 287 Replanted 1
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-77 2326 191 GoatHaul 1
```

For the population comparison, use `work 3 frontier-77 2326 0 GoatHaul 0 256`, then `512` in the last position. Repeat with rules 72 through 76. For all five trades in a single history, start the host with `--livestock --seed 2339 --watch-from 1466` and open **Settlements** at `-30951, -5713` to see the unfired bricks.

Each case gets its own warm-up. Every repeat must match its SHA-256 digest of the complete final snapshot, including the journal in emission order. Across builds use the same `MeasureScale.cs`, machine, runtime and settings. Match rows by seed, rules, layout, hour range and population; check the digests before comparing the median of the 24-tick totals. The study counts adjacent pairs of homes at the start and reports population and total events at the end.

The timer covers 24 calls to `World.Advance`. `p95` is the 23rd fastest of the 24 hours. Bytes count allocations on the simulation thread during those hours; setup, observation, hashing, saving and rendering are outside the measurement.

To run a single case, supply `30`, `1000`, `1800` or `5000` and a positive repeat count. Beyond the founders, each added adult starts aged 20–39 with a distinct plot, no food memories and no dependents. Dispersed residents know just their own cell beside fresh water. Add `--dense` for crowded banks at any of the larger sizes:

```powershell
dotnet run -c Release --file tests/MeasureScale.cs -- 1000 3
dotnet run -c Release --file tests/MeasureScale.cs -- 5000 3 --dense
```

The benchmark fills neighboring plots up to four steps inland from each bank. Each new resident starts with a walk to water. The script counts distinct pairs of homes sharing an edge and requires at least two neighbors per resident on average. These worlds are for measuring a crowded day. They cannot be reopened as ordinary saves.

For the pottery rules and the coastal founders on seed `2326`, use:

```powershell
dotnet run -c Release --file tests/MeasureScale.cs -- 1800 3 --dense --pottery
dotnet run -c Release --file tests/MeasureScale.cs -- 5000 3 --dense --pottery
```

These are first-day tests. A settlement of 1,876 people on day 2,502 had accumulated over 2.8 million trail steps, 44,084 fruit patches and 12,974 camp records. Measure those costs separately. For a long, disposable replay, use `--pottery --seed 2326 --watch-from 60042`. Allow substantial memory and time. Follow person `787` and compare the first map download with subsequent hours. Measure simulation, snapshot creation, storage and the browser separately. Include a full checkpoint in any weekly save comparison.

#### Profile one simulation day

The [E1.2 study](ROADMAP.md#e12--cpu-cost-of-a-simulation-day) uses two Release builds of `3e562fc` on Windows: the unmodified benchmark for elapsed time and a disposable copy with counters for attribution. Run these cases serially in each build, one process per case. The heap limit is hexadecimal (6 GiB).

```powershell
$env:DOTNET_PROCESSOR_COUNT = '2'
$env:DOTNET_TieredCompilation = '0'
$env:DOTNET_GCHeapHardLimit = '180000000'
foreach ($former in 0, 10000, 100000) {
    dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 3 1000 --deceased $former
}
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 3 25000
```

Discard one warm-up per process. Time three fresh days of 24 calls to `World.Advance`. Exclude placement, forced collection between runs, observer snapshots, serialization and output. Require every full snapshot digest to match the unmodified run of that case. For the three 1,000-person cases, also compare the starting and ending digests with former residents and their plots excluded. The 25,000-person day has different residents, births and activity.

In the disposable copy, insert a counter read immediately after each of these original lines of `src/Firmament.Core/World.cs` at `3e562fc`:

```text
80, 82, 83, 84, 85, 86, 87, 88, 89, 90, 96, 97, 98, 105, 106, 108, 111, 112, 113, 114, 115,
116, 117, 120, 122, 123, 124, 125, 129, 138, 139, 141, 149, 152, 162, 163, 164, 165, 167, 168, 169, 170
```

Line 80 marks entry. Store `QueryThreadCycleTime(GetCurrentThread())`, `Stopwatch.GetTimestamp()`, `GC.GetAllocatedBytesForCurrentThread()` and `GC.GetTotalPauseDuration()` in a preallocated array. Reject incomplete days: `frontier-81` reaches all 42 markers each hour here. Subtract consecutive readings within each hour to get 41 non-overlapping intervals. Sum each interval over the day. Include nested calls in their enclosing interval exactly once.

For a phase's share of daily cycles, take the median of the three daily percentages. To rank the added work, subtract the control's median cycles from the median with 100,000 former residents, for each phase and for the whole day. Divide the phase difference by the whole-day difference. Repeat the two endpoints in reverse order. Thread cycles include work charged to that thread during collection. Process-wide collection pauses overlap the intervals; report them separately. A pause during a task does not establish which task triggered it.

For a closer look, split the same intervals after `World.Timber.cs:17`, `World.Crowding.cs:95,96`, `World.Drying.cs:82–86` and `World.Pottery.cs:35`. Inside `FindPeopleWithinStep`, count and time only the rebuild from `peopleAt.Clear()` through `indexedLocations = true`. Charge it to the phase that requested the lookup. It is already included in the daily total.

**Reference results.** Windows x64, Ryzen 7 5700X3D, 64 GiB RAM, .NET 10.0.16, SDK 10.0.116. Medians per simulated day from the first comparison. The cycle and pause columns come from the instrumented build.

| Living | Former | Unmodified | Instrumented | Million thread cycles | Collection pauses |
|---:|---:|---:|---:|---:|---:|
| 1,000 | 0 | 46.9 ms | 48.4 ms | 144.8 | 1.8 ms |
| 1,000 | 10,000 | 157.1 ms | 154.2 ms | 427.3 | 24.6 ms |
| 1,000 | 100,000 | 999.7 ms | 855.1 ms | 2,459.6 | 52.9 ms |
| 25,000 | 0 | 2,657.8 ms | 2,682.4 ms | 7,247.9 | 484.1 ms |

In reverse order the unmodified endpoints took 958.7 ms and 48.2 ms. The individual unmodified runs with 100,000 former residents ranged from 938.3 to 1,323.9 ms across both orders. Use the unmodified runs for elapsed time and the profiles for ranking. Differences between builds do not measure a speedup.

#### Measure allocations and retained memory

Repeat the [four CPU study cases](#profile-one-simulation-day) at `0134b55` with the same Release settings. The [E1.3 study](ROADMAP.md#e13--temporary-allocations-and-retained-memory) uses a disposable copy of `tests/MeasureScale.cs`. Keep the starting snapshot and its checks in a separate method that returns only the comparison digest. Returning from that method releases the snapshot before measuring the world.

For each fresh day, measure the managed heap before construction, after checking the starting state, after 24 advances before observing the result, and after returning from the day with only the measurements and verification results. At each boundary call `GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true)`, wait for pending finalizers and repeat the collection. Read `HeapSizeBytes - FragmentedBytes` from `GC.GetGCMemoryInfo()`. Subtract the pre-construction reading for each day. Keep the world alive through the final observation. No forced collection goes inside the 24 advances.

| Living | Former | Allocated during day | Live at start | Live at end | Net growth |
|---:|---:|---:|---:|---:|---:|
| 1,000 | 0 | 63.58 | 15.14 | 17.65 | 2.51 |
| 1,000 | 10,000 | 168.82 | 22.07 | 25.16 | 3.09 |
| 1,000 | 100,000 | 1,115.95 | 84.45 | 92.67 | 8.22 |
| 25,000 | 0 | 1,613.99 | 39.19 | 95.53 | 56.34 |

Decimal MB, median of three days after warm-up. Allocations count simulation-thread bytes. Live sizes cover the process's managed heap, including caches. Growth is the net change after collection; objects present at the start can also die during the day. Releasing the world left less than 1 KB above the pre-construction reading in each trial.

Bracket just the first `foreach` over `people` in `ArrangeCrossings`, `ArrangeDrying`, `ArrangeRacks` and `ArrangeWorkshops` with `GC.GetAllocatedBytesForCurrentThread()`. Sum the differences and `people.Length` at each loop entry separately, excluding subsequent calls such as `ArrangeRacks` inside `ArrangeDrying`. Inspect the Release `newobj` instructions before the first eligibility test: two compiler-generated closures per visit in crossings, one in each work loop. The four totals matched **104, 40, 40 and 40 bytes per visit** on all 12 days, including 600,003 visits per loop on the day with three births. All full snapshot and ordered journal digests matched the E1.2 controls. The filtered starting and final digests also agreed across the three former-resident cases.

#### Separate population growth from history

The [E1.4 study](ROADMAP.md#e14--population-and-history-growth) uses `105f627` and the [E1.2 Release settings](#profile-one-simulation-day). Run one process at a time. Use one untimed warm-up and three fresh 24-hour days per case. With seed `2326`, `frontier-81`, dispersed homes and no saves, time only the 24 calls to `World.Advance`. Record elapsed time, the slowest hour and simulation-thread allocations. Require each final snapshot digest, including the journal in order, to match its warm-up.

```powershell
foreach ($living in 1000, 2000, 5000, 10000, 25000) {
    dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 3 $living
}
foreach ($former in 100000, 10000, 0) {
    dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 3 1000 --deceased $former
}
dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- work 3 frontier-81 2326 0 Reclaimed 0
foreach ($living in 100000, 25000, 10000, 5000, 2000, 1000) {
    dotnet run --no-cache -c Release --file tests/MeasureScale.cs -- synthetic 3 $living
}
```

For each history comparison, start again with 1,000 living residents, 625 adjacent pairs of homes and the original 23 coastal pear patches. In a disposable copy of `MeasureScale.cs`, change one input after `AddResidents` and before the first observation. Reuse `Check` and `Digest`. Take [live heap readings](#measure-allocations-and-retained-memory) outside the timed day. Repeat the cases in reverse order. All added history is synthetic and stays in memory.

- **Journal.** Prepend 0, 10,000 or 100,000 cyclic copies of the original 1,127 hour-zero incidents to the `events` builder. Copy each record and its detail string. Use only `ChoseAim` and `Saw`; neither withdraws boat materials or fish. Check every copy against the untouched sequence at both ends of the day. Remove exactly the prefix for comparison with the control. Leave the two resource indexes cold. In a separate diagnostic, record the hour and journal count when `LastBoatTake` runs.
- **Abandoned frames.** Keep 10,000 former residents in all three cases. Start at the highest ID and choose the first 0, 100 or 1,000 bare plots with two adjacent forks more than 25 steps from every living resident. Use one branch and place a beam between the forks, built by the former resident at hour −2, one hour before death. Leave the bed uncovered. Check supports, stock, dates and vacancy at both ends. Restore just those plots to `Frontier.Bed` for comparison against the bare-plot control, retaining all former residents. Count `VacantBed` calls and candidates in a separate build.
- **Walking trails.** For each of the 873 added adults, start at home. Visit land in breadth-first order using `Frontier.Neighbors`, excluding water, Alder Vale and duplicates. Keep the first 1, 32, 33, 256 or 1,024 cells. Keep coastal founders and food memories unchanged.
- **Food sightings.** Start again from the original population. For each of the 127 coastal founders, start the same search from their original trail. Keep the original cells and the union of predecessor paths to all 23 pear patches, in discovery order. Freeze these routes across cases (33,068 cells across all residents). Keep the original sighting first, then choose other patches in discovery order up to 1, 8, 9 or 23 total sightings per founder. Use hour-zero portions and sort by patch ID. Check distinct cells, connected land, access to fresh water and a reachable tree for each memory. The adjacent sizes straddle the thresholds for caching water routes above 32 cells and ordering food routes above eight sightings.

All journal and frame cases must reproduce their controls at hours 0 and 24 after removing only the staged differences. Check all 6,192 subsequent incidents in order. A person with a different map or memory can make a different choice, so the knowledge comparisons require matching starts after removing the added knowledge and identical outcomes on repeats of each individual case.

**Reading the [results](docs/engine-scaling.jsonl).** Each `ascending`, `former` or `descending` row records three days in run order. `descending` includes the natural 127-founder control before the synthetic sequence. The four history series record six days per level, three in each order. Use the median within each row. `dayMs` and `slowestHourMs` cover advancement only; `allocatedBytes` is cumulative, so it can exceed the 6 GiB heap limit. `liveStartBytes` and `liveEndBytes` subtract the pre-construction heap. `scanHoursMs` sums the two complete hours that initialized the boat and fishing indexes. The 10,000-copy days ranged from 48.27 to 82.28 ms. Use the exact number of records scanned to establish the effect of journal length. The host's disk-backed pages and real journal payloads need separate measurements.

**Attribution.** In a separate Release copy, sample elapsed time and thread allocations around `World.cs` lines 105, 130–138, 142–149 and 168 at `105f627`. These are `reveal`, `decide`, `arrive` and `births` in the two `profile` rows. Inside `RevealPatches`, count the length of `patches` immediately before each append at `World.Exploration.cs:64`. Time and count allocations for that statement separately. Its `append` figures are already included in `reveal`. Cross-check the total references copied by summing IDs of the newly discovered wild patches in an unmodified run. Exclude orchards planted by residents, which enter the array separately. For the frame diagnostic, bracket each `VacantBed` call with the allocation counter. The Release compiler creates two closure objects per candidate before the distance check.

### Measure save growth

```powershell
$output = Join-Path ([IO.Path]::GetTempPath()) ("save-study-" + [guid]::NewGuid().ToString("N"))
dotnet run -c Release --file tests/MeasureSaveGrowth.cs --artifacts-path $output -- smoke
dotnet run -c Release --file tests/MeasureSaveGrowth.cs --artifacts-path $output
```

This separate study starts an ordinary `--households` world on `1422` with 30 founders and renewing food. It saves every simulated hour in a disposable SQLite database. The short run checks hours 24 and 48. The full run closes and reopens the database after years 1, 5 and 10. Each recovery must reproduce the clock, state and complete ordered journal. The study removes its own temporary database on exit.

The reported heap includes managed runtime data still in use after collection, measured before reopening. File size is measured after closing SQLite. Reopening includes validation and replay. These measurements describe one process and one particular history; resident count alone cannot predict them.

#### Measure the saved clock

Use the generated weekly control first. For a mature comparison, substitute a **closed development save** for `alder`. The runner copies it under exclusive read access and advances only its disposable copy. Leave enough space for another database and a full replay.

```powershell
dotnet restore tests/RecoveryStudy --locked-mode
dotnet run -c Release --no-restore --project tests/RecoveryStudy -- --clock
dotnet run -c Release --no-restore --project tests/RecoveryStudy -- --clock alder
```

After two warm-up hours, the runner times 168 consecutive hours of decisions, observation, durable writes and recent journal updates. It runs without timer waits, networking or drawing. Compare the mean with Historical speed (41.67 ms/hour). Check the slowest hour separately. A weekly save crosses one checkpoint boundary; earlier formats write the full state every hour. Allocations cover the clock thread during the timed week.

Outside the timer, the runner compares the recent journal with a fresh scan and reopens the copy from founding. The clock must still be running and the complete snapshot, including ordered incidents, must reproduce the printed SHA-256 digest. Match digests for the same starting save across builds before comparing timings.

#### Measure verified recovery

Run from the repository root after building the observer. Use the 48-hour control first. For a longer history, substitute the name of a **closed development save** for `alder`. Keep enough memory and disk space free for another host and a full copy.

```powershell
$output = Join-Path ([IO.Path]::GetTempPath()) ("recovery-study-" + [guid]::NewGuid().ToString("N"))
dotnet run -c Release --file tests/MeasureSaveGrowth.cs --artifacts-path $output -- recovery
dotnet run -c Release --file tests/MeasureSaveGrowth.cs --artifacts-path $output -- recovery alder
```

Each trial creates a disposable world or copies the named file under a fresh name. The runner requires exclusive read access and rejects SQLite sidecars. Only the disposable file goes to the host. The runner removes its copy on exit and reports the Host revision from its build sidecar.

The timer starts at process launch and stops after the client receives and parses a full, paused `/api/map` response for that copy. It excludes fixture preparation and browser drawing. Peak resident bytes cover the host through that response. A failed audit or two minutes without a startup message fails the trial.

Read the phase durations alongside the two cumulative timers. Advancing hours measures `World.Advance`; matching batches includes reading the replayed journal, serializing each new batch and comparing it with the stored incidents. Both are part of replay. Other work includes creating founders, stepping through database rows and checking age transitions. Record the CPU model, installed memory, runtime limits and competing workloads when comparing builds.

#### Test a local recovery cache

`RecoveryStudy` exercises the host’s recovery code on disposable copies without starting an HTTP server. It reports the revision in its own assembly’s informational version and leaves automatic cache refresh off so the measurement covers one open. Run the generated weekly control first. For the last command, replace `alder` with a closed development save. Allow room for the disposable database, authenticated cache, temporary journal and replay shortcuts. For a large study, set `TEMP` and `TMP` to a private directory on the study drive before starting.

```powershell
dotnet restore tests/RecoveryStudy --locked-mode
dotnet run -c Release --no-restore --project tests/RecoveryStudy
dotnet run -c Release --no-restore --project tests/RecoveryStudy -- --advance 0
dotnet run -c Release --no-restore --project tests/RecoveryStudy -- --advance 168
dotnet run -c Release --no-restore --project tests/RecoveryStudy -- --advance 24 alder
```

The first audit records the snapshot and readable journal. The cache stores numeric action codes, regenerates their standard labels and retains any custom wording. With `--advance N` the study then records a running clock, saves another N hours and suspends the disposable copy. Zero tests a clock change at the same hour. The weekly control starts at hour 170, so 168 more hours cross the checkpoint at 336. Two fresh processes open the resulting save: one audits from founding and the other attempts to reuse the earlier hour.

ASP.NET Core Data Protection authenticates a receipt specific to the core and host builds and the current culture. It binds the world identity, save format, hour and clock cursor to SHA-256 fingerprints of the snapshot, checkpoint and earlier records. While holding the SQLite lock, recovery checks the ordered incident batches, earlier clock inputs and prior age archives against that receipt. It verifies the current clock journal in full. An unchanged weekly checkpoint can predate the cached hour. New checkpoints, hours and founding requests must match replay starting from that hour. The final clock mode comes from the save.

The study trusts its private temporary directory and key ring. Windows protects the keys for the current user. The snapshot itself is readable. The trial removes its directory on exit. No cache or key travels with a save. A rejected cache triggers a full audit, which still rejects damaged saves.

- **Time:** launch to encoding and decoding the first map update. The worker also times loading, recent trails and map preparation separately. Peak resident memory covers the process through the first map. The SQLite, cache, temporary journal and replay sizes are measured at that point. HTTP, browser drawing, cache creation, appending hours and the comparison are outside the timer.
- **Correctness:** compare the clock, state, recent trails and entire ordered journal at open, plus the state and new incidents after 1, 24 and 48 hours. The study hashes the journal in ordered batches so it can compare large worlds in bounded memory. A difference, a fallback in the timed cache run or an unexpected number of replayed hours fails the trial. Use the same version of the runner to compare digests across builds.
- **Limits:** checking the earlier records still reads the entire journal. Earlier historical visits may need to replay from founding because the study restores only one snapshot.

#### Measure storage and resume costs

The [E1.5 measurements](docs/engine-recovery.jsonl) use `105f627` on Windows x64, Ryzen 7 5700X3D, 64 GiB RAM, SDK 10.0.116 and .NET 10.0.16. Use the [Release settings](#profile-one-simulation-day) and an empty study directory on the data drive for `TEMP`, `TMP` and build outputs. Run the observer build before building the host. The tests run headlessly. The roadmap uses decimal MB and GB. Leave the operating system's disk cache alone.

**Generated saves.** Run the [save growth check](#measure-save-growth) for format 2. Its single-process timer covers opening and loading, with a checkpoint every hour. For the weekly comparison run the [cache control](#test-a-local-recovery-cache) first, including its checks for a damaged receipt, payload and journal. Use the stock `RecoveryStudy` for format 3. In a disposable second copy add `compressed: true` to the generated world's `store.Initialize` call in `tests/RecoveryStudy/Program.cs` for format 4. The simulation and host are identical. Run these arguments three times, reversing the list on the second pass:

| Format | `RecoveryStudy` arguments | Comparison |
|---|---|---|
| 4 | `--history 672`, `--history 3360`, `--history 6720` | One, five and ten years |
| 3 | `--history 6720` | Same ten-year history without compression |
| 4 | `--history 6720 --advance 0`, `--history 6552 --advance 168` | Same suspended hour, different numbers of hours to replay |

In `recovery` rows, `totalMs` measures process launch through decoding the first map. Cache creation, verification of the following 48 hours, networking and drawing are outside the timer. Count SQLite, cache, temporary journal and replay files separately. `cacheBytes` is the snapshot file; `cacheDiskBytes` includes the local protection metadata. `peakBytes` measures the worker's peak resident memory through the map. All ten-year states must agree. Match the complete evidence digest within each clock mode, since suspension changes the recorded inputs. Some runs shared the machine with preparation of the mature fixture. Use the timings to locate costs; small differences between formats need further trials.

**Mature fixture.** Use the closed, previously audited format 4 copy on seed `72486251`, `frontier-81`, hour 93,913. Its checkpoint is one hour old. The recovery receipt is tied to a build. For this study the original matching binaries verified the old cache on a disposable database. Export that verified state with its `CapturePrefix` record, ordered pages and recent trails. Require the exported digest to match the independent saved-week fixture. On the study copy, use `LoadAfter` to check the database against that prefix and require the restored state digest to match the original audit. Write a new private cache from this verified result with the measurement build. Exclude preparation from opening time. Never transfer keys or disable receipt verification.

- **Storage.** With SQLite closed, check its integrity, count `history` and `state_parts` blocks and sum their uncompressed `size` and stored payload lengths separately. Count the two block sizes per full cache page (membership index and incident payload). `stateAndRecentBytes` includes the remaining journal tail. These are logical byte counts. File-system caching and repeated reads prevent interpreting them as physical disk traffic.
- **Open.** In three fresh processes call `RecoveryCache.Open` with refresh disabled. Fail on fallback or any replayed hours. Measure from archive and store construction through the first locally encoded and decoded `MapFeed` update, excluding process launch. Require a suspended clock, the expected hour and population, matching state and consistent recent histories. Record recovery phase durations and peak resident bytes through the map. At the archive, count decoded pages only on a cache miss in `IncidentArchive.Read`. Reading a file to authenticate it does not decode its incidents.
- **Resume.** On the third open, advance only a separate copy. For each of 26 hours time `ValleyClock.Advance` and `Recent`, including storage. In a disposable build, bracket `LastBoatTake` with elapsed time, managed thread allocations and process-wide collection pauses. Count incidents at entry, page loads and compressed and expanded incident bytes. The page counters record changes between successive scan completions. In this run the first two deltas each matched the complete cached incident payload and page count. Scan times are included in the corresponding hour. Compare the running clock, final state, new incidents in order and recent trails at hour 93,939 with the earlier headless profile. Recheck the original file digest.

For the page count check, `scan` rows cover the two complete resource scans. The `extension` row also counts pages decoded to save new incidents and rebuild recent trails. After `ArchiveJournal` trims full pages, `Save` reads the newly archived part of the current hour forward. `RecentTrail` goes backward, reusing the last decoded page. In this 26-hour sample, when the new incidents occupied *n* archived pages, these two passes accounted for *2n − 1* additional decodes. Check this against the incident totals and 4,096-entry page boundaries for each hour. Confirm the pre-existing SQLite rows are unchanged in the extension, apart from the advancing checkpoint cursor.

This mature trial reuses the earlier audit through hour 93,913. It measures a cached return and one continuation. The generated cases provide new audits from founding.

#### Compare history length and observer load

`--history H` sets the age of the generated control when the cache is written (default 170). `--advance H` adds saved hours after that point. Change them independently. For a closed development save use its name in place of `--history H`.

```powershell
$env:DOTNET_PROCESSOR_COUNT = '2'
$env:DOTNET_TieredCompilation = '0'
dotnet run -c Release --no-restore --project tests/RecoveryStudy -- --observers 4 --history 320
dotnet run -c Release --no-restore --project tests/RecoveryStudy -- --observers 4 --history 640
dotnet run -c Release --no-restore --project tests/RecoveryStudy -- --observers 4 --history 640 --advance 12
```

`--observers N` runs three fresh workers with zero, one and N viewers (N ≥ 2). Each opens a separate copy of the same database and saves the next 48 hours. All three must match the independent replay from founding, including the wording and order of incidents. Allow room for one more database. The first decoded map checks recovery in every worker, even for the zero-viewer baseline.

Each viewer requests one map per saved hour. The workers share the host's map feed within each run, select people in ID order and encode the updates serially. Initial map bytes are separate from the 48 updates. Timings include the first saved hour, which can include runtime compilation. The 95th percentile and slowest hour cover saving and map work together. Disk growth includes SQLite sidecars, temporary pages and replay files while the database is open. Peak resident memory includes verification. Use [live map timings](#measure-the-live-map) for transfer and drawing costs.

Run cases serially, repeat on the same machine and match evidence digests before comparing builds. Record living population as well as history length: births and deaths can change the cost of a day. Pair these checks with [population and activity trials](#measure-population-scale) for the feature under study. Keep the [saved clock](#measure-the-saved-clock) trial for the full-week speed target.

#### Measure a checkpoint visit

Use the [mature capacity setup](#measure-capacity-at-each-pace) on a disposable copy. Open at H93913 and continue to H94083. Keep the uninterrupted state, new incidents in order and recent trail at H94079, H94080 and H94083. Finish the outstanding weekly write with `Settle(null)`. Require a recorded H94080 checkpoint. Leave the publication fixed for all visits.

First request H94079 with cancellation scheduled after 200 ms. Record elapsed time until cancellation returns. Then time the same two calls as `/api/history/{hour}`: `World.Revisit` with the checkpoint trail output and `ValleyClock.Recent` with that trail. Visit H94080, H94083 and H94079 in that order. Require a checkpoint trail each time. Keep hashing, HTTP, response encoding and drawing outside the timer. Match state, ordered incidents since the starting checkpoint and recent events with uninterrupted play. Check the live world's private state again and reopen the saved week.

Run `dotnet test -c Release --no-build --filter-class 'Firmament.Tests.BackgroundCheckpointTests'` for smaller comparisons, including visits before the first checkpoint, immediately after one and after reopening. The retention test models 560 weekly files with room for 75 equally sized checkpoints. A second test varies file lengths and checks the recovery-only setting.

#### Measure a historical visit

The [E1.6 rankings](ROADMAP.md#e16--rank-engine-costs-by-workload) separate the time to write a replay shortcut from the time to use it. The [visit records](docs/engine-visits.jsonl) use Windows x64, Ryzen 7 5700X3D, 64 GiB RAM, SDK 10.0.116 and .NET 10.0.16. Use the [Release settings](#profile-one-simulation-day) and a fresh private directory on the study drive for `TEMP`, `TMP` and the disposable build. Build the observer before the host.

1. At `105f627`, run the unmodified [recovery control](#test-a-local-recovery-cache) first. In a disposable copy of `tests/RecoveryStudy/Program.cs` add `compressed: true` to the generated world's `store.Initialize` call. Use `--history 6720` with no appended hours. The paused format 4 control has 98,243 incidents. Run three pairs serially, with fresh processes for the audit and cached open in each pair.
2. In `RunWorker`, after the map and any cache creation, before comparing or advancing, keep `clock.Published` fixed. Visit 6,386 once to warm up. Time visits to 6,384, 6,385 and 6,719 in that order, rotating the first target to the end after each pair. Use the same order in both workers. Require all compressed replay shortcuts to fit in memory after audit and zero shortcut bytes after cached recovery. Reject a fallback or any recovery advances.
3. Follow `/api/history/{hour}` headlessly. Time `World.Revisit`, `ValleyClock.Recent(past)`, `JsonSerializer.SerializeToUtf8Bytes` with `JsonSerializerOptions.Web` and `JsonDocument.Parse` in sequence. Record `Stopwatch.GetTimestamp()` at each boundary. In the disposable `World.Replay`, record the starting tick (`from`) and a timestamp immediately after the call to `ReplayIndex.Start`. Take another timestamp just before returning the world. `setupMs` ends at that first boundary. `replayMs` includes journal verification even at a shortcut. `observeMs` covers the rest of `Revisit`. `allocatedBytes` counts managed allocations on the calling thread from entry through parsing. Exclude recovery, HTTP, response compression, drawing and result checks. Take each column's median independently.
4. Outside the timer, advance a fresh `World(1422, rules: RuleSet.Households)` from founding. At each target require byte-identical web JSON for the complete snapshot with ordered incidents (`fullSHA256`) and the recent view (`responseSHA256`). Check that the same paused publication still matches hour 6,720. Require the usual evidence digest through the next 48 hours to agree across both paths and all repeats.

#### Compare ordinary hours in the mature profile

The earlier mature profile used the [saved week](ROADMAP.md#a-saved-week-with-14188-living-residents) fixture at `88cfe2f`. After two warm-up hours, time hours 93,916–93,939 with `ValleyClock.Advance` and `Recent`. In `World.Advance`, measure from the end of `ArrangeDrying` through clearing `indexedCareHour`, and time `VisitCamps` separately. In `WorldStore.Save(World)` separate trimming the archive, `Observe` and `Save(next)`. Walk timers span callers. The instrumented mean was 659.85 ms per hour. Timers include collection pauses and add overhead. The final state, ordered extension and recent trails matched the later recovery study.

#### Check the first saved hour after a cached open

The [resume study](docs/engine-resume.jsonl) follows the [E1.5 protocol](https://github.com/kninetimmy/The-Firmament/blob/3637bedad9ff3ede1730f6aff9a8be3c9dc9bf6b/TECHNICAL.md#measure-storage-and-resume-costs) on the same machine and runtime limits. Run the [recovery control](#test-a-local-recovery-cache) first. Repeat `--history 6720` with one and four logical processors. Compare the evidence through the following 48 hours. Run `FirstBoatAndFishingDecisionsAfterCachedRecoveryNeedNoArchivedPages` for a fresh audit on `frontier-81`. It closes the archive before the next 48 hours and checks the new incidents and full state against uninterrupted play.

**Preparing the mature comparison.** Use the previously audited, closed study copy of `72486251` at hour 93,913. Verify the original cache with its matching build on a disposable database. Require the same exported digest as the saved week and verify the database against that prefix. The old fixture predates the withdrawal records. For this comparison only, read its 219,219,703 verified incidents once in order. For each `RiverStep`, keep the latest `TriedSkill`, `FittedCasks` or `CutReeds` hour for materials and the latest `Fished` hour separately. Require 1,253 material sites and 21,253 fishing sites. Supply those records to the restored world before writing a private cache with the measurement build. Exclude this preparation from the timers. Normal cache creation takes the records directly from the audited world. The old fixture lacks private roof sightings. This trial compares continuations of the same exported state; the generated control checks those sightings against play from founding.

**Measuring.** Run three fresh headless opens with refresh disabled. Reject a fallback, any hours replayed on open, or any incident page decoded through the first map. On the third open, use a separate copy of the save. Set the suspended clock running and time each of 26 calls to `ValleyClock.Advance` plus `Recent`. Add the third map time to its own first hour. Exclude digest checks, HTTP and drawing. Count cache misses in `IncidentArchive.Read` and reject any call to `LastBoatTake` during advancement. Compare every hour's cumulative incident count and page reads against [the baseline](https://github.com/kninetimmy/The-Firmament/blob/3637bedad9ff3ede1730f6aff9a8be3c9dc9bf6b/docs/engine-recovery.jsonl), allowing only the removal of the two complete scans. Check the earlier database rows on the closed copy.

**Checking continuation.** At hour 93,939, require a running clock. Hash the default `System.Text.Json` UTF-8 serialization of `state with { Events = state.IncidentsFrom(219219703).ToArray() }` with SHA-256. Separately hash `clock.Recent().Events` the same way. Match both E1.5 digests. On another copy use two warm-up hours and the [saved week](#measure-the-saved-clock), then reopen from the verified prefix and check all 170 advances. Match the SHA-256 digest of the closed database to the earlier week. The `week` row reports `mean`, `ordinary` and `checkpoint` in milliseconds and `bytes` as mean clock thread allocations per hour.

#### Profile a saved week of decisions

Use the [Release settings](#profile-one-simulation-day), [audited export and withdrawal records](#check-the-first-saved-hour-after-a-cached-open) and [saved clock](#measure-the-saved-clock). The export predates the roof memory fix. This comparison holds the old starting state fixed. In each fresh process, restore the exported state with `World.ReplayIndex.Resume`, supply the verified records with `RestoreBoatWithdrawals` and use `WorldStore.LoadAfter` on a separate database copy. Check the prefix, suspended clock, state and recent trail at 93,913. Seed `RecoveredTrail` with the exported recent events. Resume at pace 1, read `Recent` and advance two warm-up hours.

Time each `ValleyClock.Advance` plus `Recent` through hour 94,083. Keep the 167 ordinary hours separate from 94,080, when both the durable checkpoint and the replay shortcut are written. Record elapsed time, clock thread allocations and process-wide collection pauses. Pauses overlap elapsed time. Keep setup, hashing and replay outside the timer. Compare every timed hour's clock and cumulative incident count with the earlier saved week. Require the [reference](docs/engine-resume.jsonl) final state with ordered new incidents and recent trail digests, and the same SHA-256 digest of the closed database. For the replay check, restore the starting export again and open the extended copy with `LoadAfter`. Require 170 advances, a running clock and the same state and ordered incidents.

Use separate disposable builds for attribution. In `World.Advance` use the [ordinary hour boundaries](#compare-ordinary-hours-in-the-mature-profile). Time `Perceive`, `Commitment`, `ChooseAction` and invoking the selected action individually. Time every `Valley.Walk` across callers, including the initial arrival check. Inside it time the `Trails.GetValue` factory on cache misses and the search from `WalkBuffers.Rent` through disposal separately. Count input cells on those misses. Time `history?.Remember`, `WriteWeeklyState` and `Recent` separately. Use timestamp and allocation differences, accumulate by hour, and print after the week. Nested timers overlap. Compare whole-clock speed only between builds without these counters.

In [the results](docs/engine-decisions.jsonl), `phase` rows give mean milliseconds and bytes per ordinary hour, total calls and input cells across those hours, and elapsed milliseconds for that phase at the checkpoint. `replayed` counts advances checked by reopening that particular copy.

Run the two builds serially in both orders. The first pair is `before2` then `after1`; the second is `after2` then `before3`. An earlier baseline overlapped a build and is excluded. `after1` includes the separate replay check. `profile` and `updated` are the two instrumented runs. As a control, run `RecoveryStudy --clock` on each build with `DOTNET_PROCESSOR_COUNT` set to 1, 2 and 4. All six controls on `1422`, `frontier-48` reproduced the same 5,122 incidents and snapshot digest from founding.

#### Measure camp visits

Use the [same saved week, export and checks](#profile-a-saved-week-of-decisions). Run `486926a` then `d3d9a2f` for pair 1 and reverse the order for pair 2. Reopen `after1` from the verified prefix. Compare the [camp results](docs/engine-camps.jsonl) with the earlier week, including the closed database digest. Run the small `--clock` control on both builds with one, two and four logical processors.

In separate builds time `VisitCamps` from entry to return. `CommitUses` ends after `IndexCamps`. For each living resident, split the loop after gathering nearby camps, reading earlier sightings, sorting, processing the sorted candidates and assigning any updated person. The outer timer includes counter overhead and work between intervals. Across the 167 ordinary hours count nearby candidates (`Visible`), incoming sightings (`Prior`) and retained sightings beyond one step (`Distant`). `WithPrior`, `OutOfSight` and `UnchangedDistant` count resident-hours with earlier sightings, no camp in view, and no camp in view with all earlier sightings retained respectively. The last count requires an earlier sighting.

As a separate check from founding, compare every person's ordered `Sites` and `KnownWells` after each hour and the full final snapshot on `1407` (Camps, 550 hours), `1427` (FoodAndWater, 550 hours) and `2326` (Pottery, 135 hours). All three matched across builds. In `KiraOnlyRefreshesTheCampSheCanStillSee`, the 48-hour memory limit, a new observation and a retained distant sighting all occur on the same tick.

#### Compare checkpoint and replay work

Repeat the [saved week of decisions](#profile-a-saved-week-of-decisions) on `afe173a` and `6eb25c0` with the same audited export, which predates the roof memory fix. Run `before1`, `after1`, `after2`, `before2` serially in fresh processes. Reopen `after1` and verify the 170 advances from the audited prefix. Use `RecoveryStudy --clock` on each build with one, two and four logical processors for a separate check from founding.

For `profile` and `updated`, instrument only hour 94,080 in separate builds. Bracket `Advance` plus `Recent` with `GC.GetTotalAllocatedBytes(true)` to count managed allocations across the process, including the replay encoder. In each lazy trail copy count calls, input cells and the allocating thread's byte difference around `ToArray`. Count calls and measure elapsed time and calling thread allocations for `World.Capture`, `ReplayArchive.Store`, `WriteWeeklyState` and transaction commit. Inside the weekly write, time the state block stream, compression and SQLite inserts. The block stream timer includes both compression and inserts.

In [the measurements](docs/engine-checkpoints.jsonl), `allocated` covers the process, `threadBytes` covers only the calling thread, and `trailBytes` counts copies on either thread. `raw` sums the uncompressed state block lengths. Allocation counts include temporary objects. After the timed checkpoint, require a disk shortcut, revisit 94,080 through `World.Revisit` and compare the state and ordered new incidents with the published hour using the [continuation digest](#check-the-first-saved-hour-after-a-cached-open). Compare `SawHomeRoof` separately for every person because it is private. The `visit` record includes that public digest and the replay archive's disk bytes. Use only the four uninstrumented weeks for clock comparisons.

#### Measure checkpoint encoding

Use the [same checkpoint study](#compare-checkpoint-and-replay-work), including the audited export, processor limits, warm-up, historical visit and digest checks. In format 4, `SnapshotWriter` sends JSON through a bounded pipe for snapshots with at least 1,024 people on two or more logical processors. Replay uses a 1 MiB pause threshold. Compressed state blocks use 4 MiB. Both resume at half their threshold and read in 256 KiB chunks. The clock thread compresses and writes each block. Hourly incident batches keep their sequential writer.

**Choose the threshold.** At hour 93,913 use the audited snapshot with empty events. In a disposable build of `8bbddf6`, serialize the durable projection through `BlockStream`. Compress each block with `JournalCompression.Pack` and hash the concatenated compressed bytes with SHA-256. Include compression and hashing in elapsed time. Exclude SQLite, replay shortcuts and fixture preparation. After one sequential warm-up, run sequentially and then with pause thresholds of 1, 4 and 8 MiB, first with the 16 KiB serializer buffer and then with 512 KiB for the three piped cases. Reverse all seven cases for the second pass. Every run produced 240 blocks with the same combined digest. With the original serializer buffer, 4 MiB took 3.42–3.48 s and 8 MiB took 3.44–3.45 s.

**Check the saved clock.** In [the results](docs/engine-encoding.jsonl), `profile`, `updated` and `updated4` measure sequential writing, the 1 MiB trial and the final 4 MiB threshold at hour 94,080. `overlap` counts blocks handed to compression before the worker finished encoding. `encoderMs` includes time waiting for the reader. These intervals overlap the state block timer. Use only `before1`, `after1`, `after2`, `before2` for elapsed comparisons. Replay `after1` from the verified prefix. Run the small `--clock` control and the block, rollback and replay failure tests with `DOTNET_PROCESSOR_COUNT` set to 1, 2 and 4.

#### Profile ordinary snapshots

Use the [saved week of decisions](#profile-a-saved-week-of-decisions) on `8c273b2` and `d3bdc9b`, including the audited export, withdrawal records, two warm-up hours and processor limits. The export predates the roof memory fix. Run `before1`, `after1`, `after2`, `before2` serially in fresh processes. Compare the 167 ordinary hours separately from the checkpoint at 94,080. Use only these four uninstrumented `week` rows for speed comparisons. Run the generated `--clock` control on both builds with one, two and four logical processors.

For `profile` and `updated` in [the results](docs/engine-snapshots.jsonl), count sightings after warm-up, then time `World.Capture` and the copies of people, camps, shelters, ecology, patches and fellings inside it. Separately measure archive trimming, `WorldStore.Save(Snapshot)` through commit, and `ValleyClock.Recent`. Each `phase` row gives ordinary-hour means for elapsed milliseconds, bytes allocated on the calling thread and process-wide collection pauses in milliseconds. Pauses overlap elapsed time. Full serialization forces the deferred copies, so keep digest checks outside the timers. In each profile, [revisit the checkpoint](#compare-checkpoint-and-replay-work) and compare the public account and each private roof sighting with the published hour.

Check each timed hour's clock and cumulative incident count. At 94,083 match the published state with ordered new incidents, recent trails and closed database against the [previous week](docs/engine-encoding.jsonl). For `roofs`, hash the default JSON serialization of `clock.Published.People.Select(p => p.SawHomeRoof).ToArray()` with SHA-256 and compare across builds. Reopen `after1` from the audited prefix, require 170 advances and repeat the state, roof and trail comparisons. Rebuild recent trails with `ValleyClock.RecentTrail` using the exported incident count and recent events.

#### Compare camp snapshots with and without a map reader

Repeat the [ordinary snapshot study](#profile-ordinary-snapshots) on `2eff12a` and `c6cac58`. Keep the same audited export, withdrawal records and processor limits. In the two profiles, time the original deep copy and the new `camps.ToArray()` separately within `World.Capture`. The enclosing timer includes the allocation of the lazy value. Check both historical visits and the [previous week's](docs/engine-snapshots.jsonl) public and private digests.

Use the four `week` rows without a `reader` in [the measurements](docs/engine-camp-snapshots.jsonl) for clock speed. Reopen `after1` from the audited prefix. Repeat the generated replay control on both builds with one, two and four logical processors.

For the active reader, run `mapbefore1`, `mapafter1`, `mapafter2`, `mapbefore2` serially. In each process prime one `MapFeed` at hour 93,915 after warm-up. Read `clock.Recent()` and select resident 0. Use the decimal tick as a repeatable revision and pass the previous revision on each of the next 168 requests. Time `MapFeed.Read` and `JsonSerializer.SerializeToUtf8Bytes(update, MapFeed.Options)` together, after each timed clock step. Compare each response's SHA-256 digest across builds outside the timers.

The `reader` record gives the initial full response separately. `ordinary` covers map preparation and serialization on the 167 ordinary hours, including `diffMs` for `MapFeed.Read`. `combinedMs` and `combinedBytes` add clock and reader work per hour across all 168 saved hours. `bytes`, `edits` and `additions` total the updates alone. `mapDigest` covers the concatenated full response and updates. This measures one request per hour in sequence, excluding the HTTP envelope, compression, network, concurrent requests and drawing.

#### Compare runtime settings

Use the [ordinary snapshot study](#profile-ordinary-snapshots) without a map reader or phase counters. Run the same Release build of `a95d6a9` in 18 fresh processes, serially. Keep .NET 10.0.16 x64, server garbage collection, `DOTNET_PROCESSOR_COUNT=2` and the 6 GiB heap limit fixed. Clear inherited tiering, quick JIT, ReadyToRun and memory conservation overrides. Set `DOTNET_TieredCompilation` and `DOTNET_TieredPGO` respectively to `0/0` (a), `1/0` (b) or `1/1` (c). These are process settings for the study. See [runtime compilation](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/compilation).

Run the blocks `abc`, `bca`, `cab`, `cba`, `bac`, `acb`. Within each block compare the mean elapsed time per saved hour, including the checkpoint. Report the median of the six percentage reductions. Also report the median of each setting's six runs. Repeat the small generated `--clock` control for each setting with one, two and four logical processors.

In [the results](docs/engine-runtime.jsonl), the first row records the common reference checks. `ready` measures process start through verifying the export and the initial recent trail, including the database copy. `first` and `second` are the two warm-up advances. `early` and `late` are means over the first and last 24 ordinary hours. `p95` is the 160th fastest of the 168 timed hours. All times are milliseconds. `processBytes` and `threadBytes` are mean allocations per saved hour across the process and on the clock thread respectively. `pause` is the mean process-wide collection pause per hour. `peak` is peak working set in bytes through the timed week.

For every run compare all hourly incident counts, the final state and ordered extension, private roof sightings, recent trail and closed database against the [camp study](docs/engine-camp-snapshots.jsonl). In the first block also revisit hour 94,080 and match its public digest, then reopen each extended copy from the audited prefix. Keep these checks outside the timers.

#### Count sightings and stocked camps

Use a disposable build of `a95d6a9` with the [same runtime controls](#compare-runtime-settings), setting a. In each timed hour bracket the planning loop from after the plans array allocation through wage collection, all of `VisitCamps`, and all of `SpoilCampStores` with timestamps and calling-thread allocation counters. The timers include counting overhead and collection pauses. Use the 167 ordinary hours for the [phase means and counts](docs/engine-workload.jsonl). Exclude this instrumented run when comparing clock speeds.

In `Perceive`, count visible patch IDs before updating food memories. Bin the number per living resident from zero through five. Count an insertion when `RememberSight` returns no previous sighting. Count all other updates, including quiet ones. For each person with at least one sighting, sum the lengths of all replacement arrays except the last and count the corresponding intermediate `Person` records. Estimate avoidable bytes as eight per array entry plus a 24-byte array header and 432-byte person per intermediate update, divided by 167. Measure the person size on .NET 10 x64 by filling a preallocated array with 10,000 distinct copies changing only hunger, thirst and fatigue. Check that the copies retain the source memory array.

Count camps with a reserve, a legacy store or a pot under pottery rules before loss. Count changed rows once, even if both pot and food are lost. If the whole spoilage pass takes under 1% of an ordinary hour, stop before a paired index study. Require at least 2 MB/hour in projected savings to try batching fruit observations.

### Fruit on the map

On **Town** or **Person**, switch **Fruit** between **Actual** and the selected person's memory. Tap or hover over a patch to see its count and hour. When a forager is seeking food, switching views highlights the destination if no other patch is selected. Unknown patches disappear from the memory view. An empty patch the person has seen stays visible. The switch affects fruit only; the people, terrain and buildings remain in the observer's view.

To see [Gwen follow a stale sighting](ROADMAP.md#gwen-at-the-bank), use a fresh save name and a free port.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new gwen-1427 --food-and-water --seed 1427 --ticks 56 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open gwen-1427 --port 51974
```

Open <http://127.0.0.1:51974/>, find **Gwen** in the field journal and switch between **Gwen’s memory** and **Actual**. Resume for three hours. At H59 Gwen sees the empty bank and turns toward Low orchard. Use **Search full history** to revisit H56 and compare again.

### Map scales

Open the [forgotten camp fixture](#a-forgotten-camp) at hour 516. Find Dina and try the [four views](docs/map-scales.png) using the buttons or their first letters.

| Key | View | What to look for |
|---|---|---|
| `W` | World | The whole frontier. Darker squares have more pine forest or woodland among 64 samples. Double-click the map to visit a region, or select the population marker. |
| `R` | Region | Numbers count nearby people. Hover or focus a badge to expand the breakdown of home camps, other camps, wells and ruins. The outlined group includes the selected person. Select a marker to zoom closer. |
| `T` | Town | Local activity, individual figures and actual fruit stocks. This is a viewing distance, even before a town exists. |
| `P` | Person | Follow the selected forager. Dina's label shows her activity; her journal explains the walk. |

The **Town** and **Person** presets put 50% more space between plot centers than the earlier map. Walkers and wells keep their screen size. Zoom out to see more of the neighborhood, or use **Home** to fit the founding homes on the coast.

At Town or Person scale, a numbered badge counts everyone sharing that square. Tap it to see their names, activities and needs at the displayed hour. Choose a name to open their journal and follow them. When space is tight, a pale dot marks one person. Gold marks the selection.

Tap a fruit tree or hover over it to see [one stock count](docs/town-stock.png) in place of the terrain note. Tap clear ground or pan to dismiss it. On phones the map opens with the field journal folded away. Use the book icon or select a person to open it.

The wheel zooms around the pointer when the camera is free. **Home** fits Alder Vale. The small valley fixtures offer Town and Person. Regional counts group nearby markers on screen, so a larger display can show more groups. People and sites come from the hour on display, including when revisiting history.

At a distance, `/api/regions/{x}/{y}?step=N` returns 128 × 128 samples spaced `2`, `8`, `32` or `64` cells apart. The two widest spacings use an 8 × 8 forest tally per square. At full extent, 16 requests cover the frontier. Zoom in for exact ground: `step=1` or an omitted step returns the original 32 × 32 cells.

### A witnessed crossing

```powershell
dotnet run --project src/Firmament.Host --no-build -- --frontier --seed 1407 --no-regrowth --ticks 72
dotnet test --no-build --filter-class '*ObservationTests'
```

To watch, add `--new crossing --paused` to the first command, then reopen with `--open crossing`. Press **Previous** twice from Ana. Compare Dina's **A possible route** with Wren's journal.

An awake witness on familiar ground must be within one step of the traveler both before and after the crossing. They remember one departure into unwalked ground for up to 24 hours. When scouting, they walk to the departure point and try the observed step. A crossing gives no stocks, destination or private trail. The first possible response is the following hour. Opening a `frontier-1` save retains the original independent scouting rules.

### A forgotten camp

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new stones --frontier --seed 1407 --ticks 516 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open stones
```

Press **Previous** twice from Ana. In Dina's journal, compare **Remembered sites** and **Found ruins** with **Observer’s camp records**. Select **Locate** for the ring at `(28, 8)`. Resume for three hours. To see the same stones before Dina arrives, use a separate save name and `--ticks 290`.

- A tired forager who just ate outside the valley may spend the next hour bedding down. Hunger and thirst take priority. Clearing a bed recovers four fatigue; reusing one recovers eight.
- The bed grows over after 48 hours without use in marsh or woodland, 120 in hot scrub or badlands, 72 elsewhere. Its stone edge survives. The clock and last use determine the condition, including while the region is unloaded. Reuse preserves the first builder and date.
- Each person remembers the condition last seen within one step for 48 hours. Family ties grant no site knowledge. A forgotten camp can survive in the observer's records even when nobody remembers sleeping there.
- Save format 1 includes the camps and personal sightings for `frontier-3`. Restore checks the sites against recorded stays. Opening `frontier-2` keeps the witnessed crossings without introducing camps.

```powershell
dotnet test --no-build --filter-class '*CampTests'
dotnet run --project src/Firmament.Host --no-build -- --frontier --seed 1407 --ticks 516
```

### A year in Alder Vale

Start just before summer, then open the paused save. Use a new name for each trial.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new summer --seasons --seed 1407 --ticks 167 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open summer
```

In the [viewer](http://127.0.0.1:5080/), select Pia (16 of 30), follow and resume. Compare her hour-172 decision with the fixed-climate run. The winter test starts both alternatives at hour 503 so their summers are identical.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --seasons --seed 1407 --ticks 172
dotnet run --project src/Firmament.Host --no-build -- --frontier --seed 1407 --ticks 172
dotnet test --no-build --filter-class '*SeasonTests'
```

`--seasons` selects `frontier-4` and includes the frontier, witnessed crossings and camps. The saved rules and hour determine the season. Seven days per season make a 672-hour year (28 minutes at Intimate pace). Spring starts at hour 0, summer at 168, autumn at 336 and winter at 504. The cycle repeats at 672.

Summer adds one point to hourly thirst: three in the valley, five in hot scrub and badlands. Winter fruit grows on multiples of twice the patch's usual `regrowHours`. `--no-regrowth` stays finite year-round. Spring and autumn use ordinary rates. Seasonal changes never refresh a person's distant sightings.

### Genesis exit check

Run the [seasonal comparison](ROADMAP.md#genesis-exit-at-low-orchard) after building. Count meals through the first hour of the next spring and check who can still walk at that hour.

```powershell
dotnet test --no-build --filter-class '*SeasonTests' '*WorldStoreTests'
$renewing = dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --seasons --ticks 672 | ConvertFrom-Json
$finite = dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --seasons --ticks 672 --no-regrowth | ConvertFrom-Json
foreach ($world in $renewing, $finite) {
    [pscustomobject]@{
        Regrowth = $world.patches[0].regrowHours -gt 0
        Meals = @($world.events | Where-Object kind -eq Ate).Count
        Mobile = @($world.people | Where-Object hunger -lt 100).Count
        Incidents = $world.events.Count
    }
}
```

To inspect the stale memories, create a disposable save with an unused name:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new orchard --seed 1407 --seasons --ticks 625 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open orchard
```

In the [viewer](http://127.0.0.1:5080/), find Dara and Kira. Compare **Last seen** with the actual stock at Low orchard. Resume for one hour, then pause. If you pass 626, open each person's history and select the **Empty** entry at 626.

The automated recovery case reopens a paused SQLite checkpoint at 625 and compares the result after another 60 hours, across the change of season. In the separate live trial we started at 624, resumed, terminated the disposable host while running at 625 and relaunched with `--open NAME --boot`. For the [full replay comparison](#run-alder-vale), include `--seasons` and use the actual recovered hour.

### The first shelter

After [building](#run-alder-vale), start a temporary seasonal world with construction:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --shelters --seed 1429 --paused
```

Open <http://127.0.0.1:5080/>, press `/` and find **Zev**. Choose Historical, resume and pause after hour 60. Under **Shelter at home**, select **Locate** to see the bed. Select **H35** to watch the lesson, then **Return** and try **H53** and **H60** to compare the [open frame and the roof](ROADMAP.md#the-missing-fork). Each link revisits the world at that hour.

```powershell
dotnet test --no-build --filter-class '*ShelterTests'
dotnet run --project src/Firmament.Host --no-build -- --shelters --seed 1429 --ticks 60
dotnet run --project src/Firmament.Host --no-build -- --shelters --seed 1407 --ticks 39
```

- **Learning.** A tired forager can study a fallen limb caught between two forks at home. An awake witness within one step at both ends of the roofing hour can use the method from the next hour. Finding a finished roof or being the builder's child conveys no lesson.
- **Work.** Each bed has zero to two tree forks and two to four fallen boughs. Builders prefer the edge with the most supports. They supply missing posts, raise a beam, then lean a leafy bough on it. Gathering and placing each cost one hour and two fatigue. Hunger, thirst or exhaustion can interrupt the job. Gathered wood stays at the bed.
- **Rest.** A roof needs a beam on the same edge with support at both ends. It increases recovery from eight to twelve fatigue per hour, down to zero. A partial frame gives no benefit.
- **Recovery.** `--shelters` selects `frontier-5` for new worlds. Reopen a named world with `--open NAME` alone. The host checks the recorded lessons, local stock and placements against the journal. `--seasons` still selects `frontier-4`.

### Investigate a decision

```powershell
dotnet run --project src/Firmament.Host --no-build -- --new journal --seasons --seed 1407 --ticks 1344 --paused | Out-Null
dotnet run --project src/Firmament.Host --no-build -- --open journal
```

1. In the [viewer](http://127.0.0.1:5080/), press `/` or use the field journal's magnifying glass. Search by name or activity. **Stranded** filters to people who are too hungry to walk and have no food within reach. Choose Dina to follow her.
2. Select **Search full history**, type `H250` and choose **Seeking water**. Search also matches an event's name and explanation. The hours beside recent incidents jump directly to that hour.
3. Compare Dina's needs, remembered patches and map. The header shows the historical hour. **Return** brings back the latest published hour. The live clock keeps its own setting while you look back.

`GET /api/people/{id}/events` reads one person's events through the stated live hour. `GET /api/history/{hour}` replays a separate world outside the clock lock. It checks the ordered incidents against the published history through that hour. Unknown people and unavailable hours return 404; conflicting histories return 409. The map receives the same six recent incidents per person as the live view.

The host keeps an in-memory checkpoint every 336 hours (half a year). At 128 checkpoints it doubles the spacing and keeps the checkpoints on that interval. Published hours and checkpoints share immutable incident history. Later hours can append incidents without changing earlier views. A visit starts from a private copy of the nearest preceding checkpoint or from founding. A food comparison starts early enough to observe the previous walk. Older hours can take longer as checkpoints spread out.

Opening any save format replays from founding and rebuilds these shortcuts. This verifies the history before any shortcut can serve an earlier hour. Reopening costs more as the world grows. Measure that cost at the [desktop performance gate](ROADMAP.md#desktop-release-gate) before trusting any persisted shortcut, since a checksum kept in the same database cannot independently establish that the simulated history is correct.

```powershell
dotnet test --no-build --filter-class '*HistoryTests'
dotnet run --project src/Firmament.Host --no-build -- --seasons --seed 1407 --ticks 250
```

### Thirty founders

The default `valley-3` starts 15 people on each bank. Hover, focus or select a person to see their name. A `+1` means another person shares the cell; click again to cycle through its occupants. The journal shows how far that person will go for a better prospect.

```powershell
dotnet test --no-build --filter-class '*FoundingGroupTests'
dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --ticks 800
dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --ticks 800 --no-regrowth
```

Use the same flags on the live host and its replay, changing `--paused` to `--ticks N`. Compare Cora and Finn at hour 1, or Jori at hour 27 with and without regrowth.

- **Food.** Seed `1407` starts with one portion at Redcurrant bank and 23 across four pear patches. The bank gains one portion every 12 hours and each pear patch one every 5, capped at starting stock. The river remains available on both banks. The [needs and perception rules below](#a-week-in-the-valley) still apply.
- **Choice.** A forager with `detour` zero takes the shortest familiar walk. Others consider walks up to two or four steps longer and choose the highest **remembered** stock within that limit. Ties go to the shorter walk, then the lower patch ID. Each extra step costs an hour. A forager too hungry to walk can only gather within reach.

### A week in the valley

Add `--first-week` to run the original four-person fixture (`valley-2`). Both fixtures use one hour per tick, 2.5 seconds per hour by default and no external inputs. Seed arithmetic sets the ford, pear supply and rotating claim priority. Compare the same starting conditions with and without new fruit:

```powershell
dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --first-week --ticks 168
dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --first-week --ticks 800
dotnet run --project src/Firmament.Host --no-build -- --seed 1407 --first-week --ticks 800 --no-regrowth
```

Use `--no-regrowth` on both the live host and its replay to watch the finite control. The snapshot records each patch's capacity and renewal interval (`regrowHours`, zero in the control).

- **Before anyone looks**, patches regrow up to their starting stocks. In `valley-2` the bank gains one portion at each multiple of 24 hours and the grove one every 12. A person sees only their own cell and its four immediate neighbors. Everyone who claimed a portion learns the remaining stock.
- **Thirst** rises by two each hour. At 48 it takes priority over ordinary foraging. Walk to the nearest familiar edge of the river, then spend one hour there drinking to reset thirst. A dry crossing alone does not count.
- **Hunger** rises by one. At 40, seek remembered food. All four original foragers take the shortest familiar walk. An empty sighting at least a day old is worth another look, even in the control. A meal costs an hour and relieves up to 60 hunger. At 100 a person can still gather within reach but is too hungry to walk.
- **Fatigue** rises by one while awake. When food and water can wait, return to familiar cover. At 24 fatigue or more, sleep there to recover eight points per hour until rested or interrupted by another need.

## Decisions that constrain the design

- One durable universe. The PC is the first authoritative host. The phone is a physical instrument; it can become the host later. One writer owns a world at a time.
- The world runs without an open browser, network, phone, model, human decisions or robot. Closing the viewer is different from stopping the host.
- A person acts on local evidence. The observer can inspect the truth, a person's model of it, and why they differ. Those are different reads of the same history.
- Start before agriculture with viable foragers. Bound what can be invented through physical rules and available actions. A technology is neither a calendar event nor a property shared by everybody.
- Separate spontaneous phenomena, experiments, Oracle responses, intentional interventions and new ages in the record. Reopening a save never repeats an external action.
- Original top-down illustrations. Use the same ink, paper and watercolours for the map and the field journal.

## Stack and later choices

| Job | Recommendation | Why it earns its place |
|---|---|---|
| Simulation | C# on .NET 10, ordinary portable class library | Headless execution, profiling and replay without a Windows UI dependency. Keep the core compatible with future ahead-of-time compilation. |
| Host | One ASP.NET Core process on loopback | Runs the clock, serves local assets, owns the save, accepts observations and supplies the viewer. No hosted account or cloud server. |
| History | SQLite with `Microsoft.Data.Sqlite` | Local transactions, searchable records, consistent backups, simple distribution. No separate database installation. |
| Observer | TypeScript, PixiJS, HTML/CSS; Vite for local development and static bundling | One accelerated map surface with accessible HTML inspectors and controls. Same built files served by the host. |
| Transport | HTTP for a current snapshot, detail and history; WebSocket for live changes | A reconnect can always rebuild from a known snapshot. Start with snapshot polling if that's enough for Tonight. |
| Verification | `dotnet test` with xUnit v3 on Microsoft Testing Platform, `dotnet format`, TypeScript, Biome and browser smoke checks | Exercise the world through public behavior. |
| Instruments | Local import first; optional Oulu feed and PathOn phone stream | Live hardware and data can be replaced by captured observations without rewriting the science. |
| Language | Templates first; optional local inference or approved DeepSeek Flash | Narrative quality and rare suggestions can improve without turning the simulation into a paid inference loop. |

**Reference workstation:** Windows 11 Pro, Ryzen 7 5700X3D (8 cores / 16 threads), 64 GB RAM, RX 9070 XT (16 GB), 3840 × 2160 display. .NET 10 SDK, Node 24, Git and Ollama were present at design time. Ollama installation is not evidence of a running model or GPU support. No GPU compute requirement. No Mac, printer or rover expected for the desktop release.

Commit changes to `packages.lock.json` and `package-lock.json` with their manifests. Prefer built-in .NET facilities over a framework for scheduling, event dispatch or dependency injection inside the simulation.

## One world, two directions of information

```text
 recorded data   phone on LAN   approved feeds   deliberate acts
       \              |               |                /
            validate, reduce, order and record
                            |
                            v
              host clock -> simulated world <--- saved state
                            |
                     committed tick
                    /              \
      checkpoints + history       read-only observations
                  |                 /                  \
             offline replay   map and inspector    chronicle
```

A model that describes a recorded council vote is downstream. A model that offers a possible explanation to a researcher is an outside input. Only the latter needs to be admitted to the simulation, and its accepted content is recorded before it can affect a decision.

### Start small

```text
src/Firmament.Core/       Rules, state, decisions, time and read projections
src/Firmament.Host/       Local clock, snapshot endpoint, static files and headless runner
src/observer/             Browser viewer, original art and inspectors
tests/Firmament.Tests/    Behavioral scenarios and replay
```

Use one solution and one web package. A headless run is a mode of the same host. Keep integrations in the host until their complexity warrants a split. Keep saves, personal data, keys, build outputs and imported datasets outside tracked source. A clean checkout needs no private fixtures.

### Interfaces that matter

| Module | Small interface | Complexity inside |
|---|---|---|
| World | Create from seed and rules, restore, advance one tick with accepted inputs, capture a checkpoint | All causal state, stable IDs, scheduling, conflict resolution, randomness, rules and invariants |
| Observer | Read a view at a committed tick; inspect an entity, belief or event | Zoom aggregation, redaction, knowledge as of a date, reason chains and navigation between records |
| World store | Commit, recover, back up and read history | Transactions, input order, checkpoint versions, archive indexes and migration validation |
| Instrument intake | Offer an observation from a named source | Validation, sampling, loss, freshness, normalization, consent and external-to-world timing |

These are responsibilities, not a request for four abstraction layers. Start with concrete code. A seam earns an adapter when the same behavior has two real suppliers, such as replayed depth and a live phone. No generic RELIC runtime, scripting system or plugin loader.

## The simulation contract

A **tick** is one fixed increment of simulation time. Start with an hour per tick and a 365-day year as engineering defaults. These are not units the founders must know. Durations and travel consume world time. Visual interpolation makes movement smooth between committed positions.

For the same initial state, rule version and ordered input record, expect the same causal state and significant events at tick N. Frame rate, window focus, redraws, pause duration, observer selection and the number of clients must not affect it.

1. **Admit inputs.** Freeze the next batch in recorded tick and sequence order. No reads from devices, the wall clock, files or models inside the step.
2. **Update conditions.** Advance season, weather, resource growth, decay and the Aether. Compute what is perceptible, including occlusion and missing samples.
3. **Perceive and decide.** Due inhabitants read the same pre-action world, then update private memories and propose actions from capabilities they know. Plans can span ticks.
4. **Resolve conflicts.** Allocate scarce things once. For equally valid claims use a recorded, deterministic tie-break that avoids always favoring the lowest ID. Intent cannot manufacture food or spend a resource twice.
5. **Apply consequences.** Movement, exchanges, energy balance, illness or recovery, kinship, learning, births and deaths update in defined order. Institutions act through the people and resources they have.
6. **Record and publish.** Save meaningful consequences and their causes. Publish only a consistent view. A failed durable commit must be visible; pause rather than claiming history was saved.

Use explicit, versioned simulation randomness with saved stream states. Separate terrain, weather, decisions and tie-breaking so decorative changes don't perturb births. Stable iteration order, integer quantities for causal resources and time, and quantized external readings make comparisons practical. Rendering randomness lives in the viewer. Never use object identity, process-random hashes or unspecified collection order for a decision.

**Speed and absence.** Pace the same steps faster or slower; never skip decisions to catch the viewer up. The initial policy is to advance only while the host is running and awake. When the PC sleeps, shut down cleanly if possible and resume at the last durable tick. No invented centuries from a changed system clock. Time when the viewer is closed counts normally. Log the actual tick at which each real observation enters; a faster live run may receive different inputs. Exact replay uses the recorded sequence.

## People, evidence and discovery

Use data with stable identities rather than UI objects. Introduce records as their first behaviors land.

| Record | Minimum information worth preserving |
|---|---|
| Place | Terrain and water, accessible resources, occupancy, season, traces of use, remaining structures |
| Person | Identity, birth/age, kin, location, health and needs, preferences, intent, learned methods, significant memories |
| Decision | Perceived need, known alternatives, blocking condition, chosen intent, outcome, causes |
| Claim | Holder, proposition, confidence, date, origin, supporting and conflicting evidence |
| Institution | Members and rules, authority, assets and obligations, records, decisions and succession |
| Observation | Instrument, location or sample cell, measured value, error or confidence, time, viewpoint, provenance |
| Experiment | Question, competing predictions, action and resource cost, new observation, result, revision and witnesses |
| Artifact | Maker, medium, contents, place, durability, custody and whether the finder can interpret it |

Keep three distinct perspectives:

1. **World fact:** there were two portions of food at the west bank at dawn.
2. **Belief:** Ana remembers four portions from yesterday. Ben has never been there.
3. **Observer evidence:** the record links yesterday's sighting, an intervening harvest, Ana's trip and the moment she revises her belief.

A pathfinder may check physical collisions. It must not quietly reveal unseen food, undiscovered shortcuts or distant hazards to the person choosing a goal. A document seen by the observer does not enter a character's memory.

**Choice.** Generate feasible actions from needs, remembered targets, skills and nearby signals. Score expected relief against travel, time, risk, obligations and personality. Keep a useful commitment until circumstances change. Store an explanation when the choice changes significantly; don't serialize a full score table every hour for every citizen. “Went west because she remembers fruit and the stream is closer” is a useful answer. “AI chose action 7” isn't.

**Transmission.** Watching, demonstrating, teaching, talking, reading and independent experiments are actions with reach, cost and prerequisites. An oral method can disappear with its last practitioner. An inscription can survive unread. A law needs people who remember, fund and enforce it. Derive towns, influence, trade and collective beliefs from local evidence.

**Research.** Start with one testable relationship, such as depletion and regrowth of a food patch. Give an observer a way to compare intervals, propose two competing explanations, predict an unseen outcome, revisit, and revise. A failed prediction counts. Later reuse the loop for Aether signal quality and depth. Capabilities come from demonstrated practice and evidence, not from a date, a model's prose, or an observer's omniscient state.

## Durable time and the right to get things wrong

Keep one authoritative live state and a **checkpoint plus journal** design. Three different kinds of records serve different readers:

- **Checkpoint:** world ID, age ID, tick, seed, generator and rules versions, random states, terrain, living population, institutions, beliefs, relationships, artifacts, pending work and input cursor. Everything needed to resume; no window state required.
- **Input journal:** the exact ordered external data used after reduction, including source changes, gaps, accepted Oracle suggestions, interventions and new-age choices. Never depend on a live feed still existing at replay time.
- **Chronicle:** indexed births, deaths, migrations, discoveries, disputes, evidence and links to people and places. Preserve significant personal histories after death. A chronicle is not a substitute for the checkpoint.

Persist advancing tick information and journal entries transactionally. Restore the last complete compatible checkpoint and replay through the last committed tick without duplicating events or sending external requests. Keep pending work identifiable across a crash. Start with straightforward checkpointing; measure its cost before adding incremental storage. Bound visual samples and transient diagnostics; retain the causal inputs required by the replay promise.

Validate versions, references, lengths, IDs and state invariants on load. Preserve a damaged or unknown save and tell the observer exactly why it cannot be opened. No silent reset. Use a consistent SQLite backup, verify restoration on a copy, and keep the original until a migration is proven. A changed ruleset needs an explicit transition; archive the compatible rules and save or define a tested migration. Do not promise that different scientific laws replay old inputs identically.

### Extinction is a state, not an exception

When no living inhabitants remain, let ecology and decay continue and mark the end of the age once. Only then offer **Begin a New Age**. Default proposal:

1. Preserve a recoverable pre-transition checkpoint. Record the requested interval and chosen deterministic placement criteria.
2. Advance 1,000 additional world years without quietly creating a population. Measure the cost; optimize uninhabited periods only after proving equivalence to ordinary aging.
3. Rank habitable sites by viability and distance from former population centers. Prefer a distant region with water, food and cover. If there is no viable location, explain why and allow continued aging. Do not regenerate the map or overwrite the previous age.
4. Found a new group with fresh IDs and minimal local knowledge. Keep the same world ID, continuous clock, prior lives and surviving ruins. Commit the transition once. Interruption and retry must not double-age or double-found.

Physical evidence can cross ages; collective knowledge cannot teleport across them. Verify that a newcomer can encounter and misinterpret a ruined observatory without already knowing its builders.

## The observer and the overhead map

Receive a versioned snapshot with world ID and tick, then ordered visual updates. If a client falls behind, drop obsolete visual frames and refresh the view. Never drop history or stall the simulation for a disconnected tab. Query details only when requested. Present playback controls separately from the one narrow path for deliberate, recorded intervention.

- Orthographic, north-up map. A square plot is 24 logical units wide. Draw fine lines on higher-resolution canvases and tell PixiJS their pixel density so the plot, pointer and walking distance stay aligned. Use a shallow visible building front, layered roofs and readable entrances.
- World, region, town and person views share coordinates. Preserve the point under the cursor across zooms. Use aggregation and visible chunks rather than drawing a citizen sprite across an entire continent.
- Movement is interpolated from committed states. Travel, arrivals and construction are decided by the core. A crowd graphic is never a second population model.
- Use HTML for scalable text, keyboard controls, search, inspector and chronicle. Put the camera on the map, not on a grid of dashboard cards. Provide a quiet view and non-color indicators for uncertainty and selection.
- First art budget: water, grass, trees, a distinctive food patch, a sheltering feature, a person with a direction cue and a selection ring. Prove the path is legible before adding seasonal variants.

## Evidence from outside the world

Record source identity, mode (synthetic, replayed, live), source timestamp where available, reception sequence, assigned world tick, quality, units and the accepted reduced value. Mark gaps explicitly. Invalid readings do not turn into zeros. While paused, avoid an unbounded queue; resume with a fresh observation and mark the elapsed gap. External work must never block a tick.

### Aether

Start with a small, deterministic synthetic signal for tests. Later import a local [CosmicWatch recording](https://github.com/spenceraxani/CosmicWatch-Desktop-Muon-Detector-v3X/tree/main/Data/ExampleData) and reduce event timing into documented windows. The stream contains detector events, not individually certified cosmic particles. Label any loop or end of recording. Respect the [project's terms](https://github.com/spenceraxani/CosmicWatch-Desktop-Muon-Detector-v3X); use original synthetic fixtures in the repo rather than redistributing the recording.

The [Oulu station](https://cosmicrays.oulu.fi/) publishes a slower, preliminary neutron-monitor rate updated about every five minutes. Verify the actual data interface, permitted use, attribution, timestamps and missing-data conventions before enabling retrieval. Cache accepted observations; distinguish stale or unavailable from an observed drop. Offline operation uses an explicit recorded or synthetic mode.

Combine a bounded slow deviation from baseline with fine variations from the event windows. Start with **one effect**: change the error range of an instrument during an existing experiment. Log both the field and measured result. Only introduce other effects when inhabitants can isolate and test them. A live high reading alone never causes a discovery.

### Monolith

First prove a synthetic room with an occluder and two known viewpoints. Then try the free [Record3DStream – PathOn iOS app](https://apps.apple.com/us/app/record3dstream-pathon/id6761314229) and its [documented SDK and protocol](https://github.com/PathOn-AI/PathOnRoboticsOSS/tree/main/software/iphone_sensor_suite/Record3DStream/sdk). These are candidate tools, not a verified connection to this phone. A short-lived Python viewer is a diagnostic option, not a permanent requirement.

The documented stream provides depth in meters, pose, calibration, RGB and, with the appropriate protocol, confidence and motion data. A Windows reader can use the local Wi-Fi connection while the phone app is active. Verify orientation, range, unit scale, tracking stability, temperature, foreground operation and reconnect behavior on the actual device. No custom iOS build is required for this experiment.

Process locally. Discard color by default, reduce valid depth patches to modest grids, and retain only the samples needed for history. Reject bad sizes, incomplete frames, low confidence and implausible readings. Mark tracking resets as a new reference frame; do not treat them as evidence that the universe moved. Keep sensor access on a trusted local link, separate from the viewer. If the phone disappears, their instrument loses observations; society goes on.

Expose a noisy return, then a few cells, then a progressively sampled map as instruments improve. Keep the truth, instrument reading and scientific interpretation separate. A stationary instrument cannot see around the mug. A new viewpoint must come from a genuine move or a labeled fixture. Charging and atmospheric pressure need separately verified inputs; don't assume the camera stream includes them.

### Oracle, Library and first contact

The core decides whether an attempt is eligible using known ideas, effort, opportunity, prior attempts and a rarity budget. Repeated prayers cannot manufacture unlimited attempts. Silence costs no network call. The offline path can remain silent or use an authored hint. A reply becomes an attributed, fallible claim; practice still requires evidence.

For an approved pilot, [DeepSeek's model and pricing page](https://api-docs.deepseek.com/quick_start/pricing/) listed `deepseek-flash` for V4.1 Flash at design time. Verify mapping and cost again before use. Limit requests, billable tokens and spending independently. Keep credentials in the host's protected configuration, outside files committed to Git. Send only constructed in-world context. Never send raw images, a local file path, personal data or the answer to a hidden experiment. Validate model output as data. No model-driven tools, commands, motor control or direct state changes. Record accepted suggestions; cache optional narrative separately. A timeout means no response, not a frozen world.

The Library starts as a tiny curated offline collection with source, rights, concept prerequisites and fragments. Add an archive reader only when content volume demands it. A recovered diagram, its interpretation and a tested method have different IDs. Generated reports can express conflicting beliefs; the observer must be able to find the real event behind each claimed vote, finding or expenditure.

For contact, separate evidence of structure, agency and responsiveness. Log a challenge and its success criteria **before** observing a response. Include negative trials and chance baselines. Keep real external replies distinct from an Oracle answer or a self-generated echo. Silence is a complete outcome.

## Later physical hosts

**ARES:** a [Waveshare WAVE ROVER](https://www.waveshare.com/wiki/WAVE_ROVER) is an indoor candidate, not a purchase requirement. It accepts network commands but lacks wheel encoders. Use measured viewpoints, not promises of exact distance. Begin with an inert simulated mission queue. Apply an optional one-way delay to mission traffic, never to local stop or loss-of-control protection. Reject obsolete and replayed commands. Physical demonstrations need an attended, bounded, stair-free area and independently verified stopping behavior.

**Great Migration:** keep the portable world separate from desktop paths, rendering and sensors. Test a save export containing history, outstanding work, versions and random state against an actual iOS host before switching writers. Validate memory, thermal limits, storage, native toolchain and suspension behavior. A suspended iPhone isn't a continuous background server. The desktop stays authoritative until a reversible handoff and comparable deterministic run succeed.

## What to measure

The founding group is 30–60. The [first one-day measurements](ROADMAP.md#one-day-with-5000-people) cover up to 5,000 individuals. A supported population range still needs long runs. Tens of thousands are exploratory. Track tick duration distributions, simulated days per second, memory, bytes per simulated year, save/restore time and viewer responsiveness separately. Report seed, rules, population, duration, input mode and workstation with results. A slow run should slow down, not silently change the laws.

The [roadmap](ROADMAP.md) defines the behaviors that earn each milestone. The first end-to-end comparison is cheap and decisive: same seed, same inputs, same tick, one run watched and one ignored. The histories should agree.
