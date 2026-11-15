import { createParamDecorator, ExecutionContext, SetMetadata } from '@nestjs/common';
import { AUTHENTICATED_KEY, IS_PUBLIC_KEY, PERMISSIONS_KEY } from '../constants/metadata-keys';
import { RequestUser } from '../interfaces/request-user.interface';

/** No authentication required (login, health, public catalog). Use sparingly and on purpose. */
export const Public = () => SetMetadata(IS_PUBLIC_KEY, true);

/** Any authenticated user may call this (e.g. "my profile"). An explicit decision, not a default. */
export const Authenticated = () => SetMetadata(AUTHENTICATED_KEY, true);

/** The caller needs ALL listed permission codes (e.g. "products:update"). */
export const Permissions = (...permissions: string[]) => SetMetadata(PERMISSIONS_KEY, permissions);

/** Injects the authenticated user (or one property of it). */
export const CurrentUser = createParamDecorator(
  (property: keyof RequestUser | undefined, ctx: ExecutionContext) => {
    const request = ctx.switchToHttp().getRequest<{ user?: RequestUser }>();
    const user = request.user;
    return property && user ? user[property] : user;
  },
);
