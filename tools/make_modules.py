"""Split a checked installer snapshot into independently downloadable packages."""
import argparse
import hashlib
import json
import re
import shutil
from collections import defaultdict
from pathlib import Path
from zipfile import ZIP_STORED, ZipFile

parser = argparse.ArgumentParser()
parser.add_argument('release', type=Path)
parser.add_argument('tag')
args = parser.parse_args()
release = args.release
prefix = 'ElvenWatcherMods/'
manual = prefix + 'manual/'
manifest = json.loads((release / 'MODS-SNAPSHOT.json').read_text(encoding='utf-8'))
modules = defaultdict(dict)

def group(path):
    parts = path.split('/')
    if parts[:2] != ['BepInEx', 'plugins']:
        return 'Базовые файлы и настройки'
    plugin = parts[2]
    if plugin == 'HeroineOutfits' and parts[3] == 'outfits':
        return 'Наряд · ' + parts[4].removesuffix('.outfit')
    if plugin == 'MenuHeroine' and parts[3] == 'redrawn' and parts[4].endswith(('.outfit', '.attacks')):
        return 'Дополнение наряда · ' + Path(parts[4]).stem
    if plugin == 'SceneOutfits' and parts[3:5] in (['assets', 'masks'], ['assets', 'originals']):
        name = Path(parts[-1]).stem
        return 'Сцены · ' + re.sub(r'_\d+$', '', name) if name.startswith('publicity_') else 'Сцены · ' + name
    return plugin

for item in manifest:
    path = item['path']
    modules[group(path)][path] = item['sha256']
index = {'format': 1, 'tag': args.tag, 'modules': []}
parts_dir = release / 'modules'
parts_dir.mkdir(exist_ok=True)
with ZipFile(release / 'ElvenWatcherMods-Installer.zip') as original:
    stamps = dict(line.split('\t')[::-1] for line in
                  original.read(prefix + 'file-times.tsv').decode().splitlines())
    for label, files in sorted(modules.items()):
        key = hashlib.sha256(label.encode()).hexdigest()[:16]
        pending = parts_dir / ('mods-' + key + '.tmp')
        with ZipFile(pending, 'w', compression=ZIP_STORED) as archive:
            for path, expected in sorted(files.items()):
                digest = hashlib.sha256()
                with original.open(manual + path) as source, archive.open(manual + path, 'w') as target:
                    while block := source.read(1024 * 1024):
                        digest.update(block)
                        target.write(block)
                assert digest.hexdigest() == expected, path
            archive.writestr(prefix + 'file-times.tsv', ''.join(f'{stamps[p]}\t{p}\n' for p in sorted(files)))
        with pending.open('rb') as file:
            digest = hashlib.file_digest(file, 'sha256').hexdigest()
        target = parts_dir / f'mods-{key}-{digest[:16]}.zip'
        pending.replace(target)
        index['modules'].append(dict(label=label, asset=target.name, sha256=digest,
                                     size=target.stat().st_size, files=files))

name = f'ElvenWatcherMods-modules-{args.tag}.json'
(parts_dir / name).write_text(json.dumps(index, ensure_ascii=False, separators=(',', ':')), encoding='utf-8')
print('Packages',len(index['modules']),'Total bytes',sum(x['size'] for x in index['modules']))
print('Largest packages:',[(x['label'],round(x['size']/1e6,2)) for x in sorted(index['modules'],key=lambda x:x['size'],reverse=True)[:6]])
