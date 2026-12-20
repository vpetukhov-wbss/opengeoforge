import { useMutation } from '@tanstack/react-query';
import { required, type Gateway, type Schema } from '../../infrastructure/api/gateway';
import { Failure } from '../admin/Controls';

export function RegisterLayer({ api, workspaceId, registered }: {
  api: Gateway; workspaceId: string; registered: (id: string) => void;
}) {
  const registration = useMutation({
    mutationFn: async (body: Schema['RegisterWorkspaceLayerRequest']) =>
      required(await api.POST('/api/v1/admin/workspaces/{workspaceId}/layers', {
        params: { path: { workspaceId } }, body,
      })),
    onSuccess: layer => registered(layer.layerId),
  });

  return <details className="panel">
    <summary>Register layer</summary>
    <form className="fields" onSubmit={event => {
      event.preventDefault();
      const form = new FormData(event.currentTarget);
      const geometryType = form.get('geometry');
      if (geometryType !== 'Point' && geometryType !== 'LineString' && geometryType !== 'Polygon') return;
      const number = (field: string) => Number(form.get(field));
      registration.mutate({
        layerId: String(form.get('layerId')),
        profile: {
          geometryType, sourceCrs: String(form.get('crs')),
          bounds: { west: number('west'), south: number('south'), east: number('east'), north: number('north') },
          attribution: { license: String(form.get('license')), source: String(form.get('source')) },
        },
        settings: { title: String(form.get('title')), description: '', color: '#185E4A', opacity: 1 },
      });
    }}>
      <p>Register draft metadata, then grant the administrator access to this layer.</p>
      <label>Layer ID<input name="layerId" pattern="[a-z][a-z0-9]*(-[a-z0-9]+)*" maxLength={64} required /></label>
      <label>Layer title<input name="title" maxLength={120} required /></label>
      <div className="two">
        <label>Geometry<select name="geometry"><option>Point</option><option>LineString</option><option>Polygon</option></select></label>
        <label>Source CRS<select name="crs"><option>EPSG:4326</option><option>EPSG:3857</option></select></label>
      </div>
      <fieldset><legend>Coverage in longitude and latitude (CRS84)</legend>
        <div className="two">{['West', 'South', 'East', 'North'].map(name => {
          const limit = name === 'West' || name === 'East' ? 180 : 90;
          return <label key={name}>{name}
            <input name={name.toLowerCase()} type="number" step="any" min={-limit} max={limit} required />
          </label>;
        })}</div>
      </fieldset>
      <label>License<input name="license" maxLength={64} required /></label>
      <label>Source URL<input name="source" maxLength={512} type="url" pattern="https://.+" required /></label>
      <Failure error={registration.error} />
      {registration.isSuccess && <p role="status">Draft registered. Review the layer grants.</p>}
      <button disabled={registration.isPending}>Register draft</button>
    </form>
  </details>;
}
