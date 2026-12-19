"""Local Android G1 evidence helper. Collect only the running app's trial metrics."""
import argparse
import json
import re
import shutil
import subprocess
import sys
from datetime import datetime, timezone
from pathlib import Path

PACKAGE = 'com.gamingworld.pulsearena'
PREFIX = 'PulseLabG1 '
METRICS = {'round', 'frames', 'elapsedMs', 'p95Ms', 'hits', 'attempts', 'pauses', 'thermal'}
REASONS = {
    'start': {'none'}, 'placed': {'none'}, 'round': {'none'}, 'exit': {'exit'},
    'pause': {'manual', 'tracking', 'movement', 'thermal', 'focus', 'background',
              'anchor', 'interruption', 'camera', 'gap'},
}


def unique_fields(pairs):
    if len(dict(pairs)) != len(pairs):
        raise ValueError('duplicate key')
    return dict(pairs)


def event_from_json(line):
    """Strict schema prevents incidental log messages or unexpected data entering a report."""
    event = json.loads(line, object_pairs_hook=unique_fields)
    if type(event) is not dict or set(event) != METRICS | {'kind', 'run', 'build', 'reason'}:
        raise ValueError('unknown record layout')
    if type(event['build']) is str and re.fullmatch(
            r'[a-fA-F0-9]{8}(?:-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12}', event['build']):
        event['build'] = event['build'].replace('-', '')
    for field in ('run', 'build'):
        value = event[field]
        if type(value) is not str or not re.fullmatch(r'[0-9a-fA-F]{32}', value) or not int(value, 16):
            raise ValueError('invalid identifier')
    if (type(event['kind']) is not str or type(event['reason']) is not str
            or event['reason'] not in REASONS.get(event['kind'], ())):
        raise ValueError('unrecognized event')
    if any(type(event[k]) is not int or not 0 <= event[k] <= 2**31-1 for k in METRICS - {'thermal'}):
        raise ValueError('invalid count')
    if (type(event['thermal']) is not int or not -1 <= event['thermal'] <= 6
            or event['round'] < 1 or event['elapsedMs'] > 60000 or event['p95Ms'] > 500
            or event['hits'] > event['attempts'] or event['attempts'] > 150):
        raise ValueError('invalid metric')
    return event


def summarize(log):
    """Read the newest start through the last event. Never combine previous trials."""
    events, malformed = [], False
    for line in log.splitlines():
        if not line.startswith(PREFIX):
            continue
        try:
            event = event_from_json(line[len(PREFIX):])
        except (ValueError, RecursionError):
            malformed = True
            continue
        if event['kind'] == 'start':
            events, malformed = [], False
        events.append(event)

    def incomplete(issue):
        return {'trial': 'INCOMPLETE', 'issue': issue, 'gate': 'MANUAL REVIEW REQUIRED'}

    if malformed or not events or events[0]['kind'] != 'start':
        return incomplete('Missing start or invalid event. Repeat the session and collect promptly.')
    start = events[0]
    counters = ('elapsedMs', 'frames', 'hits', 'attempts')
    if start['round'] != 1 or any(start[k] for k in (*counters, 'pauses', 'p95Ms')):
        return incomplete('Unexpected start metrics.')
    rounds, interruptions = [], []
    placed = False
    previous, pauses = start, 0
    for event in events[1:]:
        if (event['run'], event['build']) != (start['run'], start['build']):
            return incomplete('Session or build changed.')
        kind = event['kind']
        if kind == 'exit':
            return incomplete('Collect on the results screen before exiting the session.')
        if event['round'] != len(rounds) + 1 or any(event[k] < previous[k] for k in counters):
            return incomplete('Missing, repeated or out-of-order event.')
        if not placed and any(event[k] != previous[k] for k in counters):
            return incomplete('Gameplay advanced without active placement.')
        if kind == 'placed' and placed:
            return incomplete('Duplicate placement without interruption.')
        previous = event
        pauses += int(kind == 'pause')
        if event['pauses'] != pauses:
            return incomplete('Missing or duplicated pause record.')
        if kind == 'pause':
            interruptions.append({k: event[k] for k in ('round', 'elapsedMs', 'reason', 'thermal')})
            placed = False
        elif kind == 'placed':
            placed = True
        elif kind == 'round':
            if not placed or event['elapsedMs'] != 60000 or min(event['hits'], event['frames'], event['p95Ms']) < 1:
                return incomplete('Each round needs placement, a hit, frame measurements and 60 active seconds.')
            rounds.append({**{k: event[k] for k in sorted(METRICS)}, 'fps': round(event['frames']/60, 2)})
            placed, previous, pauses = False, start, 0
    if len(rounds) != 3 or events[-1]['kind'] != 'round':
        return incomplete('Collect on the third consecutive results screen.')
    return {'trial': 'THREE ROUND RECORDS', 'gate': 'MANUAL REVIEW REQUIRED',
            'run': start['run'], 'build': start['build'], 'rounds': rounds,
            'interruptions': interruptions}


