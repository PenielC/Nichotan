import { Checkbox } from '@/components/ui/checkbox'
import { Label } from '@/components/ui/label'

export interface Agreement {
  acceptTerms: boolean
  acceptDataConsent: boolean
}

export const termsRequired = 'Tick the box to accept the Terms and Conditions.'
export const consentRequired = 'Tick the box to consent to us using your information.'

const link = 'font-medium text-primary underline'

/** The two tick boxes every form that takes someone's details must have. They start empty: agreeing is the person's own act. */
export function AgreementBoxes({ value, onChange, errors }: { value: Agreement; onChange: (value: Agreement) => void; errors?: Partial<Record<keyof Agreement, string>> }) {
  const box = (key: keyof Agreement, children: React.ReactNode) => (
    <div className="grid gap-1">
      <div className="flex items-start gap-3">
        <Checkbox id={key} className="mt-0.5" checked={value[key]} onCheckedChange={(v) => onChange({ ...value, [key]: v === true })} aria-required aria-invalid={!!errors?.[key]} />
        <Label htmlFor={key} className="block text-sm leading-snug font-normal">
          {children}
        </Label>
      </div>
      {errors?.[key] && <p className="text-xs text-destructive">{errors[key]}</p>}
    </div>
  )

  return (
    <div className="grid gap-3">
      {box(
        'acceptTerms',
        <>
          I accept the{' '}
          <a href="/terms" target="_blank" rel="noopener" className={link}>
            Terms and Conditions
          </a>
          .
        </>,
      )}
      {box(
        'acceptDataConsent',
        <>
          I consent to Nicho Tan collecting and using my information as described in the{' '}
          <a href="/privacy" target="_blank" rel="noopener" className={link}>
            Privacy Policy
          </a>
          . If I am under 18, my parent or guardian agrees too.
        </>,
      )}
    </div>
  )
}
