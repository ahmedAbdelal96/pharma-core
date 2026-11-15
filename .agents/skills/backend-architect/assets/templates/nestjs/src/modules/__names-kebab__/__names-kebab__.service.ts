import { Injectable } from '@nestjs/common';
import {
  AuditService,
  BusinessRuleError,
  computeChanges,
  ConflictError,
  NotFoundError,
  Page,
  VersionConflictError,
} from '../../common';
import { Create__Name__Dto } from './dto/create-__name-kebab__.dto';
import { Query__Names__Dto } from './dto/query-__names-kebab__.dto';
import { Update__Name__Dto } from './dto/update-__name-kebab__.dto';
import { __Name__ } from './entities/__name-kebab__.entity';
import { __Name__ErrorCode } from './__names-kebab__.errors';
import { __Names__Repository } from './__names-kebab__.repository';

/**
 * Business rules live HERE: validation that needs data, state transitions, uniqueness, orchestration,
 * transactions. No HTTP types (Request/Response) and no query code. Methods receive the acting user id
 * explicitly, which keeps them easy to test and to call from jobs or other modules.
 */
@Injectable()
export class __Names__Service {
  constructor(
    private readonly repository: __Names__Repository,
    private readonly audit: AuditService,
  ) {}

  findAll(query: Query__Names__Dto): Promise<Page<__Name__>> {
    return this.repository.findPage(query);
  }

  async findOne(id: string): Promise<__Name__> {
    const record = await this.repository.findById(id);
    if (!record) throw new NotFoundError('__Name__', id);
    return record;
  }

  async create(dto: Create__Name__Dto, actorId: string): Promise<__Name__> {
    // Friendly pre-check for a clear error. The unique index remains the real guard against races.
    if (await this.repository.findByCode(dto.code)) {
      throw new ConflictError(`__Name__ code '${dto.code}' is already in use`, __Name__ErrorCode.CODE_TAKEN, { field: 'code' });
    }
    return this.repository.insert({ name: dto.name, code: dto.code, description: dto.description ?? null, createdBy: actorId });
  }

  async update(id: string, dto: Update__Name__Dto, actorId: string): Promise<__Name__> {
    const current = await this.findOne(id);

    // RULE: archived records are read-only; they must be restored by changing status explicitly.
    if (current.status === 'archived' && dto.status === undefined) {
      throw new BusinessRuleError('Archived records cannot be edited', __Name__ErrorCode.NOT_EDITABLE, { id });
    }

    const { version, ...fields } = dto;
    const updated = await this.repository.update(id, version, { ...fields, updatedBy: actorId });
    // No row matched although the record exists => someone else changed it after the client read it.
    if (!updated) throw new VersionConflictError('__Name__', id);

    await this.audit.record({
      action: '__name-kebab__.update',
      entity: '__name-kebab__',
      entityId: id,
      changes: computeChanges({ ...current }, { ...updated }),
    });
    return updated;
  }

  async remove(id: string, actorId: string): Promise<void> {
    const current = await this.findOne(id);
    if (current.status === 'active') {
      throw new BusinessRuleError('Active records must be archived before deletion', __Name__ErrorCode.NOT_EDITABLE, { id });
    }
    await this.repository.softDelete(id, actorId);
  }
}
