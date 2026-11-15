import { ApiProperty, ApiPropertyOptional } from '@nestjs/swagger';
import { Transform } from 'class-transformer';
import { IsNotEmpty, IsOptional, IsString, Matches, MaxLength } from 'class-validator';

const trim = ({ value }: { value: unknown }): unknown => (typeof value === 'string' ? value.trim() : value);

export class Create__Name__Dto {
  @ApiProperty({ maxLength: 120, example: 'Standard item' })
  @Transform(trim)
  @IsString()
  @IsNotEmpty()
  @MaxLength(120)
  name!: string;

  @ApiProperty({ example: 'ITEM-001', description: 'Unique business code: A-Z, 0-9 and dashes.' })
  @Transform(trim)
  @IsString()
  @Matches(/^[A-Z0-9-]{2,32}$/, { message: 'code must be 2-32 characters: A-Z, 0-9 or "-"' })
  code!: string;

  @ApiPropertyOptional({ maxLength: 1000, nullable: true })
  @IsOptional()
  @Transform(trim)
  @IsString()
  @MaxLength(1000)
  description?: string;
}
