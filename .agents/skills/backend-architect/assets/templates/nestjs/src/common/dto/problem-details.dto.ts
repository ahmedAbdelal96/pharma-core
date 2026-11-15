import { ApiProperty, ApiPropertyOptional } from '@nestjs/swagger';

export class FieldErrorDto {
  @ApiProperty({ example: 'name' }) field!: string;
  @ApiProperty({ example: 'isNotEmpty' }) code!: string;
  @ApiProperty({ example: 'name should not be empty' }) message!: string;
}

/** Error response shape (RFC 9457 problem details + stable `code` + `traceId`). */
export class ProblemDetailsDto {
  @ApiProperty({ example: 'about:blank' }) type!: string;
  @ApiProperty({ example: 'Conflict' }) title!: string;
  @ApiProperty({ example: 409 }) status!: number;
  @ApiProperty({ example: 'PRODUCT_CODE_TAKEN', description: 'Stable machine-readable code. Clients translate by this.' })
  code!: string;
  @ApiProperty({ example: "Product code 'A-1' is already in use" }) detail!: string;
  @ApiProperty({ example: '/api/v1/products' }) instance!: string;
  @ApiProperty({ description: 'Correlates the response with server logs (x-request-id).' }) traceId!: string;
  @ApiProperty() timestamp!: string;
  @ApiPropertyOptional({ type: [FieldErrorDto] }) errors?: FieldErrorDto[];
  @ApiPropertyOptional({ type: 'object', additionalProperties: true }) details?: Record<string, unknown>;
}
