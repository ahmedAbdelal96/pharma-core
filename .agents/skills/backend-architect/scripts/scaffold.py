#!/usr/bin/env python3
"""Scaffold a backend foundation and feature modules that follow backend-architect conventions.

Usage
  python scaffold.py init   nestjs <target-dir> [--esm]
  python scaffold.py init   dotnet <target-dir> --namespace Company.Product
  python scaffold.py module nestjs <target-dir> <Name> [--plural Names] [--esm]
  python scaffold.py module dotnet <target-dir> <Name> [--plural Names] [--namespace Company.Product]

`init` copies the shared kernel (common/, config, bootstrap, tests utils) WITHOUT overwriting existing
files (use --force to overwrite). `module` generates controller/service/repository/DTOs/tests/README for
one feature from the worked example and wires it into the application module.

Standard library only. Names may be written as "PurchaseOrder", "purchase-order" or "purchase order".
"""
from __future__ import annotations

import argparse
import re
import shutil
import sys
from pathlib import Path

SKILL_DIR = Path(__file__).resolve().parent.parent
TEMPLATES = SKILL_DIR / "assets" / "templates"
PROFILE_TEMPLATE = SKILL_DIR / "assets" / "profile.template.md"
DOCS_TEMPLATES = SKILL_DIR / "assets" / "docs"

TEXT_EXT = {".ts", ".js", ".json", ".md", ".cs", ".csproj", ".sln", ".example", ".yml", ".yaml", ".sql", ".txt", ""}


# ---------------------------------------------------------------- naming
def split_words(name: str) -> list[str]:
    parts = re.findall(r"[A-Z]+(?![a-z])|[A-Z]?[a-z]+|\d+", name.replace("_", " ").replace("-", " "))
    if not parts:
        raise SystemExit(f"Cannot derive words from name: {name!r}")
    return parts


def pluralize(word: str) -> str:
    lower = word.lower()
    if lower.endswith(("s", "x", "z", "ch", "sh")):
        return word + "es"
    if lower.endswith("y") and len(word) > 1 and lower[-2] not in "aeiou":
        return word[:-1] + "ies"
    return word + "s"


def casings(words: list[str]) -> dict[str, str]:
    return {
        "pascal": "".join(w.capitalize() for w in words),
        "kebab": "-".join(w.lower() for w in words),
        "upper": "_".join(w.upper() for w in words),
        "spaced": " ".join(w.lower() for w in words),
    }


def build_tokens(name: str, plural: str | None, namespace: str | None) -> dict[str, str]:
    singular_words = split_words(name)
    plural_words = split_words(plural) if plural else singular_words[:-1] + [pluralize(singular_words[-1])]
    s, p = casings(singular_words), casings(plural_words)
    tokens = {
        "__names-kebab__": p["kebab"],
        "__name-kebab__": s["kebab"],
        "__Names__": p["pascal"],
        "__Name__": s["pascal"],
        "__names__": p["spaced"],
        "__name__": s["spaced"],
        "__NAME__": s["upper"],
    }
    if namespace:
        tokens["__RootNamespace__"] = namespace
    return tokens


def apply(text: str, tokens: dict[str, str]) -> str:
    # Longest tokens first so "__names-kebab__" is not consumed by a shorter one.
    for key in sorted(tokens, key=len, reverse=True):
        text = text.replace(key, tokens[key])
    return text


# ---------------------------------------------------------------- copying
def copy_tree(src: Path, dst: Path, tokens: dict[str, str], force: bool, skip: set[str] | None = None) -> tuple[list[str], list[str]]:
    created, skipped = [], []
    skip = skip or set()
    for path in sorted(src.rglob("*")):
        if path.is_dir():
            continue
        rel = path.relative_to(src)
        if any(part in skip for part in rel.parts):
            continue
        target = dst / Path(apply(str(rel), tokens))
        if target.exists() and not force:
            skipped.append(str(target))
            continue
        target.parent.mkdir(parents=True, exist_ok=True)
        if path.suffix in TEXT_EXT or path.name in {".env.example", ".gitignore"}:
            target.write_text(apply(path.read_text(encoding="utf-8"), tokens), encoding="utf-8")
        else:
            shutil.copy2(path, target)
        created.append(str(target))
    return created, skipped


def insert_before_marker(file: Path, marker: str, line: str) -> bool:
    """Insert `line` above the line containing `marker`. Idempotent. Returns True when inserted."""
    if not file.exists():
        return False
    text = file.read_text(encoding="utf-8")
    if line.strip() in text:
        return False
    out, done = [], False
    for current in text.splitlines():
        if marker in current and not done:
            indent = re.match(r"\s*", current).group(0)
            out.append(indent + line.strip() if not line.startswith(" ") else line)
            done = True
        out.append(current)
    if not done:
        return False
    file.write_text("\n".join(out) + ("\n" if text.endswith("\n") else ""), encoding="utf-8")
    return True


