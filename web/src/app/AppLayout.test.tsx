import { cleanup, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../test/FakeAnvilApi";
import { renderApp } from "../test/renderApp";

describe("AppLayout", () => {
  afterEach(() => {
    localStorage.clear();
  });

  it("collapses the menu to icons and remembers it", async () => {
    new FakeAnvilApi().install();
    renderApp("/");
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: "Collapse menu" }));
    expect(screen.getByRole("button", { name: "Expand menu" })).toBeInTheDocument();
    expect(localStorage.getItem("anvil.sidebarCollapsed")).toBe("true");

    cleanup();
    renderApp("/");
    expect(await screen.findByRole("button", { name: "Expand menu" })).toBeInTheDocument();
  });

  it("opens the menu on a phone, follows a link and closes", async () => {
    new FakeAnvilApi().install();
    renderApp("/");
    const user = userEvent.setup();

    const open = await screen.findByRole("button", { name: "Open menu" });
    await user.click(open);
    expect(open).toHaveAttribute("aria-expanded", "true");
    const menu = document.getElementById("main-menu");
    expect(menu).not.toBeNull();

    await user.click(screen.getByRole("button", { name: "Close menu" }));
    expect(document.getElementById("main-menu")).toBeNull();

    await user.click(open);
    await user.click(screen.getAllByRole("link", { name: "Repositories" }).at(-1) as HTMLElement);
    expect(await screen.findByRole("heading", { name: "Repositories" })).toBeInTheDocument();
    expect(document.getElementById("main-menu")).toBeNull();
  });
});
