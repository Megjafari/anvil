import { useQuery } from "@tanstack/react-query";
import { NavLink, Outlet } from "react-router";
import { fetchCurrentUser } from "../api/currentUser";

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
      <header className="sticky top-0 z-10 border-b border-line bg-canvas/90 backdrop-blur">
        <div className="mx-auto flex h-14 max-w-3xl items-center justify-between gap-4 px-4">
          <div className="flex min-w-0 flex-col">
            <span className="text-base font-semibold tracking-tight">Anvil</span>
            {login && (
              <span title={`Signed in as ${login}`} className="truncate text-xs text-muted">
                {login}
              </span>
            )}
          </div>
          <nav aria-label="Main" className="flex gap-1">
            {navigation.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end
                className={({ isActive }) =>
                  `rounded-md px-3 py-2 text-sm transition-colors ${isActive ? "bg-raised text-ink" : "text-muted hover:text-ink"}`
                }
              >
                {item.label}
              </NavLink>
            ))}
          </nav>
        </div>
      </header>
      <main className="mx-auto w-full max-w-3xl flex-1 px-4 py-6">
        <Outlet />
      </main>
    </div>
  );
}
