import type { ReactNode } from 'react';
import { message } from '../../infrastructure/api/gateway';

export function Icon({ name }: { name: string }) {
  return <img alt="" src={'/icons/' + name + '.svg'} />;
}

export function Brand() {
  return <div className="brand"><span><Icon name="brand" /></span>OpenGeoForge</div>;
}

export function Title({ heading, description, children }: {
  heading: string; description: string; children?: ReactNode;
}) {
  return <div className="title">
    <div><h1>{heading}</h1><p>{description}</p></div>
    {children}
  </div>;
}

export function Failure({ error, retry }: { error: unknown; retry?: () => void }) {
  if (!error) return null;
  return <div className="error" role="alert">
    {message(error)} {retry && <button className="secondary" onClick={retry}>Refresh</button>}
  </div>;
}

export function Status({ active, children }: { active: boolean; children: ReactNode }) {
  return <span className={active ? 'badge good' : 'badge'}>
    <Icon name={active ? 'active' : 'neutral'} />{children}
  </span>;
}

export function Search({ label, value, onChange }: {
  label: string; value: string; onChange: (value: string) => void;
}) {
  return <label className="with-icon search">
    <Icon name="search" />
    <input type="search" placeholder={label} aria-label={label} value={value}
      onChange={event => onChange(event.target.value)} />
  </label>;
}

export function IdentityFields() {
  return <>
    <label>Issuer URL
      <input name="issuer" type="url" pattern="https://.+" required maxLength={1024}
        placeholder="https://identity.example.org" autoComplete="off" />
    </label>
    <label>Account subject
      <span className="with-icon"><Icon name="account" />
        <input name="subject" maxLength={256} required placeholder="Exact subject from the identity provider" autoComplete="off" />
      </span>
    </label>
  </>;
}

export function identity(form: FormData) {
  return { issuer: String(form.get('issuer')), subject: String(form.get('subject')) };
}

export function More({ query }: { query: {
  hasNextPage: boolean; isFetchingNextPage: boolean; fetchNextPage: () => Promise<unknown>;
} }) {
  if (!query.hasNextPage) return null;
  return <button className="secondary" disabled={query.isFetchingNextPage}
    onClick={() => void query.fetchNextPage()}>{query.isFetchingNextPage ? 'Loading…' : 'Load more'}</button>;
}
