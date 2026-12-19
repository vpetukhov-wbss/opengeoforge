import createClient from 'openapi-fetch';
import type { paths, components } from '../../generated/schema';
export type Layer = components['schemas']['LayerMetadata'];
export const client = createClient<paths>();
export function message(status: number): string {
    if (status === 401) return 'Sign in with a valid access token.';
    if (status === 403) return 'Your account cannot access this layer.';
    if (status === 429) return 'Request limit reached. Wait before trying again.';
    if (status >= 500) return 'Backend unavailable. Check the Gateway and try again.';
    return 'The request could not be completed.';
}
export function headers(token: string): HeadersInit { return token ? {Authorization: `Bearer ${token}`} : {}; }
