"""Build an observational copy of the food census and run disposable worlds."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import subprocess
import tempfile

BASE = "d0ea590216e440e1d85d83992493ee017a28a62d"
SEEDS = (19368018, 9002, 9008)
LEVELS = (109, 115, 108, 110, 111, 112, 113, 114)
HERE = Path(__file__).resolve().parent


def prepare(repo, scratch):
    build = scratch / "build"
    build.mkdir()
    archive = scratch / "source.tar"
    subprocess.run(
        ["git", "-C", str(repo), "archive", "--output", str(archive), BASE,
         "global.json", "Directory.Build.props", "src/Firmament.Core",
         "tests/TimberStudy"],
        check=True,
    )
    subprocess.run(["tar", "-xf", str(archive), "-C", str(build)], check=True)
    archive.unlink()

    study = build / "tests/TimberStudy"
    (study / "SurvivalProbe.cs").write_bytes((HERE / "SurvivalProbe.cs").read_bytes())
    food = study / "Food.cs"
    source = food.read_text(encoding="utf-8")
    for old, new in (
        ("int founders = people.Length;",
         "var probe = new SurvivalProbe(this);\n        int founders = people.Length;"),
        ("Advance();", "Advance();\n            probe.Hour();"),
        ("year is not (4", "year is not (1 or 2 or 4"),
        ('report["firstFind"] = firstFind;',
         'report["survival"] = JsonSerializer.SerializeToNode(probe.Census(counts));\n'
         '            report["firstFind"] = firstFind;'),
        ("founders, census };", "founders, census, trace = probe.Trace };"),
    ):
        if source.count(old) != 1:
            raise ValueError(f"Expected exactly one {old!r} in {food}")
        source = source.replace(old, new)
    food.write_text(source, encoding="utf-8")

    env = dict(os.environ, DOTNET_PROCESSOR_COUNT="2", DOTNET_CLI_HOME=str(scratch),
               NUGET_PACKAGES=str(scratch / "nuget"), DOTNET_CLI_TELEMETRY_OPTOUT="1",
               DOTNET_NOLOGO="1", DOTNET_GENERATE_ASPNET_CERTIFICATE="false",
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="1", TEMP=str(scratch), TMP=str(scratch))
    subprocess.run(
        ["dotnet", "build", str(study), "-c", "Release", "--disable-build-servers",
         "-m:1", "-p:UseSharedCompilation=false", "-p:RestoreLockedMode=true",
         "-p:RestoreSources=" + str(build), "-warnaserror"],
        env=env, cwd=build, check=True,
    )
    return study / "bin/Release/net10.0/TimberStudy.dll", env


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("scratch", type=Path, help="existing directory for a fresh run folder")
    parser.add_argument("--jobs", type=int, choices=(1, 2, 3), default=3)
    args = parser.parse_args()
    repo = HERE.parents[2]
    scratch = Path(tempfile.mkdtemp(prefix="survival-", dir=args.scratch.resolve()))
    print(scratch, flush=True)
    dll, env = prepare(repo, scratch)

    def run(case):
        seed, level = case
        rules = f"frontier-{level}"
        result = scratch / f"{seed}-{level}"
        with result.with_suffix(".tmp").open("xb") as out, result.with_suffix(".err").open("xb") as err:
            subprocess.run(
                ["dotnet", str(dll), "--sowing", rules, "--seed", str(seed), "--years", "40"],
                env=env, cwd=scratch, stdout=out, stderr=err, check=True,
            )
        result.with_suffix(".tmp").rename(result.with_suffix(".json"))
        result.with_suffix(".err").unlink()
        print(f"{seed} {rules} done", flush=True)

    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        list(pool.map(run, ((seed, level) for level in LEVELS for seed in SEEDS)))


if __name__ == "__main__":
    main()
