import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Flame } from 'lucide-react'
import { toast } from 'sonner'
import { Field, FormError, SelectField } from '@/components/form'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { ApiError, get, post } from '@/lib/api'
import { todayIso } from '@/lib/admissions'
import { formatDate } from '@/lib/format'
import { destructionMethodLabel, destructionReasonLabel, destructionReasons, type PaperCopyDestruction, type PaperDestructionReason } from '@/lib/paper-copies'

/** A student's log of paper copies destroyed, on their record (BR-12.7). Entries can't be changed or removed once recorded. */
export function PaperCopiesCard({ candidateId }: { candidateId: string }) {
  const [recording, setRecording] = useState(false)
  const list = useQuery({ queryKey: ['paper-copies', candidateId], queryFn: () => get<PaperCopyDestruction[]>(`/api/candidates/${candidateId}/paper-copies`) })

  return (
    <Card>
      <CardHeader className="flex-row flex-wrap items-start justify-between gap-2">
        <div>
          <CardTitle className="text-lg text-ink">Paper copies destroyed</CardTitle>
          <CardDescription>Paper copies are burned once the application process is complete. Only the paper is destroyed; this record stays.</CardDescription>
        </div>
        <Button variant="outline" size="sm" onClick={() => setRecording(true)}>
          <Flame /> Record destruction
        </Button>
      </CardHeader>
      <CardContent>
        {list.isError ? (
          <FormError message="We couldn’t load the paper copies log." />
        ) : !list.data ? (
          <Skeleton className="h-16" />
        ) : list.data.length === 0 ? (
          <p className="py-3 text-sm text-muted-foreground">No paper copies have been recorded as destroyed.</p>
        ) : (
          <ul className="grid gap-2">
            {list.data.map((d) => (
              <li key={d.id} className="rounded-lg border px-3 py-2 text-sm">
                <p className="font-medium text-ink">
                  {destructionMethodLabel[d.method]} on {formatDate(d.destroyedOn)}: {d.description}
                </p>
                <p className="mt-0.5 text-xs text-muted-foreground">
                  {destructionReasonLabel[d.reason]} · by {d.destroyedBy ?? 'unknown'}
                </p>
              </li>
            ))}
          </ul>
        )}
      </CardContent>
      {recording && <RecordDestructionDialog candidateId={candidateId} onClose={() => setRecording(false)} />}
    </Card>
  )
}

function RecordDestructionDialog({ candidateId, onClose }: { candidateId: string; onClose: () => void }) {
  const queryClient = useQueryClient()
  const [destroyedOn, setDestroyedOn] = useState(todayIso())
  const [reason, setReason] = useState<PaperDestructionReason | ''>('')
  const [description, setDescription] = useState('')
  const record = useMutation({
    mutationFn: () => post<PaperCopyDestruction>(`/api/candidates/${candidateId}/paper-copies`, { destroyedOn, reason, method: 'Burned', description: description.trim() }),
    onSuccess: () => {
      toast.success('Destruction recorded.')
      void queryClient.invalidateQueries({ queryKey: ['paper-copies'] })
      void queryClient.invalidateQueries({ queryKey: ['timeline', candidateId] })
      onClose()
    },
  })

  return (
    <Dialog open onOpenChange={(o) => !o && !record.isPending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Record paper copies destroyed</DialogTitle>
          <DialogDescription>
            Record this after you have burned the student’s paper copies. You are recorded as the person who destroyed them. The entry can’t be changed or removed afterwards.
          </DialogDescription>
        </DialogHeader>
        <div className="grid gap-4">
          <Field label="Day destroyed" type="date" required max={todayIso()} value={destroyedOn} onChange={(e) => setDestroyedOn(e.target.value)} />
          <SelectField label="Why" required options={destructionReasons.map((r) => ({ value: r, label: destructionReasonLabel[r] }))} value={reason} onChange={(e) => setReason(e.target.value as PaperDestructionReason)} />
          <div className="grid gap-1.5">
            <Label htmlFor="destruction-description">What was destroyed</Label>
            <textarea
              id="destruction-description"
              required
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              rows={3}
              maxLength={500}
              placeholder="e.g. signed paper form, passport photocopy, certified transcripts"
              className="w-full rounded-lg border border-input bg-card px-2.5 py-2 text-sm outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
            />
            <p className="text-xs text-muted-foreground">Name the documents only. Don’t copy passport numbers or other details from them.</p>
          </div>
          <p className="text-sm text-muted-foreground">Method: burned.</p>
          <FormError message={record.error ? (record.error instanceof ApiError ? record.error.message : 'Something went wrong. Please try again.') : null} />
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={record.isPending}>
            Cancel
          </Button>
          <Button onClick={() => record.mutate()} disabled={!destroyedOn || !reason || !description.trim() || record.isPending}>
            Record destruction
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
