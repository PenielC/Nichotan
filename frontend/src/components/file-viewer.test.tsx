import { beforeEach, describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ViewFileButton } from './file-viewer'

const fetchFile = vi.fn()
vi.mock('@/lib/api', () => ({ fetchFile: (path: string) => fetchFile(path), download: vi.fn() }))

describe('viewing a stored file', () => {
  beforeEach(() => {
    fetchFile.mockReset()
    URL.revokeObjectURL = vi.fn()
  })

  it('shows a PDF in place, asking the API for the right file', async () => {
    fetchFile.mockResolvedValue({ url: 'blob:pdf', type: 'application/pdf' })
    render(<ViewFileButton path="/api/documents/abc/file?version=2" fileName="passport.pdf" label="Passport" />)
    await userEvent.click(screen.getByRole('button', { name: 'View Passport' }))
    const frame = await screen.findByTitle('passport.pdf')
    expect(frame).toHaveAttribute('src', 'blob:pdf')
    expect(fetchFile).toHaveBeenCalledWith('/api/documents/abc/file?version=2')
    expect(screen.getByRole('button', { name: /download/i })).toBeInTheDocument()
  })

  it('shows a picture, and offers the download for a kind it cannot show', async () => {
    fetchFile.mockResolvedValueOnce({ url: 'blob:png', type: 'image/png' })
    const { unmount } = render(<ViewFileButton path="/api/documents/a/file" fileName="results.png" />)
    await userEvent.click(screen.getByRole('button', { name: 'View results.png' }))
    expect(await screen.findByRole('img', { name: 'results.png' })).toHaveAttribute('src', 'blob:png')
    unmount()

    fetchFile.mockResolvedValueOnce({ url: 'blob:heic', type: 'image/heic' })
    render(<ViewFileButton path="/api/documents/b/file" fileName="photo.heic" />)
    await userEvent.click(screen.getByRole('button', { name: 'View photo.heic' }))
    expect(await screen.findByText(/can’t be shown here/)).toBeInTheDocument()
  })

  it('says so when the file cannot be opened, and lets go of the file when closed', async () => {
    fetchFile.mockRejectedValueOnce(new Error('no'))
    render(<ViewFileButton path="/api/documents/c/file" fileName="x.pdf" />)
    await userEvent.click(screen.getByRole('button', { name: 'View x.pdf' }))
    expect(await screen.findByText(/couldn’t open the file/)).toBeInTheDocument()

    fetchFile.mockResolvedValueOnce({ url: 'blob:ok', type: 'application/pdf' })
    await userEvent.keyboard('{Escape}')
    await userEvent.click(screen.getByRole('button', { name: 'View x.pdf' }))
    await screen.findByTitle('x.pdf')
    await userEvent.keyboard('{Escape}')
    expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:ok')
  })
})
