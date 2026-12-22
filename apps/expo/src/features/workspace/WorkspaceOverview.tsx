import { useQuery } from '@tanstack/react-query';
import { GatewayError, required } from '../../infrastructure/api/gateway';
import { Failure, Icon, Status, Title } from '../admin/Controls';
import type { WorkspaceProps } from './Workspace';

type Props = WorkspaceProps & {
  manageLayers: (layerId?: string) => void;
  manageMembers: () => void;
  viewAudit: () => void;
};

function Metric({ label, value, note }: { label: string; value: string; note: string }) {
  return <section className="panel overview-metric" aria-label={label}>
    <h2>{label}</h2><strong>{value}</strong><p>{note}</p>
  </section>;
}

export function WorkspaceOverview({ api, workspaceId, name, manageLayers, manageMembers, viewAudit }: Props) {
  const summary = useQuery({
    queryKey: ['workspace-overview', workspaceId, 'summary'],
    refetchOnMount: 'always',
    queryFn: async ({ signal }) => {
      const params = { path: { workspaceId }, query: { limit: 50 } };
      const [layers, members] = await Promise.all([
        api.GET('/api/v1/admin/workspaces/{workspaceId}/layers', { params, signal }),
        api.GET('/api/v1/admin/workspaces/{workspaceId}/members', { params, signal }),
      ]);
      return { layers: required(layers), members: required(members) };
    },
  });
  const activity = useQuery({
    queryKey: ['workspace-overview', workspaceId, 'activity'],
    refetchOnMount: 'always',
    queryFn: async ({ signal }) => required(await api.GET('/api/v1/admin/workspaces/{workspaceId}/audit', {
      params: { path: { workspaceId }, query: { limit: 3 } }, signal,
    })),
  });
  const refresh = () => {
    void summary.refetch();
    void activity.refetch();
  };
  const denied = [summary.error, activity.error].find(error =>
    error instanceof GatewayError && (error.status === 401 || error.status === 403));
  const pending = summary.isFetching || activity.isFetching;
  const layers = summary.isSuccess ? summary.data.layers.layers : [];
  const preview = layers.slice(0, 5);
  const members = summary.isSuccess ? summary.data.members.members : [];
  const draft = layers.filter(layer => layer.state === 'draft').length;
  const published = layers.filter(layer => layer.state === 'published').length;
  const admins = members.filter(member => member.role === 'administrator').length;
  return <>
    <Title heading="Workspace overview" description={`Manage ${name} members, spatial layers and data publication.`}>
      <button className="secondary" disabled={pending} onClick={refresh}>Refresh overview</button>
    </Title>
    {pending ? <p role="status">Loading workspace overview…</p> : denied ? <Failure error={denied} retry={refresh} /> :
      summary.isError ? <Failure error={summary.error} retry={refresh} /> : summary.isSuccess && <>
        <div className="overview-metrics" aria-label="Workspace summary">
          <Metric label="Published layers" value={String(published)}
            note={`${draft} draft · ${summary.data.layers.nextCursor ? 'First 50 visible layers' : 'Visible catalogue'}`} />
          <Metric label="Members" value={String(members.length)}
            note={`${admins} administrator${admins === 1 ? '' : 's'}${summary.data.members.nextCursor ? ' · First 50 members' : ''}`} />
          <Metric label="Imports in progress" value="—" note="Job data not available" />
          <Metric label="Ready for review" value="—" note="Staged review not available" />
        </div>
        <div className="notice">
          <div><strong>Data jobs are not connected</strong>
            <p>Imports, exports and staged review require the durable job workflow. Feature counts are not yet available.</p></div>
        </div>
        <div className="columns">
          <section className="panel table-panel" aria-label="Layer catalogue preview">
            <div className="intro pair"><div><h2>Layer catalogue</h2><p>{name}</p></div>
              <button className="secondary" onClick={() => manageLayers()}>Manage layers</button></div>
            <div className="scroll"><table>
              <thead><tr><th>Layer</th><th>Geometry</th><th>Features</th><th>Status</th></tr></thead>
              <tbody>{preview.map(layer => <tr key={layer.layerId}>
                <td><button className="row-link" onClick={() => manageLayers(layer.layerId)}>{layer.settings.title}</button></td>
                <td>{layer.profile.geometryType}</td><td><span aria-label="Feature count unavailable">—</span></td>
                <td><Status active={layer.state === 'published'}>{layer.state === 'published' ? 'Published' : 'Draft'}</Status></td>
              </tr>)}</tbody>
            </table></div>
            {!layers.length && <p className="empty">No visible layers in this workspace.</p>}
            <footer><span>{preview.length} of {layers.length} visible layers loaded{summary.data.layers.nextCursor || preview.length < layers.length ? ' · More in catalogue' : ''}</span>
              <button className="secondary" onClick={manageMembers}>Manage members</button></footer>
          </section>
          <section className="panel overview-activity" aria-label="Recent workspace activity">
            <div className="pair"><h2>Recent workspace activity</h2>
              <button className="secondary" onClick={viewAudit}>View audit</button></div>
            <Failure error={activity.error} retry={() => void activity.refetch()} />
            {activity.isSuccess && activity.data.entries.length === 0 && <p>No recorded events.</p>}
            {activity.isSuccess && activity.data.entries.map(entry => <div className="overview-event" key={entry.eventId}>
              <Icon name="overview-activity" /><div>
                <strong>{entry.actionCode}</strong>
                <p><time dateTime={entry.recordedAt}>{new Date(entry.recordedAt).toISOString().slice(0, 19).replace('T', ' ')} UTC</time> · {entry.actorSubject}</p>
                <p>{entry.resourceId} · {entry.outcome}</p>
              </div>
            </div>)}
          </section>
        </div>
      </>}
  </>;
}