class Device:
    def __init__(self, serial=None):
        adb = shutil.which('adb')
        if not adb:
            raise RuntimeError('ADB missing. Add Android SDK platform-tools to PATH.')
        self.command = [adb] + (['-s', serial] if serial else [])

    def call(self, *args):
        try:
            result = subprocess.run(self.command + list(args), capture_output=True, text=True,
                                    encoding='utf-8', errors='replace', check=True,
                                    timeout=180 if args[0] == 'install' else 30)
        except (subprocess.CalledProcessError, subprocess.TimeoutExpired) as exc:
            # ADB diagnostic text may contain local paths or serial numbers.
            raise RuntimeError(f'ADB {args[0]} failed. Check device selection, authorization and app state.') from exc
        return result.stdout.strip()

    def inspect(self):
        if self.call('get-state') != 'device':
            raise RuntimeError('Connect one authorized Android phone or select it with --serial.')
        def prop(key):
            return self.call('shell', 'getprop', 'ro.' + key)
        if prop('kernel.qemu') == '1' or prop('boot.qemu') == '1':
            raise RuntimeError('Emulated device. G1 requires a physical handset.')
        sdk = prop('build.version.sdk')
        if not sdk.isdigit() or int(sdk) < 26 or 'arm64-v8a' not in prop('product.cpu.abilist').split(','):
            raise RuntimeError('This build requires Android API 26+ and ARM64.')
        service = self.call('shell', 'dumpsys', 'package', 'com.google.ar.core')
        version = re.search(r'^\s*versionName=([\w.+-]+)', service, re.M)
        if not version:
            raise RuntimeError('Google Play Services for AR was not found. Verify the model and service installation.')
        return {'manufacturer': prop('product.manufacturer'), 'model': prop('product.model'),
                'android': prop('build.version.release'), 'sdk': int(sdk), 'arService': version[1]}

    def collect(self):
        pid = self.call('shell', 'pidof', '-s', PACKAGE)
        if not re.fullmatch(r'[1-9][0-9]*', pid):
            raise RuntimeError('Keep the game open on the third results screen.')
        return summarize(self.call('logcat', '-d', '-v', 'raw', '--pid=' + pid, '-s', 'Unity:I'))


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--serial', help='ADB device selection when several phones are connected')
    parser.add_argument('--install', type=Path, metavar='APK', help='Install or update this test APK, keeping data')
    parser.add_argument('--launch', action='store_true', help='Open Pulse Arena')
    parser.add_argument('--collect', action='store_true', help='Collect on third results screen')
    parser.add_argument('--output', type=Path, help='Create a new JSON report, without overwriting evidence')
    args = parser.parse_args(argv)
    if args.collect and (args.install or args.launch):
        parser.error('Collect separately after playing.')
    if args.install and (not args.install.is_file() or args.install.suffix.lower() != '.apk'):
        parser.error('Provide a local .apk built from this project.')
    if args.output and (args.output.suffix.lower() != '.json' or args.output.exists()):
        parser.error('Use a new .json file for this run.')
    try:
        device = Device(args.serial)
        report = {'utc': datetime.now(timezone.utc).isoformat(), 'device': device.inspect(),
                  'gate': 'MANUAL REVIEW REQUIRED'}
        if args.install:
            result = device.call('install', '-r', str(args.install.resolve()))
            if 'Success' not in result.splitlines():
                raise RuntimeError('APK installation did not report success.')
            report['installed'] = True
        if args.launch:
            result = device.call('shell', 'am', 'start', '-W', '-a', 'android.intent.action.MAIN',
                                 '-c', 'android.intent.category.LAUNCHER', '-p', PACKAGE)
            if not re.search(r'^Status:\s*ok\s*$', result, re.M):
                raise RuntimeError('Launch did not report success. Check the app installation.')
            report['launched'] = True
        if args.collect:
            report.update(device.collect())
        data = json.dumps(report, indent=2)
        if args.output:
            args.output.parent.mkdir(parents=True, exist_ok=True)
            with args.output.open('x', encoding='utf-8') as out:
                out.write(data + '\n')
        print(data)
        return 1 if report.get('trial') == 'INCOMPLETE' else 0
    except (RuntimeError, OSError) as exc:
        print(f'G1 blocked. {exc}', file=sys.stderr)
        return 2


if __name__ == '__main__':
    raise SystemExit(main())
