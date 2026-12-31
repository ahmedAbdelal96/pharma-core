using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed record CatalogPermission(string Code, string NameAr, PermissionSensitivity Sensitivity);

public static class IdentityCatalog
{
    public static readonly IReadOnlyList<CatalogPermission> Permissions =
    [
        new("platform.status.view", "عرض حالة النظام", PermissionSensitivity.Low),
        new("platform.acceptance.view", "عرض قبول التشغيل الميداني", PermissionSensitivity.High),
        new("platform.acceptance.manage", "اعتماد قبول التشغيل الميداني", PermissionSensitivity.Critical),
        new("platform.database-identity.view", "عرض هوية قاعدة الاختبار المحلية", PermissionSensitivity.Critical),
        new("settings.profile.view", "عرض بيانات الصيدلية", PermissionSensitivity.Low),
        new("settings.profile.edit", "تعديل بيانات الصيدلية", PermissionSensitivity.Medium),
        new("settings.printing.edit", "ضبط إعدادات الطباعة", PermissionSensitivity.Medium),
        new("settings.barcode.edit", "ضبط إعدادات الباركود", PermissionSensitivity.Medium),
        new("settings.operational.edit", "ضبط الإعدادات التشغيلية", PermissionSensitivity.Medium),
        new("settings.admin.manage", "إدارة الإعداد والتهيئة", PermissionSensitivity.Critical),
        new("identity.users.view", "عرض قائمة المستخدمين", PermissionSensitivity.Medium),
        new("identity.users.create", "إنشاء حساب مستخدم", PermissionSensitivity.High),
        new("identity.users.disable", "تعطيل حساب مستخدم", PermissionSensitivity.High),
        new("identity.users.unlock", "رفع الحظر عن حساب", PermissionSensitivity.High),
        new("identity.roles.view", "عرض الأدوار", PermissionSensitivity.Medium),
        new("identity.roles.assign", "تعيين دور لمستخدم", PermissionSensitivity.High),
        new("identity.permissions.view", "عرض الصلاحيات", PermissionSensitivity.Medium),
        new("identity.permissions.assign", "تعيين صلاحية مباشرة", PermissionSensitivity.Critical),
        new("identity.sessions.view", "عرض الجلسات النشطة", PermissionSensitivity.Medium),
        new("identity.sessions.revoke", "إنهاء جلسة مستخدم", PermissionSensitivity.High),
        new("identity.audit.view", "عرض سجل الأمان", PermissionSensitivity.High),
        new("identity.passwords.reset", "إعادة تعيين كلمة مرور", PermissionSensitivity.High),
        new("employees.list.view", "عرض قائمة الموظفين", PermissionSensitivity.Low),
        new("employees.detail.view", "عرض بيانات موظف", PermissionSensitivity.Medium),
        new("employees.sensitive.view", "عرض البيانات الحساسة", PermissionSensitivity.High),
        new("employees.create", "إضافة موظف جديد", PermissionSensitivity.Medium),
        new("employees.edit", "تعديل بيانات موظف", PermissionSensitivity.Medium),
        new("employees.retire", "إنهاء خدمة موظف", PermissionSensitivity.High),
        new("employees.salary.view", "عرض الرواتب ومستحقاتها", PermissionSensitivity.High),
        new("employees.salary.manage", "تعديل الراتب الشهري وتجهيز استحقاقاته", PermissionSensitivity.High),
        new("employees.salary.pay", "صرف راتب موظف", PermissionSensitivity.High),
        new("products.catalog.view", "عرض الأصناف", PermissionSensitivity.Low),
        new("products.create", "إضافة صنف", PermissionSensitivity.Medium),
        new("products.edit", "تعديل بيانات صنف", PermissionSensitivity.Medium),
        new("products.prices.edit", "تعديل الأسعار", PermissionSensitivity.High),
        new("products.delete", "حذف صنف", PermissionSensitivity.High),
        new("products.import", "استيراد الأصناف", PermissionSensitivity.High),
        new("products.barcode.manage", "إدارة الباركود", PermissionSensitivity.Medium),
        new("products.packaging.view", "عرض عبوة الصنف", PermissionSensitivity.Low),
        new("products.packaging.edit", "تعديل عبوة الصنف", PermissionSensitivity.Medium),
        new("products.packaging.approve", "اعتماد عبوة الصنف", PermissionSensitivity.High),
        new("products.packaging.history.view", "عرض تاريخ عبوة الصنف", PermissionSensitivity.Medium),
        new("inventory.stock.view", "عرض المخزون", PermissionSensitivity.Low),
        new("inventory.stock.adjust", "تعديل الكميات", PermissionSensitivity.High),
        new("inventory.shortage.view", "عرض النواقص", PermissionSensitivity.Low),
        new("inventory.shortage.create", "تسجيل صنف ناقص", PermissionSensitivity.Low),
        new("inventory.shortage.manage", "تسوية النواقص", PermissionSensitivity.Medium),
        new("inventory.minimum-stock.manage", "تحديد حدود المخزون", PermissionSensitivity.Medium),
        new("inventory.purchase.receive", "ترحيل استلام مشتريات معتمد", PermissionSensitivity.High),
        new("inventory.purchase.return", "ترحيل مرتجع مشتريات معتمد", PermissionSensitivity.High),
        new("inventory.count.view", "عرض جرد المخزون", PermissionSensitivity.Medium),
        new("inventory.count.perform", "تنفيذ جرد", PermissionSensitivity.High),
        new("inventory.transfer.create", "تحويل بين المخازن", PermissionSensitivity.High),
        new("inventory.history.view", "عرض تاريخ المخزون", PermissionSensitivity.Medium),
        new("inventory.reconcile", "مراجعة وتسوية المخزون", PermissionSensitivity.High),
        new("inventory.stores.view", "عرض المخازن", PermissionSensitivity.Low),
        new("inventory.stores.manage", "إدارة المخازن", PermissionSensitivity.Medium),
        new("inventory.opening.prepare", "تجهيز رصيد البداية", PermissionSensitivity.High),
        new("inventory.opening.approve", "اعتماد رصيد البداية", PermissionSensitivity.Critical),
        new("inventory.cost.review", "مراجعة واعتماد تكلفة رصيد البداية", PermissionSensitivity.Critical),
        new("purchases.view", "عرض المشتريات", PermissionSensitivity.Low),
        new("purchases.create", "إنشاء فاتورة شراء", PermissionSensitivity.Medium),
        new("purchases.edit", "تعديل فاتورة شراء", PermissionSensitivity.Medium),
        new("purchases.cancel", "إلغاء فاتورة شراء قبل الترحيل", PermissionSensitivity.High),
        new("purchases.review", "مراجعة فاتورة شراء", PermissionSensitivity.Medium),
        new("purchases.approve", "اعتماد فاتورة شراء", PermissionSensitivity.High),
        new("purchases.receive", "استلام مشتريات وترحيلها للمخزون", PermissionSensitivity.High),
        new("purchases.post", "ترحيل فاتورة شراء", PermissionSensitivity.High),
        new("purchases.return", "مرتجع مشتريات", PermissionSensitivity.High),
        new("purchases.recovery", "إعادة محاولة ترحيل مشتريات متعثرة", PermissionSensitivity.High),
        new("purchases.audit.view", "عرض سجل المشتريات", PermissionSensitivity.High),
        new("purchases.financial.view", "عرض البيانات المالية للمورد", PermissionSensitivity.High),
        new("suppliers.view", "عرض الموردين", PermissionSensitivity.Low),
        new("suppliers.create", "إضافة مورد", PermissionSensitivity.Medium),
        new("suppliers.edit", "تعديل مورد", PermissionSensitivity.Medium),
        new("suppliers.associations.view", "عرض أصناف المورد", PermissionSensitivity.Low),
        new("suppliers.associations.edit", "إدارة أصناف المورد", PermissionSensitivity.Medium),
        new("sales.pos.access", "الوصول لنقطة البيع", PermissionSensitivity.Low),
        new("sales.create", "إنشاء فاتورة بيع", PermissionSensitivity.Low),
        new("sales.confirm", "تأكيد وإتمام البيع", PermissionSensitivity.Low),
        new("sales.recovery.resolve", "تحرير عملية بيع غير محسومة بعد المراجعة", PermissionSensitivity.High),
        new("sales.discount.standard", "خصم ضمن الحد المسموح", PermissionSensitivity.Low),
        new("sales.discount.privileged", "خصم استثنائي", PermissionSensitivity.High),
        new("sales.price.override", "تجاوز سعر البيع المعتمد", PermissionSensitivity.High),
        new("sales.cancel", "إلغاء فاتورة", PermissionSensitivity.High),
        new("sales.return", "مرتجع مبيعاتي", PermissionSensitivity.High),
        new("sales.return.others", "مرتجع مبيعات أي موظف", PermissionSensitivity.High),
        new("sales.receipt.reprint", "إعادة طباعة فاتورة", PermissionSensitivity.Medium),
        new("customers.view", "عرض العملاء", PermissionSensitivity.Low),
        new("customers.create", "إضافة عميل", PermissionSensitivity.Medium),
        new("customers.edit", "تعديل بيانات عميل", PermissionSensitivity.Medium),
        new("customers.contact.view", "عرض بيانات التواصل الخاصة", PermissionSensitivity.High),
        new("customers.financial.view", "عرض الرصيد والمعاملات المالية", PermissionSensitivity.High),
        new("customers.duplicates.review", "مراجعة التكرارات", PermissionSensitivity.Medium),
        new("cash.summary.view", "عرض ملخص مالي", PermissionSensitivity.High),
        new("cash.payment.record", "تسجيل دفعة", PermissionSensitivity.High),
        new("cash.payment.confirm", "تأكيد دفعة", PermissionSensitivity.High),
        new("cash.refund", "استرداد مبلغ", PermissionSensitivity.High),
        new("cash.movement.record", "تسجيل حركة نقدية", PermissionSensitivity.High),
        new("cash.owner-capital.manage", "تسجيل رأس مال المالك وسحوباته", PermissionSensitivity.High),
        new("cash.account.manage", "إدارة الحسابات المالية", PermissionSensitivity.Critical),
        new("cash.payment-fee.manage", "إدارة رسوم الدفع", PermissionSensitivity.High),
        new("cash.payment-fee.override", "تجاوز رسوم الدفع", PermissionSensitivity.High),
        new("cash.shift.open", "فتح وردية خزنة", PermissionSensitivity.High),
        new("cash.shift.review", "مراجعة فرق الوردية", PermissionSensitivity.High),
        new("cash.adjustment.approve", "اعتماد تسوية مالية", PermissionSensitivity.Critical),
        new("cash.balances.view", "عرض أرصدة العملاء والموردين", PermissionSensitivity.High),
        new("cash.reconcile", "مراجعة المطابقة المالية", PermissionSensitivity.High),
        new("cash.shift.close", "تقفيل الوردية", PermissionSensitivity.High),
        new("cash.expense.category.manage", "إدارة تصنيفات المصروفات", PermissionSensitivity.High),
        new("cash.expense.record", "تسجيل مصروف", PermissionSensitivity.High),
        new("cash.expense.post", "ترحيل مصروف", PermissionSensitivity.High),
        new("cash.expense.reverse", "عكس مصروف مرحل", PermissionSensitivity.Critical),
        new("cash.income.record", "تسجيل إيراد آخر", PermissionSensitivity.High),
        new("cash.income.post", "ترحيل إيراد آخر", PermissionSensitivity.High),
        new("cash.income.reverse", "عكس إيراد آخر", PermissionSensitivity.Critical),
        new("cash.recurring.manage", "إدارة تذكيرات المصروفات الدورية", PermissionSensitivity.Medium),
        new("reports.operational.view", "تقارير تشغيلية", PermissionSensitivity.Medium),
        new("reports.cost.view", "عرض تكلفة المخزون والربحية التشغيلية", PermissionSensitivity.Critical),
        new("reports.financial.view", "تقارير مالية", PermissionSensitivity.High),
        new("reports.employee.view", "تقارير نشاط الموظفين", PermissionSensitivity.High),
        new("reports.export.standard", "تصدير تقارير", PermissionSensitivity.Medium),
        new("reports.export.sensitive", "تصدير بيانات حساسة", PermissionSensitivity.Critical),
        new("reports.migration.view", "عرض تقارير الاستيراد", PermissionSensitivity.Medium),
        new("reports.owner-alerts.view", "عرض تنبيهات مالك الصيدلية", PermissionSensitivity.Critical),
        new("duplicates.review", "مراجعة الأصناف والعملاء والموردين المكررين", PermissionSensitivity.High),
        new("duplicates.merge", "دمج السجلات المكررة", PermissionSensitivity.Critical),
        new("legacy.staging.view", "عرض بيانات الاستيراد المرحلي", PermissionSensitivity.Medium),
        new("legacy.import.initiate", "بدء استيراد معتمد", PermissionSensitivity.Critical),
        new("legacy.rejects.review", "مراجعة السجلات المرفوضة", PermissionSensitivity.Medium),
        new("legacy.mappings.approve", "اعتماد تعيينات الاستيراد", PermissionSensitivity.Critical),
        new("legacy.cutover.authorize", "تخويل التحويل النهائي", PermissionSensitivity.Critical)
    ];

    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Roles = BuildRoles();

