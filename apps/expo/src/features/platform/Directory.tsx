import { useDirectory } from './useDirectory';
import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { required, type Gateway, type Schema } from '../../infrastructure/api/gateway';
import { Failure, Icon, More, Search, Status, Title } from '../admin/Controls';

type Workspace = Schema['WorkspaceResponse'];
type Props = {
  api: Gateway;
  access: Schema['AdminContextResponse'];
  selectedId?: string;
  select: (id: string) => void;
  edit: (workspace?: Workspace) => void;
  manage: (workspace: Workspace) => void;
};

export function Directory({ api, access, selectedId, select, edit, manage }: Props) {
  const [search, setSearch] = useState('');
  const [state, setState] = useState('');
  const queries = useQueryClient();
  const directory = useDirectory(api, access.canReadPlatform);
  const change = useMutation({
    mutationFn: async (workspace: Workspace) => {
      const input = { params: { path: { workspaceId: workspace.id } }, body: { version: workspace.version } };
      return required(workspace.state === 'active'
        ? await api.POST('/api/v1/admin/workspaces/{workspaceId}/pause', input)
        : await api.POST('/api/v1/admin/workspaces/{workspaceId}/resume', input));
    },
    onSuccess: async () => {
      await queries.invalidateQueries({ queryKey: ['directory'] });
      await queries.invalidateQueries({ queryKey: ['context'] });
    },
  });
  const rows = directory.data?.pages.flatMap(page => page.workspaces) ?? [];
  const matches = rows.filter(row => (!state || row.state === state) &&
    [row.metadata.displayName, row.metadata.slug, row.id].some(value => value.toLowerCase().includes(search.trim().toLowerCase())));
  const selected = matches.find(row => row.id === selectedId) ?? matches[0];
  const pause = selected?.state === 'active';
  const refresh = () => {
    change.reset();
    void directory.refetch();
  };

  return <>
    <Title heading="Workspaces" description="Create a workspace and delegate its administration to a directory user.">
      {access.canWritePlatform && <button onClick={() => edit()}>Create workspace</button>}
    </Title>
    {!access.canReadPlatform ? <p role="alert">Platform read access is required to list workspaces.</p> :
      directory.isPending ? <p role="status">Loading workspaces…</p> :
      directory.isError ? <Failure error={directory.error} retry={refresh} /> : <>
        <section className="panel table-panel">
          <div className="intro"><h2>Workspace directory</h2><p>Review workspace status and manage access.</p></div>
          <div className="tools">
            <Search label="Search workspaces" value={search} onChange={setSearch} />
            <label className="filter"><select value={state} aria-label="Workspace status" onChange={e => setState(e.target.value)}>
              <option value="">All statuses</option><option value="active">Active</option><option value="paused">Paused</option>
            </select><Icon name="filter" /></label>
            <button className="quiet" disabled={directory.isFetching} onClick={refresh}>Refresh</button>
          </div>
          <div className="scroll"><table>
            <thead><tr><th>Workspace</th><th>Slug</th><th>Workspace ID</th><th>Status</th></tr></thead>
            <tbody>{matches.map(row => <tr key={row.id} aria-selected={row.id === selected?.id}>
              <td><button className="row-link" onClick={() => select(row.id)}>{row.metadata.displayName}</button></td>
              <td><code>{row.metadata.slug}</code></td><td><code>{row.id}</code></td>
              <td><Status active={row.state === 'active'}>{row.state === 'active' ? 'Active' : 'Paused'}</Status></td>
            </tr>)}</tbody>
          </table></div>
          {!matches.length && <p className="empty">{rows.length ? 'No matching workspaces on the loaded pages.' : 'No workspaces yet.'}</p>}
          <footer>{matches.length} of {rows.length} loaded · Installation scope <More query={directory} /></footer>
        </section>
        <Failure error={change.error} retry={refresh} />
        <div className="columns">
          {selected && <section className="panel fields">
            <div className="pair"><div><h2>{selected.metadata.displayName}</h2><p>{selected.metadata.description}</p></div>
              <button className="secondary" disabled={change.isPending} onClick={() => manage(selected)}>Manage access</button>
            </div>
            <div className="pair">Workspace ID <code>{selected.id}</code></div>
            {access.canWritePlatform && <div className="actions">
              <button className="secondary" disabled={change.isPending} onClick={() => edit(selected)}>Edit workspace</button>
              <button className="secondary" disabled={change.isPending} onClick={() => {
                const prompt = pause ? 'Pause workspace and suspend member access to ' : 'Resume workspace and restore member access to ';
                if (window.confirm(prompt + selected.metadata.displayName + '?')) change.mutate(selected);
              }}>{pause ? 'Pause workspace' : 'Resume workspace'}</button>
            </div>}
          </section>}
          <section className="panel fields">
            <h2>Workspace lifecycle</h2>
            <div className="hint"><Icon name="check" /><div><strong>Active workspaces</strong>
              <p>Members can access layers according to their grants.</p></div></div>
            <div className="hint"><Icon name="lock" /><div><strong>Paused workspaces</strong>
              <p>Workspace access is suspended. Audit records remain available.</p></div></div>
          </section>
        </div>
      </>}
  </>;
}
