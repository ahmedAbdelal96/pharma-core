#!/usr/bin/env python3
"""Read-only factual scan for the existing PharmaCore ASP.NET Core backend.

Usage:
  python scan_backend.py <repo-root> [--json]

This tool never creates profiles, scaffolds files, initializes projects, or reads
secret values. It reports what the repository contains and marks missing facts.
"""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

IGNORE_DIRS = {"node_modules", ".git", "dist", "build", "bin", "obj", "coverage", ".vs", ".idea", ".agents"}
PACKAGE_RE = re.compile(r'<PackageReference\s+Include="([^"]+)"(?:\s+Version="([^"]*)")?')
FRAMEWORK_RE = re.compile(r"<TargetFramework>([^<]+)</TargetFramework>")
NAMESPACE_RE = re.compile(r"namespace\s+([^;]+);")


def files(root: Path):
    for path in root.rglob("*"):
        if path.is_file() and not any(part in IGNORE_DIRS for part in path.parts):
            yield path


def read(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8", errors="ignore")
    except OSError:
        return ""


def scan(root: Path) -> dict:
    projects = []
    packages: dict[str, str] = {}
    frameworks: set[str] = set()
    for project in sorted(root.glob("backend/src/**/*.csproj")) + sorted(root.glob("backend/tests/**/*.csproj")):
        text = read(project)
        projects.append(str(project.relative_to(root)).replace("\\", "/"))
        frameworks.update(FRAMEWORK_RE.findall(text))
        packages.update({name: version for name, version in PACKAGE_RE.findall(text)})

    api = root / "backend" / "src" / "PharmaCore.Api"
    modules_root = api / "Modules"
    modules = []
    if modules_root.exists():
        modules = sorted(p.name for p in modules_root.iterdir() if p.is_dir())

    cs_files = list(api.rglob("*.cs")) if api.exists() else []
    migrations = sorted(
        str(path.relative_to(root)).replace("\\", "/")
        for path in cs_files
        if "Migrations" in path.parts and path.name.endswith(".cs")
    )

    return {
        "root": str(root),
        "stack": "ASP.NET Core",
        "target_frameworks": sorted(frameworks) or ["UNKNOWN"],
        "projects": projects or ["UNKNOWN"],
        "packages": packages,
        "runtime_project": str((api / "PharmaCore.Api.csproj").relative_to(root)).replace("\\", "/") if (api / "PharmaCore.Api.csproj").exists() else "UNKNOWN",
        "modules": modules,
        "has_single_db_context": any(path.name == "PharmaCoreDbContext.cs" for path in cs_files),
        "migration_files": migrations,
        "common_present": (api / "Common").exists(),
        "infrastructure_database_present": (api / "Infrastructure" / "Database").exists(),
        "architecture_doc": (root / "docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md").exists(),
        "agents_doc": (root / "AGENTS.md").exists(),
        "verification_doc": (root / "docs/development/VERIFICATION.md").exists(),
        "profile": ".backend/profile.md is not used by this project",
    }


def main() -> int:
    args = sys.argv[1:]
    as_json = "--json" in args
    positional = [arg for arg in args if not arg.startswith("--")]
    root = Path(positional[0] if positional else ".").resolve()
    if not root.exists():
        print(f"Path not found: {root}", file=sys.stderr)
        return 2

    result = scan(root)
    if as_json:
        print(json.dumps(result, ensure_ascii=False, indent=2))
    else:
        print(f"# PharmaCore backend scan: {root.name}")
        print(f"- stack: {result['stack']}")
        print(f"- target frameworks: {', '.join(result['target_frameworks'])}")
        print(f"- runtime project: {result['runtime_project']}")
        print(f"- projects: {', '.join(result['projects'])}")
        print(f"- modules: {', '.join(result['modules']) or 'none detected'}")
        print(f"- single PharmaCoreDbContext: {'yes' if result['has_single_db_context'] else 'NO'}")
        print(f"- migrations: {len(result['migration_files'])}")
        print(f"- Common: {'yes' if result['common_present'] else 'NO'}")
        print(f"- Infrastructure/Database: {'yes' if result['infrastructure_database_present'] else 'NO'}")
        print(f"- architecture docs: {'yes' if result['architecture_doc'] else 'NO'}")
        print(f"- verification docs: {'yes' if result['verification_doc'] else 'NO'}")
        print("\n## Packages")
        for name, version in sorted(result["packages"].items()):
            print(f"- {name} {version}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

