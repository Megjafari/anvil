import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("Session names", () => {
  it("lists a session by its name, with the repository and branch", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running", { name: "Add dark mode" });
    renderApp("/sessions");

    const listed = (await screen.findAllByRole("link", { name: /^Add dark mode/ })).at(-1);
    expect(listed).toHaveTextContent(/anvil · started/);
    expect(listed).toHaveTextContent(`anvil/${session.id.replaceAll("-", "")}`);
  });

  it("renames a session, and an empty name goes back to the repository's", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/runs`);
    const user = userEvent.setup();

    expect(await screen.findByRole("heading", { name: "anvil" })).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Rename session" }));
    await user.type(screen.getByLabelText("Session name"), "Fix login");
    await user.click(screen.getByRole("button", { name: "Save" }));
    expect(await screen.findByRole("heading", { name: "Fix login" })).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Rename session" }));
    await user.clear(screen.getByLabelText("Session name"));
    await user.keyboard("{Enter}");
    expect(await screen.findByRole("heading", { name: "anvil" })).toBeInTheDocument();
  });
});
