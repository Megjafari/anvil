#!/usr/bin/env node
// Anvil's MCP server in a session (stdio, no dependencies). Claude runs the repository's build and test commands as
// Anvil runs, so they show in the session's Runs tab like the ones started there. The runner writes the commands to
// ~/.anvil/commands when the session starts. The layout of ~/.anvil/runs is the runner's (WorkspaceRuns.cs): keep
// the two in step.
import { spawn } from "node:child_process";
import { existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from "node:fs";
import { homedir } from "node:os";
import { join } from "node:path";
import { createInterface } from "node:readline";

const anvil = join(homedir(), ".anvil");
const runs = join(anvil, "runs");
const workspace = "/workspace";
const maximumRuns = 20;
const maximumLogBytes = 5 * 1024 * 1024;
const resultBytes = 16 * 1024;
// Below Claude Code's 30-minute idle limit for a stdio tool call.
const waitMs = 25 * 60 * 1000;

const tools = {
  run_build: { file: "build", name: "Build", what: "build" },
  run_test: { file: "test", name: "Test", what: "tests" },
};

const toolList = Object.entries(tools).map(([name, tool]) => ({
  name,
  description:
    `Runs the repository's ${tool.what} with the command set for it in Anvil, in /workspace, and waits for it. ` +
    "The run shows in Anvil's Runs tab for the user. Returns the exit code and the end of the output.",
  inputSchema: { type: "object", properties: {}, additionalProperties: false },
}));

const send = (message) => process.stdout.write(`${JSON.stringify(message)}\n`);
const text = (body, isError = false) => ({ content: [{ type: "text", text: body }], isError });

// Version 7 ids start with the time, so the runs sort by it, as the runner's do.
function runId() {
  const random = crypto.getRandomValues(new Uint8Array(10));
  const hex = [...random].map((byte) => byte.toString(16).padStart(2, "0")).join("");
  const variant = ((random[2] & 0x3) | 0x8).toString(16);
  return `${Date.now().toString(16).padStart(12, "0")}7${hex.slice(0, 3)}${variant}${hex.slice(5, 8)}${hex.slice(8, 20)}`;
}

function alive(id) {
  if (existsSync(join(runs, id, "exit"))) return false;
  try {
    const pid = readFileSync(join(runs, id, "pid"), "utf8").trim();
    return readFileSync(`/proc/${pid}/cmdline`, "utf8").includes(id);
  } catch {
    return false;
  }
}

function start(name, command) {
  mkdirSync(runs, { recursive: true });
  const existing = readdirSync(runs).sort().reverse();
  if (existing.length > 0 && alive(existing[0])) return null;
  for (const old of existing.slice(maximumRuns - 1)) rmSync(join(runs, old), { recursive: true, force: true });

  const id = runId();
  const run = join(runs, id);
  mkdirSync(run);
  writeFileSync(join(run, "name"), name);
  writeFileSync(join(run, "command"), command);
  writeFileSync(join(run, "started"), String(Date.now()));
  // Its own process group, so stopping it in Anvil also stops what it started.
  const child = spawn(
    "bash",
    [
      "-c",
      `cd "${workspace}"
bash -c "$(cat "$0/command")" 2>&1 < /dev/null | { head -c ${maximumLogBytes}; cat > /dev/null; } > "$0/output"
echo "\${PIPESTATUS[0]}" > "$0/exit.tmp"
date +%s%3N > "$0/finished"
mv "$0/exit.tmp" "$0/exit"`,
      run,
    ],
    { detached: true, stdio: "ignore" },
  );
  writeFileSync(join(run, "pid"), String(child.pid));
  child.unref();
  return run;
}

async function call(tool) {
  let command;
  try {
    command = readFileSync(join(anvil, "commands", tool.file), "utf8").trim();
  } catch {
    command = "";
  }
  if (!command) {
    return text(
      `This repository has no ${tool.file} command in Anvil. Ask the user to set it under Repositories, or run it in the terminal.`,
      true,
    );
  }

  const run = start(tool.name, command);
  if (!run) return text("Another run is still going in this session. Wait for it, or ask the user to stop it in Anvil's Runs tab.", true);

  const started = Date.now();
  while (!existsSync(join(run, "exit"))) {
    if (Date.now() - started > waitMs) {
      return text(`${tool.name} is still running after ${Math.round(waitMs / 60000)} minutes. The user can follow it in Anvil's Runs tab.`);
    }
    await new Promise((resolve) => setTimeout(resolve, 1000));
  }

  const exit = readFileSync(join(run, "exit"), "utf8").trim();
  const output = readFileSync(join(run, "output"));
  const end = output.subarray(Math.max(0, output.length - resultBytes)).toString("utf8");
  const seconds = Math.round((Date.now() - started) / 1000);
  return text(
    `${tool.name} (\`${command}\`) exited with ${exit} after ${seconds} s.` +
      `${output.length > resultBytes ? `\n\nLast ${resultBytes} bytes of ${output.length}:` : "\n\nOutput:"}\n${end}`,
  );
}

async function handle(message) {
  const { id, method, params } = message;
  if (id === undefined) return; // A notification, such as notifications/initialized.
  switch (method) {
    case "initialize":
      return send({
        jsonrpc: "2.0",
        id,
        result: {
          protocolVersion: params?.protocolVersion ?? "2025-06-18",
          capabilities: { tools: {} },
          serverInfo: { name: "anvil", version: "1" },
        },
      });
    case "ping":
      return send({ jsonrpc: "2.0", id, result: {} });
    case "tools/list":
      return send({ jsonrpc: "2.0", id, result: { tools: toolList } });
    case "tools/call": {
      const tool = tools[params?.name];
      if (!tool) return send({ jsonrpc: "2.0", id, error: { code: -32602, message: `No tool named ${params?.name}.` } });
      try {
        return send({ jsonrpc: "2.0", id, result: await call(tool) });
      } catch (error) {
        return send({ jsonrpc: "2.0", id, result: text(`The run failed to start: ${error.message}`, true) });
      }
    }
    default:
      return send({ jsonrpc: "2.0", id, error: { code: -32601, message: `Unknown method ${method}.` } });
  }
}

createInterface({ input: process.stdin }).on("line", (line) => {
  let message;
  try {
    message = JSON.parse(line);
  } catch {
    return send({ jsonrpc: "2.0", id: null, error: { code: -32700, message: "Not JSON." } });
  }
  void handle(message);
});
