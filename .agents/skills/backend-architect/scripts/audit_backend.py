#!/usr/bin/env python3
"""Mechanical audit for NestJS (TypeScript), ASP.NET Core (C#) and SQL migrations.

Catches the violations that usually turn into incidents or fix rounds: unprotected endpoints, controllers reaching
into data access, SQL built by string concatenation, swallowed errors, float money, wildcard CORS, hardcoded
secrets, destructive/locking migrations and more. Heuristic by design: review every finding.

Usage:
  python audit_backend.py <repo-root> [--changed] [--strict] [--json] [paths...]

  --changed   only files changed vs HEAD (+ untracked), via git
  --strict    treat warnings as failures (exit 1)
  --json      machine-readable output

Suppress a finding on a line (or the line above it):  // audit-ignore: rule-id because <reason>
                                                       -- audit-ignore: rule-id because <reason>   (SQL)
Standard library only.
"""
from __future__ import annotations

import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

IGNORE_DIRS = {"node_modules", ".git", "dist", "build", "bin", "obj", "coverage", ".next", ".turbo", ".vs", ".idea"}
TS_EXT = {".ts"}
CS_EXT = {".cs"}
SQL_EXT = {".sql"}

TEST_RE = re.compile(r"(\.spec\.|\.test\.|\.e2e-spec\.|(^|/)(__tests__|tests?|e2e)(/|$)|Tests?\.cs$)", re.I)
MIGRATION_RE = re.compile(r"(^|/)(migrations?|Migrations)(/|$)", re.I)
CONFIG_RE = re.compile(r"(^|/)(config|configuration)(/|$)|main\.ts$|env\.validation|\.config\.ts$", re.I)
COMMON_RE = re.compile(r"(^|/)(common|Common|shared)(/|$)")
PLACEHOLDER_RE = re.compile(r"change-?me|example|placeholder|your[-_]|xxx|test|dummy|<.+>|\$\{", re.I)


@dataclass
class Rule:
    id: str
    severity: str
    pattern: re.Pattern
    message: str
    exts: set
    where: str = "any"  # any | controller | service | non-common | non-test (always) | migration
    skip: re.Pattern | None = None


def R(id_, sev, pat, msg, exts, where="any", skip=None, flags=0):
    return Rule(id_, sev, re.compile(pat, flags), msg, exts, where, skip)


