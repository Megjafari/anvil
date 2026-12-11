import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("Review comments", () => {
  it("comments on a line and a file, then sends them to Claude with overall feedback", async () => {
    const api = new FakeAnvilApi().install();
    api.patch = "diff --git a/src/app.ts b/src/app.ts\nindex 1..2 100644\n--- a/src/app.ts\n+++ b/src/app.ts\n@@ -10,2 +10,2 @@\n keep()\n-old()\n+compute(a, b)\n";
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/changes`);
    const user = userEvent.setup();

    await user.click(await screen.findByText("src/app.ts"));
    await user.click(await screen.findByTitle("Comment on line 11"));
    await user.type(screen.getByLabelText("Comment on line 11"), "Simplify this.");
    await user.click(screen.getByRole("button", { name: "Add to review" }));
    expect(await screen.findByText("Simplify this.")).toBeInTheDocument();
    expect(screen.getByText("src/app.ts:11")).toBeInTheDocument();

    await user.click(screen.getByTitle("Comment on removed line 11"));
    await user.type(screen.getByLabelText("Comment on removed line 11"), "Why?");
    await user.click(screen.getByRole("button", { name: "Add to review" }));
    await user.click(await screen.findByRole("button", { name: "Remove comment on src/app.ts:removed 11" }));
    expect(screen.queryByText("Why?")).not.toBeInTheDocument();

    await user.type(screen.getByLabelText("Overall feedback"), "Add tests.");
    await user.click(screen.getByRole("button", { name: "Send 1 comment to Claude" }));

    expect(await screen.findByText("Sent to Claude.")).toBeInTheDocument();
    expect(screen.getByText("Sent earlier (2)")).toBeInTheDocument();
    expect(api.reviewComments.map((comment) => [comment.path, comment.line, comment.code, comment.text])).toEqual([
      ["src/app.ts", 11, "compute(a, b)", "Simplify this."],
      [null, null, null, "Add tests."],
    ]);
  });
});
