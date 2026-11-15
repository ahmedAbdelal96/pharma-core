import { ApiPropertyOptional } from '@nestjs/swagger';
import { IsIn, IsOptional } from 'class-validator';
import { PaginationQueryDto } from '../../../common';
import { __NAME___STATUSES, __Name__Status } from '../entities/__name-kebab__.entity';

/** Pagination + this module's WHITELISTED filters. Never accept arbitrary column filters from the client. */
export class Query__Names__Dto extends PaginationQueryDto {
  @ApiPropertyOptional({ enum: __NAME___STATUSES })
  @IsOptional()
  @IsIn(__NAME___STATUSES)
  status?: __Name__Status;
}
