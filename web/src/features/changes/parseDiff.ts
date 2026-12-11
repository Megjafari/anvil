export interface FileDiff {
  readonly path: string;
  readonly status: "Added" | "Deleted" | "Renamed" | "Modified";
  readonly added: number;
  readonly removed: number;
  readonly lines: readonly string[];
}

export function parseDiff(patch: string): FileDiff[] {
  return patch.split(/^diff --git /m).slice(1).map(parseFile);
}

function parseFile(section: string): FileDiff {
  const [names = "", ...rest] = section.replace(/\n$/, "").split("\n");
  const firstHunk = rest.findIndex((line) => line.startsWith("@@"));
  const header = firstHunk < 0 ? rest : rest.slice(0, firstHunk);
  const hunks = firstHunk < 0 ? [] : rest.slice(firstHunk);
  const valueOf = (prefix: string) => header.find((line) => line.startsWith(prefix))?.slice(prefix.length).replace(/\t$/, "");

  return {
    // Without a rename both halves of "a/path b/path" are the same, which is all a binary or empty file has.
    path: valueOf("+++ b/") ?? valueOf("--- a/") ?? valueOf("rename to ") ?? names.slice((names.length + 1) / 2 + 2),
    status:
      valueOf("new file") !== undefined ? "Added"
      : valueOf("deleted file") !== undefined ? "Deleted"
      : valueOf("rename to ") !== undefined ? "Renamed"
      : "Modified",
    added: hunks.filter((line) => line.startsWith("+")).length,
    removed: hunks.filter((line) => line.startsWith("-")).length,
    lines: hunks.length > 0 ? hunks : header.filter((line) => /^(Binary|old mode|new mode)/.test(line)),
  };
}

// Where each line of a file's diff is: in the new file, or in the old one for a removed line. Hunk headers and notes
// such as "\ No newline at end of file" have none.
export interface LineNumber {
  readonly line: number;
  readonly isRemoved: boolean;
}

export function numberLines(lines: readonly string[]): (LineNumber | null)[] {
  let oldLine = 0;
  let newLine = 0;
  return lines.map((text) => {
    const hunk = /^@@ -(\d+)(?:,\d+)? \+(\d+)/.exec(text);
    if (hunk) {
      oldLine = Number(hunk[1]);
      newLine = Number(hunk[2]);
      return null;
    }

    switch (text.charAt(0)) {
      case "+":
        return { line: newLine++, isRemoved: false };
      case "-":
        return { line: oldLine++, isRemoved: true };
      case " ":
        oldLine++;
        return { line: newLine++, isRemoved: false };
      default:
        return null;
    }
  });
}
