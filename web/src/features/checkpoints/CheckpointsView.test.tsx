import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("CheckpointsView", () => {
  it("shows what a restore changes and restores after you confirm", async () => {
    const api = new FakeAnvilApi().install();
    api.checkpoints = [{ id: "1765400000000", label: "Before: add dark mode", createdAt: "2026-12-11T10:00:00Z" }];
    api.checkpointChanges = {
      commitsSince: 2,
      files: [
        { status: "M", path: "src/App.tsx" },
        { status: "D", path: "src/Dark.tsx" },
      ],
    };
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/checkpoints`);
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: /Before: add dark mode/ }));
    expect(await screen.findByText("Restoring changes 2 files:")).toBeInTheDocument();
    expect(screen.getByText("src/Dark.tsx")).toBeInTheDocument();
    expect(screen.getByText("Removed")).toBeInTheDocument();
    expect(screen.getByText(/The 2 commits made since stay on the branch/)).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Restore" }));
    expect(api.restoredCheckpoints).toEqual([]);
    await user.click(screen.getByRole("button", { name: "Restore files" }));

    expect(await screen.findByRole("button", { name: /Before restoring/ })).toBeInTheDocument();
    expect(api.restoredCheckpoints).toEqual(["1765400000000"]);
  });

  it("saves a checkpoint and does not restore while Claude works", async () => {
    const api = new FakeAnvilApi().install();
    api.checkpointChanges = { commitsSince: 0, files: [{ status: "A", path: "notes.md" }] };
    const session = api.addSession(api.addRepository("anvil"), "Running", { activity: "Working" });
    renderApp(`/sessions/${session.id}/checkpoints`);
    const user = userEvent.setup();

    expect(await screen.findByText("No checkpoints yet")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Save checkpoint" }));
    await user.click(await screen.findByRole("button", { name: /Saved by you/ }));

    expect(await screen.findByText("Comes back")).toBeInTheDocument();
    expect(screen.getByText("Claude is working. Restore once it has stopped.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Restore" })).not.toBeInTheDocument();
  });
});
