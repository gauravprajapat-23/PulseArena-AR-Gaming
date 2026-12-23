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


def check_prism(assets, settings):
    included = re.search(r'^  m_AlwaysIncludedShaders:\n((?:  - .*\n)+)', settings, re.M)
    require(included, 'missing always-included shaders')
    for suffix in ('', 'Mobile'):
        key = 'PulsePrism' + suffix
        shader = assets / 'PulseArena/Runtime/Resources' / (key + '.shader')
        matches = [p for p in assets.rglob('*') if p.is_file() and
                   p.parent.name.lower() == 'resources' and p.stem.lower() == key.lower()]
        require(matches == [shader], 'missing or ambiguous shader resource ' + key)
        source = shader.read_text(encoding='utf-8')
        require(f'Shader "PulseArena/Prism{suffix}"' in source and '_Tint' in source,
                'wrong name or tint property for ' + key)
        meta = shader.with_suffix('.shader.meta').read_text(encoding='utf-8')
        guid = re.search(r'^guid: ([0-9a-f]{32})$', meta, re.M)
        require(guid and ('fileID: 4800000, guid: ' + guid[1] + ',') in included[1],
                'shader missing from always-included list ' + key)


def check_android_inputs():
    direct = json.loads(read('unity/Packages/manifest.json'))['dependencies']
    locked = json.loads(read('unity/Packages/packages-lock.json'))['dependencies']
    require(direct == {k: v['version'] for k, v in locked.items() if v['depth'] == 0},
            'Unity manifest and locked direct dependencies differ')
    for name, entry in locked.items():
        require(set(entry['dependencies']) <= locked.keys(), 'unresolved lock dependency of ' + name)
    settings = read('unity/ProjectSettings/ProjectSettings.asset')
    for field in ('activeInputHandler: 0', 'ForceInternetPermission: 1'):
        require('  ' + field in settings.splitlines(), 'check Android setting ' + field)
    setup = read('unity/Assets/Editor/AndroidSetup.cs')
    for token in ('public static void Configure()', 'ConfigureXR();', 'ConfigureRenderer();',
                  'ValidateScene(scene);', 'new EditorBuildSettingsScene(ScenePath, true)',
                  'ValidatePrism("PulsePrism",', 'ValidatePrism("PulsePrismMobile",'):
        require(token in setup, 'missing Android setup step ' + token)
    print(f'PASS · {len(direct)} direct packages, lock references and Android setup source checks')


def check_unity_assets():
    check_android_inputs()
    assets = ROOT / 'unity/Assets'
    guids = set()
    for entry in assets.rglob('*'):
        if any(part.startswith('.') for part in entry.relative_to(assets).parts):
            continue
        if entry.suffix == '.meta':
            require(entry.with_suffix('').exists(), f'orphan Unity metadata {entry.name}')
            continue
        meta = entry.with_name(entry.name + '.meta')
        require(meta.is_file(), f'missing {meta.relative_to(ROOT)}')
        source = meta.read_text(encoding='utf-8')
        guid = re.search(r'^guid: ([0-9a-f]{32})$', source, re.M)
        require(guid and guid[1] not in guids, f'invalid or duplicate GUID in {meta.name}')
        guids.add(guid[1])
        require(('folderAsset: yes' in source) == entry.is_dir(), f'folder metadata {entry.name}')

    runtime = assets / 'PulseArena/Runtime'
    assembly = json.loads((runtime / 'PulseArena.Runtime.asmdef').read_text(encoding='utf-8'))
    tests = json.loads((assets / 'PulseArena/Tests/Editor/PulseArena.Tests.Editor.asmdef').read_text(encoding='utf-8'))
    require(assembly['name'] in tests['references'] and tests['includePlatforms'] == ['Editor'],
            'Unity test assembly must reference runtime and stay out of player builds')
    check_prism(assets, read('unity/ProjectSettings/GraphicsSettings.asset'))
    print(f'PASS · {len(guids)} unique Unity asset GUIDs, test assembly and prism shader')


def main():
    tracker = read('DEVELOPMENT_TRACKER.md')
    tasks = rows(tracker, r'AR-P\d\d[A-Z]?-\d\d')
    phases = rows(tracker, r'AR-P\d\d[A-Z]?')
    require(len(tasks) >= 83 and len(phases) >= 12, 'missing tasks or phases')
    counts = Counter(task.rsplit('-', 1)[0] for task in tasks)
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
    docs = [*ROOT.glob('*.md'), *(ROOT/'docs').rglob('*.md'), *(ROOT/'unity').glob('*.md')]
    links = 0
    for doc in docs:
        body = re.sub(r'^(~~~|```).*?^\1[ \t]*$', '', doc.read_text(encoding='utf-8'), flags=re.M | re.S)
        for url in re.findall(r'\]\(([^)]+)\)', body):
            if url.startswith(('https://', 'http://', '#')):
                continue
            target = (doc.parent / url.split('#')[0]).resolve()
            require(target.is_relative_to(ROOT) and target.exists(), f'{doc.name} -> {url}')
            links += 1
    packages = json.loads(read('unity/Packages/manifest.json'))['dependencies']
    android = json.loads(read('unity/android-baseline.json'))
    unity = read('unity/README.md')
    editor = read('unity/ProjectSettings/ProjectVersion.txt').splitlines()[0].split()[-1]
    require(editor in unity, 'editor pin differs from readme')
    require(packages['com.unity.xr.arfoundation'] == packages['com.unity.xr.arcore'], 'XR package mismatch')
    for key in ('com.unity.xr.arfoundation','com.unity.xr.arcore','com.unity.render-pipelines.universal'):
        require(re.fullmatch(r'\d+\.\d+\.\d+', packages[key]) and packages[key] in unity, key + ' pin')
    for key in ('buildTools','commandLineTools','platformTools','ndk'):
        require(android[key] in unity, 'Android tool pin ' + key)
    require(24 <= android['minSdk'] <= android['targetSdk'] <= android['compileSdk'], 'Android SDK range')
    check_unity_assets()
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
