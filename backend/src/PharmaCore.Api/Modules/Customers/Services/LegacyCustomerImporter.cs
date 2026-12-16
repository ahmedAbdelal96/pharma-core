using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Customers.DTOs;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Customers.Interfaces;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Customers.Services;

public sealed class LegacyCustomerImporter(PharmaCoreDbContext db, ICurrentUserContext user, IClock clock) : ILegacyCustomerImporter
{
    public async Task<LegacyCustomerImportResult> ImportAsync(IReadOnlyList<LegacyCustomerImportRow> rows, bool apply, CancellationToken cancellationToken = default)
    {
        var lineageIds = rows.Select(row => row.SourceLineageId).Distinct(StringComparer.Ordinal).ToArray();
        if (lineageIds.Length > 1) throw new InvalidOperationException("A customer import batch must contain one source lineage.");
        var lineage = lineageIds.SingleOrDefault();
        var existing = lineage is null ? [] : await db.Customers.Where(customer => customer.LegacySourceSystem == lineage && customer.LegacySourceTable == "Customer").ToListAsync(cancellationToken);
        var bySource = existing.ToDictionary(customer => customer.LegacySourceId!, StringComparer.Ordinal);
        var existingCodes = await db.Customers.Select(customer => new { customer.Id, customer.Code }).ToListAsync(cancellationToken);
        var duplicateCodes = rows.Where(row => !string.IsNullOrWhiteSpace(row.Code)).GroupBy(row => row.Code!.Trim(), StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var exceptions = new List<LegacyCustomerImportException>();
        var imported = 0; var updated = 0; var unchanged = 0; var ready = 0;
        var now = clock.UtcNow;

        foreach (var row in rows.OrderBy(row => row.SourceRecordId, StringComparer.Ordinal))
        {
            var invalidField = TooLong((nameof(row.SourceRecordId), row.SourceRecordId, 120), (nameof(row.Code), row.Code, 50), (nameof(row.NameAr), row.NameAr, 200), (nameof(row.NameEn), row.NameEn, 200), (nameof(row.Mobile), row.Mobile, 50), (nameof(row.Telephone), row.Telephone, 50), (nameof(row.Address), row.Address, 500), (nameof(row.ActiveRaw), row.ActiveRaw, 50), (nameof(row.DeletedRaw), row.DeletedRaw, 50));
            if (invalidField is not null) { exceptions.Add(new(row.SourceRecordId, $"FieldTooLong:{invalidField}")); continue; }
            var code = Clean(row.Code);
            var nameAr = Clean(row.NameAr) ?? Clean(row.NameEn);
            if (code is null) { exceptions.Add(new(row.SourceRecordId, "MissingCustomerCode")); continue; }
            if (nameAr is null) { exceptions.Add(new(row.SourceRecordId, "MissingCustomerName")); continue; }
            if (duplicateCodes.Contains(code)) { exceptions.Add(new(row.SourceRecordId, "DuplicateSourceCustomerCode")); continue; }
            bySource.TryGetValue(row.SourceRecordId, out var customer);
            if (customer is null && existingCodes.Any(item => item.Code == code)) { exceptions.Add(new(row.SourceRecordId, "TargetCustomerCodeCollision")); continue; }
            if (customer is not null && existingCodes.Any(item => item.Id != customer.Id && item.Code == code)) { exceptions.Add(new(row.SourceRecordId, "TargetCustomerCodeCollision")); continue; }
            ready++;
            if (customer is null)
            {
                if (!apply) continue;
                customer = new Customer
                {
                    Id = Guid.NewGuid(), Code = code, NameAr = nameAr, NameEn = Clean(row.NameEn), Phone = Clean(row.Mobile) ?? Clean(row.Telephone),
                    Mobile = Clean(row.Mobile), Telephone = Clean(row.Telephone), Address = Clean(row.Address), IsActive = IsSourceEligible(row),
                    CreditEligible = false, CreditLimit = null, LegacySourceSystem = row.SourceLineageId, LegacySourceTable = "Customer",
                    LegacySourceId = row.SourceRecordId, LegacyLifecycleReviewRequired = !IsSourceEligible(row), CreatedByUserId = user.UserId,
                    UpdatedByUserId = user.UserId, CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.Customers.Add(customer);
                ApplyEvidence(customer, row, now);
                existingCodes.Add(new { customer.Id, customer.Code });
                bySource.Add(row.SourceRecordId, customer);
                imported++;
                continue;
            }
            if (string.Equals(customer.LegacySourceFingerprint, row.RowFingerprint, StringComparison.Ordinal))
            {
                if (apply) customer.LegacyImportedProfileJson = BackfillImportedValues(customer.LegacyImportedProfileJson, new Dictionary<string, string?> { [nameof(customer.Phone)] = Clean(row.Mobile) ?? Clean(row.Telephone) });
                unchanged++; continue;
            }
            if (!apply) { updated++; continue; }
            var previous = ReadImportedValues(customer.LegacyImportedProfileJson);
            var changes = 0;
            var manualConflict = false;
            changes += ApplyIfSourceOwned(nameof(customer.Code), customer.Code, code, previous, value => customer.Code = value ?? customer.Code, out var conflict); manualConflict |= conflict;
            changes += ApplyIfSourceOwned(nameof(customer.NameAr), customer.NameAr, nameAr, previous, value => customer.NameAr = value ?? customer.NameAr, out conflict); manualConflict |= conflict;
            changes += ApplyIfSourceOwned(nameof(customer.NameEn), customer.NameEn, Clean(row.NameEn), previous, value => customer.NameEn = value, out conflict); manualConflict |= conflict;
            changes += ApplyIfSourceOwned(nameof(customer.Mobile), customer.Mobile, Clean(row.Mobile), previous, value => customer.Mobile = value, out conflict); manualConflict |= conflict;
            changes += ApplyIfSourceOwned(nameof(customer.Telephone), customer.Telephone, Clean(row.Telephone), previous, value => customer.Telephone = value, out conflict); manualConflict |= conflict;
            changes += ApplyIfSourceOwned(nameof(customer.Address), customer.Address, Clean(row.Address), previous, value => customer.Address = value, out conflict); manualConflict |= conflict;
            changes += ApplyIfSourceOwned(nameof(customer.Phone), customer.Phone, Clean(row.Mobile) ?? Clean(row.Telephone), previous, value => customer.Phone = value, out conflict); manualConflict |= conflict;
            var lifecycleManuallyReviewed = !customer.LegacyLifecycleReviewRequired;
            ApplyEvidence(customer, row, now);
            if (lifecycleManuallyReviewed) customer.LegacyLifecycleReviewRequired = false;
            else if (customer.LegacyLifecycleReviewRequired && IsSourceEligible(row)) { customer.IsActive = true; customer.LegacyLifecycleReviewRequired = false; }
            customer.UpdatedByUserId = user.UserId; customer.UpdatedAtUtc = now;
            updated += changes > 0 ? 1 : 0;
            unchanged += changes == 0 ? 1 : 0;
            if (manualConflict) exceptions.Add(new(row.SourceRecordId, "ManualCustomerCorrectionPreservedWhereSourceFieldsChanged"));
        }
        if (apply) await db.SaveChangesAsync(cancellationToken);
        return new(rows.Count, ready, imported, updated, unchanged, exceptions.Count, exceptions);
    }

    private static void ApplyEvidence(Customer target, LegacyCustomerImportRow source, DateTimeOffset now)
    {
        target.LegacySourceFingerprint = source.RowFingerprint;
        target.LegacyActiveRaw = source.ActiveRaw;
        target.LegacyDeletedRaw = source.DeletedRaw;
        target.LegacyLifecycleReviewRequired = !IsSourceEligible(source);
        target.LegacyImportedProfileJson = JsonSerializer.Serialize(new Dictionary<string, string?>
        {
            [nameof(target.Code)] = Clean(source.Code), [nameof(target.NameAr)] = Clean(source.NameAr) ?? Clean(source.NameEn),
            [nameof(target.NameEn)] = Clean(source.NameEn), [nameof(target.Mobile)] = Clean(source.Mobile),
            [nameof(target.Telephone)] = Clean(source.Telephone), [nameof(target.Address)] = Clean(source.Address),
            [nameof(target.Phone)] = Clean(source.Mobile) ?? Clean(source.Telephone)
        });
        target.UpdatedAtUtc = now;
    }

    private static Dictionary<string, string?> ReadImportedValues(string? json)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string?>>(json ?? "{}") ?? []; }
        catch (JsonException) { return []; }
    }