LINE_RULES = [
    # ------------------------------------------------------------------ TypeScript / NestJS
    R("controller-data-access", "error", r"@InjectRepository|PrismaService|DataSource|EntityManager|getRepository\(|\.createQueryBuilder\(|\bdb\.(select|insert|update|delete)\(",
      "Controller reaches into data access: controllers call services only (HTTP concerns only).", TS_EXT, "controller"),
    R("untyped-body", "error", r"@Body\(\s*\)\s*\w+\s*:\s*(any|object|Record<[^>]*>|unknown)\b|@Body\(\s*\)\s*\w+\s*[,)]",
      "Request body without a validated DTO class: whitelist + class-validator cannot protect it.", TS_EXT, "controller"),
    R("raw-sql-concat", "error", r"\.query\(\s*`[^`]*\$\{|\.query\(\s*['\"][^'\"]*['\"]\s*\+|\$(?:query|execute)RawUnsafe|sql\.raw\(",
      "SQL built from strings: use parameters / tagged templates (injection risk).", TS_EXT),
    R("orm-synchronize", "error", r"synchronize\s*:\s*true", "synchronize:true rewrites the schema from code: use reviewed migrations.", TS_EXT),
    R("process-env-direct", "warn", r"process\.env\.", "process.env outside the config layer: read validated config (ConfigService) instead.", TS_EXT, "non-config"),
    R("throw-generic-error", "warn", r"throw new Error\(", "Generic Error: throw an AppException subclass with a stable error code.", TS_EXT, "non-common"),
    R("throw-framework-http", "warn", r"throw new (?:NotFound|BadRequest|Conflict|Forbidden|Unauthorized|UnprocessableEntity)Exception\(",
      "Framework HTTP exception in business code: use domain errors with stable codes (NotFoundError, ConflictError...).", TS_EXT, "service"),
    R("unbounded-query", "warn", r"\.(?:find|findMany|getMany|findAll)\(\s*\)", "Query without limit/pagination: lists must be paginated (max page size).", TS_EXT, "non-test"),
    R("sort-user-input", "warn", r"orderBy\s*\(\s*(?:query|dto|params|req)\.|order\s*:\s*\{\s*\[\s*(?:query|dto)\.",
      "ORDER BY from user input: map the public key through a whitelist (resolveSort).", TS_EXT),
    R("cors-wildcard", "error", r"origin\s*:\s*(?:['\"]\*['\"]|true)\b|enableCors\(\s*\)", "CORS open to every origin: use an explicit allow-list.", TS_EXT),
    R("validation-pipe-lax", "warn", r"new ValidationPipe\(\s*\)", "ValidationPipe without whitelist/forbidNonWhitelisted/transform (mass-assignment risk).", TS_EXT),
    R("weak-hash", "warn", r"createHash\(\s*['\"](?:md5|sha1)['\"]", "md5/sha1 are broken for security use: use argon2id/bcrypt for passwords, sha256+ for integrity.", TS_EXT),
    R("eval-use", "error", r"\beval\(|new Function\(", "Dynamic code execution.", TS_EXT),
    R("log-secrets", "warn", r"(?:logger|console)\.\w+\([^)]*(?:password|token|authorization|secret)", "Possible secret/credential in a log call: redact.", TS_EXT),
    R("float-money-ts", "warn", r"\b(?:(?:price|amount|balance|cost|salary|fee|tax)\w*|total(?:Amount|Price|Cost|Value)?)\s*[:?!]+\s*number\b|type\s*:\s*['\"](?:float|double precision|real)['\"]",
      "Money as JS number / float column: use numeric(19,4) and decimal strings.", TS_EXT, "non-test"),
    R("select-star", "warn", r"SELECT\s+\*", "SELECT *: list columns (stable contracts, less I/O).", TS_EXT | CS_EXT, "non-test"),
    R("ts-any", "warn", r":\s*any\b|\bas any\b", "`any` disables type safety.", TS_EXT, "non-test"),
    R("ts-suppress", "warn", r"@ts-ignore|@ts-nocheck", "TS error suppression.", TS_EXT),
    R("console-log", "warn", r"console\.(?:log|debug)\(", "Use the Logger (structured), not console.", TS_EXT, "non-test"),
    R("scaffold-in-memory", "warn", r"SCAFFOLD:IN_MEMORY", "Scaffold in-memory repository still present: implement real data access.", TS_EXT | CS_EXT),
    # ------------------------------------------------------------------ C# / ASP.NET Core
    R("cs-controller-data-access", "error", r"\bDbContext\b|\bI\w*Repository\b|\bSqlConnection\b|NpgsqlConnection",
      "Controller reaches into data access: controllers call services only.", CS_EXT, "controller"),
    R("cs-sql-interpolation", "error", r"(?:FromSqlRaw|ExecuteSqlRaw|SqlQueryRaw)\(\s*\$\"|(?:FromSqlRaw|ExecuteSqlRaw)\([^)]*\"\s*\+",
      "SQL built from strings: use FromSqlInterpolated / parameters (injection risk).", CS_EXT),
    R("cs-sync-over-async", "error", r"\)\s*\.Result\b(?!\s*(?:is\b|=[^=]))|\.Wait\(\)|\.GetAwaiter\(\)\.GetResult\(\)", "Blocking on async code: deadlocks and thread starvation under load.", CS_EXT, "non-test"),
    R("cs-async-void", "warn", r"\basync\s+void\b", "async void swallows exceptions and crashes the process: return Task.", CS_EXT),
    R("cs-throw-ex", "warn", r"\bthrow\s+ex\s*;", "`throw ex;` resets the stack trace: use `throw;`.", CS_EXT),
    R("cs-generic-exception", "warn", r"throw new Exception\(", "Generic Exception: throw an AppException subclass with a stable error code.", CS_EXT, "non-common"),
    R("cs-console", "warn", r"Console\.Write", "Use ILogger (structured), not Console.", CS_EXT, "non-test"),
    R("cs-float-money", "error", r"\b(?:float|double)\s+\w*(?:Price|Amount|Total|Balance|Cost|Salary|Fee|Tax)\w*", "Money must be decimal (numeric(19,4)), never float/double.", CS_EXT),
    R("cs-any-origin", "error", r"AllowAnyOrigin\(\)", "CORS open to every origin: use an explicit allow-list.", CS_EXT),
    R("cs-datetime-now", "warn", r"DateTime\.Now\b", "Use UTC (DateTime.UtcNow / TimeProvider / DateTimeOffset.UtcNow).", CS_EXT, "non-test"),
    R("cs-load-then-page", "warn", r"\.ToList(?:Async)?\(\)\s*\.\s*(?:Skip|Take)\(", "Loads everything then pages in memory: paginate in the query.", CS_EXT),
    R("cs-httpcontext-in-service", "warn", r"\bHttpContext\b", "HTTP types in business code: inject ICurrentUser / pass values explicitly.", CS_EXT, "service"),
    R("cs-swallow", "error", r"catch\s*(?:\([^)]*\))?\s*\{\s*\}", "Empty catch swallows errors.", CS_EXT),
    # ------------------------------------------------------------------ both languages
    R("ts-swallow", "error", r"catch\s*(?:\([^)]*\))?\s*\{\s*\}", "Empty catch swallows errors: handle, rethrow or log with context.", TS_EXT),
    R("hardcoded-secret", "error", r"""(?i)\b(?:secret|password|passwd|apikey|api_key|private_?key|connectionstring)\w*\s*[:=]\s*["'][^"'\s]{8,}["']""",
      "Hardcoded secret: load it from environment/secret store.", TS_EXT | CS_EXT, "non-test"),
]

