using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R16 audit exceptions. Exception = any non-SUCCESS result or a
/// sensitive module/action even when successful (same predicate as owner
/// alerts and employee activity). Before/after is an allowlisted primitive
/// summary only; secrets, IP, session and workstation never leave the
/// backend in this report or its exports.</summary>
public sealed partial class ReportsService
{
    private sealed record R16AuditFact(
        Guid Id, DateTimeOffset OccurredAtUtc, Guid? ActorUserId, string EventType,
        string Module, string Action, string Result, string? ResourceType,
        string? ResourceId, string? Reason, string? BeforeJson, string? AfterJson,
        bool IsSensitive, bool IsException);

    private static readonly HashSet<string> AuditAllowlist = new(StringComparer.OrdinalIgnoreCase)
    {
        "nameAr", "nameEn", "displayName", "username", "status", "isActive", "active",
        "price", "unitPrice", "originalUnitPrice", "discount", "discountPercent",
        "maxSalesDiscountPercent", "maxSalesDiscountAmount", "amount", "total",
        "quantity", "reason", "code", "employeeCode", "supplierCode", "itemCode",
        "storeLocationId", "employeeId", "userAccountId", "roleId", "permission",
        "permissions", "roles", "kind", "type", "currency", "businessDate",
        "invoiceDate", "expiryDate", "batchNumber", "documentNumber", "invoiceNumber",
        "monthlySalary", "salary", "varianceAmount", "countedClosingAmount",
        "expectedClosingAmount", "openingCountAmount", "mergedIntoId", "survivorId",
        "loserId", "entityType", "result", "failureCode", "stage", "count",
    };

    private static bool IsSecretKey(string key)
    {
        var k = key.ToLowerInvariant();
        return new[] { "password", "hash", "token", "secret", "session", "credential",
            "authorization", "cookie", "connection", "private", "salt", "otp", "pin" }
            .Any(k.Contains);
    }

