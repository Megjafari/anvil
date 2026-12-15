import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("SettingsPage", () => {
  it("saves a token without ever showing it, and says which tokens are set", async () => {
    const api = new FakeAnvilApi().install();
    renderApp("/settings");
    const user = userEvent.setup();

    const field = await screen.findByLabelText("GitHub token");
    expect(field).toHaveAttribute("type", "password");
    await user.type(field, "ghp_secret");
    await user.click(within(field.closest("li") as HTMLElement).getByRole("button", { name: "Save" }));

    await waitFor(() => { expect(field).toHaveValue(""); });
    expect(api.savedTokens).toEqual(["GitHub=ghp_secret"]);
    expect(within(field.closest("li") as HTMLElement).getByText("Set")).toBeInTheDocument();
    expect(within(screen.getByLabelText("Claude Code token").closest("li") as HTMLElement).getByText("Not set")).toBeInTheDocument();
  });

  it("shows why a token was refused", async () => {
    new FakeAnvilApi().install();
    renderApp("/settings");
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText("Claude Code token"), "two words");
    await user.click(within(screen.getByLabelText("Claude Code token").closest("li") as HTMLElement).getByRole("button", { name: "Save" }));

    expect(await screen.findByText("A token has no spaces or line breaks.")).toBeInTheDocument();
  });

  it("only says where the tokens come from when the runner reads them from its environment", async () => {
    const api = new FakeAnvilApi().install();
    api.credentials = { isEditable: false, hasClaudeCode: true, hasGitHub: true };
    renderApp("/settings");

    expect(await screen.findByText(/reads its tokens from its environment/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });
});
