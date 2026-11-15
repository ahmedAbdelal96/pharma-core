import { AuditService, Page } from '../../../common';
import { Query__Names__Dto } from '../dto/query-__names-kebab__.dto';
import { __Name__ErrorCode } from '../__names-kebab__.errors';
import { __Names__Repository } from '../__names-kebab__.repository';
import { __Names__Service } from '../__names-kebab__.service';

const actor = '11111111-1111-4111-8111-111111111111';

/** Hand-rolled recorder instead of jest.fn(): the spec runs unchanged under Jest or Vitest. */
function build() {
  const recorded: Array<Record<string, unknown>> = [];
  const audit = {
    record: async (entry: Record<string, unknown>): Promise<void> => {
      recorded.push(entry);
    },
  } as unknown as AuditService;
  const service = new __Names__Service(new __Names__Repository(), audit);
  return { service, recorded };
}

function query(partial: Partial<Query__Names__Dto> = {}): Query__Names__Dto {
  return Object.assign(new Query__Names__Dto(), partial);
}

describe('__Names__Service', () => {
  it('creates a draft record with version 1', async () => {
    const { service } = build();
    const created = await service.create({ name: 'First', code: 'AB-1' }, actor);
    expect(created).toMatchObject({ name: 'First', code: 'AB-1', status: 'draft', version: 1, createdBy: actor });
  });

  it('rejects a duplicate code with the module error code', async () => {
    const { service } = build();
    await service.create({ name: 'First', code: 'AB-1' }, actor);
    await expect(service.create({ name: 'Second', code: 'AB-1' }, actor)).rejects.toMatchObject({
      code: __Name__ErrorCode.CODE_TAKEN,
      status: 409,
    });
  });

  it('updates with the current version, bumps it and audits the field changes', async () => {
    const { service, recorded } = build();
    const created = await service.create({ name: 'First', code: 'AB-1' }, actor);
    const updated = await service.update(created.id, { name: 'Renamed', version: created.version }, actor);
    expect(updated.version).toBe(2);
    expect(recorded).toHaveLength(1);
    expect(recorded[0]).toMatchObject({ action: '__name-kebab__.update', changes: { name: { from: 'First', to: 'Renamed' } } });
  });

  it('leaves omitted fields untouched on a partial update (undefined is not "clear")', async () => {
    const { service } = build();
    const created = await service.create({ name: 'First', code: 'AB-1', description: 'keep me' }, actor);
    const updated = await service.update(created.id, { name: 'Renamed', status: undefined, description: undefined, version: 1 }, actor);
    expect(updated).toMatchObject({ name: 'Renamed', status: 'draft', description: 'keep me' });
  });

  it('detects a stale version (optimistic concurrency)', async () => {
    const { service } = build();
    const created = await service.create({ name: 'First', code: 'AB-1' }, actor);
    await service.update(created.id, { name: 'A', version: 1 }, actor);
    await expect(service.update(created.id, { name: 'B', version: 1 }, actor)).rejects.toMatchObject({ code: 'VERSION_CONFLICT' });
  });

  it('keeps archived records read-only unless the status changes', async () => {
    const { service } = build();
    const created = await service.create({ name: 'First', code: 'AB-1' }, actor);
    const archived = await service.update(created.id, { status: 'archived', version: 1 }, actor);
    await expect(service.update(created.id, { name: 'X', version: archived.version }, actor)).rejects.toMatchObject({
      code: __Name__ErrorCode.NOT_EDITABLE,
    });
  });

  it('refuses to delete an active record', async () => {
    const { service } = build();
    const created = await service.create({ name: 'First', code: 'AB-1' }, actor);
    await service.update(created.id, { status: 'active', version: 1 }, actor);
    await expect(service.remove(created.id, actor)).rejects.toMatchObject({ status: 422 });
  });

  it('paginates with consistent meta and rejects an unknown sort key', async () => {
    const { service } = build();
    for (let i = 1; i <= 5; i++) await service.create({ name: `Item ${i}`, code: `CODE-${i}` }, actor);
    const page: Page<unknown> = await service.findAll(query({ page: 2, pageSize: 2, sortBy: 'name', sortOrder: 'asc' }));
    expect(page.items).toHaveLength(2);
    expect(page.meta).toMatchObject({ page: 2, pageSize: 2, totalItems: 5, totalPages: 3, hasNext: true, hasPrevious: true });
    await expect(service.findAll(query({ sortBy: 'passwordHash' }))).rejects.toMatchObject({ code: 'VALIDATION_FAILED' });
  });
});
