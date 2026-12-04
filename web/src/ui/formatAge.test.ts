import { describe, expect, it } from "vitest";
import { formatAge } from "./formatAge";

const now = new Date("2026-12-04T12:00:00Z");

describe("formatAge", () => {
  it.each([
    ["2026-12-04T11:59:30Z", "just now"],
    ["2026-12-04T11:55:00Z", "5 minutes ago"],
    ["2026-12-04T09:30:00Z", "2 hours ago"],
    ["2026-12-03T10:00:00Z", "yesterday"],
    ["2026-12-04T12:00:30Z", "just now"],
  ])("formats %s as %s", (timestamp, expected) => {
    expect(formatAge(timestamp, now)).toBe(expected);
  });
});
