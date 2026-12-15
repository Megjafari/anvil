import { act, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { shortSessionId } from "../../api/sessions";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { FakeSessionEvents } from "../../test/FakeSessionEvents";
import { renderApp } from "../../test/renderApp";

describe("SessionsPage", () => {
  it("points to the repositories page when there are none", async () => {
    new FakeAnvilApi().install();
    renderApp("/sessions");

    expect(await screen.findByRole("link", { name: "Add a repository" })).toHaveAttribute("href", "/repositories");
  });

  it("lists sessions with their repository and state", async () => {
    const api = new FakeAnvilApi().install();
    api.addSession(api.addRepository("anvil"), "Failed", { failureReason: "Image not found" });
    renderApp("/sessions");

    const link = await screen.findByRole("link", { name: /^anvil/ });
    expect(link).toHaveTextContent("Failed");
  });

  it("lists a session that needs you first", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    const blog = api.addRepository("blog");
    api.addSession(anvil, "Running", { activity: "Working", createdAt: "2026-12-04T11:00:00Z" });
    api.addSession(blog, "Running", { activity: "WaitingForInput", createdAt: "2026-12-04T09:00:00Z" });
    renderApp("/sessions");

    const continueCard = await screen.findByRole("region", { name: "Continue where you left off" });
    expect(within(continueCard).getByRole("link")).toHaveTextContent(/Needs you.*blog/);
    const links = screen.getAllByRole("link", { name: /anvil|blog/ }).filter((link) => !continueCard.contains(link));
    expect(links.map((link) => link.textContent)).toEqual([
      expect.stringContaining("Needs you"),
      expect.stringContaining("Working"),
    ]);
    expect(links[0]).toHaveTextContent("blog");
  });

  it("lists ended sessions apart, most recently ended first", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    api.addSession(anvil, "Running", { name: "live" });
    api.addSession(anvil, "Stopped", { name: "older", endedAt: "2026-12-04T09:00:00Z" });
    api.addSession(anvil, "Failed", { name: "newer", endedAt: "2026-12-04T11:00:00Z" });
    renderApp("/sessions");

    const earlier = await screen.findByRole("region", { name: "Earlier" });
    expect(within(earlier).getAllByRole("link").map((link) => link.textContent)).toEqual([
      expect.stringContaining("newer"),
      expect.stringContaining("older"),
    ]);
    expect(within(earlier).queryByRole("link", { name: /live/ })).not.toBeInTheDocument();
  });

  it("counts the sessions that need you in the menu and the tab title", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    api.addSession(anvil, "Running", { activity: "WaitingForInput" });
    api.addSession(anvil, "Running", { activity: "WaitingForInput" });
    api.addSession(anvil, "Running", { activity: "Working" });
    renderApp("/repositories");

    expect(await screen.findByRole("link", { name: /^Sessions, ?2 need you$/ })).toBeInTheDocument();
    expect(document.title).toBe("(2) Anvil");
  });

  it("starts a session for the chosen repository and opens it", async () => {
    const api = new FakeAnvilApi().install();
    api.addRepository("anvil");
    const blog = api.addRepository("blog");
    const router = renderApp("/sessions");
    const user = userEvent.setup();

    await user.selectOptions(await screen.findByLabelText("New session"), "blog");
    await user.click(screen.getByRole("button", { name: "Start session" }));

    const session = await vi.waitFor(() => {
      const started = api.sessions[0];
      if (!started) {
        throw new Error("No session was started.");
      }
      return started;
    });
    expect(session.repositoryId).toBe(blog.id);
    expect(await screen.findByRole("status", { name: "Starting session" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/sessions/${session.id}`);
  });

  it("updates the list live without asking the API again", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    const blog = api.addRepository("blog");
    const running = api.addSession(anvil, "Running", { activity: "Working" });
    const events = new FakeSessionEvents();
    renderApp("/sessions", events);
    expect(await screen.findByRole("link", { name: /^anvil/ })).toHaveTextContent("Working");

    act(() => {
      events.sessionChanged(api.updateSession(running.id, { activity: "WaitingForInput" }));
      events.sessionChanged(api.addSession(blog, "Starting"));
    });

    expect(await screen.findByRole("link", { name: /^anvil/ })).toHaveTextContent("Needs you");
    expect(screen.getByRole("link", { name: /^blog/ })).toHaveTextContent("Starting");

    act(() => { events.sessionDeleted(running.id); });

    await waitFor(() => { expect(screen.queryByRole("link", { name: /^anvil/ })).not.toBeInTheDocument(); });
    expect(api.requests.filter((request) => request === "GET /api/sessions")).toHaveLength(1);
  });

  it("learns about a repository registered elsewhere when its session arrives", async () => {
    const api = new FakeAnvilApi().install();
    const events = new FakeSessionEvents();
    renderApp("/sessions", events);
    expect(await screen.findByText("No sessions yet")).toBeInTheDocument();

    const session = api.addSession(api.addRepository("blog"), "Starting");
    act(() => { events.sessionChanged(session); });

    expect(await screen.findByRole("link", { name: /^blog/ })).toHaveTextContent("Starting");
  });

  it("catches up on what it missed when the connection comes back", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    const events = new FakeSessionEvents(false);
    renderApp("/sessions", events);
    expect(await screen.findByText("No sessions yet")).toBeInTheDocument();

    api.addSession(anvil, "Running");
    act(() => { events.connectionChanged(true); });

    expect(await screen.findByRole("link", { name: /^anvil/ })).toHaveTextContent("Running");
  });

  it("stops a running session from the list", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp("/sessions");
    const user = userEvent.setup();

    const actions = await screen.findByRole("group", { name: `anvil ${shortSessionId(session.id)}` });
    await user.click(within(actions).getByRole("button", { name: "Stop" }));

    const earlier = await screen.findByRole("region", { name: "Earlier" });
    expect(within(earlier).getByRole("button", { name: "Start" })).toHaveFocus();
    expect(screen.getByRole("link", { name: /^anvil/ })).toHaveTextContent("Stopped");
  });

  it("starts a stopped session from the list", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Stopped");
    renderApp("/sessions");
    const user = userEvent.setup();

    const actions = await screen.findByRole("group", { name: `anvil ${shortSessionId(session.id)}` });
    await user.click(within(actions).getByRole("button", { name: "Start" }));

    expect(await screen.findByRole("link", { name: /^anvil/ })).toHaveTextContent("Starting");
    expect(screen.getByRole("button", { name: "Stop" })).toHaveFocus();
  });

  it("deletes a session from the list after confirmation", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    const kept = api.addSession(anvil, "Running");
    const deleted = api.addSession(anvil, "Stopped");
    renderApp("/sessions");
    const user = userEvent.setup();

    const actions = await screen.findByRole("group", { name: `anvil ${shortSessionId(deleted.id)}` });
    await user.click(within(actions).getByRole("button", { name: "Delete" }));
    await user.click(within(actions).getByRole("button", { name: "Delete session" }));

    await waitFor(() => { expect(api.sessions.map((session) => session.id)).toEqual([kept.id]); });
    expect(await screen.findAllByRole("link", { name: /^anvil/ })).toHaveLength(1);
  });
});
