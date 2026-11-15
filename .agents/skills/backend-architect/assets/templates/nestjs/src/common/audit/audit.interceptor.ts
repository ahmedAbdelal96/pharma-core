import { CallHandler, ExecutionContext, HttpException, Injectable, NestInterceptor } from '@nestjs/common';
import { Reflector } from '@nestjs/core';
import { Observable, tap } from 'rxjs';
import { AUDIT_KEY } from '../constants/metadata-keys';
import { AuditOptions } from '../decorators/audit.decorator';
import { CommonErrorCode } from '../exceptions/error-codes';
import { AppException } from '../exceptions/app.exception';
import { AuditService } from './audit.service';

interface ParamsRequest {
  params?: Record<string, string | undefined>;
}

/** Handles @Audit(): records the action after the handler succeeds (and optionally when it fails). */
@Injectable()
export class AuditInterceptor implements NestInterceptor {
  constructor(
    private readonly reflector: Reflector,
    private readonly audit: AuditService,
  ) {}

  intercept(context: ExecutionContext, next: CallHandler): Observable<unknown> {
    const options = this.reflector.getAllAndOverride<AuditOptions | undefined>(AUDIT_KEY, [context.getHandler(), context.getClass()]);
    if (!options || context.getType() !== 'http') return next.handle();

    const request = context.switchToHttp().getRequest<ParamsRequest>();
    const paramId = request.params?.[options.idParam ?? 'id'];

    return next.handle().pipe(
      tap({
        next: (result: unknown) => {
          const resultId = (result as { id?: unknown } | null | undefined)?.id;
          void this.audit.record({
            action: options.action,
            entity: options.entity,
            entityId: typeof resultId === 'string' ? resultId : paramId,
          });
        },
        error: (error: unknown) => {
          if (!options.onFailure) return;
          void this.audit.record({
            action: options.action,
            entity: options.entity,
            entityId: paramId,
            outcome: 'failure',
            metadata: {
              code: error instanceof AppException ? error.code : CommonErrorCode.INTERNAL_ERROR,
              status: error instanceof HttpException ? error.getStatus() : 500,
            },
          });
        },
      }),
    );
  }
}
