import { describe, expect, it } from "vitest";
import { retryDelayMs } from "./sessionEvents";

describe("retryDelayMs", () => {
  it("backs off and stays below half a minute", () => {
    expect([0, 1, 2, 3, 4, 5, 10].map(retryDelayMs)).toEqual([1_000, 2_000, 4_000, 8_000, 16_000, 30_000, 30_000]);
  });
});