def report(created: list[str], skipped: list[str]) -> None:
    for item in created:
        print(f"  + {item}")
    for item in skipped:
        print(f"  = exists, kept: {item}")


def ensure_profile(target: Path) -> None:
    profile = target / ".backend" / "profile.md"
    if not profile.exists() and PROFILE_TEMPLATE.exists():
        profile.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(PROFILE_TEMPLATE, profile)
        print(f"  + {profile}  (fill it in: stack, ORM, conventions)")


def copy_docs(target: Path) -> None:
    if not DOCS_TEMPLATES.exists():
        return
    created, skipped = copy_tree(DOCS_TEMPLATES, target / "docs", {}, force=False)
    report(created, skipped)


def rewrite_esm_imports(paths: list[str]) -> int:
    """ESM projects ("type": "module", module nodenext) need explicit extensions on relative imports.
    Rewrites './x' -> './x.js' and '../dir' -> '../dir/index.js' (only when the target exists on disk)."""
    pattern = re.compile(r"""(\bfrom\s+|\bimport\s*\(\s*|^\s*import\s+)(['"])(\.{1,2}/[^'"]*)\2""", re.M)
    changed = 0
    for raw in paths:
        file = Path(raw)
        if file.suffix != ".ts" or not file.exists():
            continue
        text = file.read_text(encoding="utf-8")

        def fix(match: re.Match) -> str:
            lead, quote, spec = match.group(1), match.group(2), match.group(3)
            if spec.endswith((".js", ".json")):
                return match.group(0)
            base = (file.parent / spec).resolve()
            if base.with_suffix(".ts").exists() or Path(str(base) + ".ts").exists():
                return f"{lead}{quote}{spec}.js{quote}"
            if base.is_dir() and (base / "index.ts").exists():
                return f"{lead}{quote}{spec.rstrip('/')}/index.js{quote}"
            return match.group(0)

        new_text = pattern.sub(fix, text)
        if new_text != text:
            file.write_text(new_text, encoding="utf-8")
            changed += 1
    return changed


# ---------------------------------------------------------------- commands
def init_nestjs(target: Path, force: bool, esm: bool = False) -> None:
    src = TEMPLATES / "nestjs"
    created, skipped = copy_tree(src, target, {}, force, skip={"modules", "__names-kebab__.e2e-spec.ts"})
    report(created, skipped)
    if esm:
        print(f"  ~ ESM: added .js extensions in {rewrite_esm_imports(created)} files (set \"type\": \"module\" in package.json)")
    ensure_profile(target)
    copy_docs(target)
    print(
        "\nNext steps:\n"
        "  1. Install dependencies listed in package.additions.json (dependencies + devDependencies), then add its scripts to package.json.\n"
        "  2. cp .env.example .env and set real secrets.\n"
        "  3. Generate your first module: python scaffold.py module nestjs . <Name>\n"
        "  4. Verify: npm run typecheck && npm test && npm run test:e2e\n"
        "  5. Replace the in-memory repository bodies with your ORM/SQL, and AuditModule.forRoot({ writer }) with a DB writer."
    )


def module_nestjs(target: Path, name: str, plural: str | None, esm: bool = False) -> None:
    tokens = build_tokens(name, plural, None)
    kebab = tokens["__names-kebab__"]
    module_dir = target / "src" / "modules" / kebab
    if module_dir.exists():
        raise SystemExit(f"Module already exists: {module_dir}")
    src = TEMPLATES / "nestjs"
    created, skipped = [], []
    c, s = copy_tree(src / "src" / "modules" / "__names-kebab__", module_dir, tokens, force=False)
    created += c
    skipped += s
    e2e_src = src / "test" / "__names-kebab__.e2e-spec.ts"
    e2e_dst = target / "test" / f"{kebab}.e2e-spec.ts"
    if e2e_src.exists() and not e2e_dst.exists():
        e2e_dst.parent.mkdir(parents=True, exist_ok=True)
        e2e_dst.write_text(apply(e2e_src.read_text(encoding="utf-8"), tokens), encoding="utf-8")
        created.append(str(e2e_dst))
    report(created, skipped)

    app_module = target / "src" / "app.module.ts"
    pascal_plural = tokens["__Names__"]
    imported = insert_before_marker(
        app_module, "@scaffold:module-imports",
        f"import {{ {pascal_plural}Module }} from './modules/{kebab}/{kebab}.module';",
    )
    registered = insert_before_marker(app_module, "@scaffold:modules", f"    {pascal_plural}Module,")
    print(f"  {'~ registered in' if imported and registered else '! could not register in'} {app_module}")
    if esm:
        files = created + [str(app_module)]
        print(f"  ~ ESM: added .js extensions in {rewrite_esm_imports(files)} files")
    print(
        f"\nModule '{pascal_plural}Module' ready at {module_dir}.\n"
        f"  - Seed permissions: {kebab}:read, {kebab}:create, {kebab}:update, {kebab}:delete and assign them to roles.\n"
        f"  - Replace the in-memory repository with real queries (see references/database-postgres.md), add the migration.\n"
        f"  - Adapt the entity/DTO fields to the real domain, then run typecheck + tests."
    )


