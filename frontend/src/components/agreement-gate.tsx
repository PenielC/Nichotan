import { useState, type FormEvent } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { Loader2 } from 'lucide-react'
import { AgreementBoxes, consentRequired, termsRequired, type Agreement } from '@/components/agreement-boxes'
import { FormError } from '@/components/form'
import { Button } from '@/components/ui/button'
import { ApiError, post, type CandidateProfile } from '@/lib/api'

/** Shown in place of the portal to a student who has never agreed, such as one whose account staff created. */
export function AgreementGate() {
  const queryClient = useQueryClient()
  const [value, setValue] = useState<Agreement>({ acceptTerms: false, acceptDataConsent: false })
  const [tried, setTried] = useState(false)
  const [busy, setBusy] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    setTried(true)
    setFormError(null)
    if (!value.acceptTerms || !value.acceptDataConsent) return
    setBusy(true)
    try {
      queryClient.setQueryData(['candidates', 'me'], await post<CandidateProfile>('/api/candidates/me/agreement', value))
    } catch (error) {
      setFormError(error instanceof ApiError ? error.message : 'We couldn’t reach Nichotan. Please try again.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <form onSubmit={submit} noValidate className="mx-auto grid max-w-lg gap-4 rounded-2xl border bg-card p-6">
      <div>
        <h1 className="text-xl font-bold text-ink">Before you continue</h1>
        <p className="mt-1 text-sm text-muted-foreground">Please read and agree to these so we can work on your application.</p>
      </div>
      <FormError message={formError} />
      <AgreementBoxes
        value={value}
        onChange={setValue}
        errors={tried ? { acceptTerms: value.acceptTerms ? undefined : termsRequired, acceptDataConsent: value.acceptDataConsent ? undefined : consentRequired } : undefined}
      />
      <Button type="submit" size="lg" className="h-11 text-base" disabled={busy}>
        {busy && <Loader2 className="animate-spin" />}
        Agree and continue
      </Button>
    </form>
  )
}
