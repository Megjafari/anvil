import { Navigate, type RouteObject } from "react-router";
import { DashboardPage } from "../features/server/DashboardPage";
import { SettingsPage } from "../features/server/SettingsPage";
import { RepositoriesPage } from "../features/repositories/RepositoriesPage";
import { SessionPage } from "../features/sessions/SessionPage";
import { SessionsPage } from "../features/sessions/SessionsPage";
import { AppLayout } from "./AppLayout";
import { NotFoundPage } from "./NotFoundPage";

export const routes: RouteObject[] = [
  {
    element: <AppLayout />,
    children: [
      { index: true, element: <DashboardPage /> },
      { path: "sessions", element: <SessionsPage /> },
      { path: "repositories", element: <RepositoriesPage /> },
      { path: "settings", element: <SettingsPage /> },
      // The dashboard took the server page's place.
      { path: "server", element: <Navigate to="/" replace /> },
      { path: "sessions/:sessionId", element: <SessionPage view="terminal" /> },
      { path: "sessions/:sessionId/changes", element: <SessionPage view="changes" /> },
      { path: "sessions/:sessionId/runs", element: <SessionPage view="runs" /> },
      { path: "sessions/:sessionId/checkpoints", element: <SessionPage view="checkpoints" /> },
      { path: "*", element: <NotFoundPage /> },
    ],
  },
];
