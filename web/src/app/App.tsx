import { QueryClientProvider } from "@tanstack/react-query";
import { useState } from "react";
import { createBrowserRouter, RouterProvider } from "react-router";
import { createSignalRSessionEvents } from "../api/sessionEvents";
import { LiveSessions } from "../features/sessions/LiveSessions";
import { createQueryClient } from "./queryClient";
import { routes } from "./routes";

const router = createBrowserRouter(routes);
const sessionEvents = createSignalRSessionEvents();

export function App() {
  const [queryClient] = useState(createQueryClient);

  return (
    <QueryClientProvider client={queryClient}>
      <LiveSessions source={sessionEvents}>
        <RouterProvider router={router} />
      </LiveSessions>
    </QueryClientProvider>
  );
}
