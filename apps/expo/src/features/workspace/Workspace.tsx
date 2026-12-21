import { useState } from 'react';
import type { Gateway } from '../../infrastructure/api/gateway';
import { Navigation, NavItem } from '../admin/Navigation';
import { AuditLog } from '../audit/AuditLog';
import { Members } from './Members';
import { LayerCatalogue } from './LayerCatalogue';

export type WorkspaceProps = {
  api: Gateway;
  workspaceId: string;
  name: string;
  canWrite: boolean;
};

export function Workspace(props: WorkspaceProps) {
  const [page, setPage] = useState<'members' | 'layers' | 'audit'>('members');
  return <>
    <Navigation role="Workspace Admin" scope={props.name}>
      <NavItem icon="members" active={page === 'members'} onClick={() => setPage('members')}>Members &amp; access</NavItem>
      <NavItem icon="layers" active={page === 'layers'} onClick={() => setPage('layers')}>Layers</NavItem>
          <NavItem icon="audit" active={page === 'audit'} onClick={() => setPage('audit')}>Audit log</NavItem>
    </Navigation>
    <main className="content">
      {page === 'members' && <Members {...props} />}
      {page === 'layers' && <LayerCatalogue {...props} />}
      {page === 'audit' && <AuditLog api={props.api} scope={{ kind: 'workspace', id: props.workspaceId, name: props.name }} />}
    </main>
  </>;
}
