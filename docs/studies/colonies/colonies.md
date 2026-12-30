# Where did the second ship go?

**Five ports sent their founders on 47 further settlement voyages. All 47 sailed back along the original crossing.** A sixth port sent only a supply ship.

The retired `46879613` database was unavailable. Its manifest recorded `frontier-115`, build `2020f31`, regrowth, no new ages and final H215044. The H210730 observations (one occupied camp among 16 beyond 1,000 steps; five of 86 port foundings launched near an earlier port) remain unverified. This [fresh run](evidence.txt) stops at H40320, with no camp beyond 1,000 steps at that census.

## The chart back

Of **86 crewed departures** here, 36 launched outside 24 steps of any earlier port and founded all ten ports. The other 50 left directly from earlier ports with both sailors based there: three for supplies, 47 for new homes.

[ArrangeCrossings](../../../src/Firmament.Core/World.Seafaring.cs) picks the first ocean neighbor in [east, south, west, north order](../../../src/Firmament.Core/Valley.cs). Only supply runs consult the chart. On all 47 founding attempts that first direction happened to match the posted return bearing. **42 reached the exact bed both sailors had given up.** Inspection rejects a previously used bed even when vacant. All 42 logged “No room here for a bed and two plots.” Hurricanes turned three other trips and dwindling stores turned two. The 47 round trips cost 141 portions at packing and 16,243 hours from boarding to return, summed over ships.

Yara Reed and Dara Brook sailed from `(-23811, -716)` at H15139, reached `(-23266, -716)` and returned at H15505. They had left that bed at H12722 when they founded the port. Twenty of their 22 attempts reached it again.

## Who stayed

At H40320, four of the twenty founders still used their port, three lived at other bases, twelve had died of old age and one had starved. Six of the seven empty ports lost their final resident to old age. Only one birth was recorded at a port. These are end-of-run outcomes with unequal follow-up.

| Founded | Steps from village | Hours occupied | Last occupied | Residents at cutoff | Founding trips out / reached original bed |
|---:|---:|---:|---:|---:|---:|
| 12722 | 560 | 24,350 | 37196 | 0 | 22 / 20 |
| 15928 | 84 | 20,355 | 36282 | 0 | 0 / 0 |
| 20548 | 569 | 16,292 | 36881 | 0 | 14 / 13 |
| 25493 | 640 | 25 | 25557 | 0 | 0 / 0 |
| 27178 | 639 | 10,685 | 37862 | 0 | 4 / 3 |
| 30808 | 554 | 9,513 | 40320 | 2 | 6 / 5 |
| 34148 | 572 | 1,791 | 35938 | 0 | 0 / 0 |
| 34573 | 196 | 5,748 | 40320 | 1 | 0 / 0 |
| 35153 | 561 | 946 | 36098 | 0 | 0 / 0 |
| 37994 | 565 | 2,327 | 40320 | 2 | 1 / 1 |

- **Temporary vacancy.** Yara and Dara [gave up the bed](../../../src/Firmament.Core/World.Migration.cs) at H12745, away from home with memories of an empty orchard and no roof. The orchard yielded two portions that very hour. Both adopted the bed again at H12778. Their new private plots were one step away; “old home” in a departure entry does not mean crossing the sea.
- **Relocation.** The H25493 bed never had a roof. Both settlers left when the orchard first fruited, returned at H25556 and left again at H25558 after seeing it empty. Uma Brook was still based five steps away at cutoff. Mina Pike moved seven steps to the H30808 port at H35798. Her child was born under its roof at H35880.
- **Death.** Una Pike became too hungry to walk at H31620 and starved 72 hours later, 51 steps from her port. Ari Briar lived there until dying of old age at H36882. The vacancy alone would tell neither story.

## What could the old shore supply?

A founding ship takes three portions from one visible patch, leaving at least one after local claims. Both sailors ate on each successful crossing. Nine crews planted orchards; the H27178 port shared the planting next door. Only the new port has the [return chart](../../../src/Firmament.Core/World.SeaRoutes.cs). Its residents must build a freighter, crew it and pack two more meals to fetch surplus fruit.

Three supply ships left at H13878, H35040 and H38688. All found too little fruit after local claims (H14052, H35258 and H38857). Kira Hill died of old age on the second return leg. All three navigators came back empty.

