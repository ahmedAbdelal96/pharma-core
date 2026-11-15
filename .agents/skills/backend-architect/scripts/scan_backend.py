#!/usr/bin/env python3
"""Scan a backend repo (NestJS or ASP.NET Core) and print a factual map to seed .backend/profile.md.

Usage:  python scan_backend.py <repo-root> [--json]

Standard library only. Never reads secrets (.env*). Anything it cannot detect is reported as UNKNOWN so the agent
asks the owner instead of guessing.
"""
from __future__ import annotations

import json
import os
import re
import sys
from pathlib import Path

IGNORE_DIRS = {"node_modules", ".git", "dist", "build", "bin", "obj", "coverage", ".next", ".vs", ".idea", "packages"}

NODE_SIGNALS = {
    "orm": {
        "typeorm": "TypeORM", "@prisma/client": "Prisma", "drizzle-orm": "Drizzle", "@mikro-orm/core": "MikroORM",
        "sequelize": "Sequelize", "kysely": "Kysely", "knex": "Knex", "pg": "pg (raw driver)", "postgres": "postgres.js",
        "mongoose": "Mongoose (MongoDB)",
    },
    "validation": {"class-validator": "class-validator", "zod": "zod", "nestjs-zod": "nestjs-zod", "joi": "Joi", "@nestjs/config": "@nestjs/config"},
    "api_docs": {"@nestjs/swagger": "@nestjs/swagger"},
    "auth": {"@nestjs/jwt": "@nestjs/jwt", "@nestjs/passport": "Passport", "passport-jwt": "passport-jwt", "argon2": "argon2", "bcrypt": "bcrypt", "bcryptjs": "bcryptjs"},
    "security": {"helmet": "helmet", "@nestjs/throttler": "throttler", "csurf": "csurf"},
    "async": {"bullmq": "BullMQ", "@nestjs/bull": "Bull", "@nestjs/schedule": "schedule", "@nestjs/event-emitter": "event-emitter", "@nestjs/microservices": "microservices"},
    "cache": {"@nestjs/cache-manager": "cache-manager", "ioredis": "ioredis", "redis": "redis"},
    "logging": {"pino": "pino", "nestjs-pino": "nestjs-pino", "winston": "winston", "nest-winston": "nest-winston"},
    "observability": {"@opentelemetry/sdk-node": "OpenTelemetry", "@sentry/node": "Sentry", "prom-client": "prom-client", "@nestjs/terminus": "Terminus"},
    "testing": {"jest": "Jest", "vitest": "Vitest", "supertest": "supertest", "@testing-library/jest-dom": "jest-dom", "testcontainers": "Testcontainers", "@testcontainers/postgresql": "Testcontainers PG"},
}

CS_SIGNALS = {
    "orm": {"Microsoft.EntityFrameworkCore": "EF Core", "Npgsql.EntityFrameworkCore.PostgreSQL": "Npgsql EF Core", "Npgsql": "Npgsql", "Dapper": "Dapper", "linq2db": "linq2db"},
    "validation": {"FluentValidation": "FluentValidation"},
    "mapping_cqrs": {"MediatR": "MediatR", "AutoMapper": "AutoMapper", "Mapster": "Mapster", "Wolverine": "Wolverine", "MassTransit": "MassTransit"},
    "api_docs": {"Swashbuckle.AspNetCore": "Swashbuckle", "Microsoft.AspNetCore.OpenApi": "built-in OpenAPI", "NSwag.AspNetCore": "NSwag", "Asp.Versioning.Mvc": "Asp.Versioning"},
    "auth": {"Microsoft.AspNetCore.Authentication.JwtBearer": "JwtBearer", "Microsoft.AspNetCore.Identity.EntityFrameworkCore": "ASP.NET Identity", "OpenIddict": "OpenIddict", "Duende.IdentityServer": "Duende"},
    "logging": {"Serilog.AspNetCore": "Serilog", "NLog.Web.AspNetCore": "NLog", "OpenTelemetry.Extensions.Hosting": "OpenTelemetry"},
    "async": {"Hangfire": "Hangfire", "Quartz": "Quartz", "MassTransit": "MassTransit", "Polly": "Polly", "Microsoft.Extensions.Http.Resilience": "Http.Resilience"},
    "testing": {"xunit": "xUnit", "NUnit": "NUnit", "Moq": "Moq", "NSubstitute": "NSubstitute", "Testcontainers.PostgreSql": "Testcontainers PG", "Microsoft.AspNetCore.Mvc.Testing": "Mvc.Testing", "NetArchTest.Rules": "NetArchTest"},
}

