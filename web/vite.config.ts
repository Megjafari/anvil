/// <reference types="vitest/config" />
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig, loadEnv } from "vite";

const defaultApiUrl = "http://127.0.0.1:5080";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), "ANVIL_");

  return {
    plugins: [react(), tailwindcss()],
    server: {
      proxy: {
        "/api": {
          target: env.ANVIL_API_URL ?? defaultApiUrl,
          ws: true,
        },
      },
    },
    test: {
      environment: "jsdom",
      setupFiles: ["./src/test/setup.tsx"],
      restoreMocks: true,
      unstubGlobals: true,
    },
  };
});
