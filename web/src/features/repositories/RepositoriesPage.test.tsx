import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("RepositoriesPage", () => {
  it("adds a repository and clears the form", async () => {
    const api = new FakeAnvilApi().install();
    renderApp("/repositories");
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText("Name"), "anvil");
    await user.type(screen.getByLabelText("Clone URL"), "https://github.com/example/anvil.git");
    await user.click(screen.getByRole("button", { name: "Add repository" }));

    expect(await screen.findByText("https://github.com/example/anvil.git")).toBeInTheDocument();
    expect(screen.getByLabelText("Name")).toHaveValue("");
    expect(api.repositories).toHaveLength(1);
  });

  it("shows a validation error next to the field", async () => {
    new FakeAnvilApi().install();
    renderApp("/repositories");
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText("Name"), "anvil");
    await user.type(screen.getByLabelText("Clone URL"), "http://example.com/anvil.git");
    await user.click(screen.getByRole("button", { name: "Add repository" }));

    expect(await screen.findByText("Clone URL must be an https URL without credentials.")).toBeInTheDocument();
    expect(screen.getByLabelText("Clone URL")).toHaveAccessibleDescription(
      "Clone URL must be an https URL without credentials.",
    );
  });

  it("explains why a repository with sessions cannot be removed", async () => {
    const api = new FakeAnvilApi().install();
    api.addSession(api.addRepository("anvil"), "Stopped");
    renderApp("/repositories");
    const user = userEvent.setup();

    const item = (await screen.findByText("anvil")).closest("li");
    if (!item) {
      throw new Error("The repository is not in a list item.");
    }
    await user.click(within(item).getByRole("button", { name: "Remove" }));
    await user.click(within(item).getByRole("button", { name: "Remove" }));

    expect(await within(item).findByRole("alert")).toHaveTextContent("Delete the repository's sessions first.");
    expect(api.repositories).toHaveLength(1);
  });
});
