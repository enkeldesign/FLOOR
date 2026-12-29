"""Generate a scope-local, versioned offline cache from published WebAssembly files."""
import hashlib
import json
import shutil
from pathlib import Path
import subprocess
import sys


def package(root):
    root = root.resolve()
    template = Path(__file__).with_name("offline.js").read_text()
    # Generate the visit from this build so smoke tests cover the published save format.
    subprocess.run(["node", Path(__file__).resolve().parents[1] / "tools/open-house.mjs", root], check=True)
    entries = []
    digest = hashlib.sha256(template.encode())
    for path in sorted(root.rglob("*")):
        if not path.is_file() or path.suffix not in {
            ".html", ".js", ".css", ".svg", ".webp", ".wasm", ".json", ".webmanifest", ".dat", ".dll", ".pdb"
        } or path == root / "sw.js":
            continue
        name = path.relative_to(root).as_posix()
        if name.startswith("_framework/") or "/" not in name:
            entries.append(name)
            digest.update(name.encode())
            digest.update(hashlib.sha256(path.read_bytes()).digest())
    if not {"index.html", "player.js", "_framework/dotnet.js"}.issubset(entries):
        raise SystemExit("Pass the published wwwroot directory")
    version = digest.hexdigest()[:20]
    (root / "sw.js").write_text(template.replace("__VERSION__", version)
                               .replace("__ENTRIES__", json.dumps(entries, indent=2)))
    # Give the opt-in pilot its own scope. An old cache-first installation at
    # the parent URL must never open the saved game when following a demo link.
    # The first visit to /en/ skips the old cache-first Swedish builds even
    # when an installed tab remains open. Old bookmarks still receive updates.
    # Only the visited scope is precached. All paths share the same origin.
    # The same applies to the whole-tower visit and the V5 release.
    for folder in ("gemma", "en", "en/gemma", "en/plans", "en/plans/gemma"):
        for name in entries + ["sw.js"]:
            target = root / folder / name
            target.parent.mkdir(exist_ok=True, parents=True)
            shutil.copyfile(root / name, target)
    print("Offline build", version, "has", len(entries), "assets")
    # Keep the short illustrated chapter tiny. Only the player who chooses
    # the morning shift downloads the simulation and its starting position.
    quay = root / "quay"
    for name in entries:
        target = quay / name
        target.parent.mkdir(exist_ok=True, parents=True)
        shutil.copyfile(root / name, target)
    chapter = root / "play"
    chapter.mkdir(exist_ok=True)
    for name in ("index.html", "night.css", "game.js", "route.js", "art.js"):
        shutil.copyfile(Path(__file__).with_name("play") / name, chapter / name)
    shutil.copyfile(root / "tower.svg", chapter / "tower.svg")
    shutil.copyfile(Path(__file__).with_name("play") / "lantern-night.png", chapter / "lantern-night.png")
    for folder, paths in [(quay, entries + ["morning.json"]),
                          (chapter, sorted(p.name for p in chapter.iterdir() if p.suffix in {".js", ".css", ".svg", ".html"} and p.name != "sw.js"))]:
        h = hashlib.sha256(template.encode())
        for name in paths:
            h.update(name.encode())
            h.update(hashlib.sha256((folder / name).read_bytes()).digest())
        (folder / "sw.js").write_text(template.replace("__VERSION__", h.hexdigest()[:20])
                                      .replace("__ENTRIES__", json.dumps(paths, indent=2)))


if __name__ == "__main__":
    package(Path(sys.argv[1]))
