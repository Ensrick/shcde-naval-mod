"""Reproduce the isolated source folder from the author's licensed downloads."""
import argparse,hashlib,json,shutil,zipfile
from pathlib import Path
R=Path(__file__).resolve().parents[2]/'art/fishing'
p=argparse.ArgumentParser();p.add_argument('--boat-zip',type=Path,required=True);p.add_argument('--characters-dir',type=Path,required=True);a=p.parse_args()
manifest=json.loads((R/'source_manifest.json').read_text(encoding='utf-8-sig'))
def digest(data):return hashlib.sha256(data).hexdigest().lower()
assert digest(a.boat_zip.read_bytes())==manifest['boat_sha256'].lower(),'Boat archive differs from reviewed source'
pending=[]
with zipfile.ZipFile(a.boat_zip) as z:
 for entry in manifest['files']:
  rel=Path(entry['path']);dest=R/rel
  assert dest.resolve().is_relative_to((R/'assets').resolve()),'Manifest destination escapes assets'
  if rel.parts[1]=='iolla':
   tail='/'.join(rel.parts[2:]);matches=[n for n in z.namelist() if n==tail or n.endswith('/'+tail)]
   assert len(matches)==1,f'Expected one source match for {tail}'
   data=z.read(matches[0])
  else:data=(a.characters_dir/rel.name).read_bytes()
  assert len(data)==entry['bytes'] and digest(data)==entry['sha256'].lower(),f'Source differs: {rel}'
  pending.append((dest,data))
# Validate everything before copying. No original model is changed.
for dest,data in pending:dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(data)
print(f'Prepared {len(pending)} verified source files at {R / "assets"}')
