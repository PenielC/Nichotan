import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { FormFields, type CompareTo } from './application-form-fields'
import { toFormState, type ApplicationFormData, type ServerFormData } from '@/lib/application'

const blank = { personal: {}, contact: {}, program: { institutions: [], programChoices: [] }, academic: { highSchools: [], postSecondary: [] } } as unknown as ServerFormData

/** The fields as staff use them on a paper form: typed fresh, with the student's online answers to choose from. */
function Harness({ compare }: { compare?: CompareTo }) {
  const [data, setData] = useState<ApplicationFormData>(() => toFormState(blank))
  const edit = (change: (d: ApplicationFormData) => void) =>
    setData((current) => {
      const next = structuredClone(current)
      change(next)
      return next
    })
  return <FormFields step="personal" data={data} errors={{}} edit={edit} compare={compare} />
}

describe('choosing between the paper and online answers', () => {
  const online = toFormState({ ...blank, personal: { firstName: 'Tana', gender: 'Female' } } as unknown as ServerFormData)

  it('shows the online answer where it differs, and uses it on request', async () => {
    render(<Harness compare={{ data: online, label: 'Student’s online answer' }} />)
    const firstName = screen.getByLabelText(/^First name/)
    expect(screen.getAllByText(/Student’s online answer/)).toHaveLength(2)

    await userEvent.type(firstName, 'Tanaka')
    expect(screen.getByText('Tana')).toBeInTheDocument()

    // Using it fills the field, and the hint goes once the answers match.
    await userEvent.click(screen.getAllByRole('button', { name: 'Use this' })[0])
    expect(firstName).toHaveValue('Tana')
    expect(screen.queryByText('Tana', { selector: 'span' })).not.toBeInTheDocument()
  })

  it('shows chosen options by their label', () => {
    render(<Harness compare={{ data: online, label: 'Student’s online answer' }} />)
    expect(screen.getByText('Female', { selector: 'span' })).toBeInTheDocument()
  })

  it('shows nothing extra when there is nothing to compare', () => {
    render(<Harness />)
    expect(screen.queryByText(/online answer/)).not.toBeInTheDocument()
  })
})
