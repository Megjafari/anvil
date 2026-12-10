import { describe, expect, it } from "vitest";
import { highlightLine, languageOf } from "./highlight";

describe("highlight", () => {
  it("picks a language from the file name", () => {
    expect(languageOf("src/Anvil.Api/Program.cs")).toBe("csharp");
    expect(languageOf("web/src/App.TSX")).toBe("typescript");
    expect(languageOf("agent/Dockerfile")).toBe("dockerfile");
    expect(languageOf("README")).toBeUndefined();
    expect(languageOf("notes.unknown")).toBeUndefined();
  });

  it("escapes the code it colours", () => {
    expect(highlightLine('const html = "<img onerror=x>";', "typescript")).toContain("&lt;img onerror=x&gt;");
  });
});
