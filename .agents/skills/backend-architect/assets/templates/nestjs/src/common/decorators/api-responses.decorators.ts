import { applyDecorators, Type } from '@nestjs/common';
import {
  ApiBadRequestResponse,
  ApiConflictResponse,
  ApiExtraModels,
  ApiForbiddenResponse,
  ApiInternalServerErrorResponse,
  ApiNotFoundResponse,
  ApiOkResponse,
  ApiResponse,
  ApiTooManyRequestsResponse,
  ApiUnauthorizedResponse,
  ApiUnprocessableEntityResponse,
  getSchemaPath,
} from '@nestjs/swagger';
import { CursorMetaDto, PageMetaDto } from '../dto/pagination.dto';
import { ProblemDetailsDto } from '../dto/problem-details.dto';

/** Documents the standard error responses once per controller instead of repeating them. */
export const ApiStandardErrors = () =>
  applyDecorators(
    ApiExtraModels(ProblemDetailsDto),
    ApiBadRequestResponse({ type: ProblemDetailsDto, description: 'VALIDATION_FAILED: invalid input (see errors[])' }),
    ApiUnauthorizedResponse({ type: ProblemDetailsDto, description: 'UNAUTHENTICATED: missing or invalid token' }),
    ApiForbiddenResponse({ type: ProblemDetailsDto, description: 'FORBIDDEN: missing permission' }),
    ApiNotFoundResponse({ type: ProblemDetailsDto, description: 'NOT_FOUND' }),
    ApiConflictResponse({ type: ProblemDetailsDto, description: 'CONFLICT / VERSION_CONFLICT / duplicate value' }),
    ApiUnprocessableEntityResponse({ type: ProblemDetailsDto, description: 'BUSINESS_RULE_VIOLATION' }),
    ApiTooManyRequestsResponse({ type: ProblemDetailsDto, description: 'RATE_LIMITED' }),
    ApiInternalServerErrorResponse({ type: ProblemDetailsDto, description: 'INTERNAL_ERROR (use traceId when reporting)' }),
  );

/** Documents the `{ data: Model }` envelope that the response interceptor produces. */
export const ApiDataResponse = <TModel extends Type<unknown>>(
  model: TModel,
  options: { status?: number; isArray?: boolean; description?: string } = {},
) =>
  applyDecorators(
    ApiExtraModels(model),
    ApiResponse({
      status: options.status ?? 200,
      description: options.description,
      schema: {
        type: 'object',
        required: ['data'],
        properties: {
          data: options.isArray
            ? { type: 'array', items: { $ref: getSchemaPath(model) } }
            : { $ref: getSchemaPath(model) },
        },
      },
    }),
  );

/** Documents `{ data: Model[], meta: PageMeta }` for offset-paginated lists. */
export const ApiPaginatedResponse = <TModel extends Type<unknown>>(model: TModel) =>
  applyDecorators(
    ApiExtraModels(PageMetaDto, model),
    ApiOkResponse({
      schema: {
        type: 'object',
        required: ['data', 'meta'],
        properties: {
          data: { type: 'array', items: { $ref: getSchemaPath(model) } },
          meta: { $ref: getSchemaPath(PageMetaDto) },
        },
      },
    }),
  );

/** Documents `{ data: Model[], meta: CursorMeta }` for keyset-paginated lists. */
export const ApiCursorPaginatedResponse = <TModel extends Type<unknown>>(model: TModel) =>
  applyDecorators(
    ApiExtraModels(CursorMetaDto, model),
    ApiOkResponse({
      schema: {
        type: 'object',
        required: ['data', 'meta'],
        properties: {
          data: { type: 'array', items: { $ref: getSchemaPath(model) } },
          meta: { $ref: getSchemaPath(CursorMetaDto) },
        },
      },
    }),
  );
