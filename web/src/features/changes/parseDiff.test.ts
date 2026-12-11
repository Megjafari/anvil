import { describe, expect, it } from "vitest";
import { numberLines, parseDiff } from "./parseDiff";

describe("parseDiff", () => {
  it("finds nothing in an empty patch", () => {
    expect(parseDiff("")).toEqual([]);
  });

  it("reads changed lines that look like headers as changes", () => {
    const [file, ...others] = parseDiff(
      "diff --git a/my file.sql b/my file.sql\nindex 1..2 100644\n--- a/my file.sql\t\n+++ b/my file.sql\t\n@@ -1,2 +1,2 @@\n--- a/comment\n+++ b/comment\n diff --git a/x b/x\n",
    );

    expect(others).toEqual([]);
    expect(file).toMatchObject({ path: "my file.sql", status: "Modified", added: 1, removed: 1 });
    expect(file?.lines).toHaveLength(4);
  });

  it("names added, deleted, renamed and binary files", () => {
    const files = parseDiff(
      [
        "diff --git a/new.txt b/new.txt\nnew file mode 100644\nindex 0..1\n--- /dev/null\n+++ b/new.txt\n@@ -0,0 +1 @@\n+hi",
        "diff --git a/old.txt b/old.txt\ndeleted file mode 100644\nindex 1..0\n--- a/old.txt\n+++ /dev/null\n@@ -1 +0,0 @@\n-hi",
        "diff --git a/from.txt b/to.txt\nsimilarity index 100%\nrename from from.txt\nrename to to.txt",
        "diff --git a/img/logo.png b/img/logo.png\nindex 1..2 100644\nBinary files a/img/logo.png and b/img/logo.png differ\n",
      ].join("\n"),
    );

    expect(files.map((file) => [file.path, file.status])).toEqual([
      ["new.txt", "Added"],
      ["old.txt", "Deleted"],
      ["to.txt", "Renamed"],
      ["img/logo.png", "Modified"],
    ]);
    expect(files[3]?.lines).toEqual(["Binary files a/img/logo.png and b/img/logo.png differ"]);
  });

  it("numbers lines in the new file, and removed ones in the old file", () => {
    expect(numberLines(["@@ -10,3 +20,3 @@ fn", " same", "-gone", "+came", "\\ No newline at end of file"])).toEqual([
      null,
      { line: 20, isRemoved: false },
      { line: 11, isRemoved: true },
      { line: 21, isRemoved: false },
      null,
    ]);
  });
});
