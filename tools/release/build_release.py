"""Builds a release for launcher 1.2 from the repository and the release before it.

Packages whose mods have not changed are taken from the latest published release as they are; the others are packed anew with the
files from mods-source/. The result is a draft: publishing it stays with a person.
"""
import argparse
import hashlib
import json
import os
import re
import subprocess
import sys
import time
import urllib.request
import zipfile
from pathlib import Path

ROOT = 'ElvenWatcherMods/manual/'
PLUGINS = 'BepInEx/plugins/'
# Files that are new in the repository go into the game only from these places: next to the mods there are sources and tools too.
NEW = re.compile(r'ElvenWatcherTweaks/[^/]+\.cs$|HeroineOutfits/outfits/.+\.(outfit|png)$|MenuHeroine/redrawn/.+\.(outfit|attacks|masks)$|SceneOutfits/assets/.+\.(png|bin)$|[^/]+/[^/]+\.(dll|masks)$')

# Settings belong to the player: the mods write them on the first start, with the game's own values.
DROP = 'BepInEx/config/'


def sha(data):
    return hashlib.sha256(data).hexdigest()


def file_sha(path):
    with open(path, 'rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest() if hasattr(hashlib, 'file_digest') else sha(f.read())


def group(path):
    p = path.split('/')
    if len(p) < 4 or p[:2] != ['BepInEx', 'plugins']:
        return 'Базовые файлы и настройки'
    if p[2] == 'HeroineOutfits' and p[3] == 'outfits' and len(p) > 4:
        return 'Наряд · ' + (p[4] if len(p) > 5 else Path(p[4]).stem)
    if p[2] == 'MenuHeroine' and p[3] == 'redrawn' and path.endswith(('.outfit', '.attacks')):
        return 'Наряд · ' + Path(p[4]).stem
    return p[2]


def request(url, accept='application/vnd.github+json'):
    headers = {'Accept': accept, 'User-Agent': 'ElvenWatcherMods'}
    if os.environ.get('GH_TOKEN') and url.startswith('https://api.github.com/'):
        headers['Authorization'] = 'Bearer ' + os.environ['GH_TOKEN']
    return urllib.request.Request(url, headers=headers)


def fetch(url, target=None):
    for attempt in range(4):
        try:
            with urllib.request.urlopen(request(url), timeout=120) as r:
                data = r.read()
            if target is None:
                return data
            Path(target).write_bytes(data)
            return None
        except OSError as e:
            if attempt == 3:
                raise
            print('  повтор:', e, flush=True)
            time.sleep(5 * (attempt + 1))


def assets_of(api, release):
    found = {}
    for page in range(1, 11):
        batch = json.loads(fetch(f'{api}/releases/{release}/assets?per_page=100&page={page}'))
        found.update({a['name']: a for a in batch})
        if len(batch) < 100:
            break
    return found


def pack(target, contents):
    with zipfile.ZipFile(target, 'w') as z:
        for path in sorted(contents):
            # fixed dates: the same files always make the same package
            entry = zipfile.ZipInfo(ROOT + path, (2000, 1, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED if path.endswith(('.cs', '.dll')) else zipfile.ZIP_STORED
            z.writestr(entry, contents[path])


def build(args):
    api = 'https://api.github.com/repos/' + args.repo
    out = Path(args.out)
    out.mkdir(parents=True)
    latest = json.loads(fetch(api + '/releases/latest'))
    before = latest['tag_name']
    if before == args.tag:
        sys.exit(f'{args.tag} уже опубликован. Введите следующий номер.')
    assets = assets_of(api, latest['id'])
    old = json.loads(fetch(assets[f'ElvenWatcherMods-modules-{before}.json']['browser_download_url']))
    print(f'Прошлый релиз: {before}, пакетов: {len(old["modules"])}', flush=True)

    source = Path(args.mods) / 'mods-source'
    here = {p.relative_to(source).as_posix(): p for p in source.rglob('*') if p.is_file()}
    owner = {path: m for m in old['modules'] for path in m['files']}
    hashes = {path: h for m in old['modules'] for path, h in m['files'].items()}
    changed = {}
    for name, file in here.items():
        path = PLUGINS + name
        if path not in hashes and not NEW.fullmatch(name):
            continue
        if path not in hashes or file_sha(file) != hashes[path]:
            changed[path] = file
    # Sources alone do not change a mod, and some of them differ from what its ready DLL was made of.
    real = {PLUGINS + p[len(PLUGINS):].split('/')[0] + '/' for p in changed if not p.endswith('.cs')}
    changed = {p: f for p, f in changed.items() if not p.endswith('.cs') or any(p.startswith(r) for r in real)}
    if not changed:
        sys.exit(f'После {before} моды не изменились, выпускать нечего.')

    todo = {}
    for path, file in changed.items():
        todo.setdefault(owner[path]['label'] if path in owner else group(path), {})[path] = file
    modules = []
    known = {m['label']: m for m in old['modules']}
    for label in sorted(set(known) | set(todo)):
        m, contents = known.get(label), {}
        if m:
            kept = out / m['asset']
            fetch(assets[m['asset']]['browser_download_url'], kept)
            if kept.stat().st_size != m['size'] or file_sha(kept) != m['sha256']:
                sys.exit(f'Пакет «{label}» из {before} не совпал с контрольной суммой.')
            if label not in todo and not any(p.startswith(DROP) for p in m['files']):
                modules.append({k: m[k] for k in ('label', 'asset', 'sha256', 'size', 'files')})
                print(f'  без изменений  {label}', flush=True)
                continue
            with zipfile.ZipFile(kept) as z:
                contents = {path: z.read(ROOT + path) for path in m['files'] if not path.startswith(DROP)}
            kept.unlink()
        for path, file in todo.get(label, {}).items():
            contents[path] = file.read_bytes()
        part = out / 'part.tmp'
        pack(part, contents)
        digest = file_sha(part)
        asset = f'mods-{sha(label.encode())[:16]}-{digest[:16]}.zip'
        part.rename(out / asset)
        modules.append({'label': label, 'asset': asset, 'sha256': digest, 'size': (out / asset).stat().st_size,
                        'files': {p: sha(contents[p]) for p in sorted(contents)}})
        print(f'  НОВЫЙ          {label}: ' + ', '.join(sorted(p.split('/')[-1] for p in todo.get(label, {}))), flush=True)
    (out / f'ElvenWatcherMods-modules-{args.tag}.json').write_text(
        json.dumps({'format': 1, 'tag': args.tag, 'modules': modules}, ensure_ascii=False, separators=(',', ':')), encoding='utf-8')
    (out / 'ElvenWatcherLauncher.exe').write_bytes(Path(args.launcher).read_bytes())
    print(f'Готово: файлов {len(list(out.iterdir()))}, {sum(f.stat().st_size for f in out.iterdir()) / 2 ** 20:.0f} МБ')


def gh(*command):
    return subprocess.run(['gh', *command], check=True, stdout=subprocess.PIPE, text=True).stdout


def draft(args):
    name = 'Elven Watcher Mods ' + args.tag

    def find():
        found = json.loads(gh('api', f'repos/{args.repo}/releases?per_page=50'))
        # a draft that has lost its tag is known by its name
        return next((r for r in found if r['tag_name'] == args.tag), None) or next((r for r in found if r['draft'] and r['name'] == name), None)

    text = Path(args.mods) / 'tools' / 'release' / 'notes' / (args.tag + '.md')
    release = find()
    if release and not release['draft']:
        sys.exit(f'{args.tag} уже опубликован, его файлы не меняю.')
    commit = subprocess.run(['git', '-C', args.mods, 'rev-parse', 'HEAD'], check=True, stdout=subprocess.PIPE, text=True).stdout.strip()
    body = text.read_text(encoding='utf-8') if text.exists() else release['body'] if release else 'Обновление модов. Установка через лаунчер.'
    # All fields every time: GitHub takes the tag off a draft that is changed without naming it.
    fields = ['-f', 'tag_name=' + args.tag, '-f', 'target_commitish=' + commit, '-f', 'name=' + name, '-f', 'body=' + body, '-F', 'draft=true']
    if release:
        gh('api', '-X', 'PATCH', f'repos/{args.repo}/releases/{release["id"]}', *fields)
    else:
        gh('api', f'repos/{args.repo}/releases', *fields)
    for _ in range(10):
        release = find()
        if release and release['tag_name'] == args.tag:
            break
        time.sleep(3)
    else:
        sys.exit(f'GitHub не показывает черновик {args.tag}. Запустите сборку ещё раз.')
    files = {p.name: p for p in Path(args.out).iterdir()}

    def uploaded():
        return {a['name']: a for a in json.loads(gh('api', f'repos/{args.repo}/releases/{release["id"]}/assets?per_page=100'))}

    def good(a):
        return a['name'] in files and a['state'] == 'uploaded' and a.get('digest') == 'sha256:' + file_sha(files[a['name']])

    for name, a in uploaded().items():
        if not good(a):  # unfinished, or left from an earlier build of this same draft
            print('  убираю из черновика:', name, flush=True)
            gh('api', '-X', 'DELETE', f'repos/{args.repo}/releases/assets/{a["id"]}')
    for attempt in range(3):
        ready = {n for n, a in uploaded().items() if good(a)}
        for name in sorted(set(files) - ready):
            print('  загружаю:', name, flush=True)
            subprocess.run(['gh', 'release', 'upload', args.tag, str(files[name]), '--repo', args.repo, '--clobber'])
        if {n for n, a in uploaded().items() if good(a)} == set(files):
            break
    else:
        sys.exit('Не все файлы загрузились. Запустите сборку ещё раз, она продолжит с того же места.')
    line = f'Черновик {args.tag} готов: {len(files)} файлов на месте, контрольные суммы совпадают. Проверьте описание и нажмите Publish: https://github.com/{args.repo}/releases'
    print(line)
    if os.environ.get('GITHUB_STEP_SUMMARY'):
        with open(os.environ['GITHUB_STEP_SUMMARY'], 'a', encoding='utf-8') as f:
            f.write(line + '\n')


parser = argparse.ArgumentParser()
parser.add_argument('step', choices=['build', 'draft'])
parser.add_argument('--repo', required=True)
parser.add_argument('--tag', required=True)
parser.add_argument('--mods', required=True)
parser.add_argument('--launcher')
parser.add_argument('--out', required=True)
arguments = parser.parse_args()
if not re.fullmatch(r'v\d+\.\d+\.\d+', arguments.tag):
    sys.exit('Номер версии должен быть вида v1.5.1')
{'build': build, 'draft': draft}[arguments.step](arguments)
