import { useState } from 'react';
import type { Gateway } from '../../infrastructure/api/gateway';
import { Navigation, NavItem } from '../admin/Navigation';
import { AuditLog } from '../audit/AuditLog';
import { Members } from './Members';
import { LayerCatalogue } from './LayerCatalogue';
import { WorkspaceOverview } from './WorkspaceOverview';

export type WorkspaceProps = {
  api: Gateway;
  workspaceId: string;
  name: string;
  canWrite: boolean;
};

export function Workspace(props: WorkspaceProps) {
  const [page, setPage] = useState<'overview' | 'members' | 'layers' | 'audit'>('overview');
  const [layerId, setLayerId] = useState<string>();
  function showLayers(id?: string) {
    setLayerId(id);
    setPage('layers');
  }
  return <>
    <Navigation role="Workspace Admin" scope={props.name}>
      <NavItem icon="overview" active={page === 'overview'} onClick={() => setPage('overview')}>Overview</NavItem>
      <NavItem icon="members" active={page === 'members'} onClick={() => setPage('members')}>Members &amp; access</NavItem>
      <NavItem icon="layers" active={page === 'layers'} onClick={() => showLayers()}>Layers</NavItem>
      <NavItem icon="audit" active={page === 'audit'} onClick={() => setPage('audit')}>Audit log</NavItem>
    </Navigation>
    <main className="content">
      {page === 'overview' && <WorkspaceOverview {...props} manageLayers={showLayers}
        manageMembers={() => setPage('members')} viewAudit={() => setPage('audit')} />}
      {page === 'members' && <Members {...props} />}
      {page === 'layers' && <LayerCatalogue {...props} initialLayerId={layerId} />}
      {page === 'audit' && <AuditLog api={props.api} scope={{ kind: 'workspace', id: props.workspaceId, name: props.name }} />}
    </main>
  </>;
}
