import { useQuery } from '@tanstack/react-query';
import { required, type Gateway, type Schema } from '../../infrastructure/api/gateway';
import { Failure, Status, Title } from '../admin/Controls';
import { OverviewMetric } from '../admin/OverviewMetric';

type Props = {
  api: Gateway;
  viewWorkspaces: () => void;
  viewAssignments: (workspace: Schema['WorkspaceResponse']) => void;
};

export function PlatformOverview({ api, viewWorkspaces, viewAssignments }: Props) {
  const directory = useQuery({
    queryKey: ['platform-overview', 'directory'],
    refetchOnMount: 'always',
    queryFn: async ({ signal }) => required(await api.GET('/api/v1/admin/workspaces', {
      signal, params: { query: { limit: 50 } },
    })),
  });
  const refresh = () => void directory.refetch();
  const rows = directory.isSuccess ? directory.data.workspaces : [];
  const active = rows.filter(workspace => workspace.state === 'active').length;
  const paused = rows.filter(workspace => workspace.state === 'paused').length;
  const preview = rows.slice(0, 5);
  return <>
    <Title heading="Platform overview" description="Monitor workspaces, GIS services and jobs across this installation.">
      <button className="secondary" onClick={viewWorkspaces}>View workspaces</button>
    </Title>
    {directory.isFetching ? <p role="status">Loading platform overview…</p> : directory.isError ?
      <Failure error={directory.error} retry={refresh} /> : directory.isSuccess && <>
        <div className="overview-metrics" aria-label="Platform summary">
          <OverviewMetric label="Workspaces" value={String(rows.length)}
            note={`${active} active · ${paused} paused${directory.data.nextCursor ? ' · First 50 workspaces' : ''}`} />
          <OverviewMetric label="Core services" value="—" note="Health telemetry not available" />
          <OverviewMetric label="Running jobs" value="—" note="Job data not available" />
          <OverviewMetric label="Failed jobs" value="—" note="Job data not available" />
        </div>
        <div className="notice">
          <div><strong>Operational telemetry not connected</strong>
            <p>Per-service health, quotas and job status are not yet exposed by the administrative API.</p></div>
          <button className="secondary" onClick={refresh}>Refresh overview</button>
        </div>
        <div className="columns">
          <section className="panel table-panel" aria-label="Workspace directory preview">
            <div className="intro pair"><div><h2>Workspaces</h2><p>Provisioning and delegated administration</p></div>
              <button className="secondary" onClick={viewWorkspaces}>View all</button></div>
            <div className="scroll"><table>
              <thead><tr><th>Workspace</th><th>Slug</th><th>Status</th></tr></thead>
              <tbody>{preview.map(workspace => <tr key={workspace.id}>
                <td><button className="row-link" onClick={() => viewAssignments(workspace)}>{workspace.metadata.displayName}</button></td>
                <td><code>{workspace.metadata.slug}</code></td>
                <td><Status active={workspace.state === 'active'}>{workspace.state === 'active' ? 'Active' : 'Paused'}</Status></td>
              </tr>)}</tbody>
            </table></div>
            {!rows.length && <p className="empty">No workspaces yet.</p>}
            <footer>{preview.length} of {rows.length} workspaces loaded{directory.data.nextCursor || preview.length < rows.length ? ' · More in directory' : ''}</footer>
          </section>
          <section className="panel overview-activity" aria-label="Service availability">
            <h2>Service availability</h2>
            <div className="overview-service pair"><span>.NET Gateway</span><Status active>API responding</Status></div>
            {['PostGIS', 'GeoServer', 'GeoWebCache', 'Redis', 'GeoWorker'].map(service =>
              <div className="overview-service pair" key={service}><span>{service}</span><Status active={false}>Not monitored</Status></div>)}
            <p>Successful directory read confirms administrative API access, not individual dependency health.</p>
          </section>
        </div>
      </>}
  </>;
}
