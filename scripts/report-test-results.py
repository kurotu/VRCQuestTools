#!/usr/bin/env python3
"""Report the failed tests and the skipped tests (grouped by reason) of NUnit result files.

Writes Markdown to $GITHUB_STEP_SUMMARY (when set), an error annotation for each failed test and
one notice annotation for the skipped tests, so that a CI run can be read without downloading its
logs. game-ci does not create a check run with the test details when a test fails.

Usage: report-skipped-tests.py <result.xml>...
"""

import os
import sys
import xml.etree.ElementTree as ET
from collections import OrderedDict

MAX_NAMES = 5
MAX_FAILURE_ANNOTATIONS = 9
MAX_MESSAGE_LENGTH = 2000


def escape(text):
    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def collect(paths):
    groups = OrderedDict()
    failures = []
    for path in paths:
        for case in ET.parse(path).iter("test-case"):
            name = case.get("fullname") or case.get("name")
            if case.get("result") == "Failed":
                message = (case.findtext("failure/message") or "").strip()
                stack = (case.findtext("failure/stack-trace") or "").strip()
                failures.append((name, message, stack))
                continue
            if case.get("result") != "Skipped":
                continue
            message = case.findtext("reason/message") or case.get("label") or "(no reason)"
            reason = message.strip().splitlines()[0] if message.strip() else "(no reason)"
            groups.setdefault(reason, []).append(name)
    return groups, failures


def main(paths):
    groups, failures = collect(paths)
    total = sum(len(names) for names in groups.values())
    ordered = sorted(groups.items(), key=lambda item: -len(item[1]))

    lines = [f"### Failed tests: {len(failures)}", ""]
    for name, message, stack in failures:
        lines += [f"<details><summary><code>{name}</code></summary>", "", "```", message, stack, "```", "</details>", ""]
    lines += [f"### Skipped tests: {total}", "", "| Count | Reason | Tests |", "| ---: | --- | --- |"]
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

    if not os.environ.get("GITHUB_ACTIONS"):
        return
    # GitHub keeps only 10 error annotations of a step, so the rest are summarized in the last one.
    for name, message, stack in failures[:MAX_FAILURE_ANNOTATIONS]:
        text = f"{message}\n{stack}"[:MAX_MESSAGE_LENGTH]
        print(f"::error title=Failed: {escape(name.replace(',', ';').replace('::', '.'))}::{escape(text)}")
    rest = failures[MAX_FAILURE_ANNOTATIONS:]
    if rest:
        print(f"::error title=Failed: {len(rest)} more::{escape(chr(10).join(name for name, _, _ in rest))}")
    if total > 0:
        body = "\n".join(f"{len(names)}: {reason} ({', '.join(names[:MAX_NAMES])})" for reason, names in ordered)
        print(f"::notice title=Skipped tests ({total})::{escape(body)}")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    main(sys.argv[1:])
