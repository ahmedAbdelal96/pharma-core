import { ApiProperty } from '@nestjs/swagger';
import { __NAME___STATUSES, __Name__, __Name__Status } from '../entities/__name-kebab__.entity';

/**
 * What the API exposes. Fields are listed explicitly so adding a column to the table can never leak it
 * to clients by accident (no spreading the entity).
 */
export class __Name__ResponseDto {
  @ApiProperty({ format: 'uuid' }) id!: string;
  @ApiProperty() name!: string;
  @ApiProperty() code!: string;
  @ApiProperty({ nullable: true, type: String }) description!: string | null;
  @ApiProperty({ enum: __NAME___STATUSES }) status!: __Name__Status;
  @ApiProperty({ description: 'Send back on update for optimistic concurrency.' }) version!: number;
  @ApiProperty() createdAt!: string;
  @ApiProperty() updatedAt!: string;

  static from(record: __Name__): __Name__ResponseDto {
    const dto = new __Name__ResponseDto();
    dto.id = record.id;
    dto.name = record.name;
    dto.code = record.code;
    dto.description = record.description;
    dto.status = record.status;
    dto.version = record.version;
    dto.createdAt = record.createdAt.toISOString();
    dto.updatedAt = record.updatedAt.toISOString();
    return dto;
  }
}
