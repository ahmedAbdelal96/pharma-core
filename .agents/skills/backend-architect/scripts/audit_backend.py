#!/usr/bin/env python3
"""Focused read-only audit for the PharmaCore ASP.NET Core backend.

Usage:
  python audit_backend.py <repo-root> [--changed] [--strict] [--json]

The audit is intentionally conservative. It reports likely violations of the
approved single-project architecture; it is not a substitute for tests.
"""
from __future__ import annotations

import json
import re
import subprocess
import sys
from pathlib import Path

SOURCE_EXT = {".cs"}
IGNORE_DIRS = {"bin", "obj", ".git", "node_modules"}
PRIVATE_FOLDERS = "(?:Controllers|Repositories|Services)"
SECRET_RE = re.compile(r'(?i)(?:password|secret|apikey|connectionstring)\s*[:=]\s*["\'][^"\']{8,}["\']')
FINDING = dict


def source_files(root: Path):
    for path in root.rglob("*.cs"):
        if path.is_file() and not any(part in IGNORE_DIRS for part in path.parts):
            yield path


def add(findings, root, path, rule, severity, message, line=1):
    findings.append(
        {
            "file": str(path.relative_to(root)).replace("\\", "/"),
            "line": line,
            "rule": rule,
            "severity": severity,
            "message": message,
        }
    )


def line_number(text: str, offset: int) -> int:
    return text.count("\n", 0, offset) + 1


def changed_files(root: Path) -> list[Path] | None:
    try:
        tracked = subprocess.run(
            ["git", "-C", str(root), "diff", "--name-only", "HEAD"],
            capture_output=True,
            text=True,
            timeout=20,
            check=True,
        ).stdout.splitlines()
        untracked = subprocess.run(
            ["git", "-C", str(root), "ls-files", "--others", "--exclude-standard"],
            capture_output=True,
            text=True,
            timeout=20,
            check=True,
        ).stdout.splitlines()
        return [root / name for name in sorted(set(tracked + untracked)) if (root / name).exists()]
    except (OSError, subprocess.SubprocessError):
        return None


def audit(root: Path, targets: list[Path]) -> list[FINDING]:
    api_root = root / "backend" / "src" / "PharmaCore.Api"
    findings: list[FINDING] = []
    files = [path for target in targets for path in (source_files(root) if target == root else ([target] if target.is_file() else target.rglob("*.cs")))]
    seen = set()
    for path in files:
        if path in seen or not path.exists() or path.suffix not in SOURCE_EXT or any(part in IGNORE_DIRS for part in path.parts):
            continue
        seen.add(path)
        text = path.read_text(encoding="utf-8", errors="ignore")
        rel = path.relative_to(root).as_posix()
        if "/src/PharmaCore.Api/" not in f"/{rel}":
            continue

        if re.search(r"AllowAnyOrigin\s*\(", text):
            add(findings, root, path, "wildcard-cors", "error", "CORS must use an explicit configured origin.")
        if re.search(r"\bDateTime\.Now\b", text):
            add(findings, root, path, "local-time", "warn", "Use UTC or an explicit date-only policy.")
        if re.search(r"\bUseInMemoryDatabase\b|SCAFFOLD:IN_MEMORY", text):
            add(findings, root, path, "fake-database", "error", "Production or integration code must not use EF Core InMemory.")
        if SECRET_RE.search(text) and "appsettings.Development.json" not in rel:
            add(findings, root, path, "hardcoded-secret", "error", "Secret-looking values must come from environment or secret management.")

        if "/Controllers/" in f"/{rel}" and re.search(r"\b(?:DbContext|NpgsqlConnection|SqlConnection|EntityFrameworkCore)\b", text):
            add(findings, root, path, "controller-data-access", "error", "Controllers must call module services, not data access.")
        if "Common/" in rel and re.search(r"PharmaCore\.Api\.Modules\.", text):
            add(findings, root, path, "common-module-dependency", "error", "Common must not depend on a business module.")
        if "/Modules/" in f"/{rel}":
            match = re.search(r"/Modules/([^/]+)/", f"/{rel}")
            source_module = match.group(1) if match else None
            for private in re.finditer(r"PharmaCore\.Api\.Modules\.([A-Za-z0-9_]+)\." + PRIVATE_FOLDERS, text):
                if source_module and private.group(1) != source_module:
                    add(findings, root, path, "private-module-dependency", "error", f"Module {source_module} imports private code from module {private.group(1)}.", line_number(text, private.start()))
        if path.name.endswith("Controller.cs") and "/Modules/" not in f"/{rel}":
            add(findings, root, path, "controller-location", "error", "Controllers belong inside their owning module.")
    return findings


def main() -> int:
    args = sys.argv[1:]
    flags = {arg for arg in args if arg.startswith("--")}
    positional = [arg for arg in args if not arg.startswith("--")]
    root = Path(positional[0] if positional else ".").resolve()
    if not root.exists():
        print(f"Path not found: {root}", file=sys.stderr)
        return 2

    if "--changed" in flags:
        targets = changed_files(root)
        if targets is None:
            print("git unavailable; use a full scan explicitly", file=sys.stderr)
            return 2
        targets = [path for path in targets if path.suffix in SOURCE_EXT]
    else:
        targets = [root]

    findings = audit(root, targets)
    errors = [item for item in findings if item["severity"] == "error"]
    warnings = [item for item in findings if item["severity"] == "warn"]

    if "--json" in flags:
        print(json.dumps({"errors": len(errors), "warnings": len(warnings), "findings": findings}, ensure_ascii=False, indent=2))
    else:
        for item in findings:
            print(f"[{item['severity'].upper()}] {item['file']}:{item['line']} {item['rule']}: {item['message']}")
        print(f"Audited {len(targets)} target(s): {len(errors)} error(s), {len(warnings)} warning(s).")

    return 1 if errors or ("--strict" in flags and warnings) else 0


if __name__ == "__main__":
    raise SystemExit(main())

