import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { ArrowLeft, ChevronLeft, ChevronRight, Loader2, Mail, Search, UserPlus } from 'lucide-react'
import { toast } from 'sonner'
import { Field, FormError, PasswordField } from '@/components/form'
import { passwordRule } from '@/lib/form-errors'
import { Checkbox } from '@/components/ui/checkbox'
import { Label } from '@/components/ui/label'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { PageHeader } from '@/components/page-header'
import { ApplicationFormCard } from '@/pages/staff/Applications'
import { TimelineCard } from '@/components/timeline'
import { CandidateAdmissionsCard } from '@/pages/staff/Admissions'
import { TasksCard } from '@/pages/staff/Tasks'
import { CandidateDocumentsCard } from '@/pages/staff/Documents'
import { PaperCopiesCard } from '@/components/paper-copies-card'
import { ApiError, get, post, query, type CandidateProfile, type CandidateSummary, type Paged } from '@/lib/api'
import { formatDate, formatDateTime } from '@/lib/format'

const pageSize = 25

export function CandidateList() {
  const navigate = useNavigate()
  const [params, setParams] = useSearchParams()
  const search = params.get('search') ?? ''
  const page = Math.max(1, Number(params.get('page')) || 1)
  const [text, setText] = useState(search)

  // Search as people type, after a short pause.
  useEffect(() => {
    const timer = setTimeout(() => {
      if (text.trim() !== search) setParams(text.trim() ? { search: text.trim() } : {}, { replace: true })
    }, 300)
    return () => clearTimeout(timer)
  }, [text, search, setParams])

  const list = useQuery({
    queryKey: ['candidates', 'list', search, page, pageSize],
    queryFn: () => get<Paged<CandidateSummary>>(`/api/candidates${query({ search, page, pageSize })}`),
    placeholderData: keepPreviousData,
  })
  const pages = list.data ? Math.max(1, Math.ceil(list.data.total / pageSize)) : 1
  const goTo = (p: number) => setParams({ ...(search ? { search } : {}), page: String(p) })
  const [adding, setAdding] = useState(false)

  return (
    <>
      <PageHeader
        title="Candidates"
        description="Everyone who has registered on the candidate portal, and walk-ins staff have added."
        actions={
          <Button onClick={() => setAdding(true)}>
            <UserPlus /> Add a walk-in student
          </Button>
        }
      />
      {adding && <WalkInDialog onClose={() => setAdding(false)} onCreated={(id) => navigate(`/staff/candidates/${id}`)} />}
      <Card>
        <CardContent className="grid gap-4">
          <label className="relative max-w-md">
            <span className="sr-only">Search candidates</span>
            <Search className="absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden />
            <Input value={text} onChange={(e) => setText(e.target.value)} placeholder="Search by name or email" className="h-10 pl-9" maxLength={100} />
          </label>

          {list.isError ? (
            <FormError message="We couldn’t load candidates. Please refresh the page." />
          ) : !list.data ? (
            <Skeleton className="h-64" />
          ) : list.data.items.length === 0 ? (
            <p className="py-10 text-center text-sm text-muted-foreground">{search ? `No candidates match “${search}”.` : 'No candidates have registered yet.'}</p>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Name</TableHead>
                  <TableHead>Email</TableHead>
                  <TableHead className="hidden md:table-cell">Phone</TableHead>
                  <TableHead className="text-right">Registered</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {list.data.items.map((c) => (
                  <TableRow key={c.id} className="cursor-pointer" onClick={() => navigate(`/staff/candidates/${c.id}`)}>
                    <TableCell className="font-medium text-ink">
                      <Link to={`/staff/candidates/${c.id}`} onClick={(e) => e.stopPropagation()} className="hover:underline">
                        {c.firstName} {c.lastName}
                      </Link>
                    </TableCell>
                    <TableCell>{c.email}</TableCell>
                    <TableCell className="hidden md:table-cell">{c.phone ?? '—'}</TableCell>
                    <TableCell className="text-right text-muted-foreground">{formatDate(c.createdAtUtc)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}

          {list.data && list.data.total > pageSize && (
            <div className="flex items-center justify-between text-sm text-muted-foreground">
              <span>
                Page {page} of {pages} · {list.data.total} candidates
              </span>
              <div className="flex gap-2">
                <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => goTo(page - 1)}>
                  <ChevronLeft /> Previous
                </Button>
                <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => goTo(page + 1)}>
                  Next <ChevronRight />
                </Button>
              </div>
            </div>
          )}
        </CardContent>
      </Card>
    </>
  )
}

export function CandidateDetail() {
  const { id = '' } = useParams()
  // Opening a record is audited on the server, so it isn't refetched on window focus.
  const candidate = useQuery({ queryKey: ['candidates', id], queryFn: () => get<CandidateProfile>(`/api/candidates/${id}`), refetchOnWindowFocus: false, retry: false })

  return (
    <>
      <Button asChild variant="ghost" size="sm" className="mb-4 -ml-2">
        <Link to="/staff/candidates">
          <ArrowLeft /> Candidates
        </Link>
      </Button>
      {candidate.isError ? (
        <FormError message={candidate.error instanceof ApiError && candidate.error.status === 404 ? 'This candidate doesn’t exist.' : 'We couldn’t load this candidate.'} />
      ) : !candidate.data ? (
        <Skeleton className="h-64" />
      ) : (
        <>
          <PageHeader title={`${candidate.data.firstName} ${candidate.data.lastName}`} description={`Registered ${formatDateTime(candidate.data.createdAtUtc)}`} />
          <Card>
            <CardHeader>
              <CardTitle className="text-ink">Contact details</CardTitle>
              <CardDescription>Admissions, documents, visas, tasks and a timeline are further down this record.</CardDescription>
            </CardHeader>
            <CardContent>
              <dl className="grid gap-4 sm:grid-cols-2">
                <Detail label="First name" value={candidate.data.firstName} />
                <Detail label="Last or family name" value={candidate.data.lastName} />
                <Detail label="Email" value={candidate.data.email} />
                <Detail label="Phone" value={candidate.data.phone ?? 'Not given'} />
              </dl>
              <ResendWelcome candidateId={candidate.data.id} />
            </CardContent>
          </Card>
          <div className="mt-6 grid gap-6">
            <CandidateAdmissionsCard candidateId={candidate.data.id} />
            <ApplicationFormCard candidateId={candidate.data.id} />
            <CandidateDocumentsCard candidateId={candidate.data.id} />
            <TasksCard candidateId={candidate.data.id} />
            <PaperCopiesCard candidateId={candidate.data.id} />
            <TimelineCard candidateId={candidate.data.id} />
          </div>
        </>
      )}
    </>
  )
}

function Detail({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-xs font-medium tracking-wide text-muted-foreground uppercase">{label}</dt>
      <dd className="mt-1 text-sm text-ink">{value}</dd>
    </div>
  )
}

/** A student who came in with a paper form and has no account (BR-3.9). They're emailed a link to choose a password. */
function WalkInDialog({ onClose, onCreated }: { onClose: () => void; onCreated: (id: string) => void }) {
  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [email, setEmail] = useState('')
  const [phone, setPhone] = useState('')
  const [password, setPassword] = useState('')
  // Off by default: staff often set up the form and documents first, and send the link once the student is ready (BR-3.9).
  const [invite, setInvite] = useState(false)
  const create = useMutation({
    mutationFn: () =>
      post<CandidateProfile>('/api/candidates', {
        firstName: firstName.trim(),
        lastName: lastName.trim(),
        email: email.trim(),
        phone: phone.trim() || null,
        password: password || null,
        sendInvitation: invite,
      }),
    onSuccess: (c) => {
      toast.success(
        invite
          ? `${c.firstName}’s account is created. They’ve been emailed a link that signs them in.`
          : `${c.firstName}’s account is created. No email was sent${password ? '; they can sign in with the password you set' : ''}. You can email a sign-in link from their record.`,
      )
      onCreated(c.id)
    },
  })
  const fieldErrors = create.error instanceof ApiError ? create.error.fieldErrors : {}
  const fieldError = (name: string) => Object.entries(fieldErrors).find(([k]) => k.toLowerCase() === name.toLowerCase())?.[1]?.[0]

  return (
    <Dialog open onOpenChange={(o) => !o && !create.isPending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Add a walk-in student</DialogTitle>
          <DialogDescription>
            For a student who has no account yet. Next, fill in their application form and upload their documents on their record. They sign in with the password you set here, or with the emailed
            link.
          </DialogDescription>
        </DialogHeader>
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="First name" required value={firstName} onChange={(e) => setFirstName(e.target.value)} error={fieldError('firstName')} />
          <Field label="Last or family name" required value={lastName} onChange={(e) => setLastName(e.target.value)} error={fieldError('lastName')} />
          <Field label="Email" required type="email" className="sm:col-span-2" value={email} onChange={(e) => setEmail(e.target.value)} error={fieldError('email')} />
          <Field
            label="Phone (optional, with country code)"
            type="tel"
            className="sm:col-span-2"
            placeholder="+263 77 123 4567"
            value={phone}
            onChange={(e) => setPhone(e.target.value)}
            error={fieldError('phone')}
          />
          <div className="sm:col-span-2">
            <PasswordField
              label="Password (optional)"
              autoComplete="new-password"
              hint={`${passwordRule} Give it to the student in person, never by email or WhatsApp.`}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              error={fieldError('password')}
            />
          </div>
          <div className="flex items-start gap-3 sm:col-span-2">
            <Checkbox id="walk-in-invite" checked={invite} onCheckedChange={(v) => setInvite(v === true)} className="mt-0.5" />
            <Label htmlFor="walk-in-invite" className="leading-snug font-normal">
              Email them a link that signs them straight in. Leave it unticked to send it later from their record.
            </Label>
          </div>
        </div>
        <FormError message={create.error && Object.keys(fieldErrors).length === 0 ? (create.error instanceof ApiError ? create.error.message : 'Something went wrong. Please try again.') : null} />
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={create.isPending}>
            Cancel
          </Button>
          <Button onClick={() => create.mutate()} disabled={!firstName.trim() || !lastName.trim() || !email.trim() || create.isPending}>
            {create.isPending && <Loader2 className="animate-spin" />} Create account
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** Emails the student a fresh link that signs them straight in (BR-3.9). */
function ResendWelcome({ candidateId }: { candidateId: string }) {
  const resend = useMutation({
    mutationFn: () => post(`/api/candidates/${candidateId}/resend-invitation`),
    onSuccess: () => toast.success('A sign-in link has been emailed to the student.'),
    onError: (e) => toast.error(e instanceof ApiError ? e.message : 'Something went wrong. Please try again.'),
  })
  return (
    <Button variant="ghost" size="sm" className="mt-4 -ml-2" onClick={() => resend.mutate()} disabled={resend.isPending} title="The link signs the student straight in. It works once.">
      <Mail /> Email a sign-in link
    </Button>
  )
}
