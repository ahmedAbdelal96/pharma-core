import { Controller, Get, Inject, Optional, ServiceUnavailableException, VERSION_NEUTRAL } from '@nestjs/common';
import { ApiExcludeController } from '@nestjs/swagger';
import { Public } from '../decorators/access.decorators';
import { SkipEnvelope } from '../decorators/skip-envelope.decorator';

export const READINESS_CHECKS = Symbol('READINESS_CHECKS');
/** A check throws when its dependency is not ready (e.g. `SELECT 1` against the database). */
export type ReadinessCheck = () => Promise<void>;

/**
 * Liveness: the process is up (restart me if this fails). Readiness: dependencies are reachable
 * (stop sending me traffic if this fails). Orchestrators and load balancers call these.
 */
@ApiExcludeController()
@Public()
@SkipEnvelope()
@Controller({ path: 'health', version: VERSION_NEUTRAL })
export class HealthController {
  constructor(@Optional() @Inject(READINESS_CHECKS) private readonly checks: ReadinessCheck[] = []) {}

  @Get('live')
  live(): { status: 'ok' } {
    return { status: 'ok' };
  }

  @Get('ready')
  async ready(): Promise<{ status: 'ok' }> {
    try {
      await Promise.all(this.checks.map((check) => check()));
    } catch {
      throw new ServiceUnavailableException('Not ready');
    }
    return { status: 'ok' };
  }
}
