import { useState, type ComponentProps } from 'react'
import { Link } from 'react-router-dom'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, ArrowLeft, ArrowRight, CheckCircle2, Download, Loader2, Save } from 'lucide-react'
import { toast } from 'sonner'
import { FormStatusBadge, FormSummary } from '@/components/application-summary'
import { Field, FormError } from '@/components/form'
import { SignaturePad } from '@/components/signature-pad'
import { FormFields } from '@/components/application-form-fields'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { ApiError, download, get, post, put } from '@/lib/api'
import {
  applicantLevelLabel,
  applicantLevelOf,
  applicationKey,
  normaliseServerErrors,
  stepOf,
  toFormState,
  toRequest,
  validateApplication,
  type ApplicationFormData,
  type ApplicationFormResult,
  type FormErrors,
  type FormStep,
} from '@/lib/application'
import { formatDate, formatDateTime } from '@/lib/format'

const steps: { id: FormStep; label: string }[] = [
  { id: 'personal', label: 'Personal' },
  { id: 'program', label: 'Program' },
  { id: 'academic', label: 'Academic' },
  { id: 'sign', label: 'Review & sign' },
]

export default function Application() {
  const form = useQuery({ queryKey: applicationKey, queryFn: () => get<ApplicationFormResult>('/api/application-form') })

  return (
    <div className="grid gap-6">
      <div>
        <h1 className="text-2xl font-bold text-ink">My application form</h1>
        <p className="mt-1 text-muted-foreground">Tell us about you and where you want to study. You can save and come back at any time.</p>
      </div>
      {form.isError ? (
        <FormError message="We couldn’t load your form. Please refresh the page." />
      ) : !form.data ? (
        <Skeleton className="h-96" />
      ) : form.data.isEditable ? (
        // Re-created after a reopen, so the form starts from the saved copy.
        <Wizard key={`${form.data.status}-${form.data.currentVersion}`} form={form.data} />
      ) : (
        <Submitted form={form.data} />
      )}
    </div>
  )
}

// ─────────────────────────── Locked: submitted ───────────────────────────

function Submitted({ form }: { form: ApplicationFormResult }) {
  const [error, setError] = useState<string | null>(null)
  const pdf = async (n: number) => {
    setError(null)
    try {
      await download(`/api/application-form/versions/${n}/pdf`, `Nichotan-application-form-v${n}.pdf`)
    } catch {
      setError('We couldn’t download the PDF. Please try again.')
    }
  }
  const latest = form.versions[form.versions.length - 1]

  return (
    <>
      <Alert>
        <CheckCircle2 />
        <AlertTitle>Your form is submitted{form.submittedAtUtc ? ` on ${formatDate(form.submittedAtUtc)}` : ''}</AlertTitle>
        <AlertDescription>It’s now locked. Your counsellor will review it. If something needs correcting, they’ll reopen it and let you know.</AlertDescription>
      </Alert>
      <FormError message={error} />
      <Card>
        <CardHeader className="flex-row items-start justify-between gap-4">
          <div>
            <CardTitle className="text-lg text-ink">Signed copies</CardTitle>
            <CardDescription>Download a printable PDF of what you signed.</CardDescription>
          </div>
          <FormStatusBadge status={form.status} />
        </CardHeader>
        <CardContent className="grid gap-2">
          {[...form.versions].reverse().map((v) => (
            <div key={v.versionNumber} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border px-3 py-2">
              <div className="text-sm">
                <span className="font-medium text-ink">Version {v.versionNumber}</span>
                <span className="text-muted-foreground">
                  {' '}
                  · signed by {v.signerName} · {formatDateTime(v.submittedAtUtc)}
                  {v === latest ? ' · current' : ''}
                </span>
              </div>
              <Button variant="outline" size="sm" onClick={() => pdf(v.versionNumber)}>
                <Download /> PDF
              </Button>
            </div>
          ))}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle className="text-lg text-ink">What you submitted</CardTitle>
          {form.applicantLevel && <CardDescription>Applicant type: {applicantLevelLabel[form.applicantLevel]}</CardDescription>}
        </CardHeader>
        <CardContent>
          <FormSummary data={form.data} />
        </CardContent>
      </Card>
    </>
  )
}

