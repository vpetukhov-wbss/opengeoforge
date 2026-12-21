import { useState } from 'react';
import { useInfiniteQuery } from '@tanstack/react-query';
import { required, type Gateway } from '../../infrastructure/api/gateway';
import { Failure, Icon, More, Search, Title } from '../admin/Controls';

type Scope = { kind: 'platform' } | { kind: 'workspace'; id: string; name: string };

export function AuditLog({ api, scope }: { api: Gateway; scope: Scope }) {
  const [search, setSearch] = useState('');
  const [outcome, setOutcome] = useState('all');
  const workspace = scope.kind === 'workspace' ? scope : undefined;
  const query = useInfiniteQuery({
    queryKey: ['audit', workspace?.id ?? 'platform'],
    initialPageParam: undefined as string | undefined,
    queryFn: async ({ pageParam, signal }) => {
      const filter = { limit: 25, before: pageParam };
      return workspace ? required(await api.GET('/api/v1/admin/workspaces/{workspaceId}/audit', {
        params: { path: { workspaceId: workspace.id }, query: filter }, signal,
      })) : required(await api.GET('/api/v1/admin/audit', { params: { query: filter }, signal }));
    },
    getNextPageParam: last => last.nextBefore ?? undefined,
  });
  const entries = query.isError ? [] : query.data?.pages.flatMap(page => page.entries) ?? [];
  const filtered = entries.filter(entry => (outcome === 'all' || outcome === entry.outcome) &&
    [entry.actorSubject, entry.actorIssuer, entry.actionCode, entry.resourceId, entry.workspaceId, entry.correlationId]
      .some(value => value?.toLocaleLowerCase().includes(search.trim().toLocaleLowerCase())));
  return <>
    <Title heading={workspace ? 'Workspace audit log' : 'Platform audit log'} description={workspace ?
      `Review administrative changes within ${workspace.name}.` : 'Review administrative and operational activity across the installation.'} />
    <section className="panel table-panel audit-table" aria-label="Audit events">
      <div className="intro"><h2>{workspace ? 'Workspace events' : 'Administrative activity'}</h2>
        <p>{workspace ? 'Changes to layers, member grants and workspace settings' : 'Workspace changes, role assignments and recorded activity'}</p></div>
      <div className="tools">
        <Search label="Search loaded events" value={search} onChange={setSearch} />
        <label className="filter"><select aria-label="Audit outcome" value={outcome} onChange={event => setOutcome(event.target.value)}>
          <option value="all">All statuses</option><option value="succeeded">Succeeded</option>
          <option value="failed">Failed</option><option value="denied">Denied</option>
        </select><Icon name="filter" /></label>
        <button className="secondary" disabled={query.isFetching} onClick={() => void query.refetch()}>Refresh events</button>
      </div>
      <Failure error={query.error} retry={() => void query.refetch()} />
      {query.isPending ? <p className="empty" role="status">Loading audit events…</p> : !query.isError && <>
        <div className="scroll"><table>
          <thead><tr><th>Time (UTC)</th><th>Actor</th><th>Event</th><th>{workspace ? 'Target' : 'Workspace'}</th><th>Outcome</th></tr></thead>
          <tbody>{filtered.map(entry => <tr key={entry.eventId}>
            <td><code>{new Date(entry.recordedAt).toISOString().slice(0, 19).replace('T', ' ')}</code></td>
            <td><details><summary>{entry.actorSubject}</summary><code>{entry.actorIssuer}</code></details></td>
            <td><details><summary>{entry.actionCode}</summary><p>Target: <code>{entry.resourceId}</code></p>
              <p>Correlation: <code>{entry.correlationId}</code></p><p>Event ID: <code>{entry.eventId}</code></p></details></td>
            <td><code>{workspace ? entry.resourceId : entry.workspaceId ?? 'Platform'}</code></td>
            <td><span className={'badge audit-outcome ' + entry.outcome}>
              <Icon name={entry.outcome === 'failed' ? 'audit-failed' : entry.outcome === 'denied' ? 'audit-denied' : 'audit-succeeded'} />
              {entry.outcome === 'succeeded' ? 'Succeeded' : entry.outcome === 'failed' ? 'Failed' : 'Denied'}</span></td>
          </tr>)}</tbody>
        </table></div>
        {filtered.length === 0 && <p className="empty">{entries.length === 0 ? 'No recorded events.' : 'No matching loaded events.'}</p>}
        <footer><span>{filtered.length} shown · {entries.length} loaded{workspace ? ` · ${workspace.name}` : ''}</span><More query={query} /></footer>
      </>}
    </section>
  </>;
}
