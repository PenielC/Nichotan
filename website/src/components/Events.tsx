"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import Section, { Heading } from "@/components/Section";
import { dayNumber, fetchEvents, longDate, monthShort, posterSrc, timeRange, type EventsState, type SiteEvent } from "@/lib/events";
import { site } from "@/content/site";

/** Loads the published events once, when the page opens. The list is managed in the Nicho Tan app, so no rebuild is needed to change it. */
function useEvents(): EventsState {
  const [state, setState] = useState<EventsState>({ status: "loading" });
  useEffect(() => {
    const controller = new AbortController();
    fetchEvents(controller.signal)
      .then((events) => setState({ status: "ready", events }))
      .catch((error: unknown) => {
        if (!(error instanceof DOMException && error.name === "AbortError")) setState({ status: "error" });
      });
    return () => controller.abort();
  }, []);
  return state;
}

/** `compact` is the home page glimpse: date, title, venue and a short teaser, with a link to the full details. */
function EventCard({ event, full = false, compact = false }: { event: SiteEvent; full?: boolean; compact?: boolean }) {
  const poster = compact ? null : posterSrc(event);
  const times = timeRange(event.startTime, event.endTime);
  return (
    <article className="flex h-full flex-col overflow-hidden rounded-2xl bg-surface shadow-lg ring-1 ring-line">
      {poster && (
        // A plain <img>: the poster is served by the Nicho Tan app, not built into this site.
        // eslint-disable-next-line @next/next/no-img-element
        <img src={poster} alt={`Poster for ${event.title}`} loading="lazy" className="max-h-[30rem] w-full bg-wash object-contain" />
      )}
      <div className="flex flex-1 flex-col p-6">
        <div className="flex items-start gap-4">
          <div aria-hidden className="flex h-16 w-16 shrink-0 flex-col items-center justify-center gap-1 rounded-xl bg-ink text-center text-white">
            <span className="text-2xl font-extrabold leading-none">{dayNumber(event.date)}</span>
            <span className="text-xs font-semibold uppercase leading-none tracking-wider text-leaf">{monthShort(event.date)}</span>
          </div>
          <div>
            <h3 className="text-xl font-bold leading-snug text-ink">{event.title}</h3>
            <p className="mt-1 text-sm font-medium text-forest">
              <time dateTime={event.date}>{longDate(event.date)}</time>
              {times ? ` · ${times}` : ""}
            </p>
          </div>
        </div>
        <p className="mt-4 text-sm text-muted">
          <span className="font-semibold text-ink">{event.venue}</span>
          {event.location ? `, ${event.location}` : ""}
        </p>
        {event.summary && <p className={`mt-3 leading-relaxed text-muted ${compact ? "line-clamp-2" : ""}`}>{event.summary}</p>}
        {full && event.description && <p className="mt-3 whitespace-pre-line leading-relaxed text-muted">{event.description}</p>}
        {compact && (
          <div className="mt-auto pt-4">
            <Link href="/events/" className="font-semibold text-forest underline-offset-4 hover:underline">
              See more<span className="sr-only"> about {event.title}</span> →
            </Link>
          </div>
        )}
        {!compact && event.registrationUrl && (
          <div className="mt-auto pt-5">
            <a
              href={event.registrationUrl}
              target="_blank"
              rel="noopener noreferrer"
              className="inline-block rounded-full bg-forest px-6 py-2.5 font-semibold text-on-forest shadow transition hover:-translate-y-0.5 hover:brightness-110"
            >
              Register <span className="sr-only">for {event.title} (opens in a new tab)</span>
            </a>
          </div>
        )}
      </div>
    </article>
  );
}

/** A band on the home page. It shows nothing at all unless there is an event to announce. */
export function UpcomingEvents({ max = 3 }: { max?: number }) {
  const state = useEvents();
  if (state.status !== "ready" || state.events.length === 0) return null;
  const shown = state.events.slice(0, max);
  return (
    <Section tone="navy">
      <Heading center light>Upcoming events</Heading>
      <ul className={`mx-auto grid items-start gap-6 ${shown.length === 1 ? "max-w-md" : shown.length === 2 ? "max-w-3xl md:grid-cols-2" : "md:grid-cols-2 lg:grid-cols-3"}`}>
        {shown.map((e) => (
          <li key={e.id}>
            <EventCard event={e} compact />
          </li>
        ))}
      </ul>
      <div className="mt-10 text-center">
        <Link href="/events/" className="inline-block rounded-full border border-white/40 px-8 py-3 font-semibold text-white transition hover:bg-white hover:text-ink">
          {state.events.length > max ? "See all events" : "All events"}
        </Link>
      </div>
    </Section>
  );
}

/** The full list on the Events page, with each event's details. */
export function EventsList() {
  const state = useEvents();
  if (state.status === "loading") return <p role="status" className="py-10 text-center text-muted">Loading events…</p>;
  if (state.status === "error") {
    return (
      <p className="mx-auto max-w-xl py-10 text-center text-muted">
        We could not load our events just now. Please try again in a little while, or <Link className="underline" href="/contact-us/">contact us</Link> to ask about upcoming events.
      </p>
    );
  }
  if (state.events.length === 0) {
    return (
      <div className="mx-auto max-w-xl py-10 text-center">
        <p className="text-lg text-ink">There are no events scheduled right now.</p>
        <p className="mt-3 text-muted">
          We announce new events on{" "}
          <a className="underline" href={site.facebook} target="_blank" rel="noopener noreferrer">Facebook</a>,{" "}
          <a className="underline" href={site.instagram} target="_blank" rel="noopener noreferrer">Instagram</a> and{" "}
          <a className="underline" href={site.linkedin} target="_blank" rel="noopener noreferrer">LinkedIn</a>, so follow us to hear first.
        </p>
      </div>
    );
  }
  return (
    <ul className="grid items-start gap-8 md:grid-cols-2">
      {state.events.map((e) => (
        <li key={e.id}>
          <EventCard event={e} full />
        </li>
      ))}
    </ul>
  );
}