// ─────────────────────────── Editing ───────────────────────────

function T({
  errors,
  path,
  label,
  value,
  onChange,
  ...rest
}: { errors: FormErrors; path: string; value: string; onChange: (v: string) => void } & Omit<ComponentProps<typeof Field>, 'value' | 'onChange' | 'error'>) {
  return <Field label={label} value={value} onChange={(e) => onChange(e.target.value)} error={errors[path]} {...rest} />
}

function Wizard({ form }: { form: ApplicationFormResult }) {
  const queryClient = useQueryClient()
  const [data, setData] = useState<ApplicationFormData>(() => toFormState(form.data))
  const [step, setStep] = useState<FormStep>('personal')
  const [errors, setErrors] = useState<FormErrors>({})
  const [busy, setBusy] = useState<'save' | 'submit' | null>(null)
  const [formError, setFormError] = useState<string | null>(null)
  const [signerName, setSignerName] = useState('')
  const [accepted, setAccepted] = useState(false)
  const [consented, setConsented] = useState(false)
  const [signature, setSignature] = useState<string | null>(null)
  const [signError, setSignError] = useState<string | undefined>()

  const edit = (change: (draft: ApplicationFormData) => void) =>
    setData((current) => {
      const next = structuredClone(current)
      change(next)
      return next
    })

  const level = applicantLevelOf(data.program.programLevel)
  const problems = validateApplication(data)
  const stepIndex = steps.findIndex((s) => s.id === step)

  /** Saves the draft. Returns false (and says why) if the server refused it. */
  const save = async (): Promise<boolean> => {
    setFormError(null)
    try {
      const saved = await put<ApplicationFormResult>('/api/application-form', toRequest(data))
      queryClient.setQueryData(applicationKey, saved)
      return true
    } catch (error) {
      setFormError(error instanceof ApiError ? error.message : 'We couldn’t reach Nichotan. Check your connection and try again.')
      return false
    }
  }

  const go = async (to: FormStep) => {
    setBusy('save')
    const ok = await save()
    setBusy(null)
    if (ok) {
      setStep(to)
      window.scrollTo({ top: 0, behavior: 'smooth' })
    }
  }

  const saveDraft = async () => {
    setBusy('save')
    const ok = await save()
    setBusy(null)
    if (ok) toast.success('Draft saved.')
  }

  const submit = async () => {
    setSignError(undefined)
    setErrors(problems)
    if (Object.keys(problems).length > 0) return setFormError('Some answers are missing or need fixing. See the list above.')
    if (!signature) return setSignError('Draw your signature in the box.')
    if (!signerName.trim()) return setFormError('Type your full name to sign.')
    if (!accepted) return setFormError('Tick the box to confirm the declaration.')
    if (!consented) return setFormError('Tick the box to consent to us collecting and using your information.')

    setBusy('submit')
    try {
      if (!(await save())) return
      const result = await post<ApplicationFormResult>('/api/application-form/submit', {
        signerName: signerName.trim(),
        signatureImage: signature,
        acceptDeclaration: true,
        acceptDataConsent: true,
        declarationVersion: form.declarationVersion,
      })
      queryClient.setQueryData(applicationKey, result)
      toast.success('Your form is submitted.')
    } catch (error) {
      if (error instanceof ApiError && Object.keys(error.fieldErrors).length > 0) {
        const fromServer = normaliseServerErrors(error.fieldErrors)
        setErrors(fromServer)
        const first = Object.keys(fromServer)[0]
        setStep(stepOf(first))
        setFormError('Please fix the highlighted fields, then sign again.')
      } else {
        setFormError(error instanceof ApiError ? error.message : 'We couldn’t reach Nichotan. Check your connection and try again.')
      }
    } finally {
      setBusy(null)
    }
  }

  /** A step is complete when nothing it asks for is missing. Academic can't be judged until the program level is chosen. */
  const stepComplete = (id: FormStep) => !Object.keys(problems).some((path) => stepOf(path) === id) && (id !== 'academic' || level !== null)
  const numberStyle = (id: FormStep) => (id === 'sign' ? 'bg-muted text-foreground' : stepComplete(id) ? 'bg-primary text-primary-foreground' : 'bg-destructive text-white')

  const groupedProblems = Object.entries(problems).map(([path, message]) => ({ path, message, step: stepOf(path) }))

  return (
    <>
      {form.status === 'Reopened' && (
        <Alert variant="destructive">
          <AlertTriangle />
          <AlertTitle>Your counsellor has asked for changes</AlertTitle>
          <AlertDescription>
            {form.reopenReason}
            <span className="mt-1 block text-muted-foreground">Update your answers, then review and sign again. Your earlier submission is kept on record.</span>
          </AlertDescription>
        </Alert>
      )}

      <nav aria-label="Form steps" className="grid grid-cols-4 gap-2">
        {steps.map((s, i) => (
          <button
            key={s.id}
            type="button"
            onClick={() => go(s.id)}
            disabled={busy !== null}
            aria-current={s.id === step ? 'step' : undefined}
            className={`flex flex-col items-center gap-1 rounded-lg border px-2 py-2.5 text-xs font-medium sm:flex-row sm:justify-center sm:gap-2 sm:text-sm ${s.id === step ? 'border-primary bg-accent text-accent-foreground' : 'bg-card text-muted-foreground hover:text-foreground'}`}
          >
            <span className={`flex size-6 items-center justify-center rounded-full text-xs font-semibold ${numberStyle(s.id)}`}>
              {i + 1}
              {s.id !== 'sign' && <span className="sr-only">{stepComplete(s.id) ? ' (complete)' : ' (information missing)'}</span>}
            </span>
            {s.label}
          </button>
        ))}
      </nav>

      <Card>
        <CardContent className="grid gap-6">
          <FormError message={formError} />

          {step !== 'sign' && <FormFields step={step} data={data} errors={errors} edit={edit} />}

          {step === 'sign' && (
            <>
              {groupedProblems.length > 0 && (
                <Alert variant="destructive">
                  <AlertTriangle />
                  <AlertTitle>A few things need your attention before you can sign</AlertTitle>
                  <AlertDescription>
                    <ul className="mt-1 grid gap-1">
                      {groupedProblems.slice(0, 8).map((p) => (
                        <li key={p.path}>
                          <button type="button" className="text-left underline underline-offset-2" onClick={() => go(p.step)}>
                            {steps.find((s) => s.id === p.step)?.label}: {fieldName(p.path)}
                          </button>
                        </li>
                      ))}
                      {groupedProblems.length > 8 && <li>…and {groupedProblems.length - 8} more.</li>}
                    </ul>
                  </AlertDescription>
                </Alert>
              )}
              <div>
                <h2 className="text-lg font-semibold text-ink">Review your answers</h2>
                {level && <p className="text-sm text-muted-foreground">Applicant type: {applicantLevelLabel[level]}</p>}
              </div>
              <FormSummary data={data} />
              <section className="grid gap-4 rounded-xl bg-accent/50 p-4 sm:p-5">
                <h2 className="text-lg font-semibold text-ink">Consent for disclosure and declaration of applicant</h2>
                <p className="text-sm text-ink">{form.declarationText}</p>
                <div className="flex items-start gap-3">
                  <Checkbox id="accept" checked={accepted} onCheckedChange={(v) => setAccepted(v === true)} className="mt-0.5" />
                  <Label htmlFor="accept" className="leading-snug font-normal">
                    I have read the declaration and agree to it. I understand that signing locks this form.
                  </Label>
                </div>
                <div className="grid gap-3 border-t pt-4">
                  <h3 className="font-semibold text-ink">Consent to collect and use your information</h3>
                  <p className="text-sm text-ink">{form.consentText}</p>
                  <a href="/privacy" target="_blank" rel="noopener" className="w-fit text-sm font-medium text-primary hover:underline">
                    Read the Privacy Policy
                  </a>
                  <div className="flex items-start gap-3">
                    <Checkbox id="consent" checked={consented} onCheckedChange={(v) => setConsented(v === true)} className="mt-0.5" />
                    <Label htmlFor="consent" className="leading-snug font-normal">
                      I consent to Nicho Tan collecting and using my information as described above.
                    </Label>
                  </div>
                </div>
                <T
                  errors={{}}
                  path="signer"
                  label="Type your full name"
                  required
                  autoComplete="name"
                  value={signerName}
                  onChange={setSignerName}
                  placeholder={`${data.personal.firstName} ${data.personal.lastName}`.trim()}
                />
                <div className="grid gap-1.5">
                  <Label>Draw your signature</Label>
                  <SignaturePad
                    onChange={(v) => {
                      setSignature(v)
                      setSignError(undefined)
                    }}
                    error={signError}
                  />
                </div>
              </section>
            </>
          )}

          <div className="flex flex-wrap items-center justify-between gap-3 border-t pt-4">
            <Button type="button" variant="outline" disabled={stepIndex === 0 || busy !== null} onClick={() => go(steps[stepIndex - 1].id)}>
              <ArrowLeft /> Back
            </Button>
            <div className="flex flex-wrap gap-2">
              <Button type="button" variant="ghost" disabled={busy !== null} onClick={saveDraft}>
                {busy === 'save' ? <Loader2 className="animate-spin" /> : <Save />} Save draft
              </Button>
              {step === 'sign' ? (
                <Button type="button" className="px-5" disabled={busy !== null} onClick={submit}>
                  {busy === 'submit' && <Loader2 className="animate-spin" />} Sign and submit
                </Button>
              ) : (
                <Button type="button" className="px-5" disabled={busy !== null} onClick={() => go(steps[stepIndex + 1].id)}>
                  Next <ArrowRight />
                </Button>
              )}
            </div>
          </div>
        </CardContent>
      </Card>
      <p className="text-center text-xs text-muted-foreground">
        Questions?{' '}
        <Link to="/portal" className="underline">
          Back to your home page
        </Link>
      </p>
    </>
  )
}

