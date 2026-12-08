import { createContext, useContext, type ChangeEvent, type ComponentProps, type ReactNode } from 'react'
import { PhoneHint } from '@/components/phone-hint'
import { Field, SelectField } from '@/components/form'
import { applicantLevelOf, valueAt, destinations, genders, highSchoolGrades, programLevels, startTerms, type ApplicationFormData, type FormErrors, type FormStep } from '@/lib/application'

const thisYear = new Date().getFullYear()
const today = new Date().toISOString().slice(0, 10)

/**
 * Answers to compare against while filling the form, e.g. the student's own online answers while staff type in a paper copy.
 * Where a field differs, it shows the other answer with a button to use it, so staff choose field by field (BR-4.21).
 */
export interface CompareTo {
  data: ApplicationFormData
  label: string
}

const CompareContext = createContext<CompareTo | null>(null)
const noNotes: Record<string, string> = {}

/** Notes per field (by lower-case path), e.g. that an answer was read from a scan and needs checking (BR-4.22). */
const NotesContext = createContext<Record<string, string>>({})

function Note({ path }: { path: string }) {
  const note = useContext(NotesContext)[path]
  return note ? <span className="block text-amber-700 dark:text-amber-400">{note}</span> : null
}

/** The other answer for this field, when there is one and it differs from what's entered. */
function useOtherAnswer(path: string, value: string): { label: string; value: string } | null {
  const compare = useContext(CompareContext)
  if (!compare) return null
  const other = valueAt(compare.data, path)
  return other.trim() && other.trim() !== value.trim() ? { label: compare.label, value: other } : null
}

function OtherAnswer({ other, onUse, show = (v) => v }: { other: { label: string; value: string }; onUse: (v: string) => void; show?: (v: string) => string }) {
  return (
    <span className="flex flex-wrap items-center gap-x-1.5">
      <span>
        {other.label}: <span className="font-medium text-ink">{show(other.value)}</span>
      </span>
      <button type="button" className="font-medium text-primary underline underline-offset-2" onClick={() => onUse(other.value)}>
        Use this
      </button>
    </span>
  )
}

function T({
  errors,
  path,
  label,
  value,
  onChange,
  hint,
  ...rest
}: { errors: FormErrors; path: string; value: string; onChange: (v: string) => void } & Omit<ComponentProps<typeof Field>, 'value' | 'onChange' | 'error'>) {
  const other = useOtherAnswer(path, value)
  const note = useContext(NotesContext)[path]
  const shown =
    other || note ? (
      <>
        <Note path={path} />
        {other && <OtherAnswer other={other} onUse={onChange} />}
        {hint}
      </>
    ) : (
      hint
    )
  return <Field label={label} value={value} onChange={(e) => onChange(e.target.value)} error={errors[path]} hint={shown} {...rest} />
}

function S({ errors, path, options, value, onChange, ...rest }: { errors: FormErrors; path: string; value: string } & Omit<ComponentProps<typeof SelectField>, 'value' | 'error'>) {
  const other = useOtherAnswer(path, value)
  const labelOf = (v: string) => options.find((o) => o.value === v)?.label ?? v
  const use = (v: string) => onChange?.({ target: { value: v } } as ChangeEvent<HTMLSelectElement>)
  const note = useContext(NotesContext)[path]
  const hint =
    other || note ? (
      <>
        <Note path={path} />
        {other && <OtherAnswer other={other} onUse={use} show={labelOf} />}
      </>
    ) : undefined
  return <SelectField options={options} value={value} onChange={onChange} error={errors[path]} hint={hint} {...rest} />
}

export function Section({ title, hint, error, columns = 'sm:grid-cols-2', children }: { title: string; hint?: string; error?: string; columns?: string; children: ReactNode }) {
  return (
    <section className="grid gap-3">
      <div>
        <h2 className="text-lg font-semibold text-ink">{title}</h2>
        {hint && <p className="text-sm text-muted-foreground">{hint}</p>}
        {error && <p className="mt-1 text-sm text-destructive">{error}</p>}
      </div>
      <div className={`grid gap-4 ${columns}`}>{children}</div>
    </section>
  )
}

