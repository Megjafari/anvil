import { useEffect, useRef, useState, type CSSProperties, type RefObject } from "react";
import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { fetchGitHubContributions, type ContributionDay } from "../../api/repositories";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { sectionLabelClasses } from "../../ui/styles";

// From a cold punched hole to bright copper, one step for each of GitHub's levels.
const heat = ["", "#5a3622", "#8c5230", "#be7440", "#e2a06a"] as const;
const brightest = "#f2c298";
const months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
const rivets = ["top-2 left-2", "top-2 right-2", "bottom-2 left-2", "bottom-2 right-2"];

function holeStyle(level: number, week: number): CSSProperties {
  const color = heat[level];
  if (!color) {
    return { background: "#060606", boxShadow: "inset 0 1px 2px rgba(0,0,0,0.9), 0 1px 0 rgba(255,255,255,0.06)" };
  }

  return {
    background: `radial-gradient(circle at 50% 45%, ${level === 4 ? brightest : color}, ${color} 70%)`,
    boxShadow: `0 0 ${String(level)}px ${color}, inset 0 1px 1px rgba(0,0,0,0.4)`,
    animationDelay: `${(week * 0.05).toFixed(2)}s`,
  };
}

// GitHub's calendar starts its first week on the weekday of its first day, Sunday on top.
function weekday(day: ContributionDay): number {
  return new Date(`${day.date}T00:00:00Z`).getUTCDay();
}

const weekWidth = 20;
const statsWidth = 320;

// How many 16px weeks with their 4px gap fit beside the figures on wide screens, or across the card otherwise.
// Null until measured, which shows the whole year.
function useWeeksThatFit(area: RefObject<HTMLDivElement | null>, shown: boolean): number | null {
  const [fit, setFit] = useState<number | null>(null);
  useEffect(() => {
    const element = area.current;
    if (!element || typeof ResizeObserver === "undefined") {
      return;
    }

    const wide = window.matchMedia("(min-width: 80rem)");
    const observer = new ResizeObserver(([entry]) => {
      const width = (entry?.contentRect.width ?? 0) - (wide.matches ? statsWidth : 0);
      setFit(width > 0 ? Math.max(4, Math.floor((width + 4) / weekWidth)) : null);
    });
    observer.observe(element);
    return () => { observer.disconnect(); };
  }, [area, shown]);
  return fit;
}

export function ContributionsCard() {
  const contributions = useQuery({
    queryKey: ["github", "contributions"],
    queryFn: ({ signal }) => fetchGitHubContributions(signal),
    staleTime: 60 * 60 * 1000,
  });
  const data = contributions.data;
  const days = data?.days ?? [];
  const area = useRef<HTMLDivElement>(null);
  const fit = useWeeksThatFit(area, data?.hasToken === true);
  // A narrow screen shows the newest weeks that fit, instead of a plate to scroll sideways.
  const yearOffset = days[0] ? weekday(days[0]) : 0;
  const yearWeeks = Math.ceil((days.length + yearOffset) / 7);
  const firstWeek = fit === null ? 0 : Math.max(0, yearWeeks - fit);
  const shown = days.filter((_, index) => Math.floor((index + yearOffset) / 7) >= firstWeek);
  const offset = shown[0] ? weekday(shown[0]) : 0;
  const weeks = Math.ceil((shown.length + offset) / 7);
  const columns = `repeat(${String(weeks)}, 16px)`;
  const monthStarts = shown.flatMap((day, index) =>
    day.date.endsWith("-01") ? [{ label: months[Number(day.date.slice(5, 7)) - 1] ?? "", week: Math.floor((index + offset) / 7) }] : [],
  );

  return (
    <section
      aria-labelledby="contributions"
      className="relative flex flex-col gap-4 overflow-hidden rounded-lg border border-[#2e2b28] bg-[repeating-linear-gradient(90deg,rgba(255,255,255,0.018)_0_1px,transparent_1px_3px),linear-gradient(180deg,#1b1a19,#121110)] px-7 py-6 shadow-[inset_0_1px_0_rgba(255,255,255,0.05)]"
    >
      {rivets.map((place) => (
        <span
          key={place}
          aria-hidden="true"
          className={`absolute ${place} size-[7px] rounded-full bg-[radial-gradient(circle_at_35%_30%,#6a645e,#2a2725_70%)] shadow-[0_1px_1px_rgba(0,0,0,0.8)]`}
        />
      ))}
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h2 id="contributions" className={`${sectionLabelClasses} [text-shadow:0_1px_0_rgba(255,255,255,0.07),0_-1px_0_#000]`}>
          Contributions · last 12 months
        </h2>
        {data?.hasToken && (
          <p className="font-mono text-xs text-muted">
            <span className="text-ink">{data.total.toLocaleString("en")}</span> contributions
          </p>
        )}
      </div>
      <ErrorMessage error={contributions.error} />
      {data && !data.hasToken && (
        <p className="text-sm text-muted">
          Set a GitHub token under{" "}
          <Link to="/settings" className="text-accent underline-offset-4 hover:underline">
            Settings
          </Link>{" "}
          to see your contributions here.
        </p>
      )}
      {data?.hasToken && (
        <div ref={area} className="flex flex-col gap-6 xl:flex-row xl:items-center">
          <div className="min-w-0 overflow-x-auto">
            <div className="flex w-max flex-col gap-1.5">
              <div
                aria-hidden="true"
                className="grid font-mono text-[11px] text-muted"
                style={{ gridTemplateColumns: columns, columnGap: "4px" }}
              >
                {monthStarts.map((month) => (
                  <span key={`${month.label}-${String(month.week)}`} style={{ gridColumnStart: month.week + 1, gridRowStart: 1 }}>
                    {month.label}
                  </span>
                ))}
              </div>
              <div
                role="img"
                aria-label={`${data.total.toLocaleString("en")} contributions in the last year`}
                className="grid grid-flow-col grid-rows-[repeat(7,14px)] gap-x-1 gap-y-[3px]"
                style={{ gridAutoColumns: "16px" }}
              >
                {shown.map((day, index) => (
                  <span
                    key={day.date}
                    title={`${day.date}: ${String(day.count)}`}
                    className="flex items-center justify-center"
                    style={index === 0 ? { gridRowStart: offset + 1 } : undefined}
                  >
                    <span
                      className={`size-[11px] rounded-full ${day.level > 0 ? "heat" : ""}`}
                      style={holeStyle(day.level, Math.floor((index + offset) / 7))}
                    />
                  </span>
                ))}
              </div>
            </div>
          </div>
          <ContributionStats days={days} />
        </div>
      )}
    </section>
  );
}

