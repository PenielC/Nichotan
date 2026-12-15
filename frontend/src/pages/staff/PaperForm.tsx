import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, ArrowLeft, FileScan, Loader2, Save, ScanText } from 'lucide-react'
import { toast } from 'sonner'
import { FormFields } from '@/components/application-form-fields'
import { CandidateDocumentsCard } from '@/pages/staff/Documents'
import { Field, FormError } from '@/components/form'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { ApiError, get, post, postForm, put, type CandidateProfile } from '@/lib/api'
import {
  mergeScan,
  normaliseServerErrors,
  stepOf,
  toFormState,
  toRequest,
  validateApplication,
  type ApplicationFormData,
  type ApplicationFormResult,
  type FormErrors,
  type FormScanResult,
  type FormStep,
  type ServerFormData,
} from '@/lib/application'
import { acceptedTypes, maxUploadBytes, type DocumentDetail, type DocumentTypeDto } from '@/lib/documents'

const steps: { id: FormStep; label: string }[] = [
  { id: 'personal', label: 'Personal' },
  { id: 'program', label: 'Program' },
  { id: 'academic', label: 'Academic' },
  { id: 'sign', label: 'Signature' },
]

const blank: ServerFormData = { personal: {}, contact: {}, program: { institutions: [], programChoices: [] }, academic: { highSchools: [], postSecondary: [] } } as unknown as ServerFormData
const today = new Date().toISOString().slice(0, 10)

/**
 * Staff fill in a student's Nichotan form: save it as a draft for the student to check and sign online (BR-4.23), or type in a
 * copy the student signed on paper, with the scan beside them, and record it as signed (BR-4.21).
 */
export default function PaperForm() {
  const { id = '' } = useParams()
  const candidate = useQuery({ queryKey: ['candidate', id], queryFn: () => get<CandidateProfile>(`/api/candidates/${id}`) })
  // Opening a form is audited on the server, so it isn't refetched on window focus.
  const form = useQuery({ queryKey: ['application-forms', id, 'for-entry'], queryFn: () => get<ApplicationFormResult>(`/api/application-forms/${id}/for-entry`), refetchOnWindowFocus: false })

  return (
    <div className="grid gap-4">
      <div>
        <Button asChild variant="ghost" size="sm" className="-ml-2">
          <Link to={`/staff/candidates/${id}`}>
            <ArrowLeft /> Back to the student
          </Link>
        </Button>
        <h1 className="text-2xl font-bold text-ink">Fill in the application form</h1>
        <p className="mt-1 text-muted-foreground">
          {candidate.data ? `${candidate.data.firstName} ${candidate.data.lastName}. ` : ''}Type in the answers and save them as a draft for the student to check and sign online. If they signed a
          paper copy, upload the scan and record it as signed.
        </p>
      </div>
      {form.isError || candidate.isError ? (
        <FormError message="We couldn’t load this student’s form. Please refresh the page." />
      ) : !form.data ? (
        <Skeleton className="h-96" />
      ) : !form.data.isEditable ? (
        <Alert>
          <AlertTriangle />
          <AlertTitle>This form is already signed</AlertTitle>
          <AlertDescription>Reopen it on the student’s record first if the paper copy should replace it. The signed version stays on record either way.</AlertDescription>
        </Alert>
      ) : (
        <Entry candidateId={id} form={form.data} />
      )}
    </div>
  )
}

