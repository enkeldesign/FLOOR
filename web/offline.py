"""Generate a scope-local, versioned offline cache from published WebAssembly files."""
import hashlib
import json
import shutil
from pathlib import Path
import sys


def package(root):
    root = root.resolve()
    template = Path(__file__).with_name("offline.js").read_text()
    entries = []
    digest = hashlib.sha256(template.encode())
    for path in sorted(root.rglob("*")):
        if not path.is_file() or path.suffix not in {
            ".html", ".js", ".css", ".svg", ".wasm", ".json", ".webmanifest", ".dat", ".dll", ".pdb"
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
    # Neither service worker preloads the other copy.
    for name in entries + ["sw.js"]:
        target = root / "gemma" / name
        target.parent.mkdir(exist_ok=True, parents=True)
        shutil.copyfile(root / name, target)
    print("Offline build", version, "has", len(entries), "assets")


if __name__ == "__main__":
    package(Path(sys.argv[1]))