const fieldNames: Record<string, string> = {
  firstname: 'first name',
  lastname: 'last name',
  gender: 'gender',
  birthdate: 'date of birth',
  citizenshipcountry: 'country of citizenship',
  homeaddress: 'home address',
  city: 'city',
  country: 'country',
  email: 'email',
  phone: 'phone number',
  nextofkinname: 'next of kin name',
  nextofkinemail: 'next of kin email',
  destinationcountry: 'destination country',
  programlevel: 'program level',
  startyear: 'start year',
  startterm: 'start term',
  institutions: 'institutions',
  programchoices: 'program choices',
  highschools: 'high school',
  postsecondary: 'post-secondary institution',
  name: 'name',
  institution: 'institution',
  provincecountry: 'province, country',
  started: 'start date',
  completed: 'completion date',
  grade: 'grade',
}

/** "academic.highschools.0.name" → "High school 1, name". */
function fieldName(path: string): string {
  const parts = path.split('.')
  const last = parts[parts.length - 1]
  const readable = fieldNames[last] ?? last
  const index = parts.findIndex((p) => /^\d+$/.test(p))
  const text = index > 0 ? `${fieldNames[parts[index - 1]] ?? parts[index - 1]} ${Number(parts[index]) + 1}, ${readable}` : readable
  return text.charAt(0).toUpperCase() + text.slice(1)
}
