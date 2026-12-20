import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Failure, Icon, identity, IdentityFields, More, Search, Title } from '../admin/Controls';
import { GrantEditor } from '../admin/GrantEditor';
import { addMember, revokeMember, useMembers, type Member } from '../admin/membership';
import { useLayers, useLayerPermissions } from './layers';
import type { WorkspaceProps } from './Workspace';

export function Members(props: WorkspaceProps) {
  const { api, workspaceId, name, canWrite } = props;
  const [search, setSearch] = useState('');
  const [role, setRole] = useState('');
  const [adding, setAdding] = useState(false);
  const [selectedId, setSelectedId] = useState('');
  const queries = useQueryClient();
  const members = useMembers(api, workspaceId);
  const refresh = () => queries.invalidateQueries({ queryKey: ['members', workspaceId] });
  const add = useMutation({
    mutationFn: (form: FormData) => addMember(api, workspaceId, { ...identity(form), role: 'member' }),
    onSuccess: async result => {
      await refresh();
      setSearch('');
      setRole('');
      setSelectedId(result.id);
      setAdding(false);
    },
  });
  const remove = useMutation({
    mutationFn: (memberId: string) => revokeMember(api, workspaceId, memberId),
    onSuccess: async () => {
      setSelectedId('');
      add.reset();
      await refresh();
    },
  });
  const rows = members.data?.pages.flatMap(page => page.members) ?? [];
  const matches = rows.filter(member => (!role || member.role === role) &&
    [member.subject, member.issuer].some(value => value.toLowerCase().includes(search.trim().toLowerCase())));
  const selected = matches.find(row => row.id === selectedId) ??
    (!selectedId ? matches.find(row => row.role === 'member') : undefined);
  const busy = add.isPending || remove.isPending;

  return <>
    <Title heading="Members & access" description="Manage workspace membership and grant operations on individual layers.">
      {canWrite && !adding && members.isSuccess && <button onClick={() => {
        add.reset();
        setAdding(true);
      }}>Add member</button>}
    </Title>
    {members.isError ? <Failure error={members.error} retry={() => void members.refetch()} /> :
      members.isPending ? <p role="status">Loading members…</p> : <>
        <div className="columns">
          <div className="fields">
            <section className="panel table-panel">
              <div className="intro"><h2>Workspace members</h2><p>Directory identities assigned to {name}</p></div>
              <div className="tools">
                <Search label="Find by subject or issuer" value={search} onChange={setSearch} />
                <label className="filter"><select value={role} aria-label="Filter by role"
                  onChange={event => setRole(event.target.value)}>
                  <option value="">All roles</option>
                  <option value="administrator">Workspace Admin</option>
                  <option value="member">Member</option>
                </select><Icon name="filter" /></label>
              </div>
              <div className="scroll"><table>
                <thead><tr><th>Member</th><th>Issuer</th><th>Role</th></tr></thead>
                <tbody>{matches.map(row => <tr key={row.id} aria-selected={row.id === selected?.id}>
                  <td><button className="row-link" disabled={busy} onClick={() => setSelectedId(row.id)}>
                    {row.subject}
                  </button></td>
                  <td>{row.issuer}</td><td>{row.role === 'administrator' ? 'Workspace Admin' : 'Member'}</td>
                </tr>)}</tbody>
              </table></div>
              {!matches.length && <p className="empty">No matching members on the loaded pages.</p>}
              <footer>{matches.length} of {rows.length} loaded <More query={members} /></footer>
            </section>
            {add.isSuccess && <p className="notice positive" role="status">{add.data.subject} is a member of {name}.</p>}
            {remove.isSuccess && <p className="notice positive" role="status">Member and layer grants removed.</p>}
            <Failure error={remove.error} retry={() => void members.refetch()} />
            {canWrite && adding && <form className="panel fields" onSubmit={event => {
              event.preventDefault();
              remove.reset();
              add.mutate(new FormData(event.currentTarget));
            }}>
              <div><h2>Add member</h2><p>New members start with no layer grants.</p></div>
              <IdentityFields />
              <Failure error={add.error} />
              <div className="actions">
                <button disabled={busy}>Save member</button>
                <button type="button" className="secondary" disabled={busy} onClick={() => setAdding(false)}>Cancel</button>
              </div>
            </form>}
          </div>
          <section className="panel fields">
            <div><h2>Layer grants</h2><p>{selected ? selected.subject + ' · ' + selected.issuer : 'Select a member to review access.'}</p></div>
            {selected && <MemberGrants key={selected.id} {...props} member={selected} />}
            {canWrite && selected?.role === 'member' && <div className="member-actions form-actions">
              <button className="secondary" disabled={busy} onClick={() => {
                if (window.confirm('Remove ' + selected.subject + ' and all their grants in ' + name + '?')) remove.mutate(selected.id);
              }}>Remove member</button>
            </div>}
          </section>
        </div>
        <div className="notice"><Icon name="notice-shield" />
          <div><strong>Layer grants are scoped</strong>
            <p>{canWrite ? 'You can grant members only the operations you hold on the selected layer.' :
              'You have read-only access to this workspace.'}</p></div>
        </div>
      </>}
  </>;
}

function MemberGrants({ api, workspaceId, canWrite, member }: WorkspaceProps & { member: Member }) {
  const layers = useLayers(api, workspaceId);
  const [selected, setSelected] = useState('');
  if (layers.isPending) return <p role="status">Loading layers…</p>;
  if (layers.isError) return <Failure error={layers.error} retry={() => void layers.refetch()} />;
  const rows = layers.data.pages.flatMap(page => page.layers);
  if (!rows.length) return <p>No layers are available to your account.</p>;
  const layerId = rows.find(row => row.layerId === selected)?.layerId ?? rows[0]?.layerId;
  return <>
    <label>Layer
      <span className="with-icon"><Icon name="layer-field" />
        <select value={layerId} onChange={event => setSelected(event.target.value)}>
          {rows.map(row => <option value={row.layerId} key={row.layerId}>{row.settings.title} · {row.layerId}</option>)}
        </select>
      </span>
    </label>
    <More query={layers} />
    {layerId && <ScopedGrants key={layerId} api={api} layerId={layerId} workspaceId={workspaceId}
      member={member} canWrite={canWrite} />}
  </>;
}

function ScopedGrants({ api, workspaceId, canWrite, layerId, member }: Omit<WorkspaceProps, 'name'> & {
  layerId: string; member: Member;
}) {
  const effective = useLayerPermissions(api, workspaceId, layerId);
  if (effective.isPending) return <p role="status">Checking your permissions…</p>;
  if (effective.isError) return <Failure error={effective.error} retry={() => void effective.refetch()} />;
  return <>
    {member.role === 'administrator' && <p>Platform delegates manage administrator grants.</p>}
    <GrantEditor api={api} workspaceId={workspaceId} layerId={layerId} member={member}
      editable={canWrite && member.role === 'member' ? effective.data : null} />
  </>;
}
