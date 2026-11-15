import {
  Body,
  Controller,
  Delete,
  Get,
  HttpCode,
  HttpStatus,
  Param,
  ParseUUIDPipe,
  Patch,
  Post,
  Query,
} from '@nestjs/common';
import { ApiBearerAuth, ApiOperation, ApiTags } from '@nestjs/swagger';
import {
  ApiDataResponse,
  ApiPaginatedResponse,
  ApiStandardErrors,
  Audit,
  CurrentUser,
  Page,
  Permissions,
} from '../../common';
import { Create__Name__Dto } from './dto/create-__name-kebab__.dto';
import { Query__Names__Dto } from './dto/query-__names-kebab__.dto';
import { Update__Name__Dto } from './dto/update-__name-kebab__.dto';
import { __Name__ResponseDto } from './dto/__name-kebab__-response.dto';
import { __Name__Permission } from './__names-kebab__.permissions';
import { __Names__Service } from './__names-kebab__.service';

/**
 * HTTP only: parse/validate input (DTOs), declare access policy, call ONE service method, map to a
 * response DTO. No business rules, no data access. Every handler declares its policy explicitly.
 */
@ApiTags('__Names__')
@ApiBearerAuth()
@ApiStandardErrors()
@Controller({ path: '__names-kebab__', version: '1' })
export class __Names__Controller {
  constructor(private readonly service: __Names__Service) {}

  @Get()
  @Permissions(__Name__Permission.READ)
  @ApiOperation({ summary: 'List __names__ (paginated, filterable, sortable)' })
  @ApiPaginatedResponse(__Name__ResponseDto)
  async findAll(@Query() query: Query__Names__Dto): Promise<Page<__Name__ResponseDto>> {
    return (await this.service.findAll(query)).map(__Name__ResponseDto.from);
  }

  @Get(':id')
  @Permissions(__Name__Permission.READ)
  @ApiOperation({ summary: 'Get one __name__ by id' })
  @ApiDataResponse(__Name__ResponseDto)
  async findOne(@Param('id', ParseUUIDPipe) id: string): Promise<__Name__ResponseDto> {
    return __Name__ResponseDto.from(await this.service.findOne(id));
  }

  @Post()
  @Permissions(__Name__Permission.CREATE)
  @Audit({ action: '__name-kebab__.create', entity: '__name-kebab__' })
  @ApiOperation({ summary: 'Create a __name__' })
  @ApiDataResponse(__Name__ResponseDto, { status: HttpStatus.CREATED })
  async create(@Body() dto: Create__Name__Dto, @CurrentUser('id') userId: string): Promise<__Name__ResponseDto> {
    return __Name__ResponseDto.from(await this.service.create(dto, userId));
  }

  /** Audited inside the service (it records before/after changes), so no @Audit here. */
  @Patch(':id')
  @Permissions(__Name__Permission.UPDATE)
  @ApiOperation({ summary: 'Update a __name__ (send the current `version`)' })
  @ApiDataResponse(__Name__ResponseDto)
  async update(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: Update__Name__Dto,
    @CurrentUser('id') userId: string,
  ): Promise<__Name__ResponseDto> {
    return __Name__ResponseDto.from(await this.service.update(id, dto, userId));
  }

  @Delete(':id')
  @HttpCode(HttpStatus.NO_CONTENT)
  @Permissions(__Name__Permission.DELETE)
  @Audit({ action: '__name-kebab__.delete', entity: '__name-kebab__', onFailure: true })
  @ApiOperation({ summary: 'Delete a __name__ (soft delete)' })
  async remove(@Param('id', ParseUUIDPipe) id: string, @CurrentUser('id') userId: string): Promise<void> {
    await this.service.remove(id, userId);
  }
}