**Sponsorship looks more plausible at packing.** Eight of ten successful departures had at least three portions on camp shelves within one step. At the three later supply stops there were zero shelf or granary portions that close, despite three, four and seven other adults being present at their bases. The [walking party's one-step granary rule](../../../src/Firmament.Core/World.FoundingSupplies.cs) would have found no donors at packing either: the nearest bins were 21–136 steps away. Shelf counts cannot establish willingness to share or whether the food would keep.

**Beyond 1,000 steps.** On `2339` under `frontier-95`, five of six ports were that distant at H34980. Four [ruled out freighters](../../../src/Firmament.Core/World.PortYards.cs): even the fastest estimated passage exceeded dried fruit's 336 hours. Four onward settlement voyages took other bearings but turned for lack of water. The [published supply voyage](../../settlement-survival.md#the-first-unassisted-supply-voyage) repeated: Dara Pike loaded three portions at H34702 and lost all three at a ruined landing at H34979 with 59 hours of shelf life left. Both sailors reached their private plots at H34980. Of 642 distant camp records, 252 had zero bed uses and 35 had a living base. [Digging a well](../../../src/Firmament.Core/World.Camps.cs) can create a record without a settlement.

## What if the crew picks the other bearing?

**Changing direction alone did not produce an onward settlement.** In a disposable copy of the same `46879613` run, two residents planning a new home at their own active port checked the posted return bearing. If that was their first choice, they tried the next visible ocean direction, when available. Supply ships kept their route.

At H21248 Una Pike and Ari Briar sailed from the H20548 port in both runs. On the usual bearing they reached their old bed and came back 368 hours later. On the alternative they found no land and spent **1,198 hours** at sea before getting home. They tried that direction six more times. Una eventually died of old age at sea. Ari lived at the port through H36881 in both runs.

| Through H40320 | Usual bearing | Prefer another bearing |
|---|---:|---:|
| Settlement departures from existing ports | 47 | 33 |
| Portions packed for those departures | 141 | 99 |
| Trips away from the charted return bearing | 0 | 8 |
| Rejections for lack of room | 42 | 23 |
| New ports founded by those crews | 0 | 0 |
| All ports founded / occupied at cutoff | 10 / 3 | 6 / 3 |

[All eight diversions](alternate.txt) failed to reach land. Seven turned to keep enough stores for the return; one turned in a hurricane. The first history had a second ocean neighbor on 20 of 47 departures. Once the worlds diverged, the crews and the number of departures changed. This one comparison gives no reason to adopt the change. A more useful question is whether a crew can remember a previous failed crossing before spending another three portions.

## How to repeat

[Probe.cs](Probe.cs) advances disposable worlds from founding, keeps one hour of incidents and reuses [ObservePorts](../../../tests/TimberStudy/Settlements.cs). It checks crew totals, charts against boardings, fallback plots and range warnings. A second run matched the recorded crossings, port histories and census totals in both worlds. The two histories differ in seed, rules and duration; neither measures a policy effect.

- Wrapped grid distance from person 0's original home. `near` marks a launch within 24 steps of a port settled before packing. `sailed` gives both bases at boarding, whether the heading matches the chart (`reverse`) and the number of adjacent ocean cells. Match to `launch` by boarding hour and crew. `returned` in the crew total counts sailors.
- `occupied` counts end-of-hour samples with a living base there, including reoccupation. This matches whether the observer's [household list](../../../src/observer/model.ts) is empty. `nearby` counts living bases or fallback residences within 24. `crewHours`, `timberHours` and `provisionedHours` are nested end-of-hour observations from the settlement census. Once the hull is fitted, a launch no longer requires fresh framing timber. `origin` and loading rows show end-of-hour stock within one step and distance to the nearest granary, even if empty.

From the repository root with PowerShell 7, Git, tar and .NET 10 (SDK 10.0.116 here). One worker per world, no host or saves. The comparison should show no differences. The full timelines stay in `$root`.

```powershell
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
$root = (New-Item -Type Directory (Join-Path F:\Firmament\Studies ([guid]::NewGuid()))).FullName
git archive --format=tar --output="$root/source.tar" 2020f3121b06df2a49bf630bd072497168873e6e Directory.Build.props global.json src/Firmament.Core tests/TimberStudy/Settlements.cs tests/TimberStudy/WorkMoves.cs
tar -xf "$root/source.tar" -C $root
$core = "$root/src/Firmament.Core"
Copy-Item "$root/tests/TimberStudy/*.cs","docs/studies/colonies/Probe.cs" $core
$env:DOTNET_PROCESSOR_COUNT = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
$cache = (New-Item -Type Directory "$root/cache").FullName
$env:TEMP = $env:TMP = $env:DOTNET_CLI_HOME = $env:NUGET_PACKAGES = $cache
Push-Location $core
try {
    dotnet build -c Release --disable-build-servers -m:1 -p:OutputType=Exe -p:UseSharedCompilation=false -p:RestoreLockedMode=true -p:RestoreSources="$cache" -warnaserror
    $app = 'bin/Release/net10.0/Firmament.Core.dll'
    dotnet $app 46879613 frontier-115 40320 > "$root/seed.txt"
    dotnet $app 2339 frontier-95 34980 > "$root/older.txt"
} finally {
    Pop-Location
}
# Retain the charts, inventory observations, end-of-run counts and voyages from earlier ports.
$keep = '^\d+ frontier-|^H\d+ (port=|incidents=|sailed |\d+ (NoSurplus|LoadedShip|LostShipment|SuppliedPort) )|^  origin |^port=|^  \d+ \w+ since=|^crew=|^far=| launch=\S+ near=-?\d+/'
Get-Content "$root/seed.txt","$root/older.txt" | Where-Object { $_ -match $keep } | Set-Content "$root/evidence.txt"
git diff --no-index --ignore-space-at-eol docs/studies/colonies/evidence.txt "$root/evidence.txt"
```

### Repeat the alternate bearing trial

After the baseline comparison, in the disposable `$core` only, insert this block immediately before `var ship = new SeaCrossing` in `ArrangeCrossings` in `World.Seafaring.cs`:

```csharp
if (p.Base?.Site == p.At && mate.Base?.Site == p.At &&
    FindCamp(p.At) is { LastClearance: null, Origin.ReturnHeading: int back } posted &&
    !posted.IsRuin(tick) && back == heading)
{
    int other = Array.FindIndex(adjacent, heading + 1,
        c => Frontier.Contains(c, Wraps) && land.Terrain(c) is 'o' or 'O');
    if (other >= 0) heading = other;
}
```

Rebuild with the same command above, then from the repository root:

```powershell
dotnet "$core/$app" 46879613 frontier-115 40320 > "$root/alternate-full.txt"
$filter = '^H\d+ (port=|incidents=|sailed |80 Died )|^port=|^crew=|^far=| launch=\S+ near=-?\d+/'
Get-Content "$root/alternate-full.txt" | Where-Object { $_ -match $filter } | Set-Content "$root/alternate.txt"
git diff --no-index --ignore-space-at-eol docs/studies/colonies/alternate.txt "$root/alternate.txt"
```
