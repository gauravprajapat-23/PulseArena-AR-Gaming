"""Inspect one PulseProfile run in a raw text log. Never infer device approval."""
import argparse
import json
import re
from pathlib import Path

PREFIX = "PulseProfile "
MODES = ("Target Lab", "Sprint", "Duel", "Circuit", "Reactor")
NUMBERS = {"scenario", "players", "minute", "frames", "elapsedMs", "frameP95Ms",
           "responses", "responseP95Ms", "lost", "breaks", "peakThermal", "pssKb",
           "batteryRaw", "outstanding"}
NO_TEMPERATURE = -(2**31)


def unique(pairs):
    if len(dict(pairs)) != len(pairs):
        raise ValueError("duplicate field")
    return dict(pairs)


def validate(row):
    if type(row) is not dict or set(row) != NUMBERS | {"run", "build"}:
        raise ValueError("unknown profile layout")
    for field in ("run", "build"):
        value = row[field]
        if type(value) is not str or not re.fullmatch("[a-fA-F0-9]{32}", value) or not int(value, 16):
            raise ValueError("invalid run or build")
    if any(type(row[k]) is not int or not -(2**31) <= row[k] < 2**31 for k in NUMBERS):
        raise ValueError("invalid integer")
    mode, seats = row["scenario"], row["players"]
    if not (0 <= mode < len(MODES) and (seats == 1 if mode == 0 else 2 <= seats <= 4)):
        raise ValueError("invalid scenario")
    if mode == 2 and seats != 2:
        raise ValueError("Duel requires two seats")
    if not (1 <= row["minute"] <= 15 and row["frames"] > 0 and row["elapsedMs"] >= 60000
            and 0 <= row["frameP95Ms"] <= 2001 and -1 <= row["peakThermal"] <= 6
            and row["pssKb"] >= -1 and row["outstanding"] in (0, 1)
            and min(row["responses"], row["lost"], row["breaks"]) >= 0):
        raise ValueError("invalid measurement")
    latency = row["responseP95Ms"]
    if not (0 <= latency <= 2001 if row["responses"] else latency == -1):
        raise ValueError("invalid latency")


def summarize(lines, minutes=10):
    rows = []
    for line in lines:
        if not line.startswith(PREFIX):
            continue
        row = json.loads(line[len(PREFIX):], object_pairs_hook=unique)
        validate(row)
        if row["minute"] != len(rows) + 1:
            raise ValueError("missing or out-of-order minute")
        if rows:
            if any(row[k] != rows[0][k] for k in ("run", "build", "scenario", "players")):
                raise ValueError("mixed runs or configurations")
            if any(row[k] < rows[-1][k] for k in ("responses", "lost")):
                raise ValueError("cumulative counters decreased")
        rows.append(row)
    if minutes not in (10, 15) or len(rows) < minutes:
        raise ValueError("insufficient profile duration")

    end = rows[-1]
    threshold = 100 if end["scenario"] == 0 else 200
    issues = []
    for row in rows:
        row["fps"] = round(1000 * row["frames"] / row["elapsedMs"], 3)
        if 1000 * row["frames"] < 30 * row["elapsedMs"]:
            issues.append(f"Minute {row['minute']} below 30 FPS")
        if row["peakThermal"] >= 3:
            issues.append(f"Minute {row['minute']} severe or higher thermal status")
    if any(r["pssKb"] <= 0 or r["batteryRaw"] == NO_TEMPERATURE or r["peakThermal"] < 0 for r in rows):
        issues.append("Missing memory, temperature or thermal data")
    if end["responses"] < 100:
        issues.append("Fewer than 100 measured responses")
    if end["responseP95Ms"] >= threshold:
        issues.append(f"Response p95 at or above {threshold} ms")
    if end["lost"] or end["outstanding"]:
        issues.append("Unmatched or outstanding inputs need review")
    return {"gate": "MANUAL REVIEW REQUIRED", "mode": MODES[end["scenario"]],
            "issues": issues, "minutes": rows}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("log", type=Path)
    parser.add_argument("--minutes", type=int, choices=(10, 15), default=10)
    args = parser.parse_args()
    try:
        with args.log.open(encoding="utf-8-sig") as data:
            result = summarize(data, args.minutes)
    except (OSError, ValueError, RecursionError):
        parser.error("Incomplete or invalid profile. Supply one raw, uninterrupted sequence of minute records.")
    print(json.dumps(result, indent=2))
    return int(bool(result["issues"]))


if __name__ == "__main__":
    raise SystemExit(main())