KERNEL_MARKERS = {
    "global exception filter/handler": r"AllExceptionsFilter|GlobalExceptionHandler|IExceptionHandler|@Catch\(\)",
    "response envelope": r"ResponseEnvelope|TransformInterceptor|ResponseInterceptor",
    "pagination contract": r"PaginationQuery|PagedQuery|PagedResult|Paginated|class Page\b",
    "permission guard/policy": r"PermissionsGuard|RolesGuard|HasPermission|PermissionHandler|IAuthorizationHandler",
    "audit": r"AuditService|AuditInterceptor|IAuditWriter|audit_logs|AuditLog",
    "request context/correlation id": r"AsyncLocalStorage|nestjs-cls|RequestContext|X-Request-Id|x-request-id|CorrelationId",
    "optimistic concurrency": r"@VersionColumn|rowVersion|RowVersion|IsRowVersion|ConcurrencyToken|version\s*=\s*version\s*\+\s*1",
    "multi-tenancy": r"tenant_id\b|ROW LEVEL SECURITY|ITenant(?:Provider|Context)|TenantGuard|TenantFilter|HasQueryFilter",
    "soft delete": r"deleted_?at|DeletedAt|@DeleteDateColumn|IsDeleted",
    "idempotency": r"Idempotency-Key|idempotencyKey|IdempotencyKey",
    "health endpoints": r"health/(?:live|ready)|MapHealthChecks|Terminus|HealthController",
}


def walk(root: Path, limit: int = 30000):
    n = 0
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if d not in IGNORE_DIRS]
        for f in filenames:
            n += 1
            if n > limit:
                return
            yield Path(dirpath) / f


def read(p: Path, cap: int = 300_000) -> str:
    try:
        return p.read_text(encoding="utf-8", errors="ignore") if p.stat().st_size <= cap else ""
    except OSError:
        return ""


def signals(deps: dict[str, str], table: dict[str, dict[str, str]]) -> dict[str, list[str]]:
    out: dict[str, list[str]] = {}
    for cat, mapping in table.items():
        hits = [f"{label} {deps[name]}".strip() for name, label in mapping.items() if name in deps]
        if hits:
            out[cat] = hits
    return out


def tree(base: Path, depth: int = 3, limit: int = 70) -> list[str]:
    lines: list[str] = []

    def rec(d: Path, level: int):
        if level > depth or len(lines) >= limit:
            return
        try:
            for e in sorted(x for x in d.iterdir() if x.is_dir() and x.name not in IGNORE_DIRS and not x.name.startswith(".")):
                if len(lines) >= limit:
                    return
                lines.append("  " * level + e.name + "/")
                rec(e, level + 1)
        except OSError:
            pass

    rec(base, 0)
    return lines


