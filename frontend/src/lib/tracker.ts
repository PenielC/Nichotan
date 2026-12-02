export type TrackerKind = 'Visa' | 'Admission'

export interface TrackerEntry {
  id: string
  kind: TrackerKind
  fullName: string
  phoneNumber: string | null
  /** yyyy-MM-dd, or null when it has not been submitted yet. */
  dateSubmitted: string | null
  /** Free text. */
  status: string
  updatedBy: string | null
  updatedAtUtc: string | null
  createdAtUtc: string
}

/** Wordings offered as suggestions while typing a status. Staff can type anything. */
export const statusSuggestions: Record<TrackerKind, string[]> = {
  Visa: ['In progress', 'Submitted to Border Pass', 'Biometrics done', 'Visa refused', 'Visa granted'],
  Admission: ['In progress', 'Submitted', 'Offer granted', 'Acceptance letter granted'],
}

/** A yyyy-MM-dd date as a readable day, without any time zone shifting. */
export function formatSubmitted(date: string | null): string {
  if (!date) return '—'
  const [y, m, d] = date.split('-').map(Number)
  return new Date(y, m - 1, d).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' })
}