function Entry({ title, children }: { title: string; children: ReactNode }) {
  return (
    <fieldset className="rounded-xl border p-4">
      <legend className="px-1 text-sm font-medium text-ink">{title}</legend>
      <div className="grid gap-4 sm:grid-cols-2">{children}</div>
    </fieldset>
  )
}

/** The answer fields of one step of the Nichotan form. Used by the student online and by staff entering a paper copy. */
export function FormFields({
  step,
  data,
  errors,
  edit,
  compare,
  notes,
}: {
  step: Exclude<FormStep, 'sign'>
  data: ApplicationFormData
  errors: FormErrors
  edit: (change: (draft: ApplicationFormData) => void) => void
  compare?: CompareTo | null
  notes?: Record<string, string>
}) {
  const level = applicantLevelOf(data.program.programLevel)
  return (
    <NotesContext.Provider value={notes ?? noNotes}>
      <CompareContext.Provider value={compare ?? null}>
        {step === 'personal' && (
          <>
            <Section title="Personal information" hint="Use your names exactly as they appear in your passport.">
              <T
                errors={errors}
                path="personal.firstname"
                label="First name"
                required
                autoComplete="given-name"
                value={data.personal.firstName}
                onChange={(v) => edit((d) => void (d.personal.firstName = v))}
              />
              <T
                errors={errors}
                path="personal.middlenames"
                label="Middle name(s)"
                autoComplete="additional-name"
                value={data.personal.middleNames}
                onChange={(v) => edit((d) => void (d.personal.middleNames = v))}
              />
              <T
                errors={errors}
                path="personal.lastname"
                label="Last or family name"
                required
                autoComplete="family-name"
                value={data.personal.lastName}
                onChange={(v) => edit((d) => void (d.personal.lastName = v))}
              />
              <S
                label="Gender"
                required
                path={'personal.gender'}
                errors={errors}
                options={genders}
                value={data.personal.gender}
                onChange={(e) => edit((d) => void (d.personal.gender = e.target.value as typeof d.personal.gender))}
              />
              <T
                errors={errors}
                path="personal.birthdate"
                label="Date of birth"
                required
                type="date"
                autoComplete="bday"
                max={today}
                value={data.personal.birthDate}
                onChange={(v) => edit((d) => void (d.personal.birthDate = v))}
              />
              <T
                errors={errors}
                path="personal.citizenshipcountry"
                label="Country of citizenship"
                required
                value={data.personal.citizenshipCountry}
                onChange={(v) => edit((d) => void (d.personal.citizenshipCountry = v))}
              />
            </Section>
            <Section title="Contact information">
              <T
                errors={errors}
                path="contact.homeaddress"
                label="Home address"
                required
                autoComplete="street-address"
                className="sm:col-span-2"
                value={data.contact.homeAddress}
                onChange={(v) => edit((d) => void (d.contact.homeAddress = v))}
              />
              <T errors={errors} path="contact.city" label="City" required autoComplete="address-level2" value={data.contact.city} onChange={(v) => edit((d) => void (d.contact.city = v))} />
              <T errors={errors} path="contact.country" label="Country" required autoComplete="country-name" value={data.contact.country} onChange={(v) => edit((d) => void (d.contact.country = v))} />
              <T errors={errors} path="contact.email" label="Email" required type="email" autoComplete="email" value={data.contact.email} onChange={(v) => edit((d) => void (d.contact.email = v))} />
              <T
                errors={errors}
                path="contact.phone"
                label="Phone number (include your country code)"
                required
                type="tel"
                inputMode="tel"
                autoComplete="tel"
                placeholder="+263 77 123 4567"
                hint={<PhoneHint value={data.contact.phone} />}
                value={data.contact.phone}
                onChange={(v) => edit((d) => void (d.contact.phone = v))}
              />
              <T
                errors={errors}
                path="contact.alternativephone"
                label="Alternative phone (optional, with country code)"
                type="tel"
                inputMode="tel"
                placeholder="+263 77 123 4567"
                hint={data.contact.alternativePhone.trim() ? <PhoneHint value={data.contact.alternativePhone} /> : undefined}
                value={data.contact.alternativePhone}
                onChange={(v) => edit((d) => void (d.contact.alternativePhone = v))}
              />
            </Section>
            <Section title="Next of kin">
              <T errors={errors} path="contact.nextofkinname" label="Full name" required value={data.contact.nextOfKinName} onChange={(v) => edit((d) => void (d.contact.nextOfKinName = v))} />
              <T
                errors={errors}
                path="contact.nextofkinemail"
                label="Email"
                required
                type="email"
                value={data.contact.nextOfKinEmail}
                onChange={(v) => edit((d) => void (d.contact.nextOfKinEmail = v))}
              />
              <T
                errors={errors}
                path="contact.nextofkinphone"
                label="Phone (optional, with country code)"
                type="tel"
                inputMode="tel"
                placeholder="+263 77 123 4567"
                hint={data.contact.nextOfKinPhone.trim() ? <PhoneHint value={data.contact.nextOfKinPhone} /> : undefined}
                value={data.contact.nextOfKinPhone}
                onChange={(v) => edit((d) => void (d.contact.nextOfKinPhone = v))}
              />
            </Section>
          </>
        )}

        {step === 'program' && (
          <>
            <Section title="Where and what you want to study">
              <S
                label="Destination country"
                required
                path={'program.destinationcountry'}
                errors={errors}
                options={destinations.map((c) => ({ value: c, label: c }))}
                value={data.program.destinationCountry}
                onChange={(e) => edit((d) => void (d.program.destinationCountry = e.target.value as typeof d.program.destinationCountry))}
              />
              <S
                label="Program level"
                required
                path={'program.programlevel'}
                errors={errors}
                options={programLevels}
                value={data.program.programLevel}
                onChange={(e) => edit((d) => void (d.program.programLevel = e.target.value as typeof d.program.programLevel))}
              />
              <T
                errors={errors}
                path="program.startyear"
                label="Year you want to start"
                required
                type="number"
                inputMode="numeric"
                min={thisYear}
                max={thisYear + 10}
                value={data.program.startYear}
                onChange={(v) => edit((d) => void (d.program.startYear = v))}
              />
              <S
                label="When do you want to start?"
                required
                path={'program.startterm'}
                errors={errors}
                options={startTerms}
                value={data.program.startTerm}
                onChange={(e) => edit((d) => void (d.program.startTerm = e.target.value as typeof d.program.startTerm))}
              />
            </Section>
            <Section title="Institutions" hint="List up to 5 universities or colleges, in order of preference." error={errors['program.institutions']} columns="sm:grid-cols-1">
              {data.program.institutions.map((value, i) => (
                <T
                  key={i}
                  errors={errors}
                  path={`program.institutions.${i}`}
                  label={`Institution ${i + 1}`}
                  required={i === 0}
                  value={value}
                  onChange={(v) => edit((d) => void (d.program.institutions[i] = v))}
                />
              ))}
            </Section>
            <Section title="Program choices" hint="Up to 2 programmes you want to study." error={errors['program.programchoices']} columns="sm:grid-cols-1">
              {data.program.programChoices.map((value, i) => (
                <T
                  key={i}
                  errors={errors}
                  path={`program.programchoices.${i}`}
                  label={`Program choice ${i + 1}`}
                  required={i === 0}
                  value={value}
                  onChange={(v) => edit((d) => void (d.program.programChoices[i] = v))}
                />
              ))}
            </Section>
          </>
        )}

        {step === 'academic' && (
          <>
            <p className="text-sm text-muted-foreground">
              {!level
                ? 'Choose your program level on the previous step so we know which sections to ask for.'
                : level === 'Postgraduate'
                  ? 'For a postgraduate program, list the colleges or universities you have attended. High schools are optional.'
                  : 'List the high schools you have attended. Post-secondary study is optional.'}
            </p>
            <Section title="High schools attended, most recent first" hint="Up to 2 entries." error={errors['academic.highschools']} columns="sm:grid-cols-1">
              {data.academic.highSchools.map((h, i) => {
                const p = `academic.highschools.${i}`
                return (
                  <Entry key={i} title={`High school ${i + 1}`}>
                    <T errors={errors} path={`${p}.name`} label="Name" value={h.name} onChange={(v) => edit((d) => void (d.academic.highSchools[i].name = v))} />
                    <T
                      errors={errors}
                      path={`${p}.provincecountry`}
                      label="Province, Country"
                      value={h.provinceCountry}
                      onChange={(v) => edit((d) => void (d.academic.highSchools[i].provinceCountry = v))}
                    />
                    <T errors={errors} path={`${p}.started`} label="Started" type="month" value={h.started} onChange={(v) => edit((d) => void (d.academic.highSchools[i].started = v))} />
                    <T
                      errors={errors}
                      path={`${p}.completed`}
                      label="Completed (leave empty if still attending)"
                      type="month"
                      value={h.completed}
                      onChange={(v) => edit((d) => void (d.academic.highSchools[i].completed = v))}
                    />
                    <S
                      label="Current or completed grade"
                      path={`${p}.grade`}
                      errors={errors}
                      options={highSchoolGrades}
                      value={h.grade}
                      onChange={(e) => edit((d) => void (d.academic.highSchools[i].grade = e.target.value as typeof h.grade))}
                    />
                  </Entry>
                )
              })}
            </Section>
            <Section title="Post-secondary institutions attended, most recent first" hint="Up to 3 entries." error={errors['academic.postsecondary']} columns="sm:grid-cols-1">
              {data.academic.postSecondary.map((c, i) => {
                const p = `academic.postsecondary.${i}`
                return (
                  <Entry key={i} title={`Institution ${i + 1}`}>
                    <T errors={errors} path={`${p}.institution`} label="Institution" value={c.institution} onChange={(v) => edit((d) => void (d.academic.postSecondary[i].institution = v))} />
                    <T
                      errors={errors}
                      path={`${p}.provincecountry`}
                      label="Province, Country"
                      value={c.provinceCountry}
                      onChange={(v) => edit((d) => void (d.academic.postSecondary[i].provinceCountry = v))}
                    />
                    <T errors={errors} path={`${p}.started`} label="Started" type="month" value={c.started} onChange={(v) => edit((d) => void (d.academic.postSecondary[i].started = v))} />
                    <T
                      errors={errors}
                      path={`${p}.completed`}
                      label="Completed (leave empty if still attending)"
                      type="month"
                      value={c.completed}
                      onChange={(v) => edit((d) => void (d.academic.postSecondary[i].completed = v))}
                    />
                    <T
                      errors={errors}
                      path={`${p}.credentialawarded`}
                      label="Credential awarded"
                      value={c.credentialAwarded}
                      onChange={(v) => edit((d) => void (d.academic.postSecondary[i].credentialAwarded = v))}
                    />
                    <T
                      errors={errors}
                      path={`${p}.credentialawardedon`}
                      label="Date credential awarded"
                      type="month"
                      value={c.credentialAwardedOn}
                      onChange={(v) => edit((d) => void (d.academic.postSecondary[i].credentialAwardedOn = v))}
                    />
                  </Entry>
                )
              })}
            </Section>
          </>
        )}
      </CompareContext.Provider>
    </NotesContext.Provider>
  )
}
