import { ApiProperty, ApiPropertyOptional } from '@nestjs/swagger';
import { Transform, Type } from 'class-transformer';
import { IsIn, IsInt, IsOptional, IsString, Max, MaxLength, Min } from 'class-validator';

export const DEFAULT_PAGE_SIZE = 20;
/** Hard cap. Large pages hurt latency and memory; exports should use a dedicated async job. */
export const MAX_PAGE_SIZE = 100;

/**
 * The ONE query contract for every list endpoint (offset pagination).
 * Module query DTOs extend this and add their own whitelisted filters.
 */
export class PaginationQueryDto {
  @ApiPropertyOptional({ minimum: 1, default: 1 })
  @Type(() => Number)
  @IsInt()
  @Min(1)
  page: number = 1;

  @ApiPropertyOptional({ minimum: 1, maximum: MAX_PAGE_SIZE, default: DEFAULT_PAGE_SIZE })
  @Type(() => Number)
  @IsInt()
  @Min(1)
  @Max(MAX_PAGE_SIZE)
  pageSize: number = DEFAULT_PAGE_SIZE;

  @ApiPropertyOptional({ description: 'Free-text search (module decides which fields).', maxLength: 100 })
  @IsOptional()
  @Transform(({ value }: { value: unknown }) => (typeof value === 'string' ? value.trim() : value))
  @IsString()
  @MaxLength(100)
  search?: string;

  @ApiPropertyOptional({ description: 'Public sort key. Validated against a whitelist per module.' })
  @IsOptional()
  @IsString()
  @MaxLength(50)
  sortBy?: string;

  @ApiPropertyOptional({ enum: ['asc', 'desc'], default: 'desc' })
  @IsOptional()
  @IsIn(['asc', 'desc'])
  sortOrder: 'asc' | 'desc' = 'desc';

  get offset(): number {
    return (this.page - 1) * this.pageSize;
  }
}

/** Keyset (cursor) pagination for very large or infinite-scroll feeds. */
export class CursorQueryDto {
  @ApiPropertyOptional({ description: 'Opaque cursor from the previous response.' })
  @IsOptional()
  @IsString()
  @MaxLength(500)
  cursor?: string;

  @ApiPropertyOptional({ minimum: 1, maximum: MAX_PAGE_SIZE, default: DEFAULT_PAGE_SIZE })
  @Type(() => Number)
  @IsInt()
  @Min(1)
  @Max(MAX_PAGE_SIZE)
  limit: number = DEFAULT_PAGE_SIZE;
}

export class PageMetaDto {
  @ApiProperty() page!: number;
  @ApiProperty() pageSize!: number;
  @ApiProperty() totalItems!: number;
  @ApiProperty() totalPages!: number;
  @ApiProperty() hasNext!: boolean;
  @ApiProperty() hasPrevious!: boolean;
}

export class CursorMetaDto {
  @ApiProperty() limit!: number;
  @ApiProperty({ nullable: true, type: String }) nextCursor!: string | null;
  @ApiProperty() hasNext!: boolean;
}

export type PageMeta = PageMetaDto;
export type CursorMeta = CursorMetaDto;

/** Result of an offset-paginated query. The response interceptor turns it into `{ data, meta }`. */
export class Page<T> {
  constructor(
    readonly items: T[],
    readonly meta: PageMeta,
  ) {}

  static from<T>(items: T[], totalItems: number, query: { page: number; pageSize: number }): Page<T> {
    const totalPages = Math.max(1, Math.ceil(totalItems / query.pageSize));
    return new Page(items, {
      page: query.page,
      pageSize: query.pageSize,
      totalItems,
      totalPages,
      hasNext: query.page < totalPages,
      hasPrevious: query.page > 1,
    });
  }

  map<U>(fn: (item: T) => U): Page<U> {
    return new Page(this.items.map(fn), this.meta);
  }
}

/** Result of a keyset-paginated query. */
export class CursorPage<T> {
  constructor(
    readonly items: T[],
    readonly meta: CursorMeta,
  ) {}

  /** Pass `limit + 1` rows fetched; this trims the extra row and derives hasNext. */
  static from<T>(rowsPlusOne: T[], limit: number, cursorOf: (last: T) => string): CursorPage<T> {
    const hasNext = rowsPlusOne.length > limit;
    const items = hasNext ? rowsPlusOne.slice(0, limit) : rowsPlusOne;
    const last = items[items.length - 1];
    return new CursorPage(items, { limit, hasNext, nextCursor: hasNext && last !== undefined ? cursorOf(last) : null });
  }

  map<U>(fn: (item: T) => U): CursorPage<U> {
    return new CursorPage(this.items.map(fn), this.meta);
  }
}
