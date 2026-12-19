"""Synthetic log and fake ADB tests. Never touch a connected handset."""
import io
import json
import subprocess
import tempfile
import unittest
from contextlib import redirect_stdout, redirect_stderr
from pathlib import Path
from unittest.mock import patch

from tools.device_trial import Device, PACKAGE, PREFIX, main, summarize


def event(kind, number=1, **overrides):
    record = dict(run='a' * 32, build='b' * 32, kind=kind, round=number, frames=0, elapsedMs=0,
                  p95Ms=0, hits=0, attempts=0, pauses=0, thermal=-1, reason='none')
    if kind == 'round':
        record.update(elapsedMs=60000, frames=1800, p95Ms=35, hits=7, attempts=10, thermal=2)
    record.update(overrides)
    return PREFIX + json.dumps(record)


def session():
    return [event('start')] + [event(k, i) for i in (1, 2, 3) for k in ('placed', 'round')]


class MetricsTest(unittest.TestCase):
    def test_valid_summary_with_interruption_needs_manual_review(self):
        rows = session()
        rows[2] = event('round', pauses=1)
        rows[2:2] = [event('pause', reason='tracking', elapsedMs=2300, pauses=1),
                     event('placed', elapsedMs=2300, pauses=1)]
        report = summarize('private message\n' + '\n'.join(rows))
        self.assertEqual(report['trial'], 'THREE ROUND RECORDS')
        self.assertEqual(report['gate'], 'MANUAL REVIEW REQUIRED')
        self.assertEqual(len(report['rounds']), 3)
        self.assertEqual(report['rounds'][1]['fps'], 30.0)
        self.assertEqual(report['interruptions'][0]['reason'], 'tracking')
        self.assertNotIn('private', json.dumps(report))

    def test_gameplay_cannot_advance_while_paused_or_rewind(self):
        for pause, resume in [(dict(elapsedMs=1500), dict(elapsedMs=2000)),
                              (dict(hits=1, attempts=1), dict(hits=0, attempts=1)),
                              (dict(frames=500), dict(frames=499))]:
            rows = session()
            rows[2] = event('round', pauses=1)
            rows[2:2] = [event('pause', pauses=1, reason='manual', **pause),
                         event('placed', pauses=1, **resume)]
            self.assertEqual(summarize('\n'.join(rows))['trial'], 'INCOMPLETE')

    def test_initial_state_and_single_placement(self):
        for rows in [[event('start', attempts=1)] + session()[1:],
                     [event('start'), event('placed', elapsedMs=100)] + session()[2:],
                     session()[:2] + session()[1:]]:
            self.assertEqual(summarize('\n'.join(rows))['trial'], 'INCOMPLETE')

    def test_invalid_finish_is_rejected(self):
        for replacement in [dict(hits=0), dict(elapsedMs=59999), dict(frames=0), dict(p95Ms=0),
                            dict(hits=11), dict(thermal=7), dict(attempts=-1), dict(thermal=True),
                            dict(pauses=2), dict(p95Ms=501), dict(attempts=9999),
                            dict(hits=1.0), dict(build='c' * 32), dict(run='d' * 32), dict(build='0' * 32),
                            dict(reason='private'), dict(extra='private')]:
            with self.subTest(replacement=replacement):
                rows = session()
                rows[2] = event('round', **replacement)
                report = summarize('\n'.join(rows))
                self.assertEqual(report['trial'], 'INCOMPLETE')
                self.assertNotIn('private', json.dumps(report))

    def test_stale_duplicated_missing_or_malformed_records_dont_pass(self):
        rows = session()
        for records in [[], rows[1:], rows[:-1], rows + [event('start', run='c' * 32)],
                        rows[:1] + rows[2:], rows[:3] + rows[2:], rows[:3] + rows[5:],
                        rows[:2] + [event('pause', reason='manual')] + rows[2:],
                        rows + [PREFIX + '{'], rows + [event('exit', 3, reason='exit')],
                        rows + [PREFIX + '{"hits":7,"hits":7}']]:
            with self.subTest(count=len(records)):
                self.assertEqual(summarize('\n'.join(records))['trial'], 'INCOMPLETE')


