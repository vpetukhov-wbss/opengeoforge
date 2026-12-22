import { useState } from 'react';
import type { Gateway, Schema } from '../../infrastructure/api/gateway';
import { Navigation, NavItem } from '../admin/Navigation';
import { Directory } from './Directory';
import { WorkspaceForm } from './WorkspaceForm';
import { AuditLog } from '../audit/AuditLog';
import { Assignments } from './Assignments';
import { PlatformOverview } from './PlatformOverview';

type Page = 'overview' | 'directory' | 'create' | 'edit' | 'access' | 'audit';
type Workspace = Schema['WorkspaceResponse'];

export function Platform({ api, access }: { api: Gateway; access: Schema['AdminContextResponse'] }) {
  const [page, setPage] = useState<Page>(access.canReadPlatform ? 'overview' : access.canWritePlatform ? 'create' : 'access');
  const [selection, setSelection] = useState<Workspace>();
  const [selectedId, setSelectedId] = useState<string>();
  const [notice, setNotice] = useState('');

  function show(next: Page, workspace?: Workspace) {
    setSelection(workspace);
    if (workspace) setSelectedId(workspace.id);
    setNotice('');
    setPage(next);
  }

  return <>
    <Navigation role="Super Admin" scope="Entire installation">
      {access.canReadPlatform && <NavItem icon="overview" active={page === 'overview'} onClick={() => show('overview')}>Overview</NavItem>}
      {(access.canReadPlatform || access.canWritePlatform) && <NavItem icon="folder" active={page === 'directory' || page === 'create' || page === 'edit'}
        onClick={() => show('directory')}>Workspaces</NavItem>}
      {(access.canReadPlatform || access.canDelegatePlatform) && <NavItem icon="shield" active={page === 'access'}
        onClick={() => show('access', selection)}>Platform access</NavItem>}
      {access.canReadPlatform && <NavItem icon="audit" active={page === 'audit'} onClick={() => show('audit')}>Audit log</NavItem>}
    </Navigation>
    <main className="content">
      {notice && <p role="status" className="notice positive">{notice}</p>}
      {page === 'overview' && access.canReadPlatform && <PlatformOverview api={api}
        viewWorkspaces={() => show('directory')} viewAssignments={workspace => show('access', workspace)} />}
      {page === 'directory' && <Directory api={api} access={access} selectedId={selectedId} select={setSelectedId}
        edit={workspace => show(workspace ? 'edit' : 'create', workspace)}
        manage={workspace => show('access', workspace)} />}
      {(page === 'create' || page === 'edit') && access.canWritePlatform && <WorkspaceForm
        api={api} workspace={selection} cancel={() => show('directory')}
        complete={result => {
          show(page === 'create' && access.canDelegatePlatform ? 'access' : 'directory', result);
          setNotice(result.metadata.displayName + (page === 'create' ? ' created.' : ' updated.'));
        }} />}
      {page === 'audit' && access.canReadPlatform && <AuditLog api={api} scope={{ kind: 'platform' }} />}
      {page === 'access' && <Assignments api={api} access={access} workspace={selection}
        select={workspace => show('access', workspace)} />}
    </main>
  </>;
}
