import { describe, expect, it } from "vitest";
import { contributionStats } from "./ContributionsCard";

const day = (date: string, count: number) => ({ date, count, level: count > 0 ? 1 : 0 });

describe("contributionStats", () => {
  it("counts streaks, and today without contributions yet keeps the current one", () => {
    const stats = contributionStats([
      day("2026-12-06", 2),
      day("2026-12-07", 3),
      day("2026-12-08", 1),
      day("2026-12-09", 0),
      day("2026-12-10", 9),
      day("2026-12-11", 4),
      day("2026-12-12", 0),
    ]);

    expect(stats.longest).toBe(3);
    expect(stats.current).toBe(2);
    expect(stats.best).toEqual(day("2026-12-10", 9));
    expect(stats.busiest).toBe("Thursdays");
    expect(stats.thisWeek).toBe(19);
  });

  it("ends the current streak after a day without contributions", () => {
    expect(contributionStats([day("2026-12-10", 1), day("2026-12-11", 0), day("2026-12-12", 0)]).current).toBe(0);
  });
});
