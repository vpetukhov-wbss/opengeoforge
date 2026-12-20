import { useDirectory } from './useDirectory';
import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import type { Gateway, Schema } from '../../infrastructure/api/gateway';
import { Failure, Icon, IdentityFields, identity, More, Status, Title } from '../admin/Controls';
import { addMember, revokeMember, useMembers, type Member } from '../admin/membership';
import { GrantEditor } from '../admin/GrantEditor';
import { RegisterLayer } from './RegisterLayer';

type Props = {
  api: Gateway;
  access: Schema['AdminContextResponse'];
  workspace?: Schema['WorkspaceResponse'];
  select: (workspace: Schema['WorkspaceResponse']) => void;
};

export function Assignments({ api, access, workspace, select }: Props) {
  const [manualId, setManualId] = useState('');
  const choices = useDirectory(api, access.canReadPlatform);
  const workspaces = choices.data?.pages.flatMap(page => page.workspaces) ?? [];
  const current = workspaces.find(item => item.id === workspace?.id) ?? workspace ?? workspaces[0];
  const id = current?.id ?? manualId;

  return <>
    <Title heading="Platform access" description="Review assignments and delegate workspace administration." />
    {access.canReadPlatform ? <div className="tools selection">
      <label className="with-icon"><Icon name="folder-field" />
        <select aria-label="Workspace" value={current?.id ?? ''} disabled={!current}
          onChange={event => {
            const next = workspaces.find(item => item.id === event.target.value);
            if (next) select(next);
          }}>
          {current && !workspaces.some(item => item.id === current.id) &&
            <option value={current.id}>{current.metadata.displayName} · {current.metadata.slug}</option>}
          {workspaces.map(item => <option key={item.id} value={item.id}>
            {item.metadata.displayName} · {item.metadata.slug}
          </option>)}
        </select>
      </label>
      <More query={choices} />
      {choices.isPending && <p role="status">Loading workspaces…</p>}
      {choices.isSuccess && !current && <p>Create a workspace to assign its administrator.</p>}
      <Failure error={choices.error} retry={() => void choices.refetch()} />
    </div> : !workspace && <form className="tools selection" onSubmit={event => {
      event.preventDefault();
      setManualId(String(new FormData(event.currentTarget).get('id')));
    }}>
      <input aria-label="Workspace ID" name="id" placeholder="Workspace ID" pattern="[a-fA-F0-9-]{36}" required />
      <button>Open workspace</button>
    </form>}
    {id && <WorkspaceAccess key={id} api={api} access={access} workspaceId={id}
      name={current?.metadata.displayName ?? id} paused={current?.state === 'paused'} />}
  </>;
}

function WorkspaceAccess({ api, access, workspaceId, name, paused }: Pick<Props, 'api' | 'access'> & {
  workspaceId: string; name: string; paused: boolean;
}) {
  const queries = useQueryClient();
  const members = useMembers(api, workspaceId);
  const [selection, setSelection] = useState<Member>();
  const [layerId, setLayerId] = useState('');
  const [layerInput, setLayerInput] = useState('');
  const administrators = members.data?.pages.flatMap(page => page.members).filter(row => row.role === 'administrator') ?? [];
  const administrator = administrators.find(row => row.id === selection?.id) ?? selection ?? administrators[0];
  const canDelegate = access.canDelegatePlatform && !paused;
  const refresh = () => queries.invalidateQueries({ queryKey: ['members', workspaceId] });
  const assign = useMutation({
    mutationFn: (form: FormData) => addMember(api, workspaceId, { ...identity(form), role: 'administrator' }),
    onSuccess: async member => {
      setSelection(member);
      await refresh();
    },
  });
  const revoke = useMutation({
    mutationFn: (memberId: string) => revokeMember(api, workspaceId, memberId),
    onSuccess: async () => {
      setSelection(undefined);
      assign.reset();
      await refresh();
      await queries.invalidateQueries({ queryKey: ['context'] });
    },
  });

  return <>
    <div className="columns">
      <div className="fields">
        <section className="panel table-panel">
          <div className="intro"><h2>Administrator assignments</h2><p>{name}</p></div>
          {members.isPending ? <p className="empty" role="status">Loading administrators…</p> :
            members.isError ? <Failure error={members.error} retry={() => void members.refetch()} /> : <>
              <div className="scroll"><table>
                <thead><tr><th>Account</th><th>Issuer</th><th>Status</th>{canDelegate && <th>Action</th>}</tr></thead>
                <tbody>{administrators.map(row => <tr key={row.id} aria-selected={row.id === administrator?.id}>
                  <td><button className="row-link" onClick={() => setSelection(row)}>{row.subject}</button></td>
                  <td>{row.issuer}</td><td><Status active={!paused}>{paused ? 'Paused' : 'Active'}</Status></td>
                  {canDelegate && <td><button className="quiet" disabled={revoke.isPending} onClick={() => {
                    if (window.confirm('Revoke administration and all layer grants for ' + row.subject + ' in ' + name + '?')) revoke.mutate(row.id);
                  }}>Revoke</button></td>}
                </tr>)}</tbody>
              </table></div>
              {!administrators.length && <p className="empty">No administrators on the loaded pages.</p>}
              {members.hasNextPage && <footer><More query={members} /></footer>}
            </>}
          <Failure error={revoke.error} retry={() => void members.refetch()} />
        </section>
        {administrator && canDelegate && members.isSuccess && <section className="panel fields">
          <div><h2>Layer grants</h2><p>{administrator.subject} · {administrator.issuer}</p></div>
          <form className="actions" onSubmit={event => { event.preventDefault(); setLayerId(layerInput); }}>
            <input aria-label="Registered layer ID" placeholder="Registered layer ID" required maxLength={64}
              pattern="[a-z][a-z0-9]*(-[a-z0-9]+)*" value={layerInput} onChange={event => {
                setLayerInput(event.target.value);
                setLayerId('');
              }} />
            <button className="secondary">Load grants</button>
          </form>
          {layerId && <GrantEditor key={administrator.id + layerId} api={api}
            workspaceId={workspaceId} member={administrator} layerId={layerId} editable={access.platformGrantScopes} />}
        </section>}
      </div>
      <div className="fields">
        {canDelegate ? <form className="panel fields" onSubmit={event => {
          event.preventDefault();
          const form = new FormData(event.currentTarget);
          if (window.confirm('Assign ' + String(form.get('subject')) + ' as Workspace Admin for ' + name + '?')) assign.mutate(form);
        }}>
          <div><h2>Assign Workspace Admin</h2><p>Delegate administration of {name}.</p></div>
          <IdentityFields />
          <div className="hint"><Icon name="role" />Workspace Admin</div>
          <Failure error={assign.error} />
          {assign.isSuccess && <p role="status">Administrator assigned.</p>}
          <button disabled={assign.isPending}>Save assignment</button>
        </form> : <p className="notice">{paused ? 'Resume this workspace to change access.' : 'Viewing assignments. Delegation access is required for changes.'}</p>}
        {canDelegate && access.canWritePlatform && <RegisterLayer api={api} workspaceId={workspaceId}
          registered={id => { setLayerInput(id); setLayerId(id); }} />}
      </div>
    </div>
    <div className="notice"><Icon name="notice-lock" />
      <div><strong>Layer access requires separate grants</strong><p>Assign only the operations this administrator needs to manage.</p></div>
    </div>
  </>;
}
