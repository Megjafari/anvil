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

  it("shows the GitHub contributions of the last year, or where to set the token", async () => {
    new FakeAnvilApi().install();
    renderApp("/");

    expect(await screen.findByText(/to see your contributions here/)).toBeInTheDocument();
    const card = screen.getByRole("region", { name: "Contributions · last 12 months" });
    expect(within(card).getByRole("link", { name: "Settings" })).toHaveAttribute("href", "/settings");
  });

  it("draws a hole for each day of the year", async () => {
    const api = new FakeAnvilApi().install();
    api.contributions = {
      hasToken: true,
      total: 12,
      days: [
        { date: "2026-11-30", count: 0, level: 0 },
        { date: "2026-12-01", count: 5, level: 3 },
        { date: "2026-12-02", count: 7, level: 4 },
      ],
    };
    renderApp("/");

    const plate = await screen.findByRole("img", { name: "12 contributions in the last year" });
    expect(plate.children).toHaveLength(3);
    expect(screen.getByTitle("2026-12-02: 7")).toBeInTheDocument();
    expect(screen.getByText("Dec")).toBeInTheDocument();
  });

  it("lists pull requests from sessions and the latest runs with today's count", async () => {
    const api = new FakeAnvilApi().install();
    api.addSession(api.addRepository("anvil"), "Running", { name: "Theme" });
    api.pullRequest = { number: 66, url: "https://github.com/meg/anvil/pull/66", title: "feat: workshop theme", state: "Open", checks: "Passing" };
    const today = new Date().toISOString();
    api.runs = [
      { id: "b", name: "Test", command: "npm test", state: "Finished", exitCode: 1, startedAt: today, finishedAt: today },
      { id: "a", name: "Build", command: "npm run build", state: "Finished", exitCode: 0, startedAt: today, finishedAt: today },
    ];
    renderApp("/");

    const pullRequests = await screen.findByRole("region", { name: "Pull requests" });
    expect(await within(pullRequests).findByRole("link", { name: /feat: workshop theme/ })).toHaveAttribute("href", "https://github.com/meg/anvil/pull/66");
    expect(within(pullRequests).getByText("Passing")).toBeInTheDocument();
    const runs = screen.getByRole("region", { name: "Latest runs" });
    await waitFor(() => { expect(runs).toHaveTextContent("2 today · 1 passed · 1 failed"); });
    expect(within(runs).getAllByRole("link").map((link) => link.textContent)).toEqual([
      expect.stringMatching(/^Test · Theme.*failed/),
      expect.stringMatching(/^Build · Theme.*passed/),
    ]);
  });
});
