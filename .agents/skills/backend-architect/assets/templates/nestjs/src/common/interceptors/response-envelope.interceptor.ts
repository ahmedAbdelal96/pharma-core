import { CallHandler, ExecutionContext, Injectable, NestInterceptor, StreamableFile } from '@nestjs/common';
import { Reflector } from '@nestjs/core';
import { map, Observable } from 'rxjs';
import { SKIP_ENVELOPE_KEY } from '../constants/metadata-keys';
import { CursorPage, Page } from '../dto/pagination.dto';

/**
 * Wraps every successful JSON response in the same shape:
 *   single  -> { data }
 *   lists   -> { data: [...], meta }   (when the handler returns Page / CursorPage)
 * 204/empty and file streams are left untouched. Opt out per handler with @SkipEnvelope().
 */
@Injectable()
export class ResponseEnvelopeInterceptor implements NestInterceptor {
  constructor(private readonly reflector: Reflector) {}

  intercept(context: ExecutionContext, next: CallHandler): Observable<unknown> {
    if (context.getType() !== 'http') return next.handle();

    const skip = this.reflector.getAllAndOverride<boolean>(SKIP_ENVELOPE_KEY, [context.getHandler(), context.getClass()]);
    if (skip) return next.handle();

    return next.handle().pipe(
      map((value: unknown) => {
        if (value === undefined || value instanceof StreamableFile) return value;
        if (value instanceof Page || value instanceof CursorPage) return { data: value.items, meta: value.meta };
        return { data: value };
      }),
    );
  }
}
