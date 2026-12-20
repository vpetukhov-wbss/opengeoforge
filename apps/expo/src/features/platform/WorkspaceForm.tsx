import { useMutation, useQueryClient } from '@tanstack/react-query';
import { required, type Gateway, type Schema } from '../../infrastructure/api/gateway';
import { Failure, Icon, Title } from '../admin/Controls';

type Props = {
  api: Gateway;
  workspace?: Schema['WorkspaceResponse'];
  cancel: () => void;
  complete: (workspace: Schema['WorkspaceResponse']) => void;
};

export function WorkspaceForm({ api, workspace, cancel, complete }: Props) {
  const queries = useQueryClient();
  const save = useMutation({
    mutationFn: async (metadata: Schema['WorkspaceMetadata']) => workspace
      ? required(await api.PUT('/api/v1/admin/workspaces/{workspaceId}', {
        params: { path: { workspaceId: workspace.id } },
        body: { metadata, version: workspace.version },
      }))
      : required(await api.POST('/api/v1/admin/workspaces', { body: metadata })),
    onSuccess: async result => {
      await queries.invalidateQueries({ queryKey: ['directory'] });
      complete(result);
    },
  });

  return <>
    <Title heading={workspace ? 'Edit workspace' : 'Create workspace'}
      description={workspace ? 'Update workspace details.' : 'Create a workspace, then assign its first administrator.'}>
      <button className="secondary" disabled={save.isPending} onClick={cancel}>Back to workspaces</button>
    </Title>
    <div className="columns">
      <form className="panel fields" onSubmit={event => {
        event.preventDefault();
        const form = new FormData(event.currentTarget);
        save.mutate({
          displayName: String(form.get('displayName')).trim(),
          slug: String(form.get('slug')),
          description: String(form.get('description')),
        });
      }}>
        <h2>Workspace setup</h2>
        <label>Workspace name
          <input required name="displayName" maxLength={120} defaultValue={workspace?.metadata.displayName} />
        </label>
        <label>Workspace slug
          <input required name="slug" maxLength={64} pattern="[a-z0-9]+(-[a-z0-9]+)*"
            title="Lowercase letters and digits separated by single hyphens"
            defaultValue={workspace?.metadata.slug} placeholder="sofia-utilities" />
        </label>
        <label>Description
          <textarea name="description" rows={3} maxLength={1000} defaultValue={workspace?.metadata.description ?? ''} />
        </label>
        <Failure error={save.error} />
        <div className="actions form-actions">
          <button disabled={save.isPending}>{workspace ? 'Save changes' : 'Create workspace'}</button>
          <button className="secondary" type="button" disabled={save.isPending} onClick={cancel}>Cancel</button>
        </div>
      </form>
      <section className="panel fields">
        <h2>{workspace ? 'Workspace identity' : 'Initial configuration'}</h2>
        {workspace ? <p>Permanent ID <code>{workspace.id}</code></p> : <>
          <div className="pair">New layers <code>0</code></div>
          <div className="pair">Initial status <strong>Active</strong></div>
        </>}
        <div className="notice positive"><Icon name="verified" />
          <div><strong>Layer grants are scoped</strong><p>Grant operations separately after registering a layer.</p></div>
        </div>
      </section>
    </div>
  </>;
}