const weekdays = ["Sundays", "Mondays", "Tuesdays", "Wednesdays", "Thursdays", "Fridays", "Saturdays"];

function streaks(days: readonly ContributionDay[]): {
  readonly current: number;
  readonly longest: number;
} {
  let longest = 0;
  let run = 0;
  for (const day of days) {
    run = day.count > 0 ? run + 1 : 0;
    longest = Math.max(longest, run);
  }

  // Today without contributions yet does not end the streak.
  const last = days.at(-1);
  const current = last && last.count === 0 ? streakEndingAt(days, days.length - 2) : run;
  return { current, longest };
}

function streakEndingAt(days: readonly ContributionDay[], index: number): number {
  let count = 0;
  for (let at = index; at >= 0 && (days[at]?.count ?? 0) > 0; at -= 1) {
    count += 1;
  }

  return count;
}

export function contributionStats(days: readonly ContributionDay[]) {
  const best = days.reduce<ContributionDay | undefined>((top, day) => (!top || day.count > top.count ? day : top), undefined);
  const byWeekday = [0, 0, 0, 0, 0, 0, 0];
  for (const day of days) {
    byWeekday[weekday(day)] = (byWeekday[weekday(day)] ?? 0) + day.count;
  }

  const busiest = byWeekday.indexOf(Math.max(...byWeekday));
  return {
    best,
    busiest: weekdays[busiest] ?? "",
    ...streaks(days),
    thisWeek: days.slice(-7).reduce((sum, day) => sum + day.count, 0),
  };
}

function dayLabel(date: string): string {
  return new Date(`${date}T00:00:00Z`).toLocaleDateString("en", {
    month: "short",
    day: "numeric",
    timeZone: "UTC",
  });
}

// Fills the plate's free width on wide screens; below the plate otherwise.
function ContributionStats({ days }: { readonly days: readonly ContributionDay[] }) {
  const stats = contributionStats(days);
  const rows = [
    { label: "This week", value: String(stats.thisWeek) },
    {
      label: "Current streak",
      value: `${String(stats.current)} ${stats.current === 1 ? "day" : "days"}`,
    },
    {
      label: "Longest streak",
      value: `${String(stats.longest)} ${stats.longest === 1 ? "day" : "days"}`,
    },
    {
      label: "Best day",
      value: stats.best && stats.best.count > 0 ? `${String(stats.best.count)} on ${dayLabel(stats.best.date)}` : "–",
    },
    { label: "Busiest on", value: stats.busiest },
  ];

  return (
    <dl className="grid flex-1 grid-cols-2 gap-x-6 gap-y-3 border-line/70 sm:grid-cols-3 xl:grid-cols-2 xl:border-l xl:pl-6">
      {rows.map((row) => (
        <div key={row.label} className="flex flex-col gap-0.5">
          <dt className="font-mono text-[10px] tracking-[0.14em] text-muted uppercase">{row.label}</dt>
          <dd className="font-mono text-sm text-ink">{row.value}</dd>
        </div>
      ))}
    </dl>
  );
}
