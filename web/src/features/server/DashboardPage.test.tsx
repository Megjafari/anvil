import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";
import { formatBytes } from "./DashboardPage";

describe("DashboardPage", () => {
  it("shows how full the server is and what each running session uses", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    const small = api.addSession(anvil, "Running", { name: "small" });
    const big = api.addSession(anvil, "Running");
    api.server = {
      ...api.server,
      sessions: [
        { id: small.id, cpuPercent: 3.2, memoryBytes: 300e6 },
        { id: big.id, cpuPercent: 150.4, memoryBytes: 2.5e9 },
      ],
    };
    renderApp("/");

    expect(await screen.findByRole("meter", { name: "CPU" })).toHaveAttribute("aria-valuenow", "25");
    expect(screen.getByRole("meter", { name: "Memory" })).toHaveAttribute("aria-valuetext", "12.0 GB of 16.0 GB");
    expect(screen.getByRole("meter", { name: "Disk" })).toHaveAttribute("aria-valuenow", "95");
    const rows = within(screen.getByRole("region", { name: "Running sessions" })).getAllByRole("listitem");
    expect(rows.map((row) => row.textContent)).toEqual(["anvil150% CPU · 2.5 GB", "small3% CPU · 300 MB"]);
    expect(within(rows[0] as HTMLElement).getByRole("link", { name: "anvil" })).toHaveAttribute("href", `/sessions/${big.id}`);
  });

  it("says when no session is running", async () => {
    new FakeAnvilApi().install();
    renderApp("/");

    expect(await screen.findByText("No session is running")).toBeInTheDocument();
  });

  it("lists the runner's containers and removes only one Anvil does not know, after confirming", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Stopped", { name: "login fix" });
    const orphan = "0193b5c4-1111-7000-8000-0000000000aa";
    api.containers = [
      { sessionId: session.id, state: "Stopped", createdAt: "2026-12-04T11:00:00Z", isKnown: true },
      { sessionId: orphan, state: "Running", createdAt: null, isKnown: false },
    ];
    renderApp("/");
    const user = userEvent.setup();

    const containers = await screen.findByRole("region", { name: "Containers" });
    const rows = await within(containers).findAllByRole("listitem");
    expect(within(rows[0] as HTMLElement).getByRole("link", { name: "login fix" })).toBeInTheDocument();
    expect(within(rows[0] as HTMLElement).queryByRole("button", { name: "Remove" })).not.toBeInTheDocument();
    expect(rows[1]).toHaveTextContent("Unknown to Anvil");

    await user.click(within(rows[1] as HTMLElement).getByRole("button", { name: "Remove" }));
    await user.click(within(rows[1] as HTMLElement).getByRole("button", { name: "Remove container and its work" }));

    await waitFor(() => { expect(within(containers).getAllByRole("listitem")).toHaveLength(1); });
    expect(api.containers.map((container) => container.sessionId)).toEqual([session.id]);
  });

  it("writes sizes in megabytes below a gigabyte", () => {
    expect(formatBytes(524_288_000)).toBe("524 MB");
    expect(formatBytes(1.25e9)).toBe("1.3 GB");
  });

  it("sends the old server page to the dashboard", async () => {
    new FakeAnvilApi().install();
    renderApp("/server");

    expect(await screen.findByRole("heading", { name: "Dashboard" })).toBeInTheDocument();
  });

  it("counts the sessions that need you", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    api.addSession(anvil, "Running", { activity: "WaitingForInput" });
    api.addSession(anvil, "Running");
    renderApp("/");

    expect(await screen.findByRole("link", { name: /Needs you\s*1/ })).toHaveAttribute("href", "/sessions");
    expect(screen.getByRole("link", { name: /Running\s*2/ })).toBeInTheDocument();
  });
});
