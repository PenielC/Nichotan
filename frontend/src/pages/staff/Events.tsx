import { useEffect, useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { CalendarDays, ImagePlus, MapPin, Pencil, Plus, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import { Field, FormError } from '@/components/form'
import { PageHeader } from '@/components/page-header'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { ApiError, blobUrl, del, get, postForm, post, put } from '@/lib/api'
import { admissionsRoles, hasAnyRole, useAuth } from '@/lib/auth'
import { emptyEventForm, formatEventDate, formatEventTimes, isPastEvent, toEventForm, toEventRequest, type EventForm, type EventItem } from '@/lib/events'

const textareaClass = 'w-full rounded-lg border border-input bg-card px-2.5 py-2 text-sm outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50'
const posterTypes = 'image/jpeg,image/png,image/webp'
const maxPosterBytes = 4 * 1024 * 1024

const errorMessage = (e: unknown) => (e instanceof ApiError ? e.message : 'Something went wrong. Please try again.')

export function EventsPage() {
  const { state } = useAuth()
  const canManage = state.status === 'signedIn' && hasAnyRole(state.session, admissionsRoles)
  const [editing, setEditing] = useState<EventItem | 'new' | null>(null)
  const [deleting, setDeleting] = useState<EventItem | null>(null)
  const list = useQuery({ queryKey: ['events', 'all'], queryFn: () => get<EventItem[]>('/api/events/all') })

  return (
    <>
      <PageHeader
        title="Events"
        description="Events shown on the website, such as expos. Published events appear there until their day is over; drafts are only visible here."
        actions={
          canManage && (
            <Button onClick={() => setEditing('new')}>
              <Plus /> New event
            </Button>
          )
        }
      />
      {list.isError ? (
        <FormError message="We couldn’t load events. Please refresh the page." />
      ) : !list.data ? (
        <Skeleton className="h-48" />
      ) : list.data.length === 0 ? (
        <Card>
          <CardContent className="py-12 text-center text-sm text-muted-foreground">No events yet. {canManage ? 'Add one with “New event”.' : ''}</CardContent>
        </Card>
      ) : (
        <ul className="grid gap-3">
          {list.data.map((e) => (
            <li key={e.id}>
              <Card>
                <CardContent className="flex flex-wrap items-center gap-4">
                  <PosterThumb event={e} />
                  <div className="min-w-56 flex-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <h2 className="font-semibold text-ink">{e.title}</h2>
                      {isPastEvent(e.date) ? <Badge variant="outline">Finished</Badge> : e.isPublished ? <Badge>On the website</Badge> : <Badge variant="secondary">Draft</Badge>}
                    </div>
                    <p className="mt-1 flex items-center gap-1.5 text-sm text-muted-foreground">
                      <CalendarDays className="size-4" aria-hidden /> {formatEventDate(e.date)} · {formatEventTimes(e.startTime, e.endTime)}
                    </p>
                    <p className="mt-0.5 flex items-center gap-1.5 text-sm text-muted-foreground">
                      <MapPin className="size-4" aria-hidden /> {e.venue}
                      {e.location ? `, ${e.location}` : ''}
                    </p>
                    {e.updatedBy && <p className="mt-1 text-xs text-muted-foreground">Last changed by {e.updatedBy}</p>}
                  </div>
                  {canManage && (
                    <div className="flex gap-2">
                      <Button variant="outline" size="sm" onClick={() => setEditing(e)}>
                        <Pencil /> Edit
                      </Button>
                      <Button variant="outline" size="sm" onClick={() => setDeleting(e)} aria-label={`Delete ${e.title}`}>
                        <Trash2 />
                      </Button>
                    </div>
                  )}
                </CardContent>
              </Card>
            </li>
          ))}
        </ul>
      )}
      {editing && <EventDialog key={editing === 'new' ? 'new' : editing.id} event={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {deleting && <DeleteDialog event={deleting} onClose={() => setDeleting(null)} />}
    </>
  )
}

/** The poster needs the sign-in token (a draft's poster is staff-only), so it is fetched rather than linked. */
function usePosterPreview(event: EventItem | null) {
  const posterUrl = event?.posterUrl ?? null
  const poster = useQuery({ queryKey: ['events', 'poster', posterUrl], queryFn: () => blobUrl(posterUrl!), enabled: !!posterUrl, staleTime: Infinity, gcTime: 60_000 })
  return poster.data ?? null
}

function PosterThumb({ event }: { event: EventItem }) {
  const src = usePosterPreview(event)
  return (
    <div className="grid h-20 w-16 shrink-0 place-items-center overflow-hidden rounded-md border bg-muted text-muted-foreground">
      {src ? <img src={src} alt={`Poster for ${event.title}`} className="h-full w-full object-cover" /> : <ImagePlus className="size-5" aria-hidden />}
    </div>
  )
}

function EventDialog({ event, onClose }: { event: EventItem | null; onClose: () => void }) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState<EventForm>(event ? toEventForm(event) : emptyEventForm)
  const [file, setFile] = useState<File | null>(null)
  const [removePoster, setRemovePoster] = useState(false)
  const [fileError, setFileError] = useState<string | null>(null)
  const set = <K extends keyof EventForm>(key: K, value: EventForm[K]) => setForm((f) => ({ ...f, [key]: value }))

  const existing = usePosterPreview(event)
  const picked = useMemo(() => (file ? URL.createObjectURL(file) : null), [file])
  useEffect(() => () => { if (picked) URL.revokeObjectURL(picked) }, [picked])
  const preview = picked ?? (removePoster ? null : existing)

  const save = useMutation({
    mutationFn: async () => {
      const body = toEventRequest(form)
      let saved = event ? await put<EventItem>(`/api/events/${event.id}`, body) : await post<EventItem>('/api/events', body)
      if (file) {
        const data = new FormData()
        data.append('File', file)
        saved = await postForm<EventItem>(`/api/events/${saved.id}/poster`, data)
      } else if (removePoster && event?.posterUrl) {
        saved = await del<EventItem>(`/api/events/${saved.id}/poster`)
      }
      return saved
    },
    onSuccess: (saved) => {
      toast.success(saved.isPublished ? 'Saved. It is on the website.' : 'Saved as a draft.')
      void queryClient.invalidateQueries({ queryKey: ['events'] })
      onClose()
    },
  })

  const fieldError = (name: string) => (save.error instanceof ApiError ? save.error.fieldMessage(name) : undefined)
  const canSave = form.title.trim() && form.date && form.venue.trim()

  const choose = (picked: File | null) => {
    setFileError(null)
    if (!picked) return setFile(null)
    if (!posterTypes.split(',').includes(picked.type)) return setFileError('Choose a JPG, PNG or WebP image.')
    if (picked.size > maxPosterBytes) return setFileError('That image is over 4 MB. Choose a smaller one.')
    setFile(picked)
    setRemovePoster(false)
  }

  return (
    <Dialog open onOpenChange={(o) => !o && !save.isPending && onClose()}>
      <DialogContent className="max-h-[90svh] overflow-y-auto sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>{event ? 'Edit event' : 'New event'}</DialogTitle>
          <DialogDescription>Times are the venue’s local time, shown on the website exactly as you enter them.</DialogDescription>
        </DialogHeader>
        <form
          id="event-form"
          className="grid gap-4"
          onSubmit={(e) => {
            e.preventDefault()
            if (canSave) save.mutate()
          }}
        >
          <Field label="Title" required maxLength={150} value={form.title} onChange={(e) => set('title', e.target.value)} error={fieldError('title')} placeholder="International Education Expo" />
          <div className="grid gap-1.5">
            <Label htmlFor="ev-summary">Short description</Label>
            <textarea id="ev-summary" rows={2} maxLength={300} className={textareaClass} value={form.summary} onChange={(e) => set('summary', e.target.value)} />
            <p className="text-xs text-muted-foreground">One or two sentences for the event card. {form.summary.length}/300</p>
          </div>
          <div className="grid gap-1.5">
            <Label htmlFor="ev-description">Full details</Label>
            <textarea id="ev-description" rows={5} maxLength={4000} className={textareaClass} value={form.description} onChange={(e) => set('description', e.target.value)} />
            <p className="text-xs text-muted-foreground">Shown on the event’s page. Line breaks are kept.</p>
          </div>
          <div className="grid gap-4 sm:grid-cols-3">
            <Field label="Date" type="date" required value={form.date} onChange={(e) => set('date', e.target.value)} error={fieldError('date')} />
            <Field label="Starts" type="time" value={form.startTime} onChange={(e) => set('startTime', e.target.value)} error={fieldError('startTime')} />
            <Field label="Ends" type="time" value={form.endTime} onChange={(e) => set('endTime', e.target.value)} error={fieldError('endTime')} />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Venue" required maxLength={200} value={form.venue} onChange={(e) => set('venue', e.target.value)} error={fieldError('venue')} placeholder="St John’s College" />
            <Field label="Town and country" maxLength={150} value={form.location} onChange={(e) => set('location', e.target.value)} placeholder="Harare, Zimbabwe" />
          </div>
          <Field
            label="Registration link"
            type="url"
            maxLength={500}
            value={form.registrationUrl}
            onChange={(e) => set('registrationUrl', e.target.value)}
            error={fieldError('registrationUrl')}
            hint="Optional. Adds a “Register” button that opens this address."
            placeholder="https://"
          />

          <div className="grid gap-2">
            <Label htmlFor="ev-poster">Poster</Label>
            <div className="flex flex-wrap items-center gap-4">
              <div className="grid h-32 w-24 shrink-0 place-items-center overflow-hidden rounded-md border bg-muted text-muted-foreground">
                {preview ? <img src={preview} alt="Poster preview" className="h-full w-full object-cover" /> : <ImagePlus className="size-6" aria-hidden />}
              </div>
              <div className="grid gap-2 text-sm">
                <input id="ev-poster" type="file" accept={posterTypes} onChange={(e) => choose(e.target.files?.[0] ?? null)} className="text-sm file:mr-3 file:rounded-md file:border file:bg-card file:px-3 file:py-1.5 file:text-sm" />
                <p className="text-xs text-muted-foreground">JPG, PNG or WebP, up to 4 MB. A portrait or square image works best.</p>
                {(preview && !file) && (
                  <Button type="button" variant="outline" size="sm" className="w-fit" onClick={() => setRemovePoster(true)}>
                    Remove poster
                  </Button>
                )}
                {fileError && <p className="text-xs text-destructive">{fileError}</p>}
              </div>
            </div>
          </div>

          <div className="flex items-start gap-3 rounded-lg border bg-accent/40 p-3">
            <Checkbox id="ev-published" checked={form.isPublished} onCheckedChange={(v) => set('isPublished', v === true)} className="mt-0.5" />
            <div>
              <Label htmlFor="ev-published">Show on the website</Label>
              <p className="text-xs text-muted-foreground">Leave this off to keep it as a draft. It disappears from the website by itself once the day is over.</p>
            </div>
          </div>
          <FormError message={save.error ? errorMessage(save.error) : null} />
        </form>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={save.isPending}>
            Cancel
          </Button>
          <Button type="submit" form="event-form" disabled={!canSave || save.isPending}>
            {save.isPending ? 'Saving…' : form.isPublished ? 'Save and publish' : 'Save draft'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

function DeleteDialog({ event, onClose }: { event: EventItem; onClose: () => void }) {
  const queryClient = useQueryClient()
  const remove = useMutation({
    mutationFn: () => del(`/api/events/${event.id}`),
    onSuccess: () => {
      toast.success('Event deleted.')
      void queryClient.invalidateQueries({ queryKey: ['events'] })
      onClose()
    },
  })
  return (
    <Dialog open onOpenChange={(o) => !o && !remove.isPending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Delete “{event.title}”?</DialogTitle>
          <DialogDescription>This removes the event and its poster for good. To take it off the website but keep it, edit it and turn off “Show on the website” instead.</DialogDescription>
        </DialogHeader>
        <FormError message={remove.error ? errorMessage(remove.error) : null} />
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={remove.isPending}>
            Keep it
          </Button>
          <Button variant="destructive" onClick={() => remove.mutate()} disabled={remove.isPending}>
            Delete event
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
