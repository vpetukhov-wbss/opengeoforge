import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { required, type Schema } from '../../infrastructure/api/gateway';
import { Failure, Icon, More, Search, Status, Title } from '../admin/Controls';
import { useLayerPermissions, useLayers } from './layers';
import type { WorkspaceProps } from './Workspace';
import { LayerSettings } from './LayerSettings';

export function LayerCatalogue(props: WorkspaceProps & { initialLayerId?: string }) {
  const { api, workspaceId, name } = props;
  const [search, setSearch] = useState('');
  const [state, setState] = useState('');
  const [selectedId, setSelectedId] = useState(props.initialLayerId ?? '');
  const [settingsId, setSettingsId] = useState<string>();
  const layers = useLayers(api, workspaceId);
  const rows = layers.data?.pages.flatMap(page => page.layers) ?? [];
  const matches = rows.filter(row => (!state || row.state === state) &&
    [row.layerId, row.settings.title].some(value => value.toLowerCase().includes(search.trim().toLowerCase())));
  const selected = matches.find(row => row.layerId === selectedId) ?? matches[0];

  if (settingsId) return <LayerSettings {...props} layerId={settingsId} back={() => setSettingsId(undefined)} />;

  return <>
    <Title heading="Layer catalogue" description="Review layer metadata and manage publication in this workspace." />
    {layers.isError ? <Failure error={layers.error} retry={() => void layers.refetch()} /> :
      layers.isPending ? <p role="status">Loading layers…</p> : <>
        <section className="panel table-panel">
          <div className="intro"><h2>Spatial layers</h2><p>Layers available to you in {name}</p></div>
          <div className="tools">
            <Search label="Search layers" value={search} onChange={setSearch} />
            <label className="filter"><select value={state} aria-label="Publication status" onChange={e => setState(e.target.value)}>
              <option value="">All statuses</option><option value="draft">Draft</option><option value="published">Published</option>
            </select><Icon name="filter" /></label>
          </div>
          <div className="scroll"><table>
            <thead><tr><th>Layer</th><th>Layer ID</th><th>Geometry</th><th>Source CRS</th><th>Status</th></tr></thead>
            <tbody>{matches.map(layer => <tr key={layer.layerId} aria-selected={layer.layerId === selected?.layerId}>
              <td><button className="row-link" onClick={() => setSelectedId(layer.layerId)}>{layer.settings.title}</button></td>
              <td><code>{layer.layerId}</code></td><td>{layer.profile.geometryType}</td><td>{layer.profile.sourceCrs}</td>
              <td><Status active={layer.state === 'published'}>{layer.state === 'published' ? 'Published' : 'Draft'}</Status></td>
            </tr>)}</tbody>
          </table></div>
          {!matches.length && <p className="empty">No matching layers on the loaded pages.</p>}
          <footer>{matches.length} of {rows.length} loaded · {name}<More query={layers} /></footer>
        </section>
        {selected && <LayerDetails key={selected.layerId} {...props} layer={selected} settings={() => setSettingsId(selected.layerId)} />}
      </>}
  </>;
}

function LayerDetails({ api, workspaceId, canWrite, layer, settings: openSettings }: WorkspaceProps & {
  layer: Schema['WorkspaceLayerResponse']; settings: () => void;
}) {
  const { layerId, version, settings, profile } = layer;
  const queries = useQueryClient();
  const permissions = useLayerPermissions(api, workspaceId, layerId);
  const published = layer.state === 'published';
  const refresh = () => queries.invalidateQueries({ queryKey: ['workspace-layers', workspaceId] });
  const change = useMutation({
    mutationFn: async () => {
      const input = { params: { path: { workspaceId, layerId } }, body: { version } };
      return required(published
        ? await api.POST('/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/withdraw', input)
        : await api.POST('/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/publish', input));
    },
    onSuccess: refresh,
  });

  return <div className="columns">
    <section className="panel fields">
      <div className="pair"><div><h2>{settings.title}</h2><p>{settings.description || profile.geometryType}</p></div>
        <button className="secondary" onClick={openSettings}>Layer settings</button></div>
      <div className="pair">Colour <span className="hint"><span className="swatch" style={{ backgroundColor: settings.color }} />
        <code>{settings.color}</code></span></div>
      <div className="pair">Opacity <strong>{Math.round(settings.opacity * 100)}%</strong></div>
      <div className="pair">License <strong>{profile.attribution.license}</strong></div>
    </section>
    <section className="panel fields">
      <h2>Catalogue publication</h2>
      <p>Published metadata is visible to members with Discover access. Data delivery requires separate services and grants.</p>
      <Failure error={permissions.error} retry={() => void permissions.refetch()} />
      <Failure error={change.error} retry={() => { change.reset(); void refresh(); }} />
      {canWrite && permissions.isSuccess && permissions.data.edit &&
        <button disabled={change.isPending} onClick={() => {
          if (window.confirm((published ? 'Withdraw' : 'Publish') + ' catalogue metadata for ' + settings.title + '?')) change.mutate();
        }}>{published ? 'Withdraw metadata' : 'Publish metadata'}</button>}
    </section>
  </div>;
}
