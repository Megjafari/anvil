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
    expect(within(screen.getByRole("region", { name: "Tokens" })).queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });

  it("turns a notice off, changes the wait and sends a test", async () => {
    const api = new FakeAnvilApi().install();
    renderApp("/settings");
    const user = userEvent.setup();
    const notifications = await screen.findByRole("region", { name: "Notifications" });

    await user.click(await within(notifications).findByRole("checkbox", { name: /Done/ }));
    const wait = within(notifications).getByLabelText(/Wait before telling you/);
    await user.clear(wait);
    await user.type(wait, "10");
    await user.click(within(notifications).getByRole("button", { name: "Save" }));
    await user.click(within(notifications).getByRole("button", { name: "Send test" }));

    await waitFor(() => { expect(api.notifications).toEqual({ needsYou: true, done: false, failed: true, delayMinutes: 10 }); });
    expect(await within(notifications).findByText("Sent. Look in Telegram.")).toBeInTheDocument();
    expect(api.testNotifications).toBe(1);
  });

  it("will not save a wait that is not a number of minutes", async () => {
    new FakeAnvilApi().install();
    renderApp("/settings");
    const user = userEvent.setup();
    const notifications = await screen.findByRole("region", { name: "Notifications" });

    const wait = await within(notifications).findByLabelText(/Wait before telling you/);
    await user.clear(wait);
    await user.type(wait, "soon");

    expect(within(notifications).getByRole("button", { name: "Save" })).toBeDisabled();
    expect(within(notifications).getByText("The wait is 0 to 1440 minutes.")).toBeInTheDocument();
  });

  it("saves the Telegram bot without ever showing its token", async () => {
    const api = new FakeAnvilApi().install();
    renderApp("/settings");
    const user = userEvent.setup();
    const telegram = await screen.findByRole("region", { name: "Telegram" });

    const token = await within(telegram).findByLabelText("Bot token");
    expect(token).toHaveAttribute("type", "password");
    await user.type(token, "123456:ABC-xyz");
    await user.type(within(telegram).getByLabelText("Your user id"), "42");
    await user.click(within(telegram).getByRole("button", { name: "Save" }));

    expect(await within(telegram).findByText("Set")).toBeInTheDocument();
    expect(api.savedTelegram).toEqual([{ botToken: "123456:ABC-xyz", userId: 42 }]);
    expect(within(telegram).getByLabelText("Bot token")).toHaveValue("");
    expect(within(telegram).getByLabelText("Your user id")).toHaveValue("42");
  });

  it("says where Telegram is set when the runner cannot keep it", async () => {
    const api = new FakeAnvilApi().install();
    api.telegram = { isEditable: false, hasBotToken: true, userId: 42 };
    renderApp("/settings");

    expect(await screen.findByText(/set up in the API's environment/)).toBeInTheDocument();
    expect(screen.queryByLabelText("Bot token")).not.toBeInTheDocument();
  });

  it("saves session limits in CPUs and GiB, and keeps an empty one as the runner's own", async () => {
    const api = new FakeAnvilApi().install();
    renderApp("/settings");
    const user = userEvent.setup();
    const limits = await screen.findByRole("region", { name: "Session limits" });

    await user.type(await within(limits).findByLabelText(/^CPU/), "2");
    await user.type(within(limits).getByLabelText(/^Memory/), "4");
    await user.type(within(limits).getByLabelText(/^Docker disk/), "20");
    await user.click(within(limits).getByRole("button", { name: "Save" }));

    await waitFor(() => {
      expect(api.sessionLimits).toEqual({ cpus: 2, memoryBytes: 4 * 1024 ** 3, dockerMemoryBytes: null, dockerStorageBytes: 20 * 1024 ** 3 });
    });
    expect(await within(limits).findByText(/Restart a session to give it the new limits/)).toBeInTheDocument();
  });

  it("says which agent images are behind and how to pull them", async () => {
    const api = new FakeAnvilApi().install();
    api.agentImages = [
      { image: "ghcr.io/megjafari/anvil-agent:main", latestDigest: "sha256:aaaaaaaaaaaaffff", runningDigests: ["sha256:bbbbbbbbbbbbffff"], isBehind: true },
      { image: "ghcr.io/megjafari/anvil-agent-dotnet:main", latestDigest: "sha256:cc", runningDigests: [], isBehind: false },
    ];
    renderApp("/settings");

    const about = await screen.findByRole("region", { name: "About" });
    expect(await within(about).findByText("Behind")).toBeInTheDocument();
    expect(within(about).getByText(/runs bbbbbbbbbbbb, newest aaaaaaaaaaaa/)).toBeInTheDocument();
    expect(within(about).getByText("No running session uses it")).toBeInTheDocument();
    expect(within(about).getByText("sudo crictl pull ghcr.io/megjafari/anvil-agent:main")).toBeInTheDocument();
  });
});
