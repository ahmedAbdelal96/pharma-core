import { ApiProperty, ApiPropertyOptional, OmitType, PartialType } from '@nestjs/swagger';
import { IsIn, IsInt, IsOptional, Min } from 'class-validator';
import { __NAME___STATUSES, __Name__Status } from '../entities/__name-kebab__.entity';
import { Create__Name__Dto } from './create-__name-kebab__.dto';

/** `code` is immutable (it is referenced elsewhere), so it is omitted from updates. */
export class Update__Name__Dto extends PartialType(OmitType(Create__Name__Dto, ['code'] as const)) {
  @ApiPropertyOptional({ enum: __NAME___STATUSES })
  @IsOptional()
  @IsIn(__NAME___STATUSES)
  status?: __Name__Status;

  @ApiProperty({ description: 'The version the client last read. A mismatch returns 409 VERSION_CONFLICT.', minimum: 1 })
  @IsInt()
  @Min(1)
  version!: number;
}
