"""Offline structural checks. Does not run Unity, contact GitHub or probe a phone."""
import json
import re
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(name):
    return (ROOT / name).read_text(encoding='utf-8')


def require(check, message):
    if not check:
        raise SystemExit('Baseline check failed: ' + message)


def rows(text, pattern):
    result = {}
    for line in text.splitlines():
        if not line.startswith('|'):
            continue
        cells = [part.strip() for part in line.strip('|').split('|')]
        if re.fullmatch(pattern, cells[0]):
            require(cells[0] not in result, 'duplicate ' + cells[0])
            result[cells[0]] = cells[1:]
    return result


def main():
    tracker = read('DEVELOPMENT_TRACKER.md')
    tasks = rows(tracker, r'AR-P\d\d-\d\d')
    phases = rows(tracker, r'AR-P\d\d')
    require(len(tasks) >= 79 and len(phases) >= 11, 'missing tasks or phases')
    counts = Counter(task[:6] for task in tasks)
    require(set(counts) == set(phases), 'unknown phase')
    for phase, fields in phases.items():
        require(counts[phase] == int(fields[1]), phase + ' count')
    dependencies = {}
    for task, fields in tasks.items():
        require(len(fields) == 4 and all(fields), task + ' fields')
        deps = set() if fields[1] == '—' else set(fields[1].split(', '))
        require(deps <= tasks.keys(), task + ' unknown prerequisite')
        dependencies[task] = deps
        if fields[-1] == 'VERIFIED':
            require(all(tasks[d][-1] == 'VERIFIED' for d in deps), task + ' prerequisite incomplete')
    resolved = set()
    while len(resolved) < len(tasks):
        ready = {t for t, deps in dependencies.items() if deps <= resolved} - resolved
        require(ready, 'cycle in task graph')
        resolved.update(ready)
    for n in range(1,6):
        task = f'AR-P00-{n:02}'
        require(tasks[task][-1] == 'VERIFIED' and '](' in tasks[task][2],task + ' evidence')
    require(len(rows(tracker, r'G[0-5]')) == 6, 'gate inventory')
    require(len(rows(read('PULSE_ARENA_AR_PRD.md'), r'FR-\d\d')) >= 21, 'requirements')
    require(len(rows(read('PULSE_ARENA_AR_UI_UX.md'), r'UI-\d\d')) >= 30, 'screens')
    require(read('docs/DEVICES.md').count('| Listed, Depth API |') >= 3, 'device inventory')
    docs = [*ROOT.glob('*.md'), *(ROOT/'docs').rglob('*.md'), ROOT/'unity/README.md']
    links = 0
    for doc in docs:
        for url in re.findall(r'\]\(([^)]+)\)', doc.read_text(encoding='utf-8')):
            if url.startswith(('https://', 'http://', '#')):
                continue
            target = (doc.parent / url.split('#')[0]).resolve()
            require(target.is_relative_to(ROOT) and target.exists(), f'{doc.name} -> {url}')
            links += 1
    packages = json.loads(read('unity/Packages/manifest.json'))['dependencies']
    android = json.loads(read('unity/android-baseline.json'))
    unity = read('unity/README.md')
    editor = read('unity/ProjectSettings/ProjectVersion.txt').strip().split()[-1]
    require(editor in unity, 'editor pin differs from readme')
    require(packages['com.unity.xr.arfoundation'] == packages['com.unity.xr.arcore'], 'XR package mismatch')
    for key in ('com.unity.xr.arfoundation','com.unity.xr.arcore','com.unity.render-pipelines.universal'):
        require(re.fullmatch(r'\d+\.\d+\.\d+', packages[key]) and packages[key] in unity, key + ' pin')
    for key in ('buildTools','commandLineTools','platformTools','ndk'):
        require(android[key] in unity, 'Android tool pin ' + key)
    require(24 <= android['minSdk'] <= android['targetSdk'] <= android['compileSdk'], 'Android SDK range')
    html = read('prototype/target-lab/index.html')
    ids = re.findall(r' id="([^"]+)"',html)
    require(len(ids)==len(set(ids)), 'duplicate HUD controls')
    used = set(re.findall(r"(?:\$|display|say)\('([^']+)'",read('prototype/target-lab/app.mjs')))
    require(used <= set(ids), 'missing controls ' + str(used-set(ids)))
    print(f'PASS · {len(tasks)} tasks, {len(phases)} phases, acyclic dependencies, 5 G0 records, 6 gates')
    print(f'PASS · 21+ requirements, 30+ screens, 3+ devices, {links} local links, {len(ids)} HUD elements')
    print(f'PASS · Unity {editor}, XR package pair, URP and Android SDK baseline')


if __name__ == '__main__':
    main()
