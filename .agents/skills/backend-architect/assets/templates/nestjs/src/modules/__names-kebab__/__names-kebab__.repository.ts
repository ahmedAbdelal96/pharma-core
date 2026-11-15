import { randomUUID } from 'node:crypto';
import { Injectable } from '@nestjs/common';
import { Page, resolveSort } from '../../common';
import { __Name__, __Name__Status } from './entities/__name-kebab__.entity';
import { Query__Names__Dto } from './dto/query-__names-kebab__.dto';

/** Public sort keys -> real columns. Anything else is rejected with 400. */
const SORTABLE = { createdAt: 'createdAt', name: 'name', code: 'code', status: 'status' } as const;

export interface New__Name__ {
  name: string;
  code: string;
  description: string | null;
  createdBy: string;
}

export interface __Name__Patch {
  name?: string;
  description?: string | null;
  status?: __Name__Status;
  updatedBy: string;
}

/**
 * SCAFFOLD:IN_MEMORY - this storage exists so the module runs and its tests pass on day one.
 * Replace the BODIES with your ORM/SQL (keep the signatures and the contract each method documents),
 * then delete this banner. The repository is the ONLY layer that knows how data is stored:
 * services never see query builders, SQL or ORM types.
 */
@Injectable()
export class __Names__Repository {
  private readonly rows = new Map<string, __Name__>();

  /** SELECT ... WHERE id = $1 AND deleted_at IS NULL */
  async findById(id: string): Promise<__Name__ | null> {
    const row = this.rows.get(id);
    return row && !row.deletedAt ? { ...row } : null;
  }

  /** SELECT ... WHERE code = $1 AND deleted_at IS NULL (backed by a partial unique index). */
  async findByCode(code: string): Promise<__Name__ | null> {
    for (const row of this.rows.values()) if (row.code === code && !row.deletedAt) return { ...row };
    return null;
  }

  /**
   * Paginated list. Contract: WHERE built only from whitelisted filters, ORDER BY from SORTABLE plus
   * `id` as a tie-breaker, LIMIT/OFFSET from the query, total from a COUNT with the same WHERE.
   */
  async findPage(query: Query__Names__Dto): Promise<Page<__Name__>> {
    const sort = resolveSort(query.sortBy, query.sortOrder, SORTABLE, 'createdAt');
    const search = query.search?.toLowerCase();
    const filtered = [...this.rows.values()].filter(
      (row) =>
        !row.deletedAt &&
        (!query.status || row.status === query.status) &&
        (!search || row.name.toLowerCase().includes(search) || row.code.toLowerCase().includes(search)),
    );
    const key = sort.column as keyof __Name__;
    const factor = sort.direction === 'asc' ? 1 : -1;
    filtered.sort((a, b) => {
      const left = a[key] as string | number | Date | null;
      const right = b[key] as string | number | Date | null;
      if (left === right) return a.id.localeCompare(b.id);
      return (left! < right! ? -1 : 1) * factor;
    });
    const items = filtered.slice(query.offset, query.offset + query.pageSize).map((row) => ({ ...row }));
    return Page.from(items, filtered.length, query);
  }

  /** INSERT ... RETURNING *  (version = 1). A unique violation surfaces as 409 DUPLICATE_VALUE via the filter. */
  async insert(data: New__Name__): Promise<__Name__> {
    const now = new Date();
    const row: __Name__ = {
      id: randomUUID(),
      name: data.name,
      code: data.code,
      description: data.description,
      status: 'draft',
      version: 1,
      createdAt: now,
      updatedAt: now,
      createdBy: data.createdBy,
      updatedBy: data.createdBy,
      deletedAt: null,
    };
    this.rows.set(row.id, row);
    return { ...row };
  }

  /**
   * Optimistic update: UPDATE ... SET ..., version = version + 1 WHERE id = $1 AND version = $2 AND deleted_at IS NULL
   * RETURNING *. Returns null when no row matched (wrong id OR stale version); the service tells them apart.
   */
  async update(id: string, expectedVersion: number, patch: __Name__Patch): Promise<__Name__ | null> {
    const row = this.rows.get(id);
    if (!row || row.deletedAt || row.version !== expectedVersion) return null;
    const { updatedBy, ...fields } = patch;
    // PATCH semantics: `undefined` means "not provided" and must never overwrite a stored value
    // (DTO instances can carry own `undefined` properties); use `null` to clear a nullable field.
    const provided = Object.fromEntries(Object.entries(fields).filter(([, value]) => value !== undefined));
    Object.assign(row, provided, { updatedBy, updatedAt: new Date(), version: row.version + 1 });
    return { ...row };
  }

  /** UPDATE ... SET deleted_at = now(), updated_by = $2 WHERE id = $1 AND deleted_at IS NULL. Returns true if a row changed. */
  async softDelete(id: string, deletedBy: string): Promise<boolean> {
    const row = this.rows.get(id);
    if (!row || row.deletedAt) return false;
    row.deletedAt = new Date();
    row.updatedBy = deletedBy;
    return true;
  }
}
