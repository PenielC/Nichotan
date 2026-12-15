import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { Directory } from './Directory'

const auth = vi.hoisted(() => ({ roles: ['Administrator'] as string[] }))

vi.mock('@/lib/auth', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/lib/auth')>()),
  useAuth: () => ({ state: { status: 'signedIn', session: { user: { roles: auth.roles } } } }),
}))

const fetchMock = vi.fn<typeof fetch>()
const json = (status: number, body: unknown) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const institutions = [
  { id: 'i-1', name: 'University of Manitoba', country: 'Canada', website: null, notes: null, isArchived: false, programmeCount: 2, takesApplications: true },
  { id: 'i-2', name: 'Arden University', country: 'UnitedKingdom', website: null, notes: null, isArchived: true, programmeCount: 0, takesApplications: false },
]

function renderPage(roles: string[]) {
  auth.roles = roles
  fetchMock.mockImplementation(async (input) => (String(input).startsWith('/api/institutions') ? json(200, institutions) : json(200, [])))
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <Directory />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

beforeEach(() => vi.stubGlobal('fetch', fetchMock))
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
})

describe('Partners and institutions', () => {
  it('lets an administrator add, edit and archive', async () => {
    renderPage(['Administrator'])
    await screen.findByText('University of Manitoba')
    expect(screen.getByRole('button', { name: /Add institution/ })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Edit University of Manitoba' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Archive University of Manitoba' })).toBeInTheDocument()
  })

  it('shows counsellors the list without any way to change it', async () => {
    renderPage(['AdmissionsCounsellor'])
    await screen.findByText('University of Manitoba')
    expect(screen.getByText('Arden University')).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: 'Programmes' })).toHaveLength(2)
    expect(screen.queryByRole('button', { name: /Add institution/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Edit / })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Archive / })).not.toBeInTheDocument()
    expect(screen.getByText(/Only administrators can change this list/)).toBeInTheDocument()
  })

  it('names partner countries in full and marks the ones Nicho Tan no longer recruits for', async () => {
    renderPage(['AdmissionsCounsellor'])
    await screen.findByText('Arden University')
    expect(screen.getByRole('cell', { name: 'United Kingdom' })).toBeInTheDocument()
    expect(screen.getAllByText('Not recruiting')).toHaveLength(1)
  })

  it('doesn’t offer to restore a partner outside Canada and Germany', async () => {
    renderPage(['Administrator'])
    await screen.findByText('Arden University')
    expect(screen.queryByRole('button', { name: 'Restore Arden University' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Edit Arden University' })).toBeInTheDocument()
  })
})
