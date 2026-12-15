import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { NavLink, Outlet, useMatch } from "react-router";
import { fetchCurrentUser } from "../api/currentUser";
import { countNeedingAttention } from "../features/sessions/sessionLifecycle";
import { useSessions } from "../features/sessions/sessionQueries";
import { AnvilMark, DashboardIcon, MenuIcon, RepositoriesIcon, SessionsIcon, SettingsIcon, SidebarIcon } from "../ui/icons";

const navigation = [
  { to: "/", label: "Dashboard", icon: <DashboardIcon /> },
  { to: "/sessions", label: "Sessions", icon: <SessionsIcon /> },
  { to: "/repositories", label: "Repositories", icon: <RepositoriesIcon /> },
  { to: "/settings", label: "Settings", icon: <SettingsIcon /> },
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

// Sessions waiting for you, wherever you are in the app: a badge in the menu and a count in the tab title.
function useWaitingSessions(): number {
  const waiting = countNeedingAttention(useSessions().data);
  useEffect(() => {
    document.title = waiting > 0 ? `(${String(waiting)}) Anvil` : "Anvil";
  }, [waiting]);
  return waiting;
}

export function AppLayout() {
  const login = useCurrentLogin();
  const waiting = useWaitingSessions();
  const [collapsed, toggleCollapsed] = useCollapsed();
  const [drawerOpen, setDrawerOpen] = useState(false);
  // A session fills the screen; on a phone it keeps its own header instead of the menu bar.
  const inSession = useMatch("/sessions/:sessionId/*") !== null;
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
        className={`sticky top-0 hidden h-dvh shrink-0 border-r border-line bg-sidebar transition-[width] duration-200 ease-out lg:flex ${collapsed ? "w-16" : "w-60"}`}
      >
        <Sidebar
          collapsed={collapsed}
          login={login}
          waiting={waiting}
          toggleLabel={collapsed ? "Expand menu" : "Collapse menu"}
          onToggle={toggleCollapsed}
        />
      </aside>

      {drawerOpen && (
        <div className="fixed inset-0 z-30 lg:hidden">
          <div aria-hidden="true" className="absolute inset-0 bg-black/60" onClick={() => { setDrawerOpen(false); }} />
          <div id="main-menu" className="relative flex h-full w-72 max-w-[85%] border-r border-line bg-sidebar shadow-2xl shadow-black/50">
            <Sidebar
              collapsed={false}
              login={login}
              waiting={waiting}
              toggleLabel="Close menu"
              onToggle={() => { setDrawerOpen(false); }}
              onNavigate={() => { setDrawerOpen(false); }}
            />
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
              className="inline-flex size-11 items-center justify-center rounded-md text-muted transition-colors hover:bg-raised hover:text-ink"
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
  readonly waiting: number;
  readonly toggleLabel: string;
  readonly onToggle: () => void;
  readonly onNavigate?: () => void;
}

function Sidebar({ collapsed, login, waiting, toggleLabel, onToggle, onNavigate }: SidebarProps) {
  return (
    <div className={`flex w-full flex-col gap-6 py-3 ${collapsed ? "items-center px-2" : "px-3"}`}>
      {/* Collapsed, the button takes the logo's place; open, it sits to the right of it. */}
      <div className="flex h-11 w-full items-center justify-between gap-2">
        {!collapsed && <Brand />}
        <button
          type="button"
          aria-label={toggleLabel}
          title={toggleLabel}
          onClick={onToggle}
          className={`inline-flex size-11 shrink-0 items-center justify-center rounded-md text-muted transition-colors hover:bg-raised/60 hover:text-ink ${collapsed ? "mx-auto" : ""}`}
        >
          <SidebarIcon />
        </button>
      </div>
      <nav aria-label="Main" className="flex w-full flex-col gap-1">
        {navigation.map((item) => (
          <NavLink
            key={item.to}
            to={item.to}
            end
            title={collapsed ? item.label : undefined}
            onClick={onNavigate}
            className={({ isActive }) =>
              `flex min-h-11 items-center rounded-md text-sm font-medium transition-colors ${collapsed ? "justify-center" : "gap-3 px-3"} ${isActive ? "bg-raised text-ink" : "text-muted hover:bg-raised/60 hover:text-ink"}`
            }
          >
            <span className="relative shrink-0">
              {item.icon}
              {item.to === "/sessions" && waiting > 0 && collapsed && (
                <span aria-hidden="true" className="absolute -top-1 -right-1 size-2 rounded-full bg-attention" />
              )}
            </span>
            <span className={collapsed ? "sr-only" : "truncate"}>{item.label}</span>
            {item.to === "/sessions" && waiting > 0 && (
              <>
                <span className="sr-only">{`, ${String(waiting)} need you`}</span>
                {!collapsed && (
                  <span aria-hidden="true" className="ml-auto rounded-full bg-attention/15 px-2 py-0.5 font-mono text-xs font-medium text-attention">
                    {waiting}
                  </span>
                )}
              </>
            )}
          </NavLink>
        ))}
      </nav>
      {login && !collapsed && (
        <p title={`Signed in as ${login}`} className="mt-auto truncate px-3 text-xs text-muted">
          {login}
        </p>
      )}
    </div>
  );
}

// A logo of your own, served at /brand/logo.png by the deployment, replaces the copper mark. It stays out of this repository.
const customLogo = "/brand/logo.png";

// Once the logo has loaded, the tab shows it too instead of the copper mark.
function showCustomFavicon() {
  const icon = document.querySelector<HTMLLinkElement>('link[rel="icon"]');
  icon?.setAttribute("type", "image/png");
  icon?.setAttribute("href", customLogo);
}

function Brand() {
  const [hasCustomLogo, setHasCustomLogo] = useState(true);
  return (
    <span className="flex min-w-0 items-center gap-2.5 pl-2 text-accent">
      {hasCustomLogo ? (
        <img src={customLogo} alt="Anvil" className="h-9 w-auto max-w-[100px] object-contain" onLoad={showCustomFavicon} onError={() => { setHasCustomLogo(false); }} />
      ) : (
        <>
          <AnvilMark className="size-7 shrink-0" />
          <span className="truncate font-mono text-base font-medium tracking-[0.18em]">ANVIL</span>
        </>
      )}
    </span>
  );
}