SQL_RULES = [
    R("sql-add-not-null", "warn", r"ADD\s+COLUMN\s+(?!IF NOT EXISTS\s)[^;]*\bNOT\s+NULL\b(?![^;]*\bDEFAULT\b)",
      "NOT NULL column without DEFAULT fails on non-empty tables: add nullable, backfill in batches, then set NOT NULL.", SQL_EXT | TS_EXT | CS_EXT, "migration", flags=re.I),
    R("sql-index-not-concurrent", "warn", r"CREATE\s+(?:UNIQUE\s+)?INDEX\s+(?!CONCURRENTLY)(?!IF NOT EXISTS\s+CONCURRENTLY)",
      "CREATE INDEX blocks writes on big tables: use CREATE INDEX CONCURRENTLY (outside a transaction).", SQL_EXT | TS_EXT | CS_EXT, "migration", flags=re.I),
    R("sql-destructive", "warn", r"\bDROP\s+(?:TABLE|COLUMN|SCHEMA)\b|migrationBuilder\.Drop(?:Table|Column)|\.dropTable\(|\.dropColumn\(",
      "Destructive migration: use expand/contract (stop using -> deploy -> drop in a later release) and keep a backup/rollback.", SQL_EXT | TS_EXT | CS_EXT, "migration", flags=re.I),
    R("sql-type-rewrite", "warn", r"ALTER\s+COLUMN\s+\w+\s+(?:SET\s+DATA\s+)?TYPE\b", "Changing a column type rewrites the table and takes a lock: plan it as expand/contract.", SQL_EXT | TS_EXT | CS_EXT, "migration", flags=re.I),
    R("sql-write-no-where", "error", r"^\s*(?:UPDATE\s+\"?\w+\"?\s+SET\b(?![^;]*\bWHERE\b)|DELETE\s+FROM\s+\"?\w+\"?\s*;)", "UPDATE/DELETE without WHERE.", SQL_EXT, "migration", flags=re.I | re.M),
    R("sql-timestamp-no-tz", "warn", r"\btimestamp\b(?!\s*(?:with|without)?\s*(?:time\s+zone)?tz)(?!\s+with\s+time\s+zone)(?!tz)(?!\w)", "Use timestamptz (UTC instants), not timestamp without time zone.", SQL_EXT, "migration", flags=re.I),
    R("sql-float-money", "warn", r"\b(?:price|amount|total|balance|cost|salary|fee|tax)\w*\s+(?:real|float\w*|double\s+precision|money)\b", "Money columns must be numeric(19,4), never float/real/money.", SQL_EXT | TS_EXT, "migration", flags=re.I),
    R("sql-serial", "warn", r"\b(?:big)?serial\b", "Prefer GENERATED ... AS IDENTITY (or uuid v7) over serial.", SQL_EXT, "migration", flags=re.I),
]

