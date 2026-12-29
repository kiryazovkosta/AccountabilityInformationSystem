"""Merges Cobertura reports and prints a Markdown coverage table for the job summary (AIS-055).

Usage: coverage_summary.py "<title>" <report.xml> [<report.xml> ...]

A line counts as covered when any report covers it, so the unit and integration test runs add up.
Migrations and generated code are left out.
"""

import re
import sys
import xml.etree.ElementTree as ET
from collections import defaultdict

SKIPPED = re.compile(r"(^|/)(Migrations|obj)/|\.g\.cs$|\.Designer\.cs$|<")
LOWEST = 15


def read(paths):
    """file -> {line number: covered?}"""
    files = defaultdict(dict)
    for path in paths:
        root = ET.parse(path).getroot()
        source = (root.findtext("sources/source") or "").rstrip("/")
        for cls in root.iter("class"):
            name = cls.get("filename", "").replace("\\", "/")
            if not name.startswith("/") and source:
                name = f"{source}/{name}"
            if SKIPPED.search(name):
                continue
            lines = files[name]
            for line in cls.iterfind("lines/line"):
                number = int(line.get("number"))
                lines[number] = lines.get(number, False) or int(line.get("hits", "0")) > 0
    return {name: lines for name, lines in files.items() if lines}


def percent(covered, total):
    return f"{100 * covered / total:.1f}%" if total else "-"


def shorten(names):
    """Drops the folders that all files have in common."""
    parts = [name.split("/")[:-1] for name in names]
    common = 0
    while parts and all(len(p) > common for p in parts) and len({p[common] for p in parts}) == 1:
        common += 1
    return {name: "/".join(name.split("/")[common:]) for name in names}


def summary(title, files):
    if not files:
        return f"## {title}\n\nNo coverage data was found.\n"

    names = shorten(files)
    covered = sum(sum(lines.values()) for lines in files.values())
    total = sum(len(lines) for lines in files.values())
    out = [f"## {title}", "", f"**{percent(covered, total)}** of lines covered ({covered} of {total}).", ""]

    missing = sorted(((len(l) - sum(l.values()), n) for n, l in files.items()), key=lambda x: (-x[0], x[1]))
    missing = [(count, name) for count, name in missing if count][:LOWEST]
    if missing:
        out += ["Files with the most lines not covered:", "", "| File | Not covered | Coverage |", "|---|---:|---:|"]
        for count, name in missing:
            lines = files[name]
            out.append(f"| {names[name]} | {count} | {percent(sum(lines.values()), len(lines))} |")
        out.append("")
    return "\n".join(out)


if __name__ == "__main__":
    print(summary(sys.argv[1], read(sys.argv[2:])))
