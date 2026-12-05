import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../test/FakeAnvilApi";
import { renderApp } from "../test/renderApp";

describe("AppLayout", () => {
  it("shows who is signed in through Tailscale", async () => {
    const api = new FakeAnvilApi().install();
    api.login = "meg@example.com";
    renderApp("/");

    expect(await screen.findByTitle("Signed in as meg@example.com")).toHaveTextContent("meg@example.com");
  });

  it("shows no one when Tailscale gives no login", async () => {
    new FakeAnvilApi().install();
    renderApp("/");

    expect(await screen.findByRole("heading", { name: "Sessions" })).toBeInTheDocument();
    expect(screen.queryByTitle(/Signed in as/)).not.toBeInTheDocument();
  });
});
