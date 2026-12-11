import type { RouteObject } from "react-router";
import { RepositoriesPage } from "../features/repositories/RepositoriesPage";
import { SessionPage } from "../features/sessions/SessionPage";
import { SessionsPage } from "../features/sessions/SessionsPage";
import { AppLayout } from "./AppLayout";
import { NotFoundPage } from "./NotFoundPage";

export const routes: RouteObject[] = [
  {
    element: <AppLayout />,
    children: [
      { index: true, element: <SessionsPage /> },
      { path: "repositories", element: <RepositoriesPage /> },
      { path: "sessions/:sessionId", element: <SessionPage view="terminal" /> },
      { path: "sessions/:sessionId/changes", element: <SessionPage view="changes" /> },
      { path: "sessions/:sessionId/runs", element: <SessionPage view="runs" /> },
      { path: "sessions/:sessionId/checkpoints", element: <SessionPage view="checkpoints" /> },
      { path: "*", element: <NotFoundPage /> },
    ],
  },
];
