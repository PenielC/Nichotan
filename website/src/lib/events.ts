import { site } from "@/content/site";

/** An event as the Nicho Tan app's public API returns it. Dates are "yyyy-MM-dd" and times "HH:mm:ss", the venue's own clock. */
export type SiteEvent = {
  id: string;
  title: string;
  summary: string | null;
  description: string | null;
  date: string;
  startTime: string | null;
  endTime: string | null;
  venue: string;
  location: string | null;
  registrationUrl: string | null;
  posterUrl: string | null;
};

export type EventsState = { status: "loading" } | { status: "error" } | { status: "ready"; events: SiteEvent[] };

/** Published events that have not finished, soonest first. Throws if the app can't be reached. */
export async function fetchEvents(signal?: AbortSignal): Promise<SiteEvent[]> {
  const response = await fetch(`${site.apiBase}/api/events`, { signal, headers: { Accept: "application/json" } });
  if (!response.ok) throw new Error(`Events request failed: ${response.status}`);
  return (await response.json()) as SiteEvent[];
}

/** Built from the parts, never from a UTC string, so the day can't shift in any time zone. */
function dayParts(date: string) {
  const [y, m, d] = date.split("-").map(Number);
  return new Date(y, m - 1, d);
}

export const longDate = (date: string) => dayParts(date).toLocaleDateString("en-GB", { weekday: "long", day: "numeric", month: "long", year: "numeric" });
export const dayNumber = (date: string) => String(dayParts(date).getDate());
export const monthShort = (date: string) => dayParts(date).toLocaleDateString("en-GB", { month: "short" });

function clock(t: string) {
  const [h, m] = t.split(":").map(Number);
  return `${h % 12 || 12}:${String(m).padStart(2, "0")} ${h < 12 ? "am" : "pm"}`;
}

export function timeRange(start: string | null, end: string | null): string | null {
  if (!start) return null;
  return end ? `${clock(start)} to ${clock(end)}` : clock(start);
}

export const posterSrc = (e: SiteEvent) => (e.posterUrl ? `${site.apiBase}${e.posterUrl}` : null);