def init_dotnet(target: Path, namespace: str, force: bool) -> None:
    src = TEMPLATES / "dotnet"
    if not src.exists():
        raise SystemExit("dotnet templates are missing from this skill")
    tokens = {"__RootNamespace__": namespace}
    created, skipped = copy_tree(src, target, tokens, force, skip={"Modules"})
    report(created, skipped)
    ensure_profile(target)
    copy_docs(target)
    print(
        "\nNext steps:\n"
        "  1. dotnet restore && dotnet build   (fix any version drift for your SDK)\n"
        "  2. Generate your first module: python scaffold.py module dotnet . <Name> --namespace " + namespace + "\n"
        "  3. Add package references listed in NOTES.md (Swashbuckle, EF Core/Npgsql, Serilog...) as needed.\n"
        "  4. Replace the in-memory repository with EF Core/Dapper queries and the audit writer with a DB writer."
    )


def module_dotnet(target: Path, name: str, plural: str | None, namespace: str | None) -> None:
    namespace = namespace or detect_namespace(target)
    tokens = build_tokens(name, plural, namespace)
    src = TEMPLATES / "dotnet"
    module_dir = target / "Modules" / tokens["__Names__"]
    if module_dir.exists():
        raise SystemExit(f"Module already exists: {module_dir}")
    created, skipped = copy_tree(src / "Modules" / "__Names__", module_dir, tokens, force=False)
    report(created, skipped)
    tests_src = src / "Tests"
    if tests_src.exists():
        c, s = copy_tree(tests_src / "Modules" / "__Names__", target / "Tests" / "Modules" / tokens["__Names__"], tokens, False) if (tests_src / "Modules" / "__Names__").exists() else ([], [])
        report(c, s)
    program = target / "Program.cs"
    plural_pascal = tokens["__Names__"]
    ok = insert_before_marker(program, "@scaffold:modules", f"builder.Services.Add{plural_pascal}Module();")
    using = insert_before_marker(program, "@scaffold:module-usings", f"using {namespace}.Modules.{plural_pascal};")
    print(f"  {'~ registered in' if ok and using else '! could not register in'} {program}")
    print(f"\nModule '{plural_pascal}' ready at {module_dir}. Replace the in-memory repository with real data access and add the migration.")


def detect_namespace(target: Path) -> str:
    for csproj in sorted(target.glob("*.csproj")):
        match = re.search(r"<RootNamespace>([\w.]+)</RootNamespace>", csproj.read_text(encoding="utf-8"))
        if match:
            return match.group(1)
    program = target / "Program.cs"
    if program.exists():
        match = re.search(r"using\s+([\w.]+?)\.Common(?:\.[\w.]+)?;", program.read_text(encoding="utf-8"))
        if match:
            return match.group(1)
    raise SystemExit("Pass --namespace (could not detect the root namespace from the csproj or Program.cs)")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)

    init = sub.add_parser("init", help="copy the shared kernel into a project")
    init.add_argument("stack", choices=["nestjs", "dotnet"])
    init.add_argument("target")
    init.add_argument("--namespace", help="root namespace (dotnet)")
    init.add_argument("--force", action="store_true", help="overwrite existing files")
    init.add_argument("--esm", action="store_true", help="NestJS ESM project (type: module): add .js extensions to relative imports")

    mod = sub.add_parser("module", help="generate a feature module")
    mod.add_argument("stack", choices=["nestjs", "dotnet"])
    mod.add_argument("target")
    mod.add_argument("name")
    mod.add_argument("--plural")
    mod.add_argument("--namespace", help="root namespace (dotnet)")
    mod.add_argument("--esm", action="store_true", help="NestJS ESM project: add .js extensions to relative imports")

    args = parser.parse_args()
    target = Path(args.target).resolve()

    if args.command == "init":
        target.mkdir(parents=True, exist_ok=True)
        print(f"Initializing {args.stack} foundation in {target}")
        if args.stack == "nestjs":
            init_nestjs(target, args.force, args.esm)
        else:
            if not args.namespace:
                raise SystemExit("--namespace is required for dotnet (e.g. Acme.Orders)")
            init_dotnet(target, args.namespace, args.force)
    else:
        print(f"Generating module '{args.name}' ({args.stack}) in {target}")
        if args.stack == "nestjs":
            module_nestjs(target, args.name, args.plural, args.esm)
        else:
            module_dotnet(target, args.name, args.plural, args.namespace)
    return 0


if __name__ == "__main__":
    sys.exit(main())
