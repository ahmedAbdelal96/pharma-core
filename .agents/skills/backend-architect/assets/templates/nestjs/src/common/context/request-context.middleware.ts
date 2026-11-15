import { randomUUID } from 'node:crypto';
import { RequestContext } from './request-context';

interface HttpReqLike {
  headers: Record<string, string | string[] | undefined>;
  ip?: string;
}
interface HttpResLike {
  setHeader(name: string, value: string): unknown;
}

const SAFE_REQUEST_ID = /^[A-Za-z0-9._-]{8,64}$/;

/**
 * First middleware in the chain. Reuses a well-formed inbound `x-request-id` (so traces span the
 * gateway and this service) or creates one, echoes it back, and opens the request context.
 */
export function requestContextMiddleware(req: HttpReqLike, res: HttpResLike, next: () => void): void {
  const inbound = req.headers['x-request-id'];
  const candidate = Array.isArray(inbound) ? inbound[0] : inbound;
  const requestId = candidate && SAFE_REQUEST_ID.test(candidate) ? candidate : randomUUID();
  res.setHeader('x-request-id', requestId);
  RequestContext.run({ requestId, ip: req.ip }, next);
}
