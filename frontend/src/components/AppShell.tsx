'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';

const nav = [
  { label: 'Overview', href: '/overview', icon: '⌂' },
  { label: 'Inbox', href: '/inbox', icon: '✉' },
  { label: 'Comments', href: '/comments', icon: '◌' },
  { label: 'Approvals', href: '/approvals', icon: '✓' },
  { label: 'Marketing', href: '/marketing', icon: '✦' },
  { label: 'Negotiations', href: '/negotiations', icon: '৳' },
  { label: 'Analytics', href: '/analytics', icon: '▥' },
  { label: 'Restock', href: '/restock', icon: '□' },
  { label: 'Products', href: '/products', icon: '◇' },
];

export default function AppShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">
          <div className="brand-mark">C</div>
          <div><div className="brand-title">Co-Pilot</div><div className="brand-sub">AI Business Operations</div></div>
        </div>
        <div className="nav-section">Workspace</div>
        {nav.map((item) => {
          const active = pathname === item.href || pathname.startsWith(item.href + '/');
          return <Link className={`nav-item ${active ? 'active' : ''}`} href={item.href} key={item.href}><span className="nav-icon">{item.icon}</span>{item.label}</Link>;
        })}
        <div className="nav-section">Account</div>
        <Link className={`nav-item ${pathname.startsWith('/settings') ? 'active' : ''}`} href="/settings"><span className="nav-icon">⚙</span>Settings</Link>
        <div className="sidebar-bottom">
          <div className="connection"><div className="connection-row"><span className="dot"/> Facebook Page connected</div><small>Urban Loom · Connected 2m ago</small></div>
          <div className="user-mini"><div className="avatar">SA</div><div><div className="user-name">Seller Admin</div><div className="user-role">Business owner</div></div></div>
        </div>
      </aside>
      <main className="main">
        <header className="topbar">
          <div><div className="page-kicker">Urban Loom · AI Operations</div><h1 className="page-title">{titleFor(pathname)}</h1></div>
          <div className="top-actions"><input className="search" placeholder="Search products, customers..."/><button className="icon-button" aria-label="Notifications">♢</button><button className="icon-button" aria-label="Help">?</button></div>
        </header>
        {children}
      </main>
    </div>
  );
}

function titleFor(path: string) {
  if (path.startsWith('/overview')) return 'Good morning, Samira';
  if (path.startsWith('/inbox')) return 'Unified Inbox';
  if (path.startsWith('/comments')) return 'Comment Handling';
  if (path.startsWith('/approvals')) return 'Pending Approvals';
  if (path.startsWith('/marketing')) return 'Product Marketing';
  if (path.startsWith('/negotiations')) return 'Price Negotiations';
  if (path.startsWith('/analytics')) return 'Business Growth Analytics';
  if (path.startsWith('/restock')) return 'Restock Suggestions';
  if (path.startsWith('/products')) return 'Products';
  return 'Settings';
}
