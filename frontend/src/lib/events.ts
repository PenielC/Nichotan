/** An event as staff see it. Dates are "yyyy-MM-dd" and times "HH:mm:ss", the venue's own wall-clock time. */
export interface EventItem {
  id: string
  title: string
  summary: string | null
  description: string | null
  date: string
  startTime: string | null
  endTime: string | null
  venue: string
  location: string | null
  registrationUrl: string | null
  isPublished: boolean
  /** A relative address for the poster, or null when there is none. */
  posterUrl: string | null
  updatedBy: string | null
  updatedAtUtc: string | null
  createdAtUtc: string
}

export interface EventForm {
  title: string
  summary: string
  description: string
  date: string
  startTime: string
  endTime: string
  venue: string
  location: string
  registrationUrl: string
  isPublished: boolean
}

export const emptyEventForm: EventForm = {
  title: '',
  summary: '',
  description: '',
  date: '',
  startTime: '',
  endTime: '',
  venue: '',
  location: '',
  registrationUrl: '',
  isPublished: false,
}

/** "09:00:00" becomes "09:00", which is what a time input wants. */
export const timeInput = (t: string | null) => (t ? t.slice(0, 5) : '')

export function toEventForm(e: EventItem): EventForm {
  return {
    title: e.title,
    summary: e.summary ?? '',
    description: e.description ?? '',
    date: e.date,
    startTime: timeInput(e.startTime),
    endTime: timeInput(e.endTime),
    venue: e.venue,
    location: e.location ?? '',
    registrationUrl: e.registrationUrl ?? '',
    isPublished: e.isPublished,
  }
}

/** The request body: empty text becomes null so the server stores nothing rather than blanks. */
export function toEventRequest(f: EventForm) {
  const text = (v: string) => (v.trim() ? v.trim() : null)
  return {
    title: f.title.trim(),
    summary: text(f.summary),
    description: text(f.description),
    date: f.date,
    startTime: f.startTime || null,
    endTime: f.endTime || null,
    venue: f.venue.trim(),
    location: text(f.location),
    registrationUrl: text(f.registrationUrl),
    isPublished: f.isPublished,
  }
}

/** Builds the day from its parts, never from a UTC string, so it can't shift by a day in any time zone. */
export function formatEventDate(date: string): string {
  const [y, m, d] = date.split('-').map(Number)
  return new Date(y, m - 1, d).toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' })
}

export function formatEventTimes(start: string | null, end: string | null): string {
  if (!start) return 'All day'
  return end ? `${timeInput(start)} to ${timeInput(end)}` : timeInput(start)
}

/** Whether the day has passed (by the viewer's calendar, which is enough for a label). */
export function isPastEvent(date: string): boolean {
  const [y, m, d] = date.split('-').map(Number)
  const end = new Date(y, m - 1, d + 1)
  return end.getTime() <= Date.now()
}
