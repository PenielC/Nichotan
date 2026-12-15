import { describe, expect, it } from 'vitest'
import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { AgreementGate } from './agreement-gate'

function renderGate(updated?: boolean) {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <AgreementGate updated={updated} />
    </QueryClientProvider>,
  )
}

describe('Agreement gate', () => {
  it('asks a student who has never agreed to agree before continuing', () => {
    renderGate()
    expect(screen.getByRole('heading', { name: 'Before you continue' })).toBeInTheDocument()
  })

  it('tells a student who agreed to an earlier version that the terms changed', () => {
    renderGate(true)
    expect(screen.getByRole('heading', { name: 'We’ve updated our terms' })).toBeInTheDocument()
    expect(screen.getByText(/you submit your own applications/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Agree and continue' })).toBeInTheDocument()
  })
})
