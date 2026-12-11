import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("RunsView", () => {
  it("runs the tests, shows the output and stops them", async () => {
    const api = new FakeAnvilApi().install();
    const repository = { ...api.addRepository("anvil"), testCommand: "dotnet test" };
    api.repositories.splice(0, 1, repository);
    api.runOutput = "Passed! 150 tests";
    const session = api.addSession(repository, "Running");
    renderApp(`/sessions/${session.id}`);
    const user = userEvent.setup();

    await user.click(await screen.findByRole("link", { name: "Runs" }));
    expect(await screen.findByText("No runs yet")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Build" })).toBeDisabled();
    await user.click(screen.getByRole("button", { name: "Test" }));

    expect(await screen.findByText("Passed! 150 tests")).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("Running");
    expect(screen.getByRole("button", { name: "Test" })).toBeDisabled();

    await user.click(screen.getByRole("button", { name: "Stop" }));
    expect(await screen.findByText("Stopped")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Test" })).toBeEnabled();
  });

  it("shows how earlier runs ended", async () => {
    const api = new FakeAnvilApi().install();
    const run = { command: "npm test", state: "Finished", startedAt: "2026-12-11T10:00:00Z", finishedAt: "2026-12-11T10:00:42Z" } as const;
    api.runs = [
      { ...run, id: "run2", name: "Test", exitCode: 1 },
      { ...run, id: "run1", name: "Build", exitCode: 0 },
    ];
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/runs`);
    const user = userEvent.setup();

    expect(await screen.findByText("42 s")).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("TestFailed (exit 1)42 s");
    await user.click(screen.getByRole("button", { name: /^Build\s*Passed/ }));
    expect(screen.getByRole("status")).toHaveTextContent("BuildPassed42 s");
    expect(screen.getByRole("link", { name: "Edit the repository" })).toHaveAttribute("href", "/repositories");
  });
});
