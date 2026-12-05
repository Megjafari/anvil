import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("GitHubRepositoryPicker", () => {
  it("lists GitHub repositories with what the token allows", async () => {
    const api = new FakeAnvilApi().install();
    api.addGitHubRepository("meg/api", { isPrivate: true });
    api.addGitHubRepository("meg/anvil", { canPush: false });
    renderApp("/repositories");

    const apiItem = (await screen.findByText("meg/api")).closest("li");
    const anvil = screen.getByText("meg/anvil").closest("li");

    expect(apiItem).toHaveTextContent("Private");
    expect(apiItem).not.toHaveTextContent("Read only");
    expect(anvil).toHaveTextContent("Read only");
  });

  it("adds a repository with one tap", async () => {
    const api = new FakeAnvilApi().install();
    api.addGitHubRepository("meg/api");
    renderApp("/repositories");
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: "Add meg/api" }));

    expect(await screen.findByRole("img", { name: "meg/api is added" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Add meg/api" })).not.toBeInTheDocument();
    expect(api.repositories).toEqual([expect.objectContaining({ name: "api", cloneUrl: "https://github.com/meg/api.git" })]);
  });

  it("filters by search", async () => {
    const api = new FakeAnvilApi().install();
    api.addGitHubRepository("meg/api");
    api.addGitHubRepository("meg/anvil");
    renderApp("/repositories");
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText("Search GitHub repositories"), "anv");

    expect(screen.queryByText("meg/api")).not.toBeInTheDocument();
    expect(screen.getByText("meg/anvil")).toBeInTheDocument();
  });

  it("explains how to get a list without a token", async () => {
    new FakeAnvilApi().install();
    renderApp("/repositories");

    expect(await screen.findByText(/Set a GitHub token on the runner/)).toBeInTheDocument();
  });

  it("shows why the list could not be loaded", async () => {
    const api = new FakeAnvilApi().install();
    api.gitHubFailure = "GitHub answered 401 when listing repositories.";
    renderApp("/repositories");

    expect(await screen.findByText("GitHub answered 401 when listing repositories.")).toBeInTheDocument();
  });
});
