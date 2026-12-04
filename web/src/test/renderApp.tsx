import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { routes } from "../app/routes";
import { LiveSessions } from "../features/sessions/LiveSessions";
import { FakeSessionEvents } from "./FakeSessionEvents";

export function renderApp(path: string, events = new FakeSessionEvents()) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(routes, { initialEntries: [path] });
  render(
    <QueryClientProvider client={queryClient}>
      <LiveSessions source={events}>
        <RouterProvider router={router} />
      </LiveSessions>
    </QueryClientProvider>,
  );
  return router;
}
