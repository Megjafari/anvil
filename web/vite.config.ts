import react from "@vitejs/plugin-react";
import { defineConfig, loadEnv } from "vite";

const runnerKeyHeader = "X-Anvil-Runner-Key";
const defaultRunnerUrl = "http://127.0.0.1:5116";

export default defineConfig(({ command, mode }) => {
  const env = loadEnv(mode, process.cwd(), "ANVIL_");
  const runnerKey = env.ANVIL_RUNNER_KEY;

  if (command === "serve" && !runnerKey) {
    throw new Error("Set ANVIL_RUNNER_KEY to the runner's API key before starting the dev server.");
  }

  return {
    plugins: [react()],
    server: {
      proxy: {
        "/runner": {
          target: env.ANVIL_RUNNER_URL ?? defaultRunnerUrl,
          ws: true,
          rewrite: (path) => path.replace(/^\/runner/, ""),
          headers: { [runnerKeyHeader]: runnerKey ?? "" },
        },
      },
    },
  };
});