    private static string BackfillImportedValues(string? json, IReadOnlyDictionary<string, string?> sourceValues)
    {
        var current = ReadImportedValues(json);
        foreach (var (field, value) in sourceValues) current.TryAdd(field, value);
        return JsonSerializer.Serialize(current);
    }

    private static int ApplyIfSourceOwned(string field, string? current, string? next, IReadOnlyDictionary<string, string?> previous, Action<string?> set, out bool conflict)
    {
        conflict = false;
        if (!previous.TryGetValue(field, out var old)) return 0;
        if (!string.Equals(current, old, StringComparison.Ordinal)) { conflict = !string.Equals(current, next, StringComparison.Ordinal); return 0; }
        if (string.Equals(current, next, StringComparison.Ordinal)) return 0;
        set(next);
        return 1;
    }

    private static string? TooLong(params (string Name, string? Value, int Limit)[] fields) => fields.FirstOrDefault(field => field.Value?.Length > field.Limit).Name is { Length: > 0 } name ? name : null;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool IsSourceEligible(LegacyCustomerImportRow row)
    {
        if (!string.Equals(Clean(row.ActiveRaw), "1", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Clean(row.DeletedRaw), "0", StringComparison.OrdinalIgnoreCase)
            || row.LegacySalesHeaderCount <= 0) return false;
        var name = $"{row.NameAr} {row.NameEn}";
        return !System.Text.RegularExpressions.Regex.IsMatch(name, "cash|walk.?in|كاش|نقدي|نقدًا|عميل عام", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }
}
