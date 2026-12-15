import { act, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { FakeSessionEvents } from "../../test/FakeSessionEvents";
import { renderApp } from "../../test/renderApp";

describe("SessionPage", () => {
  it("shows the terminal for a running session", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}`);

    expect(await screen.findByText(`Terminal for ${session.id}`)).toBeInTheDocument();
    expect(await screen.findByRole("heading", { name: "anvil" })).toBeInTheDocument();
  });

  it("shows the terminal and the changes side by side on a wide screen", async () => {
    vi.stubGlobal("matchMedia", (query: string) => ({
      matches: query === "(min-width: 1024px)",
      addEventListener: () => undefined,
      removeEventListener: () => undefined,
    }));
    const api = new FakeAnvilApi().install();
    api.commits = [{ hash: "abc1234", subject: "Fix the login" }];
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}`);

    expect(await screen.findByText(`Terminal for ${session.id}`)).toBeInTheDocument();
    expect(screen.getByRole("complementary", { name: "Review" })).toBeInTheDocument();
    expect(await screen.findByText("Fix the login")).toBeInTheDocument();
    expect(screen.getByText(`anvil/${session.id.replaceAll("-", "")}`)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Changes" })).toHaveAttribute("aria-current", "page");
    expect(screen.queryByRole("link", { name: "Terminal" })).not.toBeInTheDocument();
  });

  it("shows only the session, its state and the way back", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}`);

    expect(await screen.findByText(`Terminal for ${session.id}`)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to sessions" })).toHaveAttribute("href", "/sessions");
    expect(screen.getByText("Running")).toBeInTheDocument();
    expect(within(screen.getByRole("banner")).getAllByRole("button").map((button) => button.getAttribute("aria-label"))).toEqual(["Rename session"]);
  });

  it("starts a stopped session again", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Stopped");
    const events = new FakeSessionEvents();
    renderApp(`/sessions/${session.id}`, events);
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: "Start" }));
    expect(await screen.findByRole("status", { name: "Starting session" })).toBeInTheDocument();

    act(() => { events.sessionChanged(api.updateSession(session.id, { state: "Running" })); });
    expect(await screen.findByText(`Terminal for ${session.id}`)).toBeInTheDocument();
  });

  it("shows a starting session until it runs", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Starting");
    const events = new FakeSessionEvents();
    renderApp(`/sessions/${session.id}`, events);

    expect(await screen.findByRole("status", { name: "Starting session" })).toBeInTheDocument();
    expect(screen.getByText(/Fetching the repository/)).toBeInTheDocument();

    act(() => { events.sessionChanged(api.updateSession(session.id, { state: "Running" })); });

    expect(await screen.findByText(`Terminal for ${session.id}`)).toBeInTheDocument();
    expect(screen.queryByRole("status", { name: "Starting session" })).not.toBeInTheDocument();
  });

  it("shows why a start failed as soon as it fails", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Starting");
    const events = new FakeSessionEvents();
    renderApp(`/sessions/${session.id}`, events);
    await screen.findByRole("status", { name: "Starting session" });

    act(() => {
      events.sessionChanged(api.updateSession(session.id, { state: "Failed", failureReason: "Could not fetch the repository." }));
    });

    expect(await screen.findByText("Could not fetch the repository.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Start" })).toBeInTheDocument();
  });

  it("shows not found when the session is deleted elsewhere", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running");
    const events = new FakeSessionEvents();
    renderApp(`/sessions/${session.id}`, events);
    await screen.findByText(`Terminal for ${session.id}`);

    act(() => { events.sessionDeleted(session.id); });

    expect(await screen.findByText("Session not found")).toBeInTheDocument();
  });

  it("shows why a session failed", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Failed", { failureReason: "Image anvil-agent:dev not found" });
    renderApp(`/sessions/${session.id}`);

    expect(await screen.findByText("Image anvil-agent:dev not found")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Start" })).toBeInTheDocument();
  });

  it.each(["00000000-0000-7000-8000-000000000999", "not-a-session"])("shows not found for %s", async (id) => {
    new FakeAnvilApi().install();
    renderApp(`/sessions/${id}`);

    expect(await screen.findByText("Session not found")).toBeInTheDocument();
  });
});
