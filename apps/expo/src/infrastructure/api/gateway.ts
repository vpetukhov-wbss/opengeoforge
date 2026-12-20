import createClient from 'openapi-fetch';
import type { components, paths } from '../../generated/schema';

export type Schema = components['schemas'];

export function connect(token: string) {
  return createClient<paths>({
    baseUrl: window.location.origin,
    headers: { Authorization: 'Bearer ' + token },
    cache: 'no-store',
    redirect: 'error',
    credentials: 'omit',
    fetch: request => fetch(request, {
      signal: AbortSignal.any([request.signal, AbortSignal.timeout(25000)]),
    }),
  });
}

export type Gateway = ReturnType<typeof connect>;

type Reply<T> = { response: Response; data?: T; error?: { type?: string | null } };

export class GatewayError extends Error {
  constructor(public readonly status: number, public readonly code?: string) {
    super('Gateway request failed');
  }
}

export function checked<T>(reply: Reply<T>) {
  if (!reply.response.ok) {
    throw new GatewayError(reply.response.status, reply.error?.type?.split(':').pop());
  }
  return reply.data;
}

export function required<T>(reply: Reply<T>): T {
  const value = checked(reply);
  if (value === undefined) throw new Error('Empty Gateway response');
  return value;
}

export function message(error: unknown): string {
  if (!(error instanceof GatewayError)) return 'Cannot reach the Gateway. Check your connection and reload before retrying.';
  switch (error.status) {
    case 400: case 422: return 'Check the values and the required format, then try again.';
    case 401: return 'Sign in with a valid access token.';
    case 403: return 'Access denied. Your account does not have permission for this action.';
    case 404: return 'This resource is unavailable. Refresh to see the latest changes.';
    case 409: return error.code === 'workspace-slug-conflict'
      ? 'This workspace slug is already in use.'
      : 'The resource already exists or has changed. Refresh and review it before retrying.';
    case 429: return 'Too many requests. Wait a moment before retrying.';
    case 503: case 504: return 'Service unavailable. Refresh when the Gateway is available.';
    default: return 'The Gateway could not complete the request. Refresh before retrying.';
  }
}