IGNORE_TOKEN = re.compile(r"audit-ignore(?::\s*([\w,\- ]+))?")

DECOR = r"@\w+(?:\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\))?"
TS_HANDLER = re.compile(r"((?:" + DECOR + r"\s*)+)(?:public\s+|async\s+)*(\w+)\s*\(", re.S)
TS_CLASS = re.compile(r"((?:" + DECOR + r"\s*)+)export\s+class\s+(\w+)", re.S)
TS_POLICY = re.compile(r"@(?:Permissions|Public|Authenticated|UseGuards|Roles|RequirePermissions)\b")
TS_HTTP = re.compile(r"@(?:Get|Post|Put|Patch|Delete|Head|Options|All)\b")

CS_HANDLER = re.compile(r"((?:\s*\[[^\]]+\]\s*)+)public\s+(?:async\s+)?[\w<>\[\],.? ]+?\s+(\w+)\s*\(([^)]*)\)", re.S)
CS_CLASS = re.compile(r"((?:\s*\[[^\]]+\]\s*)+)(?:public|internal)\s+(?:sealed\s+|abstract\s+)*class\s+(\w+)", re.S)
CS_POLICY = re.compile(r"\[(?:HasPermission|Authorize|AllowAnonymous)\b")
CS_HTTP = re.compile(r"\[Http(?:Get|Post|Put|Patch|Delete|Head|Options)\b")


def lineno(text: str, pos: int) -> int:
    return text.count("\n", 0, pos) + 1


def is_ignored(lines: list[str], idx: int, rule_id: str) -> bool:
    for j in (idx, idx - 1):
        if 0 <= j < len(lines):
            m = IGNORE_TOKEN.search(lines[j])
            if m:
                ids = m.group(1)
                if not ids:
                    return True
                first = re.split(r"\s+because\b", ids)[0]
                if rule_id in [x.strip() for x in re.split(r"[,\s]+", first) if x.strip()]:
                    return True
    return False


def category(rel: str, ext: str) -> set[str]:
    cats = set()
    name = rel.rsplit("/", 1)[-1]
    if (ext == ".ts" and name.endswith(".controller.ts")) or (ext == ".cs" and name.endswith("Controller.cs")):
        cats.add("controller")
    if (ext == ".ts" and name.endswith(".service.ts")) or (ext == ".cs" and ("/Services/" in rel or name.endswith("Service.cs"))):
        cats.add("service")
    if not COMMON_RE.search(rel):
        cats.add("non-common")
    if not CONFIG_RE.search(rel):
        cats.add("non-config")
    if MIGRATION_RE.search(rel):
        cats.add("migration")
    if not TEST_RE.search(rel):
        cats.add("non-test")
    return cats


def applies(rule: Rule, cats: set[str]) -> bool:
    return rule.where == "any" or rule.where in cats


