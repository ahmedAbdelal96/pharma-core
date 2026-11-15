import { DynamicModule, Global, Module, Type } from '@nestjs/common';
import { AuditService } from './audit.service';
import { AuditInterceptor } from './audit.interceptor';
import { AuditWriter } from './audit.writer';
import { LoggerAuditWriter } from './logger-audit.writer';

@Global()
@Module({})
export class AuditModule {
  /** `AuditModule.forRoot({ writer: DbAuditWriter })` swaps the destination without touching callers. */
  static forRoot(options: { writer?: Type<AuditWriter> } = {}): DynamicModule {
    return {
      module: AuditModule,
      providers: [{ provide: AuditWriter, useClass: options.writer ?? LoggerAuditWriter }, AuditService, AuditInterceptor],
      exports: [AuditService, AuditInterceptor],
    };
  }
}
