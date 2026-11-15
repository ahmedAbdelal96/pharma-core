/** The authenticated caller attached to the request by JwtAuthGuard. */
export interface RequestUser {
  id: string;
  tenantId?: string;
  roles: string[];
  /** Permission codes such as "products:read". "*" means everything (super admin). */
  permissions: string[];
}

export interface JwtPayload {
  sub: string;
  tid?: string;
  roles?: string[];
  permissions?: string[];
}
