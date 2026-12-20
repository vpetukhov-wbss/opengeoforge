import { useInfiniteQuery } from '@tanstack/react-query';
import { checked, required, type Gateway, type Schema } from '../../infrastructure/api/gateway';

export type Member = Schema['WorkspaceMember'];
export type Permissions = Schema['LayerPermissions'];
export type Operation = keyof Permissions;
export const operations = ['discover', 'render', 'query', 'edit'] as const satisfies readonly Operation[];

const membersPath = '/api/v1/admin/workspaces/{workspaceId}/members';

export function useMembers(api: Gateway, workspaceId: string) {
  return useInfiniteQuery({
    queryKey: ['members', workspaceId],
    initialPageParam: undefined as string | undefined,
    queryFn: async ({ signal, pageParam }) => required(await api.GET(membersPath, {
      signal, params: { path: { workspaceId }, query: { after: pageParam, limit: 50 } },
    })),
    getNextPageParam: page => page.nextCursor,
  });
}

export async function addMember(api: Gateway, workspaceId: string, body: Schema['CreateWorkspaceMemberRequest']) {
  return required(await api.POST(membersPath, { params: { path: { workspaceId } }, body }));
}

export async function revokeMember(api: Gateway, workspaceId: string, memberId: string) {
  checked(await api.DELETE('/api/v1/admin/workspaces/{workspaceId}/members/{memberId}', {
    params: { path: { workspaceId, memberId } },
  }));
}

export type GrantTarget = { workspaceId: string; layerId: string; memberId: string };

export async function readGrants(api: Gateway, target: GrantTarget, signal: AbortSignal): Promise<Permissions> {
  const { workspaceId, layerId, memberId } = target;
  let after: string | undefined;
  // Sparse pages are sorted by member UUID. A member may have no saved operations.
  for (;;) {
    const page: Schema['WorkspaceLayerGrantPage'] = required(await api.GET(
      '/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/grants', {
        signal, params: { path: { workspaceId, layerId }, query: { after, limit: 100 } },
      }));
    const found = page.grants.find(grant => grant.memberId === memberId);
    if (found) return found.permissions;
    if (!page.nextCursor || page.nextCursor >= memberId) {
      return { discover: false, query: false, render: false, edit: false };
    }
    if (after && page.nextCursor <= after) throw new Error('Invalid grant cursor');
    after = page.nextCursor;
  }
}

export async function setGrant(api: Gateway, target: GrantTarget, operation: Operation, allowed: boolean) {
  const path = '/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/grants/{memberId}/{operation}';
  const params = { path: { ...target, operation } };
  checked(allowed ? await api.PUT(path, { params }) : await api.DELETE(path, { params }));
}