def audit_file(root: Path, path: Path) -> list[dict]:
    rel = str(path.relative_to(root)).replace("\\", "/")
    ext = path.suffix.lower()
    if ext not in TS_EXT | CS_EXT | SQL_EXT:
        return []
    cats = category(rel, ext)
    is_test = "non-test" not in cats
    is_migration = "migration" in cats
    # Migrations are generated or one-off: only migration-hazard rules apply there.
    if is_test and not is_migration:
        return []
    try:
        text = path.read_text(encoding="utf-8", errors="ignore")
    except OSError:
        return []
    if len(text) > 800_000:
        return []

    lines = text.splitlines()
    findings: list[dict] = []

    def add(rule_id: str, sev: str, msg: str, i: int):
        if is_ignored(lines, i, rule_id):
            return
        findings.append({"file": rel, "line": i + 1, "rule": rule_id, "severity": sev, "message": msg, "code": lines[i].strip()[:140] if i < len(lines) else ""})

    rules = SQL_RULES if is_migration else LINE_RULES
    for rule in rules:
        if ext not in rule.exts or not applies(rule, cats):
            continue
        if rule.skip and rule.skip.search(rel):
            continue
        multi = rule.pattern.flags & re.M
        if rule.id.startswith("sql-") and ext == ".sql":
            for m in rule.pattern.finditer(text):
                add(rule.id, rule.severity, rule.message, lineno(text, m.start()) - 1)
            continue
        for i, line in enumerate(lines):
            stripped = line.lstrip()
            if stripped.startswith(("//", "*", "/*", "--")) and rule.id != "sql-destructive":
                continue
            if rule.pattern.search(line):
                if rule.id == "hardcoded-secret":
                    value = re.search(r"""["']([^"'\s]{8,})["']""", line)
                    if value and PLACEHOLDER_RE.search(value.group(1)):
                        continue
                    if "process.env" in line or "Configuration[" in line or "GetEnvironmentVariable" in line:
                        continue
                add(rule.id, rule.severity, rule.message, i)

    if is_migration:
        return findings

    # ---- endpoint access policy (every endpoint must declare who may call it) ----
    if "controller" in cats and ext == ".ts":
        class_policy = any(TS_POLICY.search(m.group(1)) for m in TS_CLASS.finditer(text))
        if not re.search(r"@ApiTags\(|@ApiExcludeController\(", text):
            add("missing-api-docs", "warn", "Controller without @ApiTags: endpoints will be undocumented/ungrouped in Swagger.", 0)
        for m in TS_HANDLER.finditer(text):
            decorators = m.group(1)
            if TS_HTTP.search(decorators) and not class_policy and not TS_POLICY.search(decorators):
                add("endpoint-no-policy", "warn", "Endpoint declares no access policy (@Permissions / @Public / @Authenticated): deny by default needs an explicit decision.", lineno(text, m.start(2)) - 1)
    if "controller" in cats and ext == ".cs":
        class_policy = any(CS_POLICY.search(m.group(1)) for m in CS_CLASS.finditer(text))
        for m in CS_HANDLER.finditer(text):
            attrs = m.group(1)
            if CS_HTTP.search(attrs):
                line_idx = lineno(text, m.start(2)) - 1
                if not class_policy and not CS_POLICY.search(attrs):
                    add("endpoint-no-policy", "warn", "Endpoint declares no access policy ([HasPermission] / [Authorize] / [AllowAnonymous]).", line_idx)
                if "async" in m.group(0)[: m.start(2) - m.start()] and "CancellationToken" not in m.group(3):
                    add("missing-cancellation-token", "warn", "Async action without CancellationToken: abandoned requests keep burning DB/CPU.", line_idx)

    # ---- N+1: awaited data access inside loops ----
    if ext == ".ts" and "non-test" in cats:
        depth_markers = re.compile(r"\bfor\s*\(|\.forEach\(\s*async|\.map\(\s*async|\bwhile\s*\(")
        i = 0
        while i < len(lines):
            if depth_markers.search(lines[i]):
                window = lines[i : i + 12]
                for k, w in enumerate(window):
                    if re.search(r"\bawait\s+this\.\w*(?:repo|repository|Repository|service|Service|prisma|db)\b", w):
                        add("n-plus-one", "warn", "Awaited data access inside a loop (N+1): batch the query (IN / join) or use Promise.all with a bound.", i + k)
                        break
            i += 1
    if ext == ".cs" and "non-test" in cats:
        for i, line in enumerate(lines):
            if re.search(r"\bforeach\s*\(|\bfor\s*\(", line):
                for k, w in enumerate(lines[i : i + 12]):
                    if re.search(r"\bawait\s+\w*(?:_?repo\w*|_?repository|_?context|_?db)\w*\.", w, re.I):
                        add("n-plus-one", "warn", "Awaited data access inside a loop (N+1): batch the query or load with Include/joins.", i + k)
                        break

    return findings


