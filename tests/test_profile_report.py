"""Synthetic records only. These tests do not inspect a phone."""
import json
import unittest

from tools.profile_report import PREFIX, NO_TEMPERATURE, summarize


class ProfileReportTest(unittest.TestCase):
    def rows(self, **options):
        return [dict(dict(run="a" * 32, build="b" * 32, scenario=0, players=1,
                          minute=i, frames=1800, elapsedMs=60000, frameP95Ms=34,
                          responses=i * 10, responseP95Ms=99, lost=0, breaks=1,
                          peakThermal=1, pssKb=123456, batteryRaw=350, outstanding=0), **options)
                for i in range(1, 16)]

    @staticmethod
    def lines(rows):
        return [PREFIX + json.dumps(r) for r in rows]

    def test_one_run_never_approves_or_includes_incidental_logs(self):
        report = summarize(["unrelated private text"] + self.lines(self.rows()), 15)
        self.assertEqual(report["gate"], "MANUAL REVIEW REQUIRED")
        self.assertNotIn("unrelated", str(report))
        self.assertEqual(report["minutes"][-1]["fps"], 30)
        self.assertEqual(report["issues"], [])

    def test_short_or_reordered_runs_are_incomplete(self):
        rows = self.lines(self.rows())
        for data in ([], rows[1:], rows[:9], rows + rows, rows[::-1], rows + [PREFIX + "{"]):
            with self.assertRaises(ValueError):
                summarize(data)
        with self.assertRaises(ValueError):
            summarize(rows[:14], 15)

    def test_unknown_fields_and_mixed_runs_fail_closed(self):
        for change in (dict(alias="guest"), dict(players=2), dict(scenario=2, players=3),
                       dict(scenario=3, players=3), dict(build="c"*32), dict(run="c"*32),
                       dict(responses=5), dict(frames=True), dict(frameP95Ms=2002)):
            rows = self.rows()
            rows[-1].update(change)
            with self.subTest(change=change), self.assertRaises(ValueError):
                summarize(self.lines(rows))
        data = self.lines(self.rows())
        data[-1] = data[-1].replace("{", '{"frames":1800,', 1)
        with self.assertRaises(ValueError):
            summarize(data)

    def test_latency_is_strict_and_scenario_specific(self):
        for mode, players, threshold in ((0, 1, 100), (3, 3, 200)):
            for ms in (threshold-1, threshold, threshold+20):
                rows = self.rows(scenario=mode, players=players, responseP95Ms=ms)
                report = summarize(self.lines(rows))
                self.assertEqual(bool(report["issues"]), ms >= threshold)

    def test_under_sampling_and_unavailable_metrics_are_visible(self):
        rows = self.rows(responses=99, outstanding=1)
        rows[2].update(elapsedMs=60001, peakThermal=3)
        rows[3].update(batteryRaw=NO_TEMPERATURE, pssKb=-1, peakThermal=-1)
        issues = summarize(self.lines(rows))["issues"]
        self.assertEqual(len(issues), 5)
        self.assertIn("Minute 3 below 30 FPS", issues)
        self.assertIn("Minute 3 severe or higher thermal status", issues)
