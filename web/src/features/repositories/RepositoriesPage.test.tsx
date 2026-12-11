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

  it("adds a repository with a toolchain", async () => {
    const api = new FakeAnvilApi().install();
    renderApp("/repositories");
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText("Name"), "anvil");
    await user.type(screen.getByLabelText("Clone URL"), "https://github.com/example/anvil.git");
    await user.selectOptions(screen.getByLabelText("Toolchain"), ".NET");
    await user.click(screen.getByRole("button", { name: "Add repository" }));

    expect(await screen.findByText(".NET", { selector: "span" })).toBeInTheDocument();
    expect(api.repositories[0]).toMatchObject({ toolchain: "DotNet", buildCommand: "dotnet build", testCommand: "dotnet test" });
  });

  it("renames a repository and changes its toolchain", async () => {
    const api = new FakeAnvilApi().install();
    api.addRepository("Test2");
    renderApp("/repositories");
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: "Edit Test2" }));
    const name = screen.getByDisplayValue("Test2");
    await user.clear(name);
    await user.type(name, "anvil");
    await user.selectOptions(screen.getAllByLabelText("Toolchain").at(-1) as HTMLElement, ".NET and Node.js");
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByRole("button", { name: "Edit anvil" })).toBeInTheDocument();
    expect(screen.getByText(".NET and Node.js", { selector: "span" })).toBeInTheDocument();
    expect(api.repositories[0]).toMatchObject({ name: "anvil", toolchain: "Full" });
  });

  it("suggests a toolchain's commands but keeps your own", async () => {
    const api = new FakeAnvilApi().install();
    api.addRepository("shop");
    renderApp("/repositories");
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: "Edit shop" }));
    await user.type(screen.getByLabelText("Test command"), "make check");
    await user.selectOptions(screen.getAllByLabelText("Toolchain").at(-1) as HTMLElement, "Node.js");
    expect(screen.getByLabelText("Build command")).toHaveValue("npm run build");
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByRole("button", { name: "Edit shop" })).toBeInTheDocument();
    expect(api.repositories[0]).toMatchObject({ buildCommand: "npm run build", testCommand: "make check" });
  });

  it("refuses a name another repository has", async () => {
    const api = new FakeAnvilApi().install();
    api.addRepository("anvil");
    api.addRepository("Test2");
    renderApp("/repositories");
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: "Edit Test2" }));
    const name = screen.getByDisplayValue("Test2");
    await user.clear(name);
    await user.type(name, "anvil");
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("A repository with this name already exists.")).toBeInTheDocument();
    expect(name).toHaveAttribute("aria-invalid", "true");
  });

  it("says which name a GitHub repository was added under", async () => {
    const api = new FakeAnvilApi().install();
    api.repositories.push({
      id: "01a244ec-21d5-72bf-93e8-52649bca6609",
      name: "Test2",
      cloneUrl: "https://github.com/Megjafari/anvil.git",
      toolchain: "None",
      buildCommand: null,
      testCommand: null,
      createdAt: "2026-12-05T06:37:00Z",
    });
    api.addGitHubRepository("Megjafari/anvil");
    renderApp("/repositories");

    expect(await screen.findByText("Added as Test2")).toBeInTheDocument();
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
