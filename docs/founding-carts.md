# Founding carts · frontier-88

**The missing item at all 264 departures was a spare roof pole.** In 44 cases a working cart was already at the granary. At the other 220 departures, the party also lacked a working cart.

The [sixty-year study](../ROADMAP.md#the-second-bank) recorded 4,827 cart builds across the three worlds and zero `LoadedFoundingCart` events for 264 parties. Replaying each seed at `9f95120` through H40320 with one decision worker and no interventions let us inspect the woodpile and axle just before each party packed.

| Seed | Parties | Cart unfinished or absent | Axle worn | Cart usable | Zero poles | One pole | Two poles |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1432 | 171 | 75 | 65 | 31 | 143 | 28 | 0 |
| 2326 | 43 | 21 | 15 | 7 | 32 | 11 | 0 |
| 2339 | 50 | 36 | 8 | 6 | 42 | 8 | 0 |
| **Total** | **264** | **132** | **88** | **44** | **217** | **47** | **0** |

The cart and pole columns count the same parties separately. Across 48 departure addresses, 31 parties had a working cart beside an empty woodpile and 13 had a working cart beside one pole. All 36 five-year censuses matched the original runs on population, departures, distinct sites founded and addresses occupied.

## Where the timber went

Neighbors can pool meals. [Packing](../src/Firmament.Core/World.FoundingSupplies.cs#L31) checks only the departure camp for a completed cart with fewer than three loads and a [spare pole](../src/Firmament.Core/World.Settlements.cs#L110). The pile holds two; one stays for roof repairs. A guide can pull by hand. The camp must already be covered, in use and free for work that hour.

[Building the granary](../src/Firmament.Core/World.Granaries.cs#L74) takes a spare. For 102 departures the pile had no recorded refill to two after that bin went up. For the other 162, tracing the most recent refill led to **37 distinct deliveries**, counting each seed, address and delivery hour once. In 22 cases the pile fell below two the very next hour. Across all 37, the hour the spare disappeared showed 19 wheel, cart or axle jobs, seven waystations or bridges, four pottery firings, five drying rack attempts, one gift and one trade.

On seed `2339` at `(-30936, -5698)`, the bin went up at H146. A second pole arrived at H165. [Finishing the cart](../src/Firmament.Core/World.Freight.cs#L67) took it at H167. At H223 the party left a brand-new cart beside the one pole reserved for the roof. Building more carts alone would leave that requirement unmet.

## Who stayed

Through H40320, 38 parties settled at 37 distinct addresses. At the cutoff six appeared as a living person's base or home plot. The rolls list 117 adult arrivals by 111 people. **Two stays continued without a break**, both on seed `2326`. Those residents arrived at H38064 and H39381.

For each of the other 115 stays, the first `Leave` at that base recorded one of three [reasons](../src/Firmament.Core/World.Migration.cs#L73): **80 moves to another bed for food and water**, 32 reports of an empty tree without known cover and three reports of ruin. An address can be occupied again. These counts cannot establish household descent or what a cart would have changed.

## Reproduce

From the repository root with PowerShell 7.4+, Git, tar and .NET 10, set `$scratch` to a writable directory outside the checkout. This builds a disposable copy of Core with the [probe](studies/carts/Trace.cs) and one call inserted immediately before the packing check. Use `1295` with seed `2339` for a quick check, or `40320` for all sixty years. The long runs keep a full journal in memory. Run the seeds sequentially; a 6 GiB managed heap limit was too small for two of them.

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$study = (New-Item -Type Directory (Join-Path $scratch 'cart-replay')).FullName
git archive -o "$study/core.tar" 9f95120 Directory.Build.props global.json src/Firmament.Core
tar -xf "$study/core.tar" -C $study
$core = "$study/src/Firmament.Core"
Copy-Item docs/studies/carts/Trace.cs $core
$path = "$core/World.FoundingSupplies.cs"
$anchor = 'if (camps[index].Freight is not'
$source = Get-Content $path -Raw
if ($source.Split($anchor).Count -ne 2) { throw 'Unexpected packing code' }
Set-Content $path ($source.Replace($anchor, "TraceDeparture(guide, index);`n        $anchor")) -NoNewline
dotnet restore $core --locked-mode
dotnet build $core -c Release --no-restore -p:OutputType=Exe -warnaserror
$env:DOTNET_PROCESSOR_COUNT = 2
foreach ($seed in 1432,2326,2339) {
    dotnet "$core/bin/Release/net10.0/Firmament.Core.dll" $seed 40320 > "$study/$seed.log"
    Get-Content "$study/$seed.log" | Where-Object { $_ -like 'go,*' } |
        Group-Object { ($_ -split ',')[5,6] -join '/' } | Select-Object Name,Count
}
```

`go` lists hour, leader, x, y, cart state, poles, trips, wheel hour, build hour, loads, granary hour, last two-pole delivery since that granary was built (0 if none), hour the pile fell below two and actions there that hour. `census` lists hour, living, departures, carts packed, carts built, arrivals, distinct sites and occupied sites. The probe matches each call to `LedParty` by hour, leader and address. `town` records the adult count; `leave` gives the first recorded reason each adult gave up that base. `stayed` and `died` close out adults without such a departure.
