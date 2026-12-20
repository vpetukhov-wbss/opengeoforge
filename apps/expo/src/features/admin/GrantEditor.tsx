import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { Gateway } from '../../infrastructure/api/gateway';
import { Failure, Status } from './Controls';
import { operations, readGrants, setGrant, type GrantTarget, type Member, type Permissions } from './membership';

const labels = {
  discover: 'Discover layer', render: 'Render on map', query: 'Query features', edit: 'Edit features',
};

type Props = {
  api: Gateway;
  workspaceId: string;
  layerId: string;
  member: Member;
  editable?: Permissions | null;
};

export function GrantEditor({ api, workspaceId, layerId, member, editable }: Props) {
  const target: GrantTarget = { workspaceId, layerId, memberId: member.id };
  const queryKey = ['grants', target];
  const saved = useQuery({
    queryKey,
    queryFn: ({ signal }) => readGrants(api, target, signal),
    refetchOnWindowFocus: false,
  });
  const queries = useQueryClient();
  const [changes, setChanges] = useState<Partial<Permissions>>({});
  const save = useMutation({
    mutationFn: async (desired: Partial<Permissions>) => {
      // The Gateway commits one operation at a time. Remove access before adding any.
      for (const allow of [false, true]) {
        for (const op of operations) {
          if (desired[op] === allow && editable?.[op]) await setGrant(api, target, op, allow);
        }
      }
    },
    onSettled: async () => {
      setChanges({});
      await queries.invalidateQueries({ queryKey });
    },
  });
  if (saved.isPending) return <p role="status">Loading grants…</p>;
  if (saved.isError) return <Failure error={saved.error} retry={() => void saved.refetch()} />;

  const dirty = operations.some(op => editable?.[op] && changes[op] !== undefined && changes[op] !== saved.data[op]);
  return <div className="fields">
    <fieldset disabled={save.isPending || saved.isFetching}>
      <legend>Layer permissions</legend>
      {operations.map(op => {
        const allowed = editable?.[op] ? changes[op] ?? saved.data[op] : saved.data[op];
        return <label key={op} className="operation">
          {labels[op]}
          <span className="grant-value">
            <span aria-hidden="true"><Status active={allowed}>{allowed ? 'Allowed' : 'Off'}</Status></span>
            <input type="checkbox" aria-label={labels[op]} checked={allowed} disabled={!editable?.[op]}
              onChange={event => {
                save.reset();
                setChanges({ ...changes, [op]: event.target.checked });
              }} />
          </span>
        </label>;
      })}
    </fieldset>
    {save.isError && <div>
      <Failure error={save.error} />
      <p>Some changes may have been saved. Review the current grants before retrying.</p>
    </div>}
    {save.isSuccess && <p role="status">Grants saved.</p>}
    {editable && <button disabled={!dirty || save.isPending || saved.isFetching} onClick={() => {
      const desired: Partial<Permissions> = {};
      for (const op of operations) {
        const value = changes[op];
        if (editable[op] && value !== undefined && value !== saved.data[op]) desired[op] = value;
      }
      if (window.confirm('Save these grants for ' + member.subject + ' (' + member.issuer + ') on ' + layerId + '?')) {
        save.mutate(desired);
      }
    }}>Save grants</button>}
  </div>;
}
