import { Card, CardContent } from '@/components/ui/card'
import type { TrackerSummary } from '@/lib/tracker'

// Green for done, orange for not done. Checked as a pair for colour-blind separation; the counts are always written out,
// so the colours are never the only way to read the chart.
const milestoneColors = { reached: '#357a1a', notReached: '#e07b12' } as const

const percent = (part: number, total: number) => (total === 0 ? 0 : Math.round((part / total) * 100))

/** One bar split into done and not done, with the counts beside it. */
export function TrackerSummaryChart({ summary, label }: { summary: TrackerSummary; label: { reached: string; notReached: string; title: string } }) {
  const { total, reached, notReached } = summary
  const segments = [
    { key: 'reached', name: label.reached, count: reached, color: milestoneColors.reached },
    { key: 'notReached', name: label.notReached, count: notReached, color: milestoneColors.notReached },
  ].filter((s) => s.count > 0)

  return (
    <Card>
      <CardContent className="grid gap-3">
        <div className="flex flex-wrap items-baseline justify-between gap-2">
          <h2 className="text-sm font-semibold text-ink">{label.title}</h2>
          <p className="text-sm text-muted-foreground">
            <span className="text-2xl font-bold text-ink">{reached}</span> of {total} {label.reached.toLowerCase()} ({percent(reached, total)}%)
          </p>
        </div>
        {total === 0 ? (
          <p className="text-sm text-muted-foreground">Nothing on the list yet.</p>
        ) : (
          <>
            <div className="flex h-3 w-full gap-0.5" role="img" aria-label={`${reached} ${label.reached.toLowerCase()}, ${notReached} ${label.notReached.toLowerCase()}`}>
              {segments.map((s, i) => (
                <div
                  key={s.key}
                  title={`${s.name}: ${s.count} (${percent(s.count, total)}%)`}
                  className={`h-full transition-opacity hover:opacity-80 ${i === 0 ? 'rounded-l' : ''} ${i === segments.length - 1 ? 'rounded-r' : ''}`}
                  style={{ width: `${(s.count / total) * 100}%`, backgroundColor: s.color }}
                />
              ))}
            </div>
            <ul className="flex flex-wrap gap-x-6 gap-y-1 text-sm text-muted-foreground">
              {[
                { name: label.reached, count: reached, color: milestoneColors.reached },
                { name: label.notReached, count: notReached, color: milestoneColors.notReached },
              ].map((s) => (
                <li key={s.name} className="flex items-center gap-2">
                  <span aria-hidden className="size-2.5 rounded-sm" style={{ backgroundColor: s.color }} />
                  {s.name}: <span className="font-semibold text-ink">{s.count}</span> ({percent(s.count, total)}%)
                </li>
              ))}
            </ul>
          </>
        )}
      </CardContent>
    </Card>
  )
}