def scan_node(root: Path, pkg_path: Path, pkg: dict) -> dict:
    deps = {**pkg.get("dependencies", {}), **pkg.get("devDependencies", {})}
    base = pkg_path.parent
    nest_ver = deps.get("@nestjs/core", "")
    major = re.search(r"(\d+)", nest_ver)
    result = {
        "stack": "NestJS" if "@nestjs/core" in deps else "Node (no NestJS)",
        "nest_version": nest_ver or "n/a",
        "module_system": "ESM (type: module)" if pkg.get("type") == "module" else "CommonJS",
        "typescript": deps.get("typescript", "UNKNOWN"),
        "node_engine": (pkg.get("engines") or {}).get("node", "UNKNOWN"),
        "signals": signals(deps, NODE_SIGNALS),
        "scripts": pkg.get("scripts", {}),
        "package_manager": next((pm for lock, pm in (("pnpm-lock.yaml", "pnpm"), ("yarn.lock", "yarn"), ("package-lock.json", "npm"), ("bun.lockb", "bun")) if (base / lock).exists() or (root / lock).exists()), "UNKNOWN (no lockfile)"),
    }
    if major and int(major.group(1)) >= 12:
        result["note"] = "NestJS 12+: packages are ESM; CJS apps need Node >= 20.19/22.12; Jest needs Node >= 24.9 (else use Vitest + SWC)."

    src = base / "src"
    modules: list[str] = []
    for p in walk(src if src.exists() else base):
        if p.name.endswith(".module.ts") and p.name != "app.module.ts":
            modules.append(str(p.parent.relative_to(base)).replace("\\", "/"))
    result["modules"] = sorted(set(modules))[:60]
    result["tree"] = tree(src if src.exists() else base)
    return result


def scan_dotnet(root: Path, csprojs: list[Path]) -> dict:
    packages: dict[str, str] = {}
    frameworks: set[str] = set()
    projects = []
    for cs in csprojs:
        text = read(cs)
        for m in re.finditer(r'<PackageReference\s+Include="([^"]+)"(?:\s+Version="([^"]*)")?', text):
            packages[m.group(1)] = m.group(2) or ""
        for m in re.finditer(r"<TargetFramework>([^<]+)</TargetFramework>", text):
            frameworks.add(m.group(1))
        sdk = re.search(r'Sdk="([^"]+)"', text)
        projects.append(f"{cs.relative_to(root)} [{sdk.group(1) if sdk else 'sdk?'}]")
    layout = []
    for p in walk(root):
        if p.suffix == ".cs":
            rel = str(p.relative_to(root)).replace("\\", "/")
            for part in ("Controllers", "Services", "Repositories", "Modules", "Features", "Domain", "Application", "Infrastructure", "Common"):
                if f"/{part}/" in "/" + rel and part not in layout:
                    layout.append(part)
    return {
        "stack": "ASP.NET Core",
        "target_frameworks": sorted(frameworks) or ["UNKNOWN"],
        "projects": projects[:25],
        "signals": signals(packages, CS_SIGNALS),
        "folders_seen": layout,
        "solution": [str(p.relative_to(root)) for p in root.glob("*.sln*")],
        "migrations_dirs": sorted({str(p.parent.relative_to(root)) for p in walk(root) if p.suffix == ".cs" and "Migrations" in p.parts and p.name.endswith("Snapshot.cs")}),
    }


def kernel_markers(root: Path) -> dict[str, bool]:
    found = {k: False for k in KERNEL_MARKERS}
    compiled = {k: re.compile(v, re.I if k in {"multi-tenancy", "soft delete"} else 0) for k, v in KERNEL_MARKERS.items()}
    for p in walk(root):
        if p.suffix not in {".ts", ".cs", ".sql"}:
            continue
        text = read(p)
        if not text:
            continue
        for key, rx in compiled.items():
            if not found[key] and rx.search(text):
                found[key] = True
        if all(found.values()):
            break
    return found


