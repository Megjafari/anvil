import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";

describe("PreviewPanel", () => {
  it("shows a port of the session and opens it apart from Anvil", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running");
    renderApp(`/sessions/${session.id}/runs`);
    const user = userEvent.setup();

    const port = await screen.findByLabelText("Port");
    await user.clear(port);
    await user.type(port, "3000");
    await user.click(screen.getByRole("button", { name: "Show" }));

    const link = await screen.findByRole("link", { name: "Open preview" });
    expect(link).toHaveAttribute("href", "https://anvil.test:8443");
    expect(link).toHaveAttribute("rel", "noopener noreferrer");
    expect(screen.getByText("Port 3000 is shown.")).toBeInTheDocument();
    expect(api.preview).toMatchObject({ sessionId: session.id, port: 3000 });

    await user.click(screen.getByRole("button", { name: "Close" }));
    expect(await screen.findByText(/Start the app in the terminal/)).toBeInTheDocument();
    expect(api.preview.port).toBeNull();
  });

  it("says when another session is previewed", async () => {
    const api = new FakeAnvilApi().install();
    const session = api.addSession(api.addRepository("anvil"), "Running");
    api.preview = { url: null, sessionId: "00000000-0000-0000-0000-000000000001", port: 5173 };
    renderApp(`/sessions/${session.id}/runs`);

    expect(await screen.findByText(/Another session's preview is open/)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Open preview" })).not.toBeInTheDocument();
  });
});