    public static Guid StableId(string value)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(value));
        return new Guid(bytes);
    }

    private static IReadOnlyDictionary<string, IReadOnlySet<string>> BuildRoles()
    {
        var all = Permissions.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);
        var roles = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["OWNER"] = all.Where(item => item != "legacy.cutover.authorize").ToHashSet(StringComparer.Ordinal),
            ["MANAGER"] = all.Except(["identity.permissions.assign", "settings.admin.manage", "legacy.import.initiate", "legacy.mappings.approve", "legacy.cutover.authorize", "reports.export.sensitive", "sales.return.others", "platform.acceptance.manage", "reports.owner-alerts.view", "duplicates.merge"]).ToHashSet(StringComparer.Ordinal),
            ["PHARMACIST"] = Set("products.catalog.view", "products.barcode.manage", "products.packaging.view", "products.packaging.history.view", "inventory.stock.view", "inventory.shortage.view", "inventory.shortage.create", "inventory.history.view", "sales.pos.access", "sales.create", "sales.confirm", "sales.discount.standard", "sales.return", "sales.receipt.reprint", "customers.view", "customers.create", "customers.financial.view", "cash.payment.record", "cash.shift.open", "cash.shift.close", "cash.expense.record", "cash.expense.post", "cash.refund", "reports.operational.view", "inventory.stores.view", "platform.status.view", "employees.list.view"),
            ["CASHIER"] = Set("sales.pos.access", "sales.create", "sales.confirm", "sales.discount.standard", "sales.return", "sales.receipt.reprint", "inventory.shortage.create", "customers.view", "customers.create", "customers.financial.view", "cash.payment.record", "cash.shift.open", "cash.shift.close", "cash.expense.record", "cash.expense.post", "cash.refund", "platform.status.view"),
            ["PURCHASING"] = Set("products.barcode.manage", "purchases.view", "purchases.create", "purchases.edit", "purchases.review", "purchases.cancel", "purchases.receive", "purchases.post", "purchases.return", "purchases.recovery", "purchases.audit.view", "purchases.financial.view", "suppliers.view", "suppliers.create", "suppliers.edit", "suppliers.associations.view", "suppliers.associations.edit", "products.catalog.view", "products.packaging.view", "products.packaging.history.view", "inventory.stock.view", "inventory.shortage.view", "inventory.shortage.create", "inventory.shortage.manage", "inventory.purchase.receive", "inventory.purchase.return", "reports.operational.view", "inventory.stores.view", "platform.status.view"),
            ["INVENTORY_CTRL"] = Set("products.barcode.manage", "inventory.stock.view", "inventory.stock.adjust", "inventory.shortage.view", "inventory.shortage.create", "inventory.shortage.manage", "inventory.minimum-stock.manage", "inventory.count.view", "inventory.count.perform", "inventory.transfer.create", "inventory.history.view", "inventory.reconcile", "inventory.stores.view", "inventory.stores.manage", "inventory.opening.prepare", "products.catalog.view", "products.packaging.view", "products.packaging.history.view", "reports.operational.view", "platform.status.view"),
            ["FINANCE"] = Set("cash.summary.view", "cash.payment.record", "cash.payment.confirm", "cash.refund", "cash.movement.record", "cash.owner-capital.manage", "cash.account.manage", "cash.payment-fee.manage", "cash.payment-fee.override", "cash.adjustment.approve", "cash.balances.view", "cash.reconcile", "cash.shift.open", "cash.shift.close", "cash.shift.review", "cash.expense.category.manage", "cash.expense.record", "cash.expense.post", "cash.expense.reverse", "cash.income.record", "cash.income.post", "cash.income.reverse", "cash.recurring.manage", "employees.salary.view", "employees.salary.pay", "employees.list.view", "reports.operational.view", "reports.financial.view", "reports.cost.view", "reports.employee.view", "reports.export.standard", "reports.export.sensitive", "customers.view", "customers.financial.view", "suppliers.view", "purchases.view", "purchases.financial.view", "products.catalog.view", "inventory.stock.view", "inventory.stores.view", "sales.receipt.reprint", "platform.status.view"),
            ["AUDITOR"] = Set("platform.status.view", "settings.profile.view", "identity.users.view", "identity.roles.view", "identity.permissions.view", "identity.sessions.view", "identity.audit.view", "employees.list.view", "employees.detail.view", "employees.sensitive.view", "products.catalog.view", "products.packaging.view", "products.packaging.history.view", "inventory.stock.view", "inventory.shortage.view", "inventory.count.view", "inventory.history.view", "purchases.view", "purchases.financial.view", "sales.receipt.reprint", "customers.view", "customers.contact.view", "customers.financial.view", "cash.summary.view", "cash.balances.view", "reports.operational.view", "reports.financial.view", "reports.cost.view", "reports.employee.view", "reports.export.standard", "reports.export.sensitive", "reports.migration.view", "inventory.stores.view", "suppliers.view", "duplicates.review", "legacy.staging.view", "legacy.rejects.review")
        };
        static IReadOnlySet<string> Set(params string[] values) => values.ToHashSet(StringComparer.Ordinal);
        return roles;
    }
}

