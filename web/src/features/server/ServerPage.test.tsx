import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeAnvilApi } from "../../test/FakeAnvilApi";
import { renderApp } from "../../test/renderApp";
import { formatBytes } from "./ServerPage";

describe("ServerPage", () => {
  it("shows how full the server is and what each running session uses", async () => {
    const api = new FakeAnvilApi().install();
    const anvil = api.addRepository("anvil");
    const small = api.addSession(anvil, "Running", { name: "small" });
    const big = api.addSession(anvil, "Running");
    api.server = {
      ...api.server,
      sessions: [
        { id: small.id, cpuPercent: 3.2, memoryBytes: 300e6 },
        { id: big.id, cpuPercent: 150.4, memoryBytes: 2.5e9 },
      ],
    };
    renderApp("/server");

    expect(await screen.findByRole("meter", { name: "CPU" })).toHaveAttribute("aria-valuenow", "25");
    expect(screen.getByRole("meter", { name: "Memory" })).toHaveAttribute("aria-valuetext", "12.0 GB of 16.0 GB");
    expect(screen.getByRole("meter", { name: "Disk" })).toHaveAttribute("aria-valuenow", "95");
    const rows = within(screen.getByRole("region", { name: "Running sessions" })).getAllByRole("listitem");
    expect(rows.map((row) => row.textContent)).toEqual(["anvil150% CPU · 2.5 GB", "small3% CPU · 300 MB"]);
    expect(within(rows[0] as HTMLElement).getByRole("link", { name: "anvil" })).toHaveAttribute("href", `/sessions/${big.id}`);
  });

  it("says when no session is running", async () => {
    new FakeAnvilApi().install();
    renderApp("/server");

    expect(await screen.findByText("No session is running")).toBeInTheDocument();
  });

  it("writes sizes in megabytes below a gigabyte", () => {
    expect(formatBytes(524_288_000)).toBe("524 MB");
    expect(formatBytes(1.25e9)).toBe("1.3 GB");
  });
});
