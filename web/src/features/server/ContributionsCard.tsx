import type { CSSProperties } from "react";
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

export function ContributionsCard() {
  const contributions = useQuery({
    queryKey: ["github", "contributions"],
    queryFn: ({ signal }) => fetchGitHubContributions(signal),
    staleTime: 60 * 60 * 1000,
  });
  const data = contributions.data;
  const days = data?.days ?? [];
  const offset = days[0] ? weekday(days[0]) : 0;
  const weeks = Math.ceil((days.length + offset) / 7);
  const columns = `repeat(${String(weeks)}, minmax(14px, 1fr))`;
  const thisWeek = days.slice(-7).reduce((sum, day) => sum + day.count, 0);
  const monthStarts = days.flatMap((day, index) =>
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
            <span className="text-ink">{data.total.toLocaleString("en")}</span> contributions ·{" "}
            <span className="text-ink">{thisWeek}</span> this week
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
        <div className="overflow-x-auto">
          {/* The weeks share the card's width, and scroll sideways once each would be narrower than a hole. */}
          <div className="flex w-full min-w-max flex-col gap-1.5">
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
              className="grid grid-flow-col grid-rows-[repeat(7,auto)] gap-1"
              style={{ gridTemplateColumns: columns }}
            >
              {days.map((day, index) => (
                <span
                  key={day.date}
                  title={`${day.date}: ${String(day.count)}`}
                  className="flex aspect-square items-center justify-center"
                  style={index === 0 ? { gridRowStart: offset + 1 } : undefined}
                >
                  <span
                    className={`size-[70%] rounded-full ${day.level > 0 ? "heat" : ""}`}
                    style={holeStyle(day.level, Math.floor((index + offset) / 7))}
                  />
                </span>
              ))}
            </div>
          </div>
        </div>
      )}
    </section>
  );
}
