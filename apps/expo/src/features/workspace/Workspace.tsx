import { useState } from 'react';
import type { Gateway } from '../../infrastructure/api/gateway';
import { Navigation, NavItem } from '../admin/Navigation';
import { Members } from './Members';
import { LayerCatalogue } from './LayerCatalogue';

export type WorkspaceProps = {
  api: Gateway;
  workspaceId: string;
  name: string;
  canWrite: boolean;
};

export function Workspace(props: WorkspaceProps) {
  const [page, setPage] = useState<'members' | 'layers'>('members');
  return <>
    <Navigation role="Workspace Admin" scope={props.name}>
      <NavItem icon="members" active={page === 'members'} onClick={() => setPage('members')}>Members &amp; access</NavItem>
      <NavItem icon="layers" active={page === 'layers'} onClick={() => setPage('layers')}>Layers</NavItem>
    </Navigation>
    <main className="content">
      {page === 'members' ? <Members {...props} /> : <LayerCatalogue {...props} />}
    </main>
  </>;
}
