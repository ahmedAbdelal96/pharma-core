import { CallHandler, ExecutionContext, HttpException, Injectable, Logger, NestInterceptor } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { Observable, tap } from 'rxjs';
import { Env } from '../../config/env.validation';
import { RequestContext } from '../context/request-context';

interface RequestLike {
  method: string;
  originalUrl?: string;
  url: string;
}
interface ResponseLike {
  statusCode: number;
}

/**
 * One structured line per request: who, what, how long. The query string is dropped on purpose
 * (it can carry tokens or personal data). Swap Logger for pino/Serilog-style JSON logging in production.
 */
@Injectable()
export class HttpLoggingInterceptor implements NestInterceptor {
  private readonly logger = new Logger('HTTP');
  private readonly slowMs: number;

  constructor(config: ConfigService<Env, true>) {
    this.slowMs = config.get('SLOW_REQUEST_MS', { infer: true });
  }

  intercept(context: ExecutionContext, next: CallHandler): Observable<unknown> {
    if (context.getType() !== 'http') return next.handle();

    const http = context.switchToHttp();
    const req = http.getRequest<RequestLike>();
    const res = http.getResponse<ResponseLike>();
    const started = process.hrtime.bigint();

    const log = (status: number): void => {
      const durationMs = Number(process.hrtime.bigint() - started) / 1e6;
      const ctx = RequestContext.get();
      const line = JSON.stringify({
        requestId: ctx?.requestId,
        userId: ctx?.userId,
        method: req.method,
        path: (req.originalUrl ?? req.url).split('?')[0],
        status,
        durationMs: Math.round(durationMs),
      });
      if (status >= 500) this.logger.error(line);
      else if (status >= 400 || durationMs > this.slowMs) this.logger.warn(line);
      else this.logger.log(line);
    };

    return next.handle().pipe(
      tap({
        next: () => log(res.statusCode),
        error: (err: unknown) => log(err instanceof HttpException ? err.getStatus() : 500),
      }),
    );
  }
}
