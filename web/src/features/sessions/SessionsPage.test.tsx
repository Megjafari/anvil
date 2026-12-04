import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("SessionsPage", () => {
  it("points to the repositories page when there are none", async () => {
    new FakeAnvilApi().install();
    renderApp("/");

    expect(await screen.findByRole("link", { name: "Add a repository" })).toHaveAttribute("href", "/repositories");
  });

  it("lists sessions with their repository and state", async () => {
    const api = new FakeAnvilApi().install();
    api.addSession(api.addRepository("anvil"), "Failed", { failureReason: "Image not found" });
    renderApp("/");

    const link = await screen.findByRole("link", { name: /anvil/ });
    expect(link).toHaveTextContent("Failed");
  });

  it("starts a session for the chosen repository and opens it", async () => {
    const api = new FakeAnvilApi().install();
    api.addRepository("anvil");
    const blog = api.addRepository("blog");
    const router = renderApp("/");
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
    expect(await screen.findByText(`Terminal for ${session.id}`)).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/sessions/${session.id}`);
  });
});
