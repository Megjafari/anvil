import { useQuery } from "@tanstack/react-query";
import { useEffect, useState, type ReactNode } from "react";
import { NavLink, Outlet, useMatch } from "react-router";
import { fetchCurrentUser } from "../api/currentUser";
import { AnvilMark, MenuIcon, RepositoriesIcon, SessionsIcon, SidebarIcon } from "../ui/icons";

const navigation = [
  { to: "/", label: "Sessions", icon: <SessionsIcon /> },
  { to: "/repositories", label: "Repositories", icon: <RepositoriesIcon /> },
] as const;

const collapsedKey = "anvil.sidebarCollapsed";

function useCurrentLogin(): string | null {
  const currentUser = useQuery({
    queryKey: ["currentUser"],
    queryFn: ({ signal }) => fetchCurrentUser(signal),
    staleTime: Infinity,
  });
  return currentUser.data?.login ?? null;
}

function useCollapsed(): [boolean, () => void] {
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem(collapsedKey) === "true");
  const toggle = () => {
    setCollapsed((current) => {
      localStorage.setItem(collapsedKey, String(!current));
      return !current;
    });
  };
  return [collapsed, toggle];
}

export function AppLayout() {
  const login = useCurrentLogin();
  const [collapsed, toggleCollapsed] = useCollapsed();
  const [drawerOpen, setDrawerOpen] = useState(false);
  // A session fills the screen; on a phone it keeps its own header instead of the menu bar.
  const inSession = useMatch("/sessions/*") !== null;
  useEffect(() => {
    if (!drawerOpen) {
      return undefined;
    }

    const close = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setDrawerOpen(false);
      }
    };
    window.addEventListener("keydown", close);
    return () => { window.removeEventListener("keydown", close); };
  }, [drawerOpen]);

  return (
    <div className="flex min-h-dvh pt-[env(safe-area-inset-top)] pr-[env(safe-area-inset-right)] pb-[env(safe-area-inset-bottom)] pl-[env(safe-area-inset-left)]">
      <aside
        className={`sticky top-0 hidden h-dvh shrink-0 border-r border-line/70 bg-surface/60 transition-[width] duration-200 ease-out lg:flex ${collapsed ? "w-16" : "w-60"}`}
      >
        <Sidebar collapsed={collapsed} login={login} footer={<CollapseButton collapsed={collapsed} onToggle={toggleCollapsed} />} />
      </aside>

      {drawerOpen && (
        <div className="fixed inset-0 z-30 lg:hidden">
          <button
            type="button"
            aria-label="Close menu"
            className="absolute inset-0 bg-black/60"
            onClick={() => { setDrawerOpen(false); }}
          />
          <div id="main-menu" className="relative flex h-full w-72 max-w-[85%] border-r border-line bg-surface shadow-2xl shadow-black/50">
            <Sidebar collapsed={false} login={login} onNavigate={() => { setDrawerOpen(false); }} />
          </div>
        </div>
      )}

      <div className="flex min-w-0 flex-1 flex-col">
        {!inSession && (
          <header className="sticky top-0 z-10 flex h-14 items-center gap-2 border-b border-line/70 bg-canvas/80 px-2 backdrop-blur-md lg:hidden">
            <button
              type="button"
              aria-label="Open menu"
              aria-expanded={drawerOpen}
              aria-controls="main-menu"
              onClick={() => { setDrawerOpen(true); }}
              className="inline-flex size-11 items-center justify-center rounded-xl text-muted transition-colors hover:bg-raised hover:text-ink"
            >
              <MenuIcon />
            </button>
            <Brand />
          </header>
        )}
        {inSession ? (
          <Outlet />
        ) : (
          <main className="mx-auto w-full max-w-screen-2xl flex-1 px-4 pt-7 pb-10 lg:px-8">
            <Outlet />
          </main>
        )}
      </div>
    </div>
  );
}

interface SidebarProps {
  readonly collapsed: boolean;
  readonly login: string | null;
  readonly footer?: ReactNode;
  readonly onNavigate?: () => void;
}

function Sidebar({ collapsed, login, footer, onNavigate }: SidebarProps) {
  return (
    <div className="flex w-full flex-col gap-6 p-3">
      <div className="flex h-10 items-center px-0.5">
        <Brand hideName={collapsed} />
      </div>
      <nav aria-label="Main" className="flex flex-col gap-1">
        {navigation.map((item) => (
          <NavLink
            key={item.to}
            to={item.to}
            end
            title={collapsed ? item.label : undefined}
            onClick={onNavigate}
            className={({ isActive }) =>
              `flex min-h-11 items-center gap-3 rounded-xl px-3 text-sm font-medium transition-colors ${isActive ? "bg-raised text-ink shadow-sm shadow-black/30" : "text-muted hover:bg-raised/60 hover:text-ink"}`
            }
          >
            <span className="shrink-0">{item.icon}</span>
            <span className={collapsed ? "sr-only" : "truncate"}>{item.label}</span>
          </NavLink>
        ))}
      </nav>
      <div className="mt-auto flex flex-col gap-2">
        {login && !collapsed && (
          <p title={`Signed in as ${login}`} className="truncate px-3 text-xs text-muted">
            {login}
          </p>
        )}
        {footer}
      </div>
    </div>
  );
}

function Brand({ hideName = false }: { readonly hideName?: boolean }) {
  return (
    <span className="flex min-w-0 items-center gap-3">
      <span className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-accent/15 text-accent ring-1 ring-accent/25">
        <AnvilMark />
      </span>
      <span className={hideName ? "sr-only" : "text-base font-semibold tracking-tight"}>Anvil</span>
    </span>
  );
}

function CollapseButton({ collapsed, onToggle }: { readonly collapsed: boolean; readonly onToggle: () => void }) {
  return (
    <button
      type="button"
      aria-label={collapsed ? "Expand menu" : "Collapse menu"}
      title={collapsed ? "Expand menu" : "Collapse menu"}
      onClick={onToggle}
      className="flex min-h-11 items-center gap-3 rounded-xl px-3 text-sm text-muted transition-colors hover:bg-raised/60 hover:text-ink"
    >
      <span className="shrink-0">
        <SidebarIcon />
      </span>
      {!collapsed && <span>Collapse</span>}
    </button>
  );
}
