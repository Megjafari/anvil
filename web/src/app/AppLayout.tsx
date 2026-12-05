import { useQuery } from "@tanstack/react-query";
import { NavLink, Outlet } from "react-router";
import { fetchCurrentUser } from "../api/currentUser";
import { AnvilMark } from "../ui/icons";

const navigation = [
  { to: "/", label: "Sessions" },
  { to: "/repositories", label: "Repositories" },
] as const;

function useCurrentLogin(): string | null {
  const currentUser = useQuery({
    queryKey: ["currentUser"],
    queryFn: ({ signal }) => fetchCurrentUser(signal),
    staleTime: Infinity,
  });
  return currentUser.data?.login ?? null;
}

export function AppLayout() {
  const login = useCurrentLogin();

  return (
    <div className="flex min-h-dvh flex-col pt-[env(safe-area-inset-top)] pr-[env(safe-area-inset-right)] pb-[env(safe-area-inset-bottom)] pl-[env(safe-area-inset-left)]">
      <header className="sticky top-0 z-10 border-b border-line/70 bg-canvas/80 backdrop-blur-md">
        <div className="mx-auto flex h-16 max-w-3xl items-center justify-between gap-4 px-4">
          <div className="flex min-w-0 items-center gap-3">
            <span className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-accent/15 text-accent ring-1 ring-accent/25">
              <AnvilMark />
            </span>
            <div className="flex min-w-0 flex-col">
              <span className="text-base leading-tight font-semibold tracking-tight">Anvil</span>
              {login && (
                <span title={`Signed in as ${login}`} className="truncate text-xs text-muted">
                  {login}
                </span>
              )}
            </div>
          </div>
          <nav aria-label="Main" className="flex gap-1 rounded-xl border border-line bg-surface p-1">
            {navigation.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end
                className={({ isActive }) =>
                  `rounded-lg px-3 py-1.5 text-sm font-medium transition-colors ${isActive ? "bg-raised text-ink shadow-sm shadow-black/30" : "text-muted hover:text-ink"}`
                }
              >
                {item.label}
              </NavLink>
            ))}
          </nav>
        </div>
      </header>
      <main className="mx-auto w-full max-w-3xl flex-1 px-4 pt-7 pb-10">
        <Outlet />
      </main>
    </div>
  );
}
