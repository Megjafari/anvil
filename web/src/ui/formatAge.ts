const units: readonly (readonly [Intl.RelativeTimeFormatUnit, number])[] = [
  ["day", 86_400],
  ["hour", 3_600],
  ["minute", 60],
];

const formatter = new Intl.RelativeTimeFormat("en", { numeric: "auto" });

export function formatAge(timestamp: string, now: Date): string {
  const elapsedSeconds = Math.max(0, Math.round((now.getTime() - new Date(timestamp).getTime()) / 1000));

  for (const [unit, seconds] of units) {
    if (elapsedSeconds >= seconds) {
      return formatter.format(-Math.floor(elapsedSeconds / seconds), unit);
    }
  }

  return "just now";
}
