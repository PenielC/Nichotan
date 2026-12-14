import { useState } from 'react'
import { Link } from 'react-router-dom'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { ChevronLeft, ChevronRight } from 'lucide-react'
import { Field, FormError } from '@/components/form'
import { PageHeader } from '@/components/page-header'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { ApiError, get, query, type Paged } from '@/lib/api'
import { formatDate, formatDateTime } from '@/lib/format'
import { destructionMethodLabel, destructionReasonLabel, type PaperCopyDestruction } from '@/lib/paper-copies'

const pageSize = 50

/** Every paper-copy destruction recorded, newest first: evidence for the data protection compliance pack (BR-12.7). Administrators only. */
export default function PaperCopies() {
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [page, setPage] = useState(1)
  const register = useQuery({
    queryKey: ['paper-copies', 'register', from, to, page],
    queryFn: () => get<Paged<PaperCopyDestruction>>(`/api/paper-copies${query({ from: from || undefined, to: to || undefined, page, pageSize })}`),
    placeholderData: keepPreviousData,
  })
  const pages = register.data ? Math.max(1, Math.ceil(register.data.total / pageSize)) : 1

  return (
    <>
      <PageHeader
        title="Paper copies destroyed"
        description="Every time staff burned a student’s paper copies, newest first. Only the paper is destroyed; students’ online records are kept. Entries are recorded on each student’s record and can’t be changed."
      />
      <Card>
        <CardContent className="grid gap-4">
          <div className="flex flex-wrap items-end gap-3">
            <Field label="Destroyed from" type="date" className="w-44" value={from} onChange={(e) => { setFrom(e.target.value); setPage(1) }} />
            <Field label="to" type="date" className="w-44" value={to} onChange={(e) => { setTo(e.target.value); setPage(1) }} />
          </div>

          {register.isError ? (
            <FormError message={register.error instanceof ApiError ? register.error.message : 'We couldn’t load the register. Please refresh the page.'} />
          ) : !register.data ? (
            <Skeleton className="h-64" />
          ) : register.data.items.length === 0 ? (
            <p className="py-10 text-center text-sm text-muted-foreground">{from || to ? 'Nothing was destroyed in those dates.' : 'No destructions have been recorded yet.'}</p>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Destroyed</TableHead>
                  <TableHead>Student</TableHead>
                  <TableHead>What</TableHead>
                  <TableHead>Why</TableHead>
                  <TableHead>By</TableHead>
                  <TableHead>Recorded</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {register.data.items.map((d) => (
                  <TableRow key={d.id}>
                    <TableCell className="whitespace-nowrap">
                      {formatDate(d.destroyedOn)}
                      <span className="block text-xs text-muted-foreground">{destructionMethodLabel[d.method]}</span>
                    </TableCell>
                    <TableCell>
                      <Link to={`/staff/candidates/${d.candidateId}`} className="font-medium text-ink underline-offset-4 hover:underline">
                        {d.candidateName}
                      </Link>
                    </TableCell>
                    <TableCell className="max-w-72 whitespace-normal">{d.description}</TableCell>
                    <TableCell className="whitespace-normal">{destructionReasonLabel[d.reason]}</TableCell>
                    <TableCell>{d.destroyedBy ?? '—'}</TableCell>
                    <TableCell className="whitespace-nowrap text-xs text-muted-foreground">{formatDateTime(d.recordedAtUtc)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}

          {register.data && register.data.total > pageSize && (
            <div className="flex items-center justify-between text-sm text-muted-foreground">
              <span>
                Page {page} of {pages} · {register.data.total} entries
              </span>
              <div className="flex gap-2">
                <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
                  <ChevronLeft /> Newer
                </Button>
                <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => setPage(page + 1)}>
                  Older <ChevronRight />
                </Button>
              </div>
            </div>
          )}
        </CardContent>
      </Card>
    </>
  )
}
