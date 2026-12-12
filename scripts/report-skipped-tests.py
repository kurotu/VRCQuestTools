#!/usr/bin/env python3
"""Group the skipped tests of NUnit result files by reason.

Writes a Markdown table to $GITHUB_STEP_SUMMARY (when set) and one notice annotation, so that
the skip reasons of a CI run can be read without downloading its logs.

Usage: report-skipped-tests.py <result.xml>...
"""

import os
import sys
import xml.etree.ElementTree as ET
from collections import OrderedDict

MAX_NAMES = 5


def collect(paths):
    groups = OrderedDict()
    for path in paths:
        for case in ET.parse(path).iter("test-case"):
            if case.get("result") != "Skipped":
                continue
            message = case.findtext("reason/message") or case.get("label") or "(no reason)"
            reason = message.strip().splitlines()[0] if message.strip() else "(no reason)"
            groups.setdefault(reason, []).append(case.get("fullname") or case.get("name"))
    return groups


def main(paths):
    groups = collect(paths)
    total = sum(len(names) for names in groups.values())
    ordered = sorted(groups.items(), key=lambda item: -len(item[1]))

    lines = [f"### Skipped tests: {total}", "", "| Count | Reason | Tests |", "| ---: | --- | --- |"]
    for reason, names in ordered:
        shown = ", ".join(f"`{n}`" for n in names[:MAX_NAMES])
        if len(names) > MAX_NAMES:
            shown += f", ... ({len(names) - MAX_NAMES} more)"
        lines.append(f"| {len(names)} | {reason.replace('|', '/')} | {shown} |")
    summary = "\n".join(lines)
    print(summary)

    summary_path = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary_path:
        with open(summary_path, "a", encoding="utf-8") as f:
            f.write(summary + "\n")

    if os.environ.get("GITHUB_ACTIONS") and total > 0:
        body = "\n".join(f"{len(names)}: {reason} ({', '.join(names[:MAX_NAMES])})" for reason, names in ordered)
        body = body.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
        print(f"::notice title=Skipped tests ({total})::{body}")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    main(sys.argv[1:])
