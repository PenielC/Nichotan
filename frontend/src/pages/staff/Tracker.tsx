import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ChevronLeft, ChevronRight, Pencil, Plus, Search, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import { Field, FormError } from '@/components/form'
import { PageHeader } from '@/components/page-header'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { ApiError, del, get, post, put, query, type Paged } from '@/lib/api'
import { formatDateTime } from '@/lib/format'
import { TrackerSummaryChart } from '@/components/tracker-summary'
import { formatSubmitted, reachedMilestone, statusSuggestions, type TrackerEntry, type TrackerKind, type TrackerSummary } from '@/lib/tracker'

const errorMessage = (e: unknown) => (e instanceof ApiError ? e.message : 'Something went wrong. Please try again.')

const kinds: { value: TrackerKind; label: string; noun: string }[] = [
  { value: 'Visa', label: 'Visa applications', noun: 'visa application' },
  { value: 'Admission', label: 'Admission applications', noun: 'admission application' },
]

const pageSize = 25

const visaTone = {
  submitted: 'border-l-4 border-l-[#357a1a] bg-[#eef5e3]',
  pending: 'border-l-4 border-l-[#e07b12] bg-[#fdf1e3]',
}

const statusInputClass = 'h-9 w-full min-w-44 rounded-lg border border-input px-2.5 text-sm outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 disabled:opacity-60'

