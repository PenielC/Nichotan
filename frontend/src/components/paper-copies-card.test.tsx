import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { PaperCopiesCard } from './paper-copies-card'
import PaperCopies from '@/pages/staff/PaperCopies'

const fetchMock = vi.fn<typeof fetch>()
const json = (status: number, body: unknown) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const entry = {
  id: 'd-1',
  candidateId: 'c-1',
  candidateName: 'Ada Student',
  destroyedOn: '2026-12-10',
  reason: 'Withdrawn',
  method: 'Burned',
  description: 'Signed paper form and transcript copies',
  destroyedBy: 'staff@example.test',
  recordedAtUtc: '2026-12-10T09:00:00Z',
}

function renderWith(ui: React.ReactNode) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter>{ui}</MemoryRouter>
    </QueryClientProvider>,
  )
}

beforeEach(() => vi.stubGlobal('fetch', fetchMock))
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
})

describe('Paper copies destroyed', () => {
  it('lists a student’s destructions without any way to change or remove them', async () => {
    fetchMock.mockResolvedValue(json(200, [entry]))
    renderWith(<PaperCopiesCard candidateId="c-1" />)
    expect(await screen.findByText(/Signed paper form and transcript copies/)).toBeInTheDocument()
    expect(screen.getByText(/Student withdrew · by staff@example.test/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Edit|Delete|Remove/ })).not.toBeInTheDocument()
  })

  it('records a burning with the reason and what was destroyed', async () => {
    fetchMock.mockImplementation(async (_input, init) => (init?.method === 'POST' ? json(201, entry) : json(200, [])))
    renderWith(<PaperCopiesCard candidateId="c-1" />)
    await screen.findByText(/No paper copies have been recorded/)

    fireEvent.click(screen.getByRole('button', { name: /Record destruction/ }))
    const submit = screen.getAllByRole('button', { name: 'Record destruction' }).at(-1)!
    expect(submit).toBeDisabled()

    fireEvent.change(screen.getByLabelText(/Why/), { target: { value: 'CaseClosed' } })
    fireEvent.change(screen.getByLabelText('What was destroyed'), { target: { value: '  Paper application form  ' } })
    expect(submit).toBeEnabled()
    fireEvent.click(submit)

    await waitFor(() => expect(fetchMock.mock.calls.some(([, init]) => init?.method === 'POST')).toBe(true))
    const [url, init] = fetchMock.mock.calls.find(([, i]) => i?.method === 'POST')!
    expect(String(url)).toBe('/api/candidates/c-1/paper-copies')
    expect(JSON.parse(String(init!.body))).toMatchObject({ reason: 'CaseClosed', method: 'Burned', description: 'Paper application form' })
  })

  it('shows administrators the register across all students', async () => {
    fetchMock.mockResolvedValue(json(200, { items: [entry], total: 1, page: 1, pageSize: 50 }))
    renderWith(<PaperCopies />)
    expect(await screen.findByRole('link', { name: 'Ada Student' })).toHaveAttribute('href', '/staff/candidates/c-1')
    expect(screen.getByText('Student withdrew')).toBeInTheDocument()
    expect(String(fetchMock.mock.calls[0][0])).toContain('/api/paper-copies')
  })
})
