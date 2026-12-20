import { useInfiniteQuery } from '@tanstack/react-query';
import { required, type Gateway } from '../../infrastructure/api/gateway';

export function useDirectory(api: Gateway, enabled: boolean) {
  return useInfiniteQuery({
    queryKey: ['directory'],
    initialPageParam: undefined as string | undefined,
    queryFn: async ({ signal, pageParam }) => required(await api.GET('/api/v1/admin/workspaces', {
      signal, params: { query: { after: pageParam, limit: 50 } },
    })),
    getNextPageParam: page => page.nextCursor,
    enabled,
  });
}