class DeviceTest(unittest.TestCase):
    @patch('tools.device_trial.shutil.which', return_value=None)
    def test_missing_adb_blocks_preflight(self, _):
        with redirect_stderr(io.StringIO()) as output:
            self.assertEqual(main([]), 2)
        self.assertIn('ADB missing', output.getvalue())

    @patch('tools.device_trial.shutil.which', return_value='adb')
    @patch('tools.device_trial.subprocess.run')
    def test_preflight_only_and_private_collection(self, run, _):
        def respond(cmd, **kwargs):
            self.assertEqual(cmd[:3], ['adb', '-s', 'PRIVATE-SERIAL'])
            reply = {
                'get-state': 'device',
                'shell getprop ro.kernel.qemu': '',
                'shell getprop ro.boot.qemu': '',
                'shell getprop ro.build.version.sdk': '34',
                'shell getprop ro.product.cpu.abilist': 'arm64-v8a,armeabi-v7a',
                'shell dumpsys package com.google.ar.core': '  versionName=1.42\nprivate data',
                'shell getprop ro.product.manufacturer': 'Google',
                'shell getprop ro.product.model': 'Pixel 8 Pro',
                'shell getprop ro.build.version.release': '14',
                'shell pidof -s ' + PACKAGE: '1234',
                'logcat -d -v raw --pid=1234 -s Unity:I': 'private data\n' + '\n'.join(session())
            }[' '.join(cmd[3:])]
            return subprocess.CompletedProcess(cmd, 0, stdout=reply)
        run.side_effect = respond
        with tempfile.TemporaryDirectory() as directory, redirect_stdout(io.StringIO()) as output:
            path = Path(directory) / 'evidence' / 'trial.json'
            args = ['--serial', 'PRIVATE-SERIAL']
            self.assertEqual(main(args), 0)
            self.assertFalse(any('logcat' in call.args[0] for call in run.call_args_list))
            args += ['--collect', '--output', str(path)]
            self.assertEqual(main(args), 0)
            content = path.read_text()
            self.assertNotIn('private', (content + output.getvalue()).lower())
            self.assertEqual(json.loads(content)['device']['arService'], '1.42')
            with self.assertRaises(SystemExit), redirect_stderr(io.StringIO()):
                main(args)
            self.assertEqual(path.read_text(), content)

    @patch('tools.device_trial.shutil.which', return_value='adb')
    def test_phone_prerequisites_block_emulators_and_unsupported_environments(self, _):
        for replies in [['device', '1'], ['device', '', '', '25'], ['device', '', '', '34', 'x86_64'],
                        ['device', '', '', '34', 'arm64-v8a', 'Package not found']]:
            with patch.object(Device, 'call', side_effect=replies), self.assertRaises(RuntimeError):
                Device().inspect()

    @patch('tools.device_trial.Device')
    def test_install_and_launch_require_explicit_options(self, device):
        phone = device.return_value
        phone.inspect.return_value = {}
        with tempfile.TemporaryDirectory() as directory, redirect_stdout(io.StringIO()):
            apk = Path(directory) / 'debug.apk'
            apk.touch()
            self.assertEqual(main([]), 0)
            phone.call.assert_not_called()
            phone.call.side_effect = ['Performing Streamed Install\nSuccess', 'Status: ok']
            self.assertEqual(main(['--install', str(apk), '--launch']), 0)
            self.assertEqual(phone.call.call_args_list[0].args, ('install', '-r', str(apk.resolve())))
            self.assertEqual(phone.call.call_args_list[1].args[-1], PACKAGE)


if __name__ == '__main__':
    unittest.main()
