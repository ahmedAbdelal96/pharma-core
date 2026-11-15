#!/usr/bin/env python3
"""Focused read-only audit for the PharmaCore frontend.

Usage:
  python audit_frontend.py <repo-root> [--strict] [--json]

This complements, but does not replace, npm typecheck/lint/tests/build and the
PowerShell architecture checks.
"""
from __future__ import annotations

import json
import os
import re
import sys
from pathlib import Path

IGNORE_DIRS = {"node_modules", ".git", "dist", "build", "coverage", ".cache"}
CODE_EXT = {".ts", ".tsx", ".js", ".jsx"}
TEST_RE = re.compile(r"(\.test\.|\.spec\.|\.stories\.|__tests__|/e2e/|/tests?/|\.d\.ts$)")


RULES = [
    ("dangerous-html", "error", re.compile(r"dangerouslySetInnerHTML"), "Avoid raw HTML injection."),
    ("browser-dialog", "warn", re.compile(r"(?<![\w.])(?:window\.)?(?:alert|confirm|prompt)\("), "Use the shared shadcn dialog/alert pattern."),
    ("token-in-storage", "error", re.compile(r"""localStorage\.(?:set|get)Item\(\s*['"][^'"]*(?:token|jwt|auth|password|secret)"""), "Do not store authentication secrets in localStorage."),
    ("console-debug", "warn", re.compile(r"console\.(?:log|debug)\("), "Remove debug output or use the approved application logging path."),
    ("ts-any", "warn", re.compile(r":\s*any\b|\bas any\b|<any>"), "Prefer strict types or unknown with narrowing."),
    ("float-money", "warn", re.compile(r"parseFloat\([^)]*(?:amount|price|total|cost|balance|rate)|\.toFixed\("), "Do not perform authoritative money calculations with JavaScript floating point."),
    ("physical-direction", "warn", re.compile(r"(?<![\w-])(?:m|p)[lr]-|(?:left|right)-|text-(?:left|right)\b|border-(?:l|r)(?:-|\b)"), "Review physical direction classes for RTL/mixed-direction correctness."),
    ("raw-table-element", "warn", re.compile(r"<table(?:\s|>)"), "Avoid raw <table> elements; use <DataTable> or shared <Table> from @/common/components."),
    ("artificial-pharma-copy", "warn", re.compile(r"وشيك الانتهاء|مكتب الصرف|نقطة الشراء|شكل الجرعة|نموذج العبوة|إيصال سلع|التماس شراء|إدخال اليومية|نشر المعاملة|المخزون الميت|نقص السلع|عجز المخزون|قيد يومية|سند قبض|سند صرف|وحدة التدبير"), "Use authentic, natural pharmacy terminology from references/arabic-rtl-pharma.md instead of literal or ERP translations."),
]


def source_files(frontend: Path):
    for root, dirs, files in os.walk(frontend):
        dirs[:] = [d for d in dirs if d not in IGNORE_DIRS]
        for name in files:
            path = Path(root) / name
            if path.suffix in CODE_EXT:
                yield path


def findings_for_file(path: Path) -> list[dict]:
    findings = []
    text = path.read_text(encoding="utf-8", errors="replace")
    lines = text.splitlines()
    is_test = bool(TEST_RE.search(path.as_posix()))
    for number, line in enumerate(lines, 1):
        previous = lines[number - 2] if number > 1 else ""
        for rule_id, severity, pattern, message in RULES:
            if is_test and severity != "error":
                continue
            if rule_id == "raw-table-element" and "common/components/ui/table.tsx" in path.as_posix():
                continue
            if f"audit-ignore: {rule_id}" in line or f"audit-ignore: {rule_id}" in previous:
                continue
            if pattern.search(line):
                findings.append({"file": path.as_posix(), "line": number, "rule": rule_id, "severity": severity, "message": message, "snippet": line.strip()[:160]})
    return findings


def repository_findings(root: Path) -> list[dict]:
    frontend = root / "frontend" / "src"
    findings = []
    old_ui = frontend / "components" / "ui"
    common_ui = frontend / "common" / "components" / "ui"
    if any(old_ui.rglob("*")) if old_ui.exists() else False:
        findings.append({"file": old_ui.as_posix(), "line": 1, "rule": "shared-ui-location", "severity": "error", "message": "Shared UI belongs under frontend/src/common/components/ui.", "snippet": ""})
    if not common_ui.exists():
        findings.append({"file": common_ui.as_posix(), "line": 1, "rule": "shared-ui-missing", "severity": "error", "message": "The approved shared UI directory is missing.", "snippet": ""})

    for path in source_files(frontend):
        rel = path.relative_to(frontend).as_posix()
        match = re.match(r"modules/([^/]+)/", rel)
        if not match:
            continue
        source_module = match.group(1)
        text = path.read_text(encoding="utf-8", errors="replace")
        for import_match in re.finditer(r"""(?:from\s+|import\s+(?:\(\s*)?)['"]([^'"]+)['"]""", text):
            specifier = import_match.group(1)
            alias = re.match(r"@/modules/([^/]+)/(components|hooks|services|types|pages)(?:/|$)", specifier)
            if alias and alias.group(1) != source_module:
                findings.append({"file": path.as_posix(), "line": text.count("\n", 0, import_match.start()) + 1, "rule": "cross-module-private-import", "severity": "error", "message": f"Module {source_module} imports private files from module {alias.group(1)}.", "snippet": specifier})
    return findings


def main() -> int:
    args = sys.argv[1:]
    flags = {arg for arg in args if arg.startswith("--")}
    positional = [arg for arg in args if not arg.startswith("--")]
    root = Path(positional[0] if positional else ".").resolve()
    frontend = root / "frontend" / "src"
    if not frontend.exists():
        print(f"Directory {frontend} not found.", file=sys.stderr)
        return 2

    findings = []
    for path in source_files(frontend):
        findings.extend(findings_for_file(path))
    findings.extend(repository_findings(root))
    errors = [item for item in findings if item["severity"] == "error"]
    warnings = [item for item in findings if item["severity"] == "warn"]

    if "--json" in flags:
        print(json.dumps({"errors": len(errors), "warnings": len(warnings), "findings": findings}, ensure_ascii=False, indent=2))
    else:
        print(f"PharmaCore frontend audit: {len(errors)} error(s), {len(warnings)} warning(s)")
        for item in findings:
            print(f"[{item['severity'].upper()}] {item['file']}:{item['line']} {item['rule']}: {item['message']}")
            if item["snippet"]:
                print(f"  > {item['snippet']}")

    return 1 if errors or ("--strict" in flags and warnings) else 0


if __name__ == "__main__":
    raise SystemExit(main())