def repo_level_findings(root: Path) -> list[dict]:
    out = []
    gitignore = root / ".gitignore"
    ignored = gitignore.read_text(encoding="utf-8", errors="ignore") if gitignore.exists() else ""
    for env in root.glob(".env*"):
        if env.name in {".env.example", ".env.sample", ".env.template"}:
            continue
        if not re.search(r"(^|\n)\s*\.env(\*|\b)", ignored):
            out.append({"file": env.name, "line": 1, "rule": "env-not-ignored", "severity": "error",
                        "message": f"{env.name} exists but .env is not git-ignored: secrets can be committed.", "code": ""})
    for settings in root.glob("appsettings*.json"):
        try:
            data = settings.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        if settings.name != "appsettings.Development.json" and re.search(r'"(?:Secret|Password|ApiKey|ConnectionString)"\s*:\s*"[^"\s]{8,}"', data, re.I):
            out.append({"file": settings.name, "line": 1, "rule": "secret-in-appsettings", "severity": "warn",
                        "message": "Secret-looking value committed in appsettings: use environment variables / a secret store.", "code": ""})
    return out


def git_changed(root: Path) -> list[Path] | None:
    try:
        a = subprocess.run(["git", "-C", str(root), "diff", "--name-only", "HEAD"], capture_output=True, text=True, timeout=20)
        b = subprocess.run(["git", "-C", str(root), "ls-files", "--others", "--exclude-standard"], capture_output=True, text=True, timeout=20)
        if a.returncode != 0:
            a = subprocess.run(["git", "-C", str(root), "diff", "--name-only"], capture_output=True, text=True, timeout=20)
        return [root / n for n in sorted(set(a.stdout.split()) | set(b.stdout.split()))]
    except (OSError, subprocess.SubprocessError):
        return None


def iter_files(targets: list[Path]):
    for t in targets:
        if t.is_file():
            yield t
            continue
        for dirpath, dirnames, filenames in os.walk(t):
            dirnames[:] = [d for d in dirnames if d not in IGNORE_DIRS]
            for f in filenames:
                yield Path(dirpath) / f


def main() -> int:
    argv = sys.argv[1:]
    flags = {a for a in argv if a.startswith("--")}
    pos = [a for a in argv if not a.startswith("--")]
    root = Path(pos[0] if pos else ".").resolve()
    rest = pos[1:]
    if not root.exists():
        print(f"Path not found: {root}", file=sys.stderr)
        return 2

    full_scan = False
    if rest:
        targets = [(root / r).resolve() for r in rest]
    elif "--changed" in flags:
        changed = git_changed(root)
        if changed is None:
            print("git unavailable: falling back to full scan", file=sys.stderr)
            targets, full_scan = [root], True
        else:
            targets = [c for c in changed if c.exists()]
            if not targets:
                print("No changed files to audit.")
                return 0
    else:
        targets, full_scan = [root], True

    findings: list[dict] = []
    scanned = 0
    for f in iter_files(targets):
        if f.suffix.lower() in TS_EXT | CS_EXT | SQL_EXT:
            scanned += 1
        findings.extend(audit_file(root, f))
    if full_scan:
        findings.extend(repo_level_findings(root))

    errors = [x for x in findings if x["severity"] == "error"]
    warns = [x for x in findings if x["severity"] == "warn"]

    if "--json" in flags:
        print(json.dumps({"scanned": scanned, "errors": len(errors), "warnings": len(warns), "findings": findings}, ensure_ascii=False, indent=2))
    else:
        by_rule: dict[str, list] = {}
        for item in findings:
            by_rule.setdefault(item["rule"], []).append(item)
        for rule_id, items in sorted(by_rule.items(), key=lambda kv: (kv[1][0]["severity"] != "error", kv[0])):
            print(f"\n[{items[0]['severity'].upper()}] {rule_id} ({len(items)}): {items[0]['message']}")
            for it in items[:10]:
                print(f"  {it['file']}:{it['line']}  {it['code']}")
            if len(items) > 10:
                print(f"  ... and {len(items) - 10} more")
        print(f"\nScanned {scanned} source files: {len(errors)} errors, {len(warns)} warnings.")
        if findings:
            print("Heuristic audit: fix real issues, or add `// audit-ignore: <rule-id> because <reason>` for justified exceptions.")

    return 1 if errors or ("--strict" in flags and warns) else 0


if __name__ == "__main__":
    sys.exit(main())
