import { CanActivate, ExecutionContext, Injectable, Logger } from '@nestjs/common';
import { Reflector } from '@nestjs/core';
import { AUTHENTICATED_KEY, IS_PUBLIC_KEY, PERMISSIONS_KEY } from '../constants/metadata-keys';
import { ForbiddenError } from '../exceptions/app.exception';
import { CommonErrorCode } from '../exceptions/error-codes';
import { RequestUser } from '../interfaces/request-user.interface';

/**
 * Global guard #2: authorize. DENY BY DEFAULT.
 * Every handler must declare its policy: @Public(), @Authenticated() or @Permissions(...).
 * A handler with no declaration is rejected, so forgetting a decorator fails loudly in tests
 * instead of silently exposing an endpoint.
 */
@Injectable()
export class PermissionsGuard implements CanActivate {
  private readonly logger = new Logger('PermissionsGuard');

  constructor(private readonly reflector: Reflector) {}

  canActivate(context: ExecutionContext): boolean {
    if (context.getType() !== 'http') return false;
    const targets = [context.getHandler(), context.getClass()];

    if (this.reflector.getAllAndOverride<boolean>(IS_PUBLIC_KEY, targets)) return true;

    const required = this.reflector.getAllAndOverride<string[] | undefined>(PERMISSIONS_KEY, targets);
    const authenticatedOnly = this.reflector.getAllAndOverride<boolean>(AUTHENTICATED_KEY, targets);

    if (!required && !authenticatedOnly) {
      this.logger.error(`No access policy declared on ${context.getClass().name}.${context.getHandler().name}`);
      throw new ForbiddenError('This endpoint has no access policy', CommonErrorCode.ENDPOINT_POLICY_MISSING);
    }

    if (!required || required.length === 0) return true;

    const user = context.switchToHttp().getRequest<{ user?: RequestUser }>().user;
    const granted = new Set(user?.permissions ?? []);
    if (granted.has('*') || required.every((permission) => granted.has(permission))) return true;

    throw new ForbiddenError(`Missing permission: ${required.filter((p) => !granted.has(p)).join(', ')}`);
  }
}
