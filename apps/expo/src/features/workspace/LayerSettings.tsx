import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { GatewayError, message, required, type Schema } from '../../infrastructure/api/gateway';
import { Failure, Status, Title } from '../admin/Controls';
import { useLayerPermissions } from './layers';
import type { WorkspaceProps } from './Workspace';

type Layer = Schema['WorkspaceLayerResponse'];
type Settings = Schema['WorkspaceLayerSettings'];
type Props = WorkspaceProps & { layerId: string; back: () => void };

export function LayerSettings({ api, workspaceId, name, canWrite, layerId, back }: Props) {
  const queries = useQueryClient();
  const queryKey = ['layer-settings', workspaceId, layerId];
  const [notice, setNotice] = useState('');
  const detail = useQuery({
    queryKey, refetchOnMount: 'always', refetchOnWindowFocus: false,
    queryFn: async ({ signal }) => required(await api.GET('/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}', {
      signal, params: { path: { workspaceId, layerId } },
    })),
  });
  const permissions = useLayerPermissions(api, workspaceId, layerId, { refetchOnWindowFocus: false });
  const refreshCatalogue = () => Promise.all([
    queries.invalidateQueries({ queryKey: ['workspace-layers', workspaceId] }),
    queries.invalidateQueries({ queryKey: ['workspace-overview', workspaceId] }),
  ]);
  const refresh = () => {
    setNotice('');
    void detail.refetch();
    void permissions.refetch();
    void refreshCatalogue();
  };
  const save = useMutation({
    mutationFn: async (body: Schema['UpdateWorkspaceLayerRequest']) => required(await api.PUT(
      '/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}', { params: { path: { workspaceId, layerId } }, body })),
    onSuccess: async (updated) => {
      queries.setQueryData(queryKey, updated);
      setNotice('Layer settings saved.');
      await refreshCatalogue();
    },
    onError: error => {
      setNotice('');
      if (error instanceof GatewayError && (error.status === 401 || error.status === 403)) {
        void detail.refetch();
        void permissions.refetch();
        void refreshCatalogue();
      }
    },
  });
  const pending = detail.isFetching || permissions.isFetching;
  const accessDenied = [detail.error, permissions.error].find(error =>
    error instanceof GatewayError && (error.status === 401 || error.status === 403));
  const layer = detail.isSuccess && permissions.isSuccess ? detail.data : undefined;
  return <>
    <Title heading={pending || accessDenied || !layer ? 'Layer settings' : layer.settings.title}
      description={`Configure catalogue metadata and presentation for the selected layer in ${name}.`}>
      <button className="secondary" disabled={save.isPending} onClick={back}>Back to layers</button>
    </Title>
    {notice && !pending && !accessDenied && <p role="status" className="notice positive">{notice}</p>}
    {pending ? <p role="status">Loading layer settings…</p> : accessDenied ? <Failure error={accessDenied} retry={refresh} /> :
      detail.isError || permissions.isError ? <Failure error={detail.error ?? permissions.error} retry={refresh} /> :
      layer && permissions.isSuccess && <LayerSettingsEditor key={layer.version} layer={layer}
        editable={canWrite && permissions.data.edit} busy={save.isPending} error={save.error}
        submit={settings => { setNotice(''); save.mutate({ version: layer.version, settings }); }}
        refresh={() => { save.reset(); refresh(); }} />}
  </>;
}

type EditorProps = {
  layer: Layer; editable: boolean; busy: boolean; error: unknown;
  submit: (settings: Settings) => void; refresh: () => void;
};

function LayerSettingsEditor({ layer, editable, busy, error, submit, refresh }: EditorProps) {
  const [settings, setSettings] = useState(layer.settings);
  const changed = Object.entries(settings).some(([field, value]) => value !== layer.settings[field as keyof Settings]);
  const conflict = error instanceof GatewayError && error.status === 409;
  const blocked = !editable || busy || conflict;
  return <div className="columns">
    <form className="panel fields" onSubmit={event => {
      event.preventDefault();
      if (!blocked && changed && settings.title.trim() && window.confirm('Save catalogue settings for ' + layer.layerId + '?')) submit(settings);
    }}>
      <div><h2>Layer settings</h2><p>Catalogue metadata and access policy</p></div>
      {!editable && <p>Read-only access. Editing requires workspace write access and an exact layer Edit grant.</p>}
      <fieldset disabled={blocked} className="fields">
        <label>Display name<input value={settings.title} required maxLength={120} pattern={'.*\\S.*'}
          onChange={event => setSettings({ ...settings, title: event.target.value })} /></label>
        <label>Description<textarea value={settings.description} maxLength={1000} rows={3}
          onChange={event => setSettings({ ...settings, description: event.target.value })} /></label>
        <div className="two">
          <label>Colour<input type="color" value={settings.color} onChange={event => setSettings({ ...settings, color: event.target.value })} /></label>
          <label>Opacity<input type="number" value={Number.isFinite(settings.opacity) ? settings.opacity : ''} min={0} max={1} step="any" required
            onChange={event => setSettings({ ...settings, opacity: event.target.valueAsNumber })} /></label>
        </div>
      </fieldset>
      <label>Layer ID<input value={layer.layerId} readOnly /></label>
      <div className="two">
        <label>Geometry type<input value={layer.profile.geometryType} readOnly /></label>
        <label>Source CRS<input value={layer.profile.sourceCrs} readOnly /></label>
      </div>
      <label>Visibility<input value="Workspace grants" readOnly /></label>
      {Boolean(error) && <div role="alert" className="error">{message(error)}{conflict && <p>Reload the current settings before making a new change.</p>}</div>}
      <div className="form-actions actions">
        {editable && <button type="submit" disabled={blocked || !changed || !Number.isFinite(settings.opacity)}>Save settings</button>}
        <button type="button" className="secondary" disabled={busy} onClick={() => {
          if (!changed || window.confirm('Discard local changes and reload current settings?')) refresh();
        }}>Reload settings</button>
      </div>
    </form>
    <section className="panel fields" aria-label="Layer preview">
      <div><h2>Layer preview</h2><p>Symbol style preview, not geographic feature data</p></div>
      <div className="symbol-preview" role="img" aria-label={`${layer.profile.geometryType} symbol, ${settings.color}, opacity ${settings.opacity}`}>
        <span className={'symbol-' + layer.profile.geometryType.toLowerCase()} style={{ backgroundColor: settings.color, opacity: Number.isFinite(settings.opacity) ? settings.opacity : 0 }} />
      </div>
      <div className="pair">Catalogue status <Status active={layer.state === 'published'}>{layer.state === 'published' ? 'Published' : 'Draft'}</Status></div>
      <div className="pair">Published features <span>Not available</span></div>
      <div className="pair">Data delivery <span>Not connected</span></div>
      <div className="pair">License <strong>{layer.profile.attribution.license}</strong></div>
      <p>Staged data review requires the import workflow. No sample features are shown.</p>
    </section>
  </div>;
}
