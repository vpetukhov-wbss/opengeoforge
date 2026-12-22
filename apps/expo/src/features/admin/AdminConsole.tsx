import { useState, type FormEvent, type ReactNode } from 'react';
import { QueryClient, QueryClientProvider, useIsMutating, useQuery, useQueryClient } from '@tanstack/react-query';
import { connect, required, type Gateway } from '../../infrastructure/api/gateway';
import { Platform } from '../platform/Platform';
import { Workspace } from '../workspace/Workspace';
import { Brand, Failure, Icon } from './Controls';

type Session = {
  api: Gateway;
  queries: QueryClient;
};

export function AdminConsole() {
  const [session, setSession] = useState<Session>();

  function signIn(token: string) {
    const queries = new QueryClient({
      defaultOptions: {
        queries: { retry: false, gcTime: 60000, networkMode: 'always' },
        mutations: { retry: false, gcTime: 0, networkMode: 'always' },
      },
    });
    setSession({ api: connect(token), queries });
  }

  if (!session) return <SignIn onSubmit={signIn} />;

  function signOut() {
    session?.queries.clear();
    setSession(undefined);
  }

  return (
    <QueryClientProvider client={session.queries}>
      <ConsoleSession api={session.api} signOut={signOut} />
    </QueryClientProvider>
  );
}

function SignIn({ onSubmit }: { onSubmit: (token: string) => void }) {
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const token = String(new FormData(event.currentTarget).get('token')).trim();
    if (token) onSubmit(token);
  }

  return (
    <main className="signin">
      <section>
        <Brand />
        <form className="panel fields" onSubmit={submit}>
          <div>
            <h1>Administration</h1>
            <p>Use your identity provider’s access token for this session.</p>
          </div>
          <label>
            Access token
            <input name="token" type="password" autoComplete="off" required spellCheck={false} />
          </label>
          <button>Sign in</button>
        </form>
      </section>
    </main>
  );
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
    return (
      <main className="signin">
        <section>
          <Brand />
          <div className="panel fields">
            <h1>Administration</h1>
            {context.isPending && <p role="status">Checking your access…</p>}
            <Failure error={context.error} retry={() => void context.refetch()} />
            <button className="secondary" onClick={signOut}>Change account</button>
          </div>
        </section>
      </main>
    );
  }

  const access = context.data;
  const hasPlatformAccess = access.canReadPlatform || access.canWritePlatform || access.canDelegatePlatform;
  const workspaces = access.workspaceIds.flatMap(id => {
    const name = access.workspaceNames?.[id];
    return name ? [{ id, name }] : [];
  });
  const workspace = workspaces.find(item => item.id === selection) ?? (hasPlatformAccess ? undefined : workspaces[0]);
  const canSwitchScope = workspaces.length > 1 || (hasPlatformAccess && workspaces.length > 0);

  let content: ReactNode;
  if (workspace) {
    content = (
      <Workspace
        key={workspace.id}
        api={api}
        workspaceId={workspace.id}
        name={workspace.name}
        canWrite={access.canWriteWorkspace === true}
      />
    );
  } else if (hasPlatformAccess) {
    content = <Platform api={api} access={access} />;
  } else {
    content = <main className="content"><p role="alert">No active workspace assignments are available.</p></main>;
  }

  return (
    <div className="console">
      <header>
        <div className="crumbs">
          <span>Administration</span>
          <Icon name="chevron" />
          {canSwitchScope ? (
            <select
              aria-label="Administration scope"
              disabled={busy}
              value={workspace?.id ?? ''}
              onChange={event => setSelection(event.target.value)}
            >
              {hasPlatformAccess && <option value="">Platform</option>}
              {workspaces.map(item => <option key={item.id} value={item.id}>{item.name} · {item.id}</option>)}
            </select>
          ) : (
            <strong>{workspace?.name ?? (hasPlatformAccess ? 'Platform' : 'Workspace')}</strong>
          )}
        </div>
        <div className="actions">
          <button className="quiet" disabled={busy || context.isFetching} onClick={() => void queries.invalidateQueries()}>
            Refresh access
          </button>
          <button className="secondary" disabled={busy} onClick={signOut}>Sign out</button>
        </div>
      </header>
      {content}
    </div>
  );
}
