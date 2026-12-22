import { useInfiniteQuery, useQuery } from '@tanstack/react-query';
import { required, type Gateway } from '../../infrastructure/api/gateway';

export function useLayers(api: Gateway, workspaceId: string) {
  return useInfiniteQuery({
    queryKey: ['workspace-layers', workspaceId],
    initialPageParam: undefined as string | undefined,
    queryFn: async ({ signal, pageParam }) => required(await api.GET(
      '/api/v1/admin/workspaces/{workspaceId}/layers', {
        signal, params: { path: { workspaceId }, query: { after: pageParam, limit: 50 } },
      })),
    getNextPageParam: page => page.nextCursor,
  });
}

export function useLayerPermissions(api: Gateway, workspaceId: string, layerId: string, options?: { refetchOnWindowFocus: boolean }) {
  return useQuery({
    queryKey: ['effective', workspaceId, layerId],
    refetchOnWindowFocus: options?.refetchOnWindowFocus,
    queryFn: async ({ signal }) => {
      const result = required(await api.GET('/api/v1/workspace-layers/{layerId}/permissions', {
        signal, params: { path: { layerId } },
      }));
      if (result.workspaceId !== workspaceId) throw new Error('Workspace mismatch');
      return result.permissions;
    },
  });
}
