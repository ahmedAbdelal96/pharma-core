using __RootNamespace__.Common.Audit;
using __RootNamespace__.Common.Errors;
using __RootNamespace__.Common.Pagination;
using __RootNamespace__.Modules.__Names__;
using __RootNamespace__.Modules.__Names__.Dtos;
using __RootNamespace__.Modules.__Names__.Entities;
using __RootNamespace__.Modules.__Names__.Repositories;
using __RootNamespace__.Modules.__Names__.Services;
using __RootNamespace__.Tests.TestSupport;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace __RootNamespace__.Tests.Modules.__Names__;

public class __Names__ServiceTests
{
    private readonly Guid _actor = Guid.NewGuid();
    private readonly MemoryAuditWriter _audit = new();
    private readonly __Names__Service _service;

    public __Names__ServiceTests()
    {
        var auditService = new AuditService(_audit, new FakeUser(_actor), new HttpContextAccessor(), NullLogger<AuditService>.Instance);
        _service = new __Names__Service(new __Names__Repository(), auditService);
    }

    private static Create__Name__Request NewRequest(string code = "AB-1") => new() { Name = "First", Code = code };

    [Fact]
    public async Task Create_makes_a_draft_with_version_1()
    {
        var created = await _service.CreateAsync(NewRequest(), _actor, CancellationToken.None);
        Assert.Equal(__Name__Status.Draft, created.Status);
        Assert.Equal(1, created.Version);
        Assert.Equal(_actor, created.CreatedBy);
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_code_with_the_module_error_code()
    {
        await _service.CreateAsync(NewRequest(), _actor, CancellationToken.None);
        var error = await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(NewRequest(), _actor, CancellationToken.None));
        Assert.Equal(__Name__ErrorCodes.CodeTaken, error.Code);
    }

    [Fact]
    public async Task Update_bumps_the_version_leaves_omitted_fields_and_audits_the_changes()
    {
        var created = await _service.CreateAsync(new Create__Name__Request { Name = "First", Code = "AB-1", Description = "keep me" }, _actor, CancellationToken.None);
        var updated = await _service.UpdateAsync(created.Id, new Update__Name__Request { Name = "Renamed", Version = 1 }, _actor, CancellationToken.None);

        Assert.Equal(2, updated.Version);
        Assert.Equal("keep me", updated.Description);
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal("Renamed", entry.Changes!["name"].To);
    }

    [Fact]
    public async Task Update_with_a_stale_version_is_a_version_conflict()
    {
        var created = await _service.CreateAsync(NewRequest(), _actor, CancellationToken.None);
        await _service.UpdateAsync(created.Id, new Update__Name__Request { Name = "A", Version = 1 }, _actor, CancellationToken.None);
        var error = await Assert.ThrowsAsync<VersionConflictException>(
            () => _service.UpdateAsync(created.Id, new Update__Name__Request { Name = "B", Version = 1 }, _actor, CancellationToken.None));
        Assert.Equal(ErrorCodes.VersionConflict, error.Code);
    }

    [Fact]
    public async Task Archived_records_are_read_only_unless_the_status_changes()
    {
        var created = await _service.CreateAsync(NewRequest(), _actor, CancellationToken.None);
        var archived = await _service.UpdateAsync(created.Id, new Update__Name__Request { Status = __Name__Status.Archived, Version = 1 }, _actor, CancellationToken.None);
        var error = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.UpdateAsync(created.Id, new Update__Name__Request { Name = "X", Version = archived.Version }, _actor, CancellationToken.None));
        Assert.Equal(__Name__ErrorCodes.NotEditable, error.Code);
    }

    [Fact]
    public async Task Active_records_cannot_be_deleted()
    {
        var created = await _service.CreateAsync(NewRequest(), _actor, CancellationToken.None);
        await _service.UpdateAsync(created.Id, new Update__Name__Request { Status = __Name__Status.Active, Version = 1 }, _actor, CancellationToken.None);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _service.DeleteAsync(created.Id, _actor, CancellationToken.None));
    }

    [Fact]
    public async Task List_paginates_with_consistent_meta_and_rejects_unknown_sort_keys()
    {
        for (var i = 1; i <= 5; i++) await _service.CreateAsync(new Create__Name__Request { Name = $"Item {i}", Code = $"CODE-{i}" }, _actor, CancellationToken.None);

        var page = await _service.FindAllAsync(new Query__Names__Request { Page = 2, PageSize = 2, SortBy = "name", SortOrder = SortOrder.Asc }, CancellationToken.None);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(new PageMeta(2, 2, 5, 3, true, true), page.Meta);

        await Assert.ThrowsAsync<InvalidInputException>(
            () => _service.FindAllAsync(new Query__Names__Request { SortBy = "passwordHash" }, CancellationToken.None));
    }
}
