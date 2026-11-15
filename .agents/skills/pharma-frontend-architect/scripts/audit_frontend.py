#!/usr/bin/env python3
"""Mechanical audit for PharmaCore frontend: catches common architectural, safety, and RTL violations.

Usage:
  python audit_frontend.py <repo-root> [--changed] [--strict] [--json] [paths...]
"""
from __future__ import annotations

import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

IGNORE_DIRS = {"node_modules", ".git", "dist", "build", "coverage", ".cache"}
CODE_EXT = {".ts", ".tsx", ".js", ".jsx"}
JSX_EXT = {".tsx", ".jsx"}
TEST_RE = re.compile(r"(\.test\.|\.spec\.|\.stories\.|__tests__|/e2e/|/tests?/|\.d\.ts$)")

ARABIC = r"\u0600-\u06FF"


@dataclass
class Rule:
    id: str
    severity: str  # error | warn
    pattern: re.Pattern
    message: str
    exts: set
    skip_path: re.Pattern | None = None


def R(id_, sev, pat, msg, exts=CODE_EXT, skip=None, flags=0):
    return Rule(id_, sev, re.compile(pat, flags), msg, exts, skip)


RULES = [
    R("physical-direction", "warn",
      r"(?<![\w-])(?<!rtl:)(?<!ltr:)-?(?:(?:m|p)[lr]-(?:\d|\[|px|auto)|(?:left|right)-(?:\d|\[|px|full|auto|1/2)|text-(?:left|right)\b|rounded-(?:l|r|tl|tr|bl|br)(?:-|\b)|border-(?:l|r)(?:-|\b)|float-(?:left|right)\b)",
      "Physical direction class: use logical ones (ms-/me-/ps-/pe-/start-/end-/text-start/rounded-s/border-s) so RTL works natively.", JSX_EXT),
    R("inline-style-direction", "warn",
      r"style=\{\{[^}]*(marginLeft|marginRight|paddingLeft|paddingRight|\bleft\s*:|\bright\s*:|textAlign\s*:\s*['\"](?:left|right))",
      "Inline style with physical direction: use logical CSS properties (marginInlineStart, insetInlineEnd, textAlign:'start').", JSX_EXT),
    R("float-money", "warn",
      r"\.toFixed\(|parseFloat\([^)]*(?:amount|price|total|cost|balance|rate)",
      "Floating-point money calculation: use backend-calculated amounts or decimal-safe formatting.", CODE_EXT),
    R("raw-enum-render", "warn",
      r">\s*\{\s*[\w.?]+\.(?:status|type|state|kind|stage)\s*\}\s*<",
      "Raw enum code rendered directly: map enum codes to localized Arabic labels and badges.", JSX_EXT),
    R("dangerous-html", "error",
      r"dangerouslySetInnerHTML",
      "dangerouslySetInnerHTML: avoid raw HTML injection.", JSX_EXT),
    R("window-dialog", "warn",
      r"(?<![\w.])(?:window\.)?(?:alert|confirm|prompt)\(",
      "Browser alert/confirm: use dialogs or alert components from shadcn/ui.", CODE_EXT),
    R("token-in-storage", "error",
      r"""localStorage\.(?:set|get)Item\(\s*['"][^'"]*(?:token|jwt|auth|password|secret)""",
      "Auth secret in localStorage: follow the project's token and cookie authentication strategy.", CODE_EXT),
    R("console-debug", "warn",
      r"console\.(?:log|debug)\(",
      "Leftover console output.", CODE_EXT),
    R("ts-any", "warn",
      r":\s*any\b|\bas any\b|<any>",
      "`any` type: use strict TypeScript types or `unknown` with narrowing.", {".ts", ".tsx"}),
    R("cross-module-private-import", "error",
      r"""from\s+['"][.]{1,2}/modules/(?!platform/index)[\w-]+/(?:components|hooks|services|types)/""",
      "Illegal deep cross-module import: import only from module root/index.ts or shared common.", CODE_EXT),
]


def audit_file(path: Path, lines: list[str]) -> list[dict]:
    findings = []
    ext = path.suffix
    path_str = path.as_posix()
    is_test = bool(TEST_RE.search(path_str))

    for line_no, line in enumerate(lines, 1):
        prev_line = lines[line_no - 2] if line_no > 1 else ""
        for rule in RULES:
            if ext not in rule.exts:
                continue
            if is_test and rule.severity != "error":
                continue
            if rule.skip_path and rule.skip_path.search(path_str):
                continue
            if f"audit-ignore: {rule.id}" in line or f"audit-ignore: {rule.id}" in prev_line:
                continue

            if rule.pattern.search(line):
                findings.append({
                    "file": path_str,
                    "line": line_no,
                    "rule": rule.id,
                    "severity": rule.severity,
                    "message": rule.message,
                    "snippet": line.strip()[:140]
                })
    return findings


def main():
    repo_root = Path(sys.argv[1] if len(sys.argv) > 1 else ".").resolve()
    frontend_dir = repo_root / "frontend" / "src"

    if not frontend_dir.exists():
        print(f"Directory {frontend_dir} not found.")
        sys.exit(1)

    all_findings = []
    for root, dirs, files in os.walk(frontend_dir):
        dirs[:] = [d for d in dirs if d not in IGNORE_DIRS]
        for f in files:
            p = Path(root) / f
            if p.suffix in CODE_EXT:
                try:
                    with open(p, "r", encoding="utf-8", errors="replace") as fh:
                        lines = fh.readlines()
                    all_findings.extend(audit_file(p, lines))
                except Exception as e:
                    print(f"Error reading {p}: {e}", file=sys.stderr)

    errors = [f for f in all_findings if f["severity"] == "error"]
    warnings = [f for f in all_findings if f["severity"] == "warn"]

    print(f"PharmaCore Frontend Audit Summary:")
    print(f"Errors: {len(errors)} | Warnings: {len(warnings)}")
    for f in all_findings:
        print(f"[{f['severity'].upper()}] {f['file']}:{f['line']} ({f['rule']}): {f['message']}")
        print(f"   > {f['snippet']}")

    if errors:
        sys.exit(1)
    sys.exit(0)


if __name__ == "__main__":
    main()
