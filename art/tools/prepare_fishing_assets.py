"""Reproduce the Quaternius fisherman source folder from verified assets."""

import argparse
import hashlib
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "art/fishing"
parser = argparse.ArgumentParser()
parser.add_argument("--characters-dir", type=Path, required=True)
args = parser.parse_args()
manifest = json.loads((root / "source_manifest.json").read_text(encoding="utf-8-sig"))

pending = []
for entry in manifest["files"]:
    rel = Path(entry["path"])
    assert rel.parts[:2] == ("assets", "quaternius"), "Unexpected source type"
    destination = root / rel
    assert destination.resolve().is_relative_to((root / "assets").resolve())
    data = (args.characters_dir / rel.name).read_bytes()
    digest = hashlib.sha256(data).hexdigest()
    assert len(data) == entry["bytes"] and digest.lower() == entry["sha256"].lower(), rel
    pending.append((destination, data))

for destination, data in pending:
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(data)
print(f"Prepared {len(pending)} verified fisherman source files at {root / 'assets'}")
