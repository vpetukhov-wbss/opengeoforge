import type { ReactNode } from 'react';
import { Brand, Icon } from './Controls';

export function Navigation({ role, scope, children }: { role: string; scope: string; children: ReactNode }) {
  return <aside>
    <Brand />
    <div className="scope"><strong>{role}</strong><span>{scope}</span></div>
    <nav aria-label="Administration">{children}</nav>
    <div className="operator">
      <span><Icon name="shield-active" /></span>
      <div><strong>{role}</strong><small>{scope}</small></div>
    </div>
  </aside>;
}

export function NavItem({ icon, active, onClick, children }: {
  icon: string; active: boolean; onClick: () => void; children: ReactNode;
}) {
  return <button aria-current={active ? 'page' : undefined} onClick={onClick}>
    <Icon name={active ? icon + '-active' : icon} />{children}
  </button>;
}
