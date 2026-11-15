import { CanActivate, ExecutionContext, Injectable } from '@nestjs/common';
import { Reflector } from '@nestjs/core';
import { JwtService } from '@nestjs/jwt';
import { IS_PUBLIC_KEY } from '../constants/metadata-keys';
import { RequestContext } from '../context/request-context';
import { UnauthorizedError } from '../exceptions/app.exception';
import { JwtPayload, RequestUser } from '../interfaces/request-user.interface';

interface AuthRequest {
  headers: Record<string, string | string[] | undefined>;
  user?: RequestUser;
}

/**
 * Global guard #1: authenticate. Everything requires a valid access token unless marked @Public().
 * The JWT algorithm is pinned in JwtModule (verifyOptions.algorithms) so "alg" cannot be downgraded.
 *
 * NOTE: permissions inside the token go stale until it expires. For instant revocation, load roles and
 * permissions from a cache keyed by user id here instead of trusting the token claims.
 */
@Injectable()
export class JwtAuthGuard implements CanActivate {
  constructor(
    private readonly reflector: Reflector,
    private readonly jwt: JwtService,
  ) {}

  async canActivate(context: ExecutionContext): Promise<boolean> {
    if (context.getType() !== 'http') return false;

    const isPublic = this.reflector.getAllAndOverride<boolean>(IS_PUBLIC_KEY, [context.getHandler(), context.getClass()]);
    if (isPublic) return true;

    const request = context.switchToHttp().getRequest<AuthRequest>();
    const header = request.headers.authorization;
    const [scheme, token] = typeof header === 'string' ? header.split(' ') : [];
    if (scheme?.toLowerCase() !== 'bearer' || !token) throw new UnauthorizedError();

    let payload: JwtPayload;
    try {
      payload = await this.jwt.verifyAsync<JwtPayload>(token);
    } catch {
      throw new UnauthorizedError('Invalid or expired token');
    }

    request.user = {
      id: payload.sub,
      tenantId: payload.tid,
      roles: payload.roles ?? [],
      permissions: payload.permissions ?? [],
    };
    RequestContext.setUser(payload.sub, payload.tid);
    return true;
  }
}
