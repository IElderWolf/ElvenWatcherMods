from pathlib import Path
import io, json, struct, zipfile
base=Path('work/release-v1.4.0')
with zipfile.ZipFile(base/'ElvenWatcherMods-Installer.zip') as archive:
 stamps={p:int(t) for t,p in (line.split('\t') for line in archive.read('ElvenWatcherMods/file-times.tsv').decode().splitlines())}
dependent=set()
prefix='BepInEx/plugins/MenuHeroine/redrawn/'
with zipfile.ZipFile(base/'ElvenWatcherMods-Installer.zip') as archive:
 for p in stamps:
  if not p.startswith(prefix) or not p.endswith(('.outfit','.attacks')):continue
  name=Path(p).stem
  payload=io.BytesIO(archive.read('ElvenWatcherMods/manual/'+p))
  assert payload.read(4)==b'EWO1'
  def n():return struct.unpack('<i',payload.read(4))[0]
  for _ in range(n()):
   sheet=payload.read(n()).decode()
   payload.seek(n(),1)
   path=f'BepInEx/plugins/HeroineOutfits/outfits/{name}/{sheet}.png'
   if path in stamps:
    dependent.update((p,path))
def required(path):return path in dependent
f=base/'modules/ElvenWatcherMods-modules-v1.4.0.json'
doc=json.loads(f.read_text(encoding='utf8'))
for item in doc['modules']:item['fileTimes']={p:stamps[p] for p in item['files'] if required(p)}
f.write_text(json.dumps(doc,ensure_ascii=False,separators=(',',':')),encoding='utf8')