public sealed class IdentityCatalogSeeder(PharmaCoreDbContext dbContext)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var existingPermissions = await dbContext.Permissions.ToDictionaryAsync(item => item.Code, StringComparer.Ordinal, cancellationToken);
        foreach (var item in IdentityCatalog.Permissions)
        {
            if (!existingPermissions.TryGetValue(item.Code, out var permission))
            {
                permission = new Permission { Id = IdentityCatalog.StableId($"permission:{item.Code}"), Code = item.Code, NameEn = item.Code, NameAr = item.NameAr, Module = item.Code.Split('.')[0], Sensitivity = item.Sensitivity, CreatedAtUtc = now, UpdatedAtUtc = now };
                dbContext.Permissions.Add(permission);
            }
            else
            {
                permission.NameAr = item.NameAr;
                permission.Module = item.Code.Split('.')[0];
                permission.Sensitivity = item.Sensitivity;
                permission.IsActive = true;
                permission.UpdatedAtUtc = now;
            }
        }
        // A permission removed from the catalog must stop granting access on
        // existing databases too: deactivate it (rows are kept for audit/FK
        // history; PermissionService already ignores inactive permissions,
        // including direct user overrides). Without this the seeder was
        // additive-only and a withdrawn permission lived forever.
        var catalogCodes = IdentityCatalog.Permissions.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);
        foreach (var stale in existingPermissions.Values.Where(item => !catalogCodes.Contains(item.Code) && item.IsActive))
        {
            stale.IsActive = false;
            stale.UpdatedAtUtc = now;
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        var permissions = await dbContext.Permissions.ToDictionaryAsync(item => item.Code, StringComparer.Ordinal, cancellationToken);
        var roleNames = new Dictionary<string, (string Ar, string En)>
        {
            ["OWNER"] = ("مالك الصيدلية", "Pharmacy Owner"), ["MANAGER"] = ("مدير الصيدلية", "Pharmacy Manager"), ["PHARMACIST"] = ("صيدلاني", "Pharmacist"), ["CASHIER"] = ("كاشير", "Cashier"), ["PURCHASING"] = ("مسؤول المشتريات", "Purchasing"), ["INVENTORY_CTRL"] = ("مراقب المخزون", "Inventory Controller"), ["FINANCE"] = ("محاسب", "Finance"), ["AUDITOR"] = ("مراجع حسابات", "Auditor")
        };
        var existingRoles = await dbContext.Roles.ToDictionaryAsync(item => item.Code, StringComparer.Ordinal, cancellationToken);
        foreach (var item in IdentityCatalog.Roles)
        {
            var names = roleNames[item.Key];
            if (!existingRoles.TryGetValue(item.Key, out var role))
            {
                role = new Role { Id = IdentityCatalog.StableId($"role:{item.Key}"), Code = item.Key, NameAr = names.Ar, NameEn = names.En, IsSystemRole = true, IsActive = true, CreatedAtUtc = now, UpdatedAtUtc = now };
                dbContext.Roles.Add(role);
            }
            else
            {
                role.NameAr = names.Ar; role.NameEn = names.En; role.IsSystemRole = true; role.IsActive = true; role.UpdatedAtUtc = now;
            }
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        existingRoles = await dbContext.Roles.ToDictionaryAsync(item => item.Code, StringComparer.Ordinal, cancellationToken);
        foreach (var roleDefinition in IdentityCatalog.Roles)
        {
            var role = existingRoles[roleDefinition.Key];
            // System roles are catalog-owned (there is no role-editing API), so
            // reconcile them exactly: add what the catalog grants AND remove
            // what it no longer grants. The previous additive-only seeding
            // meant e.g. a MANAGER who once received sales.return.others kept
            // it forever after the catalog withdrew it. Custom (non-catalog)
            // roles and explicit per-user overrides are not touched here;
            // those remain an owner review item in the operations runbook.
            var desiredIds = roleDefinition.Value.Select(code => permissions[code].Id).ToHashSet();
            var currentLinks = await dbContext.RolePermissions.Where(item => item.RoleId == role.Id).ToListAsync(cancellationToken);
            var currentIds = currentLinks.Select(item => item.PermissionId).ToHashSet();
            foreach (var staleLink in currentLinks.Where(item => !desiredIds.Contains(item.PermissionId)))
                dbContext.RolePermissions.Remove(staleLink);
            foreach (var permissionId in desiredIds.Where(id => !currentIds.Contains(id)))
                dbContext.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permissionId, GrantedAtUtc = now });
        }
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
