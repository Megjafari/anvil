import { describe, expect, it } from "vitest";
import { formatDuration, plainOutput } from "./formatRun";

describe("formatRun", () => {
  it.each([
    [2_480, "2.5 s"],
    [42_000, "42 s"],
    [119_600, "2 min 0 s"],
  ])("formats %i ms as %s", (milliseconds, expected) => {
    expect(formatDuration(milliseconds)).toBe(expected);
  });

  it("drops terminal colours and keeps only the last state of a progress line", () => {
    expect(plainOutput("\u001b[31mfailed\u001b[39m\r\n10%\r100%\ndone")).toBe("failed\n100%\ndone");
  });
});