function Entry({ candidateId, form }: { candidateId: string; form: ApplicationFormResult }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const types = useQuery({ queryKey: ['document-types'], queryFn: () => get<DocumentTypeDto[]>('/api/document-types') })
  const paperType = types.data?.find((t) => t.purpose === 'PaperApplicationForm')

  // A student who started online: staff type the paper answers in fresh and pick the online one wherever it's better.
  // A draft staff saved earlier is carried on. Nothing saved yet: start from what the account knows (name, email, phone).
  const startedOnline = form.id !== null && !form.draftSavedByStaff
  const [data, setData] = useState<ApplicationFormData>(() => toFormState(startedOnline ? blank : form.data))
  const compare = useMemo(() => (startedOnline ? { data: toFormState(form.data), label: 'Student’s online answer' } : null), [startedOnline, form.data])

  const [file, setFile] = useState<File | null>(null)
  const [scanId, setScanId] = useState<string | null>(null)
  const preview = useMemo(() => (file ? URL.createObjectURL(file) : null), [file])
  useEffect(() => () => void (preview && URL.revokeObjectURL(preview)), [preview])

  const [step, setStep] = useState<FormStep>('personal')
  const [errors, setErrors] = useState<FormErrors>({})
  const [signerName, setSignerName] = useState('')
  const [signedOn, setSignedOn] = useState('')
  const [confirmed, setConfirmed] = useState(false)
  const [consented, setConsented] = useState(false)
  const [busy, setBusy] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)

  const edit = (change: (draft: ApplicationFormData) => void) =>
    setData((current) => {
      const next = structuredClone(current)
      change(next)
      return next
    })

  const tooBig = file !== null && file.size > maxUploadBytes

  // Reading the scan (BR-4.22) is offered only where a reading service is set up.
  const reading = useQuery({ queryKey: ['application-forms', 'scan-reading'], queryFn: () => get<{ available: boolean }>('/api/application-forms/scan-reading'), staleTime: Infinity })
  const [notes, setNotes] = useState<Record<string, string>>({})
  const [scanning, setScanning] = useState(false)

  /** Uploads the scan once; later steps reuse it. */
  const uploadScan = async () => {
    if (scanId) return scanId
    const upload = new FormData()
    upload.set('DocumentTypeId', paperType!.id)
    upload.set('CandidateId', candidateId)
    upload.set('File', file!)
    const id = (await postForm<DocumentDetail>('/api/documents', upload)).id
    setScanId(id)
    return id
  }

  const saveDraft = async () => {
    setFormError(null)
    setErrors({})
    setBusy(true)
    try {
      await put<ApplicationFormResult>(`/api/application-forms/${candidateId}/draft`, toRequest(data))
      void queryClient.invalidateQueries({ queryKey: ['application-forms', candidateId] })
      toast.success('The form is saved as a draft. The student can check and sign it once they sign in.')
      navigate(`/staff/candidates/${candidateId}`)
    } catch (error) {
      if (error instanceof ApiError && Object.keys(error.fieldErrors).length > 0) {
        const fromServer = normaliseServerErrors(error.fieldErrors)
        setErrors(fromServer)
        setStep(stepOf(Object.keys(fromServer)[0]))
        setFormError(error.message || 'Please fix the highlighted fields.')
      } else {
        setFormError(error instanceof ApiError ? error.message : 'We couldn’t reach Nichotan. Check your connection and try again.')
      }
    } finally {
      setBusy(false)
    }
  }

  const readScan = async () => {
    setFormError(null)
    if (!file && !scanId) return setFormError('Choose the scan first.')
    if (tooBig) return setFormError('The scan is over 10 MB.')
    if (!paperType) return setFormError('The paper form document type is missing. Ask an administrator.')
    setScanning(true)
    try {
      const scan = await post<FormScanResult>(`/api/application-forms/scans/${await uploadScan()}/read`)
      const merged = mergeScan(data, scan)
      const filled = Object.keys(merged.notes).length
      setData(merged.data)
      setNotes((current) => ({ ...current, ...merged.notes }))
      if (filled === 0) toast.info('Nothing new could be read from the scan. Type the answers in.')
      else toast.success(`${filled} ${filled === 1 ? 'answer' : 'answers'} filled in from the scan. Check each one against the paper.`)
    } catch (error) {
      setFormError(error instanceof ApiError ? error.message : 'We couldn’t reach Nichotan. Check your connection and try again.')
    } finally {
      setScanning(false)
    }
  }

  const submit = async () => {
    setFormError(null)
    const problems = validateApplication(data)
    setErrors(problems)
    const first = Object.keys(problems)[0]
    if (first) {
      setStep(stepOf(first))
      return setFormError('Some answers are missing or need fixing. They’re highlighted.')
    }
    if (!file && !scanId) return setFormError('Upload the scan of the signed form.')
    if (tooBig) return setFormError('The scan is over 10 MB.')
    if (!signerName.trim() || !signedOn || !confirmed || !consented) {
      setStep('sign')
      return setFormError('Fill in the signature details, and confirm the form is signed and the data consent is agreed.')
    }
    if (!paperType) return setFormError('The paper form document type is missing. Ask an administrator.')

    setBusy(true)
    try {
      // The scan first: it is the signed original. Kept if the next step fails, so it isn't uploaded twice.
      const scan = await uploadScan()
      await post<ApplicationFormResult>(`/api/application-forms/${candidateId}/paper`, {
        data: toRequest(data),
        signerName: signerName.trim(),
        signedOn,
        scanDocumentId: scan,
        signatureConfirmed: true,
        consentConfirmed: true,
        declarationVersion: form.declarationVersion,
      })
      void queryClient.invalidateQueries({ queryKey: ['application-forms', candidateId] })
      void queryClient.invalidateQueries({ queryKey: ['documents'] })
      void queryClient.invalidateQueries({ queryKey: ['admissions'] })
      toast.success('The paper form is recorded as signed.')
      navigate(`/staff/candidates/${candidateId}`)
    } catch (error) {
      if (error instanceof ApiError && Object.keys(error.fieldErrors).length > 0) {
        const fromServer = normaliseServerErrors(error.fieldErrors)
        setErrors(fromServer)
        const key = Object.keys(fromServer)[0]
        setStep(key.startsWith('personal') || key.startsWith('contact') || key.startsWith('program') || key.startsWith('academic') ? stepOf(key) : 'sign')
        setFormError(error.message || 'Please fix the highlighted fields.')
      } else {
        setFormError(error instanceof ApiError ? error.message : 'We couldn’t reach Nichotan. Check your connection and try again.')
      }
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="grid gap-4">
      {/* The scan stays in view while typing; kept in its own grid so it can't slide over the documents below. */}
      <div className="grid items-start gap-4 lg:grid-cols-2">
        <Card className="lg:sticky lg:top-4">
          <CardHeader>
            <CardTitle className="text-lg text-ink">The scan</CardTitle>
            <CardDescription>Only if the student signed a paper copy. PDF, JPG or PNG, up to 10 MB. It’s kept as the signed original.</CardDescription>
          </CardHeader>
          <CardContent className="grid gap-3">
            <Field
              label="Scanned form"
              type="file"
              accept={acceptedTypes}
              onChange={(e) => {
                setFile(e.target.files?.[0] ?? null)
                setScanId(null)
                setNotes({})
              }}
              className="[&_input]:h-auto [&_input]:py-2"
              error={tooBig ? 'This file is over 10 MB.' : undefined}
            />
            {preview && file ? (
              file.type === 'application/pdf' ? (
                <iframe src={preview} title="Scanned form" className="h-[70svh] w-full rounded-lg border" />
              ) : (
                <img src={preview} alt="Scanned form" className="max-h-[70svh] w-full rounded-lg border object-contain" />
              )
            ) : (
              <div className="flex h-48 flex-col items-center justify-center gap-2 rounded-lg border border-dashed text-sm text-muted-foreground">
                <FileScan className="size-6" />
                Choose the scan to see it here while you type.
              </div>
            )}
            {reading.data?.available && (
              <div className="grid gap-1.5">
                <Button type="button" variant="outline" disabled={(!file && !scanId) || tooBig || scanning || busy} onClick={readScan}>
                  {scanning ? <Loader2 className="animate-spin" /> : <ScanText />} Read the scan
                </Button>
                <p className="text-xs text-muted-foreground">
                  Fills in the empty answers from the scan. Handwriting can be misread: check every answer it fills against the paper. It uploads the scan to the student’s record first.
                </p>
              </div>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardContent className="grid gap-6">
            {startedOnline && (
              <Alert>
                <AlertTitle>This student started the form online</AlertTitle>
                <AlertDescription>
                  Type the answers in. Where their online answer is different, it’s shown under the field: use it if it’s the better one. Saving a draft replaces their online answers with what’s on
                  this page.
                </AlertDescription>
              </Alert>
            )}
            {form.draftSavedByStaff && (
              <Alert>
                <AlertTitle>Carrying on a draft</AlertTitle>
                <AlertDescription>Staff saved this form for the student earlier. It isn’t signed yet.</AlertDescription>
              </Alert>
            )}
            <nav aria-label="Form steps" className="grid grid-cols-4 gap-2">
              {steps.map((s, i) => (
                <button
                  key={s.id}
                  type="button"
                  onClick={() => setStep(s.id)}
                  aria-current={s.id === step ? 'step' : undefined}
                  className={`flex items-center justify-center gap-2 rounded-lg border px-2 py-2 text-xs font-medium sm:text-sm ${s.id === step ? 'border-primary bg-accent text-accent-foreground' : 'bg-card text-muted-foreground hover:text-foreground'}`}
                >
                  <span className="flex size-5 items-center justify-center rounded-full bg-muted text-xs">{i + 1}</span>
                  {s.label}
                </button>
              ))}
            </nav>
            <FormError message={formError} />

            {step === 'sign' ? (
              <section className="grid gap-4">
                <div>
                  <h2 className="text-lg font-semibold text-ink">Signature on the paper form</h2>
                  <p className="text-sm text-muted-foreground">
                    Only if the student signed a paper copy; otherwise save a draft for them to sign online. The declaration on the form reads: “{form.declarationText}”
                  </p>
                </div>
                <div className="grid gap-4 sm:grid-cols-2">
                  <Field
                    label="Name the student signed with"
                    required
                    value={signerName}
                    onChange={(e) => setSignerName(e.target.value)}
                    placeholder={`${data.personal.firstName} ${data.personal.lastName}`.trim()}
                    error={errors['signername']}
                  />
                  <Field label="Date signed" required type="date" max={today} value={signedOn} onChange={(e) => setSignedOn(e.target.value)} error={errors['signedon']} />
                </div>
                <div className="flex items-start gap-3">
                  <Checkbox id="confirm-signed" checked={confirmed} onCheckedChange={(v) => setConfirmed(v === true)} className="mt-0.5" />
                  <Label htmlFor="confirm-signed" className="leading-snug font-normal">
                    I’ve checked the scan: the student signed the declaration, and the answers above match the paper form. Recording it locks the form, as if they’d signed online.
                  </Label>
                </div>
                <div className="flex items-start gap-3">
                  <Checkbox id="confirm-consent" checked={consented} onCheckedChange={(v) => setConsented(v === true)} className="mt-0.5" />
                  <Label htmlFor="confirm-consent" className="leading-snug font-normal">
                    The scan also shows the student ticked and signed the version {form.declarationVersion} consent to collect and use their information (page 3 of the form; the version is printed at the foot of the page). If their paper form doesn’t have it, have them sign the consent page, or save a draft for them to sign online.
                  </Label>
                </div>
                <p className="text-sm text-muted-foreground">
                  Print:{' '}
                  <a className="underline" href="/forms/nichotan-application-form.pdf" target="_blank" rel="noreferrer">
                    the application form
                  </a>{' '}
                  ·{' '}
                  <a className="underline" href="/forms/nichotan-consent-page.pdf" target="_blank" rel="noreferrer">
                    the consent page on its own
                  </a>
                </p>
              </section>
            ) : (
              <FormFields step={step} data={data} errors={errors} edit={edit} compare={compare} notes={notes} />
            )}

            <div className="flex flex-wrap items-center justify-between gap-3 border-t pt-4">
              <Button type="button" variant="outline" disabled={step === 'personal' || busy} onClick={() => setStep(steps[steps.findIndex((s) => s.id === step) - 1].id)}>
                Back
              </Button>
              <div className="flex flex-wrap items-center gap-2">
                <Button type="button" variant="outline" disabled={busy || scanning} onClick={saveDraft}>
                  <Save /> Save as draft
                </Button>
                {step === 'sign' ? (
                  <Button type="button" disabled={busy || scanning} onClick={submit}>
                    {busy && <Loader2 className="animate-spin" />} Record as signed on paper
                  </Button>
                ) : (
                  <Button type="button" disabled={busy} onClick={() => setStep(steps[steps.findIndex((s) => s.id === step) + 1].id)}>
                    Next
                  </Button>
                )}
              </div>
            </div>
          </CardContent>
        </Card>
      </div>
      <CandidateDocumentsCard
        candidateId={candidateId}
        description="Upload the student’s documents here too, such as their passport and academic records. They don’t need to wait for the form to be finished."
      />
    </div>
  )
}
