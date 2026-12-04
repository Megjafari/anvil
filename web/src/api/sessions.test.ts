import { describe, expect, it } from "vitest";
import { shortSessionId } from "./sessions";

describe("shortSessionId", () => {
  it("uses the random end of the id, which differs between sessions started together", () => {
    expect(shortSessionId("01a24324-d87f-7dc0-9ab4-06ae764fd1e3")).toBe("764fd1e3");
    expect(shortSessionId("01a24324-e0a1-7b2c-8d3e-1f2a3b4c5d6e")).toBe("3b4c5d6e");
  });
});