def main() -> int:
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    as_json = "--json" in sys.argv
    root = Path(args[0] if args else ".").resolve()
    if not root.exists():
        print(f"Path not found: {root}", file=sys.stderr)
        return 2

    result: dict = {"root": str(root)}
    pkgs = [p for p in walk(root) if p.name == "package.json"]
    csprojs = [p for p in walk(root) if p.suffix == ".csproj"]

    nest_pkg = None
    for p in pkgs:
        try:
            data = json.loads(read(p) or "{}")
        except json.JSONDecodeError:
            continue
        deps = {**data.get("dependencies", {}), **data.get("devDependencies", {})}
        if "@nestjs/core" in deps:
            nest_pkg = (p, data)
            break
    if nest_pkg:
        result.update(scan_node(root, *nest_pkg))
    elif csprojs:
        result.update(scan_dotnet(root, csprojs))
    elif pkgs:
        first = pkgs[0]
        result.update(scan_node(root, first, json.loads(read(first) or "{}")))
    else:
        result["error"] = "No package.json or .csproj found: wrong root, or an empty project (use scaffold.py init)."

    if "error" not in result:
        result["kernel_markers_found"] = kernel_markers(root)
        result["db"] = {
            "docker_compose_postgres": next(
                (re.search(r"image:\s*([^\s]*postgres[^\s]*)", read(p)).group(1) for p in root.glob("docker-compose*.y*ml") if re.search(r"image:\s*[^\s]*postgres", read(p))),
                "UNKNOWN",
            ),
            "migration_dirs": sorted({str(p.parent.relative_to(root)) for p in walk(root) if "migrations" in [x.lower() for x in p.parts] and p.suffix in {".sql", ".ts", ".cs"}})[:8],
        }
        result["docs_to_read"] = sorted(
            {str(p.relative_to(root)) for p in walk(root) if p.name.lower() in {"agents.md", "claude.md", "readme.md", "contributing.md"} and p.parent in {root, root / "docs"}}
            | {str(p.relative_to(root)) for p in (root / "docs").glob("*.md")} if (root / "docs").exists() else
            {str(p.relative_to(root)) for p in root.glob("*.md")}
        )[:20]
        result["existing_profile"] = str((root / ".backend" / "profile.md").relative_to(root)) if (root / ".backend" / "profile.md").exists() else None
        result["unknown_so_ask_owner"] = [
            "ORM / data-access choice if not detected",
            "tenancy model (single tenant / shared schema + tenant_id / schema or db per tenant)",
            "ID strategy (uuid v7 / bigint identity)",
            "deployment target and scale expectations (rows, RPS, users)",
            "compliance constraints (PII, e-invoicing, retention, audit requirements)",
        ]

    if as_json:
        print(json.dumps(result, ensure_ascii=False, indent=2))
        return 0 if "error" not in result else 1
    if "error" in result:
        print(result["error"])
        return 1

    out = [f"# Backend scan: {root.name}", f"- stack: {result['stack']}"]
    for key in ("nest_version", "module_system", "typescript", "node_engine", "package_manager", "target_frameworks", "solution"):
        if key in result:
            out.append(f"- {key}: {result[key]}")
    if result.get("note"):
        out.append(f"- NOTE: {result['note']}")
    out.append("\n## Detected libraries")
    for cat, hits in result.get("signals", {}).items():
        out.append(f"- {cat}: {', '.join(hits)}")
    if "scripts" in result:
        out.append("\n## Scripts")
        out.extend(f"- {k}: `{v}`" for k, v in result["scripts"].items())
    if result.get("projects"):
        out.append("\n## .NET projects")
        out.extend(f"- {p}" for p in result["projects"])
        out.append(f"- folders seen: {', '.join(result.get('folders_seen', [])) or 'none'}")
        if result.get("migrations_dirs"):
            out.append(f"- EF migrations: {', '.join(result['migrations_dirs'])}")
    if result.get("modules"):
        out.append("\n## Modules (NestJS)")
        out.extend(f"- {m}" for m in result["modules"])
    if result.get("tree"):
        out.append("\n## Folder tree (dirs only)")
        out.extend(result["tree"])
    out.append("\n## Foundation markers (is each cross-cutting piece already in the codebase?)")
    for key, present in result["kernel_markers_found"].items():
        out.append(f"- [{'x' if present else ' '}] {key}")
    out.append(f"\n## Database\n- postgres image: {result['db']['docker_compose_postgres']}\n- migration dirs: {', '.join(result['db']['migration_dirs']) or 'none found'}")
    out.append("\n## Docs to read before coding")
    out.extend(f"- {d}" for d in result["docs_to_read"] or ["none found"])
    if result.get("existing_profile"):
        out.append(f"\nEXISTING PROFILE: {result['existing_profile']} (read it first, then verify)")
    out.append("\n## UNKNOWN: ask the owner (max 3 questions) or confirm from code")
    out.extend(f"- {u}" for u in result["unknown_so_ask_owner"])
    print("\n".join(out))
    return 0


if __name__ == "__main__":
    sys.exit(main())