    private static Dictionary<string, string> AllowlistedSummary(string? json, out int hidden)
    {
        hidden = 0;
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) { hidden++; return result; }
            foreach (var property in doc.RootElement.EnumerateObject())
            {
                if (IsSecretKey(property.Name) || !AuditAllowlist.Contains(property.Name))
                { hidden++; continue; }
                var value = property.Value.ValueKind switch
                {
                    JsonValueKind.String => property.Value.GetString(),
                    JsonValueKind.Number => property.Value.GetRawText(),
                    JsonValueKind.True => "نعم",
                    JsonValueKind.False => "لا",
                    JsonValueKind.Null => "فارغ",
                    JsonValueKind.Array => string.Join("، ", property.Value.EnumerateArray()
                        .Where(x => x.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                        .Take(20).Select(x => x.ValueKind == JsonValueKind.String
                            ? x.GetString() : x.GetRawText())),
                    _ => null,
                };
                if (value is null) { hidden++; continue; }
                if (value.Length > 120) value = value[..120] + "…";
                result[property.Name] = value;
            }
        }
        catch (JsonException) { hidden++; }
        return result;
    }

    private static string? SummaryText(Dictionary<string, string> values, int hidden)
    {
        if (values.Count == 0 && hidden == 0) return null;
        var parts = values.OrderBy(x => x.Key, StringComparer.Ordinal)
            .Select(x => $"{x.Key}: {x.Value}").ToList();
        if (hidden > 0) parts.Add($"({hidden} حقل غير معروض)");
        return string.Join(" · ", parts);
    }

    private static string AuditResultLabelAr(string result) => result.ToUpperInvariant() switch
    {
        "SUCCESS" => "نجاح",
        "DENIED" => "مرفوض بالصلاحية",
        "CONFLICT" => "تعارض",
        "FAILED" or "FAILURE" => "فشل",
        "REJECTED" => "مرفوض",
        _ => result,
    };

    private static string AuditModuleLabelAr(string module) => module.ToLowerInvariant() switch
    {
        "identity" => "الحسابات والصلاحيات",
        "employees" => "الموظفون",
        "sales" => "المبيعات",
        "purchases" or "suppliers-purchases" => "المشتريات والموردون",
        "inventory" => "المخزون والجرد",
        "products" or "catalog" => "الأصناف والأسعار",
        "cash" or "cash-financial" => "النقدية والحسابات",
        "reports" => "التقارير",
        "duplicates" => "دمج المكررات",
        "legacy-import" => "استيراد البيانات القديمة",
        "customers" => "العملاء",
        "suppliers" => "الموردون",
        _ => module,
    };

    private static string AuditActionLabelAr(string action, string eventType)
    {
        var text = $"{action} {eventType}".ToLowerInvariant();
        if (text.Contains("denied")) return "محاولة مرفوضة";
        if (text.Contains("export")) return "تصدير تقرير";
        if (text.Contains("duplicate_merge") || text.Contains("merge")) return "دمج مكرر";
        if (text.Contains("price")) return "تغيير سعر";
        if (text.Contains("discount")) return "خصم / تجاوز";
        if (text.Contains("salary")) return "راتب";
        if (text.Contains("permission") || text.Contains("role")) return "صلاحيات / أدوار";
        if (text.Contains("password")) return "كلمة مرور";
        if (text.Contains("login") || text.Contains("session")) return "دخول / جلسة";
        if (text.Contains("return")) return "مرتجع";
        if (text.Contains("shift")) return "وردية";
        if (text.Contains("legacy") || text.Contains("cutover")) return "بيانات قديمة / ترحيل";
        if (text.Contains("create")) return "إنشاء";
        if (text.Contains("update") || text.Contains("edit")) return "تعديل";
        if (text.Contains("delete") || text.Contains("deactivate")) return "حذف / تعطيل";
        return action;
    }

    private static R16ActionDto[] AuditActions(string? resourceType, string? resourceId, string period)
    {
        var actions = new List<R16ActionDto>();
        if (Guid.TryParse(resourceId, out var id))
        {
            var path = resourceType switch
            {
                "sale_document" => $"/sales/{id}",
                "purchase_document" => $"/purchases/{id}",
                "catalog_product" => $"/products/{id}",
                "customer" => $"/customers/{id}",
                "supplier" => $"/suppliers/{id}",
                "employee" => $"/employees/{id}",
                _ => null,
            };
            if (path is not null) actions.Add(new R16ActionDto("entity", "فتح المستند / السجل", path));
        }
        if (!string.IsNullOrWhiteSpace(resourceId))
            actions.Add(new R16ActionDto("audit", "كل أحداث نفس السجل",
                $"/reports/audit-exceptions?{period}&search={Uri.EscapeDataString(resourceId)}"));
        return actions.ToArray();
    }

    public async Task<AuditExceptionsResponse> AuditExceptionsAsync(
        AuditExceptionsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        if (request.Page < 1) throw InvalidField("page", "رقم الصفحة غير صحيح.");
        var includeIdentity = CanEmployee(permissions);
        if (request.EmployeeUserId.HasValue && !includeIdentity)
            throw new ApplicationBlockedException("فلتر الموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        var sort = (request.SortBy ?? "occurred").Trim();
        if (sort is not ("occurred" or "actor" or "module" or "action" or "result"))
            throw InvalidField("sortBy", "ترتيب التدقيق غير معروف.");
        if (sort == "actor" && !includeIdentity)
            throw new ApplicationBlockedException("الترتيب بالموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var exceptionsOnly = request.ExceptionsOnly ?? true;
        var search = NormalizeSearch(request.Search);
        var (from, to) = R9Period(request.From, request.To);
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));

        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;

        var query = db.SecurityAuditLogs.AsNoTracking()
            .Where(x => x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc < untilUtc);
        if (request.EmployeeUserId.HasValue)
            query = query.Where(x => x.ActorUserId == request.EmployeeUserId.Value);
        if (!string.IsNullOrWhiteSpace(request.Module))
            query = query.Where(x => x.Module == request.Module.Trim());
        if (!string.IsNullOrWhiteSpace(request.Action))
            query = query.Where(x => x.Action == request.Action.Trim());
        if (!string.IsNullOrWhiteSpace(request.Result))
            query = query.Where(x => x.Result == request.Result.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(request.ResourceType))
            query = query.Where(x => x.ResourceType == request.ResourceType.Trim());
        var all = await query
            .Select(x => new
            {
                x.Id, x.OccurredAtUtc, x.ActorUserId, x.EventType, x.Module, x.Action,
                x.Result, x.ResourceType, x.ResourceId, x.Reason, x.BeforeJson, x.AfterJson,
            })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(all.Count, "أحداث التدقيق");

        var actorIds = all.Where(x => x.ActorUserId.HasValue)
            .Select(x => x.ActorUserId!.Value).Distinct().ToArray();
        var users = actorIds.Length == 0 ? new Dictionary<Guid, string>()
            : await db.UserAccounts.AsNoTracking().Where(x => actorIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        var employees = actorIds.Length == 0
            ? new Dictionary<Guid, (Guid Id, string NameAr)>()
            : (await db.Employees.AsNoTracking()
                .Where(x => x.UserAccountId != null && actorIds.Contains(x.UserAccountId.Value))
                .Select(x => new { UserId = x.UserAccountId!.Value, x.Id, x.NameAr })
                .ToListAsync(ct)).ToDictionary(x => x.UserId, x => (x.Id, x.NameAr));
        string LinkOf(Guid? actor) => actor is null ? "unassigned"
            : employees.ContainsKey(actor.Value) ? "linked" : "unlinked";
        string ActorName(Guid? actor) => actor is null ? "غير مسجل / بدون موظف"
            : employees.TryGetValue(actor.Value, out var e) ? e.NameAr
            : users.TryGetValue(actor.Value, out var u) ? u : "حساب غير معروف";

        var rows = all.Select(x => new R16AuditFact(
            x.Id, x.OccurredAtUtc, x.ActorUserId, x.EventType, x.Module, x.Action,
            x.Result, x.ResourceType, x.ResourceId, x.Reason, x.BeforeJson, x.AfterJson,
            IsSensitiveAudit(x.Module, x.Action, x.EventType),
            IsAuditException(x.Module, x.Action, x.EventType, x.Result))).ToList();
        if (exceptionsOnly) rows = rows.Where(x => x.IsException).ToList();
        if (search is not null)
            rows = rows.Where(x =>
                x.Module.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.Action.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.EventType.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.Result.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (x.ResourceType?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.ResourceId?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (includeIdentity && ActorName(x.ActorUserId)
                    .Contains(search, StringComparison.OrdinalIgnoreCase))).ToList();

        var sorted = (sort switch
        {
            "actor" => descending
                ? rows.OrderByDescending(x => ActorName(x.ActorUserId), StringComparer.Ordinal)
                : rows.OrderBy(x => ActorName(x.ActorUserId), StringComparer.Ordinal),
            "module" => descending ? rows.OrderByDescending(x => x.Module, StringComparer.Ordinal)
                : rows.OrderBy(x => x.Module, StringComparer.Ordinal),
            "action" => descending ? rows.OrderByDescending(x => x.Action, StringComparer.Ordinal)
                : rows.OrderBy(x => x.Action, StringComparer.Ordinal),
            "result" => descending ? rows.OrderByDescending(x => x.Result, StringComparer.Ordinal)
                : rows.OrderBy(x => x.Result, StringComparer.Ordinal),
            _ => descending ? rows.OrderByDescending(x => x.OccurredAtUtc)
                : rows.OrderBy(x => x.OccurredAtUtc),
        }).ThenByDescending(x => x.Id).ToArray();

        var period = $"from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";
        AuditExceptionRowDto ToRow(R16AuditFact item)
        {
            var x = item;
            var before = AllowlistedSummary(x.BeforeJson, out var hiddenBefore);
            var after = AllowlistedSummary(x.AfterJson, out var hiddenAfter);
            var changes = after.Keys.Union(before.Keys, StringComparer.OrdinalIgnoreCase)
                .Where(k => !string.Equals(before.GetValueOrDefault(k), after.GetValueOrDefault(k),
                    StringComparison.Ordinal))
                .OrderBy(k => k, StringComparer.Ordinal)
                .Select(k => $"{k}: {before.GetValueOrDefault(k) ?? "—"} ← {after.GetValueOrDefault(k) ?? "—"}")
                .ToList();
            var link = includeIdentity ? LinkOf(x.ActorUserId) : "masked";
            var reason = x.Reason;
            if (reason is { Length: > 300 }) reason = reason[..300] + "…";
            return new AuditExceptionRowDto(
                x.Id, x.OccurredAtUtc,
                pharmacyCalendar.GetBusinessDate(x.OccurredAtUtc).ToString("yyyy-MM-dd"),
                includeIdentity ? x.ActorUserId : null,
                includeIdentity && x.ActorUserId.HasValue
                    && employees.TryGetValue(x.ActorUserId.Value, out var emp) ? emp.Id : null,
                includeIdentity ? ActorName(x.ActorUserId) : "محجوب بالصلاحية",
                includeIdentity && x.ActorUserId.HasValue
                    && employees.TryGetValue(x.ActorUserId.Value, out var emp2) ? emp2.NameAr : null,
                link, LinkLabelAr(link),
                x.EventType, x.Module, AuditModuleLabelAr(x.Module),
                x.Action, AuditActionLabelAr(x.Action, x.EventType),
                x.Result, AuditResultLabelAr(x.Result), item.IsException, item.IsSensitive,
                x.ResourceType, x.ResourceId, reason,
                SummaryText(before, hiddenBefore), SummaryText(after, hiddenAfter),
                changes.Count == 0 ? null : string.Join(" · ", changes),
                AuditActions(x.ResourceType, x.ResourceId, period));
        }

        var totals = new AuditExceptionsTotalsDto(
            sorted.Length,
            sorted.Count(x => x.IsException),
            sorted.Count(x => string.Equals(x.Result, "DENIED", StringComparison.OrdinalIgnoreCase)),
            sorted.Count(x => string.Equals(x.Result, "CONFLICT", StringComparison.OrdinalIgnoreCase)),
            sorted.Count(x => x.Result.Equals("FAILED", StringComparison.OrdinalIgnoreCase)
                || x.Result.Equals("FAILURE", StringComparison.OrdinalIgnoreCase)),
            sorted.Count(x => x.IsSensitive),
            sorted.Select(x => x.ActorUserId).Distinct().Count(),
            sorted.Count(x => x.ActorUserId is null));
        AuditSummaryBucketDto[] Buckets(Func<R16AuditFact, (string Key, string Label)> key) =>
            sorted.GroupBy(x => key(x))
                .Select(g => new AuditSummaryBucketDto(g.Key.Key, g.Key.Label, g.Count()))
                .OrderByDescending(x => x.Count).ThenBy(x => x.LabelAr, StringComparer.Ordinal)
                .Take(50).ToArray();
        var response = new AuditExceptionsResponse(
            from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            "الاستثناء = أي نتيجة غير ناجحة أو عملية حساسة حتى لو نجحت. قبل/بعد ملخص مسموح فقط، "
            + "ولا تظهر كلمات مرور أو جلسات أو عناوين شبكة. التاريخ بتوقيت الصيدلية.",
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(x => ToRow(x)).ToArray(),
            request.Page, request.PageSize, sorted.Length, totals,
            includeIdentity
                ? Buckets(x => (x.ActorUserId?.ToString("D") ?? "unassigned",
                    ActorName(x.ActorUserId)))
                : [new AuditSummaryBucketDto("masked", "محجوب بالصلاحية", sorted.Length)],
            Buckets(x => (x.Action, AuditActionLabelAr(x.Action, x.EventType))),
            Buckets(x => (x.Module, AuditModuleLabelAr(x.Module))),
            Buckets(x => (x.Result, AuditResultLabelAr(x.Result))),
            includeIdentity, clock.UtcNow);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return response;
    }
}