export function TrackerPage() {
  // The tab, search and page live in the address, so a refresh or a shared link keeps them.
  const [params, setParams] = useSearchParams()
  const kind: TrackerKind = params.get('kind') === 'Admission' ? 'Admission' : 'Visa'
  const search = params.get('search') ?? ''
  const page = Math.max(1, Number(params.get('page')) || 1)
  const [text, setText] = useState(search)
  const go = (next: { kind?: TrackerKind; search?: string; page?: number }) => {
    const k = next.kind ?? kind
    const s = next.search ?? search
    const p = next.page ?? 1
    setParams({ ...(k === 'Admission' ? { kind: k } : {}), ...(s ? { search: s } : {}), ...(p > 1 ? { page: String(p) } : {}) }, { replace: true })
  }

  // Search as people type, after a short pause.
  useEffect(() => {
    const timer = setTimeout(() => {
      if (text.trim() !== search) go({ search: text.trim() })
    }, 300)
    return () => clearTimeout(timer)
  })

  const [editing, setEditing] = useState<TrackerEntry | 'new' | null>(null)
  const [deleting, setDeleting] = useState<TrackerEntry | null>(null)
  const queryClient = useQueryClient()
  const current = kinds.find((k) => k.value === kind)!
  const list = useQuery({
    queryKey: ['tracker', kind, search, page, pageSize],
    queryFn: () => get<Paged<TrackerEntry>>(`/api/tracker${query({ kind, search, page, pageSize })}`),
    placeholderData: keepPreviousData,
  })
  const summary = useQuery({
    queryKey: ['tracker', 'summary', kind],
    queryFn: () => get<TrackerSummary>(`/api/tracker/summary${query({ kind })}`),
    enabled: kind === 'Admission',
  })
  const pages = list.data ? Math.max(1, Math.ceil(list.data.total / pageSize)) : 1

  const changeStatus = useMutation({
    mutationFn: (v: { entry: TrackerEntry; status: string }) =>
      put<TrackerEntry>(`/api/tracker/${v.entry.id}`, { kind: v.entry.kind, fullName: v.entry.fullName, phoneNumber: v.entry.phoneNumber, dateSubmitted: v.entry.dateSubmitted, status: v.status }),
    onSuccess: (saved) => {
      toast.success(`${saved.fullName}: ${saved.status}`)
      void queryClient.invalidateQueries({ queryKey: ['tracker'] })
    },
    onError: (e) => toast.error(errorMessage(e)),
  })

  return (
    <>
      <PageHeader
        title="Tracker"
        description="A quick list of visa and admission applications, kept by hand. Change a status straight from the list as an application moves along."
        actions={
          <Button onClick={() => setEditing('new')}>
            <Plus /> Add {current.noun}
          </Button>
        }
      />
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Tabs
          value={kind}
          onValueChange={(v) => {
            setText('')
            go({ kind: v as TrackerKind, search: '' })
          }}
        >
          <TabsList>
            {kinds.map((k) => (
              <TabsTrigger key={k.value} value={k.value}>
                {k.label}
              </TabsTrigger>
            ))}
          </TabsList>
        </Tabs>
        <label className="relative w-full sm:w-80">
          <span className="sr-only">Search {current.noun}s</span>
          <Search className="absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden />
          <Input value={text} onChange={(e) => setText(e.target.value)} placeholder="Search by name, phone or status" className="h-10 bg-card pl-9" maxLength={100} />
        </label>
      </div>

      {kind === 'Admission' && summary.data && (
        <TrackerSummaryChart summary={summary.data} label={{ title: 'Admissions done against not done', reached: 'Done', notReached: 'Not done' }} />
      )}

      {list.isError ? (
        <FormError message="We couldn’t load the tracker. Please refresh the page." />
      ) : !list.data ? (
        <Skeleton className="h-48" />
      ) : list.data.items.length === 0 ? (
        <Card>
          <CardContent className="py-12 text-center text-sm text-muted-foreground">
            {search ? `No ${current.noun}s match “${search}”.` : `No ${current.noun}s yet. Add one with “Add ${current.noun}”.`}
          </CardContent>
        </Card>
      ) : (
        <Card>
          <CardContent className="overflow-x-auto p-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Full name</TableHead>
                  <TableHead>Phone number</TableHead>
                  <TableHead>Date submitted</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>Last changed</TableHead>
                  <TableHead className="text-right">
                    <span className="sr-only">Actions</span>
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {list.data.items.map((entry) => (
                  <TableRow key={entry.id}>
                    <TableCell className="font-medium text-ink">{entry.fullName}</TableCell>
                    <TableCell className="text-sm">{entry.phoneNumber ?? '—'}</TableCell>
                    <TableCell className="whitespace-nowrap text-sm">{formatSubmitted(entry.dateSubmitted)}</TableCell>
                    <TableCell>
                      <StatusInput key={entry.status} entry={entry} saving={changeStatus.isPending && changeStatus.variables?.entry.id === entry.id} onSave={(status) => changeStatus.mutate({ entry, status })} />
                    </TableCell>
                    <TableCell className="text-sm text-muted-foreground">
                      {entry.updatedAtUtc ? formatDateTime(entry.updatedAtUtc) : '—'}
                      {entry.updatedBy && <span className="block text-xs">{entry.updatedBy}</span>}
                    </TableCell>
                    <TableCell className="text-right">
                      <div className="flex justify-end gap-2">
                        <Button variant="outline" size="sm" onClick={() => setEditing(entry)}>
                          <Pencil /> Edit
                        </Button>
                        <Button variant="outline" size="sm" onClick={() => setDeleting(entry)} aria-label={`Delete ${entry.fullName}`}>
                          <Trash2 />
                        </Button>
                      </div>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}

      {list.data && list.data.total > 0 && (
        <div className="flex flex-wrap items-center justify-between gap-3 text-sm text-muted-foreground">
          <span>
            {list.data.total > pageSize ? `Page ${page} of ${pages} · ` : ''}
            {list.data.total} {list.data.total === 1 ? current.noun : `${current.noun}s`}
          </span>
          {list.data.total > pageSize && (
            <div className="flex gap-2">
              <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => go({ page: page - 1 })}>
                <ChevronLeft /> Previous
              </Button>
              <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => go({ page: page + 1 })}>
                Next <ChevronRight />
              </Button>
            </div>
          )}
        </div>
      )}

      {(['Visa', 'Admission'] as TrackerKind[]).map((k) => (
        <datalist key={k} id={`status-options-${k}`}>
          {statusSuggestions[k].map((o) => (
            <option key={o} value={o} />
          ))}
        </datalist>
      ))}
      {editing && <EntryDialog key={editing === 'new' ? 'new' : editing.id} kind={kind} entry={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {deleting && <DeleteDialog entry={deleting} onClose={() => setDeleting(null)} />}
    </>
  )
}

/** The status is typed freely. It saves when you leave the box or press Enter, and only if it changed. */
function StatusInput({ entry, saving, onSave }: { entry: TrackerEntry; saving: boolean; onSave: (status: string) => void }) {
  const [text, setText] = useState(entry.status)
  const listId = `status-options-${entry.kind}`
  const commit = () => {
    const next = text.trim()
    if (!next) return setText(entry.status)
    if (next !== entry.status) onSave(next)
  }
  // Visas get a colour: green once the status says submitted, orange until then. The text stays dark so it reads either way.
  const tone = entry.kind === 'Visa' ? (reachedMilestone('Visa', entry.status) ? visaTone.submitted : visaTone.pending) : 'bg-card'
  return (
    <input
      aria-label={`Status for ${entry.fullName}`}
      list={listId}
      className={`${statusInputClass} ${tone}`}
      maxLength={100}
      value={text}
      disabled={saving}
      onChange={(e) => setText(e.target.value)}
      onBlur={commit}
      onKeyDown={(e) => e.key === 'Enter' && e.currentTarget.blur()}
    />
  )
}

function EntryDialog({ kind, entry, onClose }: { kind: TrackerKind; entry: TrackerEntry | null; onClose: () => void }) {
  const queryClient = useQueryClient()
  const [fullName, setFullName] = useState(entry?.fullName ?? '')
  const [phoneNumber, setPhoneNumber] = useState(entry?.phoneNumber ?? '')
  const [dateSubmitted, setDateSubmitted] = useState(entry?.dateSubmitted ?? '')
  const [status, setStatus] = useState(entry?.status ?? 'In progress')
  const noun = kinds.find((k) => k.value === kind)!.noun

  const save = useMutation({
    mutationFn: () => {
      const body = { kind, fullName: fullName.trim(), phoneNumber: phoneNumber.trim() || null, dateSubmitted: dateSubmitted || null, status: status.trim() }
      return entry ? put<TrackerEntry>(`/api/tracker/${entry.id}`, body) : post<TrackerEntry>('/api/tracker', body)
    },
    onSuccess: () => {
      toast.success('Saved.')
      void queryClient.invalidateQueries({ queryKey: ['tracker'] })
      onClose()
    },
  })

  const canSave = fullName.trim().length > 0 && status.trim().length > 0

  return (
    <Dialog open onOpenChange={(o) => !o && !save.isPending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{entry ? `Edit ${noun}` : `Add ${noun}`}</DialogTitle>
          <DialogDescription>This list is kept by hand. It is not linked to a candidate’s record.</DialogDescription>
        </DialogHeader>
        <form
          id="tracker-form"
          className="grid gap-4"
          onSubmit={(e) => {
            e.preventDefault()
            if (canSave) save.mutate()
          }}
        >
          <Field label="Full name" required maxLength={200} value={fullName} onChange={(e) => setFullName(e.target.value)} autoFocus placeholder="First name and surname" />
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Phone number" type="tel" maxLength={40} value={phoneNumber} onChange={(e) => setPhoneNumber(e.target.value)} placeholder="+263 77 123 4567" />
            <Field label="Date submitted" type="date" value={dateSubmitted} onChange={(e) => setDateSubmitted(e.target.value)} hint="Leave empty if it has not been submitted yet." />
          </div>
          <Field label="Status" required maxLength={100} list={`status-options-${kind}`} value={status} onChange={(e) => setStatus(e.target.value)} hint="Type anything, or pick a suggestion." />
          <FormError message={save.error ? errorMessage(save.error) : null} />
        </form>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={save.isPending}>
            Cancel
          </Button>
          <Button type="submit" form="tracker-form" disabled={!canSave || save.isPending}>
            {save.isPending ? 'Saving…' : 'Save'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

function DeleteDialog({ entry, onClose }: { entry: TrackerEntry; onClose: () => void }) {
  const queryClient = useQueryClient()
  const remove = useMutation({
    mutationFn: () => del(`/api/tracker/${entry.id}`),
    onSuccess: () => {
      toast.success('Removed from the tracker.')
      void queryClient.invalidateQueries({ queryKey: ['tracker'] })
      onClose()
    },
  })
  return (
    <Dialog open onOpenChange={(o) => !o && !remove.isPending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Remove {entry.fullName}?</DialogTitle>
          <DialogDescription>This takes the line off the tracker for good. It does not affect any candidate record.</DialogDescription>
        </DialogHeader>
        <FormError message={remove.error ? errorMessage(remove.error) : null} />
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={remove.isPending}>
            Keep it
          </Button>
          <Button variant="destructive" onClick={() => remove.mutate()} disabled={remove.isPending}>
            Remove
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
