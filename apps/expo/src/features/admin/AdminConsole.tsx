import { useState } from 'react';
import { QueryClient, QueryClientProvider, useIsMutating, useQuery, useQueryClient } from '@tanstack/react-query';
import { connect, required, type Gateway } from '../../infrastructure/api/gateway';
import { Brand, Failure, Icon } from './Controls';
import { Platform } from '../platform/Platform';
import { Workspace } from '../workspace/Workspace';

export function AdminConsole() {
  const [session, setSession] = useState<{ api: Gateway; queries: QueryClient }>();

  if (!session) {
    return <main className="signin">
      <section>
        <Brand />
        <form className="panel fields" onSubmit={event => {
          event.preventDefault();
          const token = String(new FormData(event.currentTarget).get('token')).trim();
          if (!token) return;
          const queries = new QueryClient({ defaultOptions: {
            queries: { retry: false, gcTime: 60000, networkMode: 'always' },
            mutations: { retry: false, gcTime: 0, networkMode: 'always' },
          } });
          setSession({ api: connect(token), queries });
        }}>
          <div><h1>Administration</h1><p>Use your identity provider’s access token for this session.</p></div>
          <label>Access token
            <input name="token" type="password" autoComplete="off" required spellCheck={false} />
          </label>
          <button>Sign in</button>
        </form>
      </section>
    </main>;
  }

  return <QueryClientProvider client={session.queries}>
    <ConsoleSession api={session.api} signOut={() => {
      session.queries.clear();
      setSession(undefined);
    }} />
  </QueryClientProvider>;
}

function ConsoleSession({ api, signOut }: { api: Gateway; signOut: () => void }) {
  const [selection, setSelection] = useState('');
  const queries = useQueryClient();
  const busy = useIsMutating() > 0;
  const context = useQuery({
    queryKey: ['context'],
    queryFn: async ({ signal }) => required(await api.GET('/api/v1/admin/context', { signal })),
  });

  if (context.isPending || context.isError) {
    return <main className="signin"><section>
      <Brand />
      <div className="panel fields">
        <h1>Administration</h1>
        {context.isPending && <p role="status">Checking your access…</p>}
        <Failure error={context.error} retry={() => void context.refetch()} />
        <button className="secondary" onClick={signOut}>Change account</button>
      </div>
    </section></main>;
  }

  const access = context.data;
  const platform = access.canReadPlatform || access.canWritePlatform || access.canDelegatePlatform;
  const ids = access.workspaceIds.filter(id => access.workspaceNames?.[id]);
  const workspaceId = ids.includes(selection) ? selection : platform ? '' : ids[0];
  const workspaceName = workspaceId && access.workspaceNames?.[workspaceId];
  return <div className="console">
    <header>
      <div className="crumbs"><span>Administration</span> <Icon name="chevron" />
        {ids.length > 1 || (platform && ids.length > 0) ?
          <select aria-label="Administration scope" disabled={busy} value={workspaceId}
            onChange={event => setSelection(event.target.value)}>
            {platform && <option value="">Platform</option>}
            {ids.map(id => <option key={id} value={id}>{access.workspaceNames?.[id]} · {id}</option>)}
          </select> : <strong>{workspaceName || (platform ? 'Platform' : 'Workspace')}</strong>}
      </div>
      <div className="actions">
        <button className="quiet" disabled={busy || context.isFetching}
          onClick={() => void queries.invalidateQueries()}>Refresh access</button>
        <button className="secondary" disabled={busy} onClick={signOut}>Sign out</button>
      </div>
    </header>
    {workspaceId && workspaceName ?
      <Workspace key={workspaceId} api={api} workspaceId={workspaceId} name={workspaceName}
        canWrite={access.canWriteWorkspace === true} /> :
      platform ? <Platform api={api} access={access} /> :
        <main className="content"><p role="alert">No active workspace assignments are available.</p></main>}
  </div>;
}
