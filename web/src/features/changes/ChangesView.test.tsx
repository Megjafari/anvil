import { act, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { FakeSessionEvents } from "../../test/FakeSessionEvents";
import { renderApp } from "../../test/renderApp";

describe("ChangesView", () => {
  it("opens from the terminal, shows a file's changes and goes back", async () => {
    const api = new FakeAnvilApi().install();
    api.patch = "diff --git a/README b/README\nindex 1..2 100644\n--- a/README\n+++ b/README\n@@ -1 +1 @@\n-old\n+new\n";
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}`);
    const user = userEvent.setup();

    await user.click(await screen.findByRole("link", { name: "Changes" }));
    expect(await screen.findByText("1 file changed, +1 −1")).toBeInTheDocument();
    expect(screen.queryByText("+new")).not.toBeInTheDocument();

    await user.click(screen.getByText("README"));
    expect(await screen.findByText("+new")).toBeInTheDocument();

    await user.click(screen.getByRole("link", { name: "Terminal" }));
    expect(await screen.findByText(`Terminal for ${session.id}`)).toBeInTheDocument();
  });

  it("refreshes on demand and says when changes are cut off", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/changes`);

    expect(await screen.findByText("No changes yet")).toBeInTheDocument();
    api.patch = "diff --git a/a b/a\nnew file mode 100644\n";
    api.patchIsTruncated = true;
    await userEvent.setup().click(screen.getByRole("button", { name: "Refresh" }));

    expect(await screen.findByText(/too many changes/)).toBeInTheDocument();
  });

  it("picks up Claude's last edits when it stops working", async () => {
    const api = new FakeAnvilApi().install();
    const events = new FakeSessionEvents();
    const session = api.addSession(api.addRepository("anvil"), "Running", { activity: "Working" });
    renderApp(`/sessions/${session.id}/changes`, events);

    expect(await screen.findByText("No changes yet")).toBeInTheDocument();
    expect(screen.getByText(/^Updated /)).toBeInTheDocument();
    api.patch = "diff --git a/b b/b\nnew file mode 100644\n";
    act(() => { events.sessionChanged(api.updateSession(session.id, { activity: "WaitingForInput" })); });

    expect(await screen.findByText("1 file changed, +0 −0")).toBeInTheDocument();
  });

  it("colours code by language, hides binary files and shortens long diffs", async () => {
    const api = new FakeAnvilApi().install();
    const added = Array.from({ length: 1_005 }, (_, index) => `+const line${String(index)} = ${String(index)};`).join("\n");
    api.patch = [
      "diff --git a/src/app.ts b/src/app.ts\nnew file mode 100644\n--- /dev/null\n+++ b/src/app.ts\n@@ -0,0 +1,1005 @@",
      added,
      "diff --git a/logo.png b/logo.png\nindex 1..2 100644\nBinary files a/logo.png and b/logo.png differ",
    ].join("\n") + "\n";
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/changes`);
    const user = userEvent.setup();

    await user.click(await screen.findByText("src/app.ts"));
    const keyword = (await screen.findAllByText("const"))[0];
    expect(keyword).toHaveClass("hljs-keyword");
    expect(screen.queryByText(/line1004/)).not.toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Show 6 more lines" }));
    expect(screen.getByText(/line1004/)).toBeInTheDocument();

    await user.click(screen.getByText("logo.png"));
    expect(screen.getByText("Binary file, not shown.")).toBeInTheDocument();
  });

  it("stages a file, commits only what is staged and pushes", async () => {
    const api = new FakeAnvilApi().install();
    api.patch = "diff --git a/a b/a\nnew file mode 100644\ndiff --git a/b b/b\nnew file mode 100644\n";
    api.unstagedPaths = ["a", "b"];
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/changes`);
    const user = userEvent.setup();

    const commit = await screen.findByRole("button", { name: "Commit 0 staged files" });
    await user.type(screen.getByLabelText("Commit message"), "Fix the login");
    expect(commit).toBeDisabled();

    await user.click(screen.getByRole("button", { name: "Stage a" }));
    await user.click(await screen.findByRole("button", { name: "Commit 1 staged file" }));
    expect(await screen.findByText("Committed.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Push branch" }));

    expect(await screen.findByRole("link", { name: "Open pull request" })).toHaveAttribute(
      "href",
      expect.stringContaining("/compare/anvil/") as string,
    );
    expect(api.fileChanges).toEqual(["Stage a"]);
    expect(api.commitMessages).toEqual(["Fix the login"]);
    expect(screen.getByRole("button", { name: "Stage b" })).toBeInTheDocument();
  });

  it("shows the branch's pull request and its checks instead of a link to open one", async () => {
    const api = new FakeAnvilApi().install();
    api.patch = "diff --git a/a b/a\nnew file mode 100644\n";
    const session = api.addSession(api.addRepository("anvil"), "Running");
    api.pullRequest = { number: 7, url: "https://github.com/example/anvil/pull/7", title: "Fix the login", state: "Open", checks: "Failing" };
    renderApp(`/sessions/${session.id}/changes`);
    const user = userEvent.setup();

    const pullRequest = await screen.findByRole("group", { name: "Pull request" });
    expect(within(pullRequest).getByRole("link", { name: "#7 Fix the login" })).toHaveAttribute("href", "https://github.com/example/anvil/pull/7");
    expect(pullRequest).toHaveTextContent("Open·Checks failed");
    await user.click(screen.getByRole("button", { name: "Push branch" }));

    expect(await screen.findByText(/Pushed to/)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Open pull request" })).not.toBeInTheDocument();
  });

  it("discards a file only after confirming", async () => {
    const api = new FakeAnvilApi().install();
    api.patch = "diff --git a/a b/a\nindex 1..2 100644\n--- a/a\n+++ b/a\n@@ -1 +1 @@\n-old\n+new\n";
    api.unstagedPaths = ["a"];
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/changes`);
    const user = userEvent.setup();

    await user.click(await screen.findByText("a"));
    await user.click(screen.getByRole("button", { name: "Discard changes" }));
    expect(api.fileChanges).toEqual([]);
    await user.click(screen.getByRole("button", { name: "Discard a" }));

    await vi.waitFor(() => { expect(api.fileChanges).toEqual(["Discard a"]); });
  });

  it("says a file was committed in the session and shows why a push failed", async () => {
    const api = new FakeAnvilApi().install();
    api.patch = "diff --git a/a b/a\nnew file mode 100644\n";
    api.gitFailure = "rejected: non-fast-forward";
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/changes`);
    const user = userEvent.setup();

    expect(await screen.findByText("Committed")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Stage a" })).not.toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Push branch" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("rejected: non-fast-forward");
  });
});
