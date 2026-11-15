import { AsyncLocalStorage } from 'node:async_hooks';

export interface RequestContextStore {
  requestId: string;
  userId?: string;
  tenantId?: string;
  ip?: string;
}

const storage = new AsyncLocalStorage<RequestContextStore>();

/**
 * Per-request context available anywhere (logs, audit, repositories) without passing it through
 * every function. Built on AsyncLocalStorage, so it needs no dependency and is safe under concurrency.
 */
export class RequestContext {
  static run<T>(store: RequestContextStore, fn: () => T): T {
    return storage.run(store, fn);
  }

  static get(): RequestContextStore | undefined {
    return storage.getStore();
  }

  static requestId(): string | undefined {
    return storage.getStore()?.requestId;
  }

  /** Called by the auth guard once the caller is known. */
  static setUser(userId: string, tenantId?: string): void {
    const store = storage.getStore();
    if (store) {
      store.userId = userId;
      store.tenantId = tenantId;
    }
  }
}
