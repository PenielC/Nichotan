import { useRef, useState } from 'react'
import { Download, Eye, Loader2 } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { download, fetchFile } from '@/lib/api'

type Viewing = { status: 'loading' } | { status: 'failed' } | { status: 'ready'; url: string; type: string }

/**
 * Opens a stored file in a window on the page, so it can be looked at without downloading it. PDFs and pictures show in place;
 * anything else offers the download. The file is fetched with the sign-in token, so the server's access checks still apply.
 * `path` is the API address of the file; `fileName` is shown as the title and used if it is downloaded.
 */
export function ViewFileButton({ path, fileName, label, link = false }: { path: string; fileName: string; label?: string; link?: boolean }) {
  const [open, setOpen] = useState(false)
  const [viewing, setViewing] = useState<Viewing>({ status: 'loading' })
  const current = useRef(0) // a late answer for a window that was closed (or reopened) is dropped
  const held = useRef<string | null>(null)

  const release = () => {
    if (held.current) URL.revokeObjectURL(held.current)
    held.current = null
  }

  const start = () => {
    const mine = ++current.current
    release()
    setViewing({ status: 'loading' })
    setOpen(true)
    fetchFile(path).then(
      (file) => {
        if (mine !== current.current) return URL.revokeObjectURL(file.url)
        held.current = file.url
        setViewing({ status: 'ready', ...file })
      },
      () => {
        if (mine === current.current) setViewing({ status: 'failed' })
      },
    )
  }

  const close = (next: boolean) => {
    if (next) return
    current.current++
    release()
    setOpen(false)
  }

  const save = async () => {
    try {
      await download(path, fileName)
    } catch {
      toast.error('We couldn’t download the file. Please try again.')
    }
  }

  const name = label ?? fileName
  return (
    <>
      {link ? (
        <button type="button" className="inline-flex items-center gap-1 text-primary hover:underline" onClick={start} aria-label={`View ${name}`}>
          <Eye className="size-3.5" /> View
        </button>
      ) : (
        <Button variant="ghost" size="icon" aria-label={`View ${name}`} title="View" onClick={start}>
          <Eye />
        </Button>
      )}
      <Dialog open={open} onOpenChange={close}>
        <DialogContent className="sm:max-w-4xl">
          <DialogHeader>
            <DialogTitle className="break-words [overflow-wrap:anywhere]">{fileName}</DialogTitle>
            <DialogDescription>Only you and the Nichotan team can see this file.</DialogDescription>
          </DialogHeader>
          <div className="min-h-40">
            {viewing.status === 'loading' && (
              <p className="flex items-center justify-center gap-2 py-16 text-muted-foreground" role="status">
                <Loader2 className="animate-spin" /> Opening the file…
              </p>
            )}
            {viewing.status === 'failed' && <p className="py-16 text-center text-destructive">We couldn’t open the file. Please close this and try again.</p>}
            {viewing.status === 'ready' && viewing.type === 'application/pdf' && <iframe src={viewing.url} title={fileName} className="h-[70svh] w-full rounded-lg border" />}
            {viewing.status === 'ready' && viewing.type.startsWith('image/') && viewing.type !== 'image/heic' && viewing.type !== 'image/heif' && (
              <img src={viewing.url} alt={fileName} className="mx-auto max-h-[70svh] max-w-full rounded-lg border object-contain" />
            )}
            {viewing.status === 'ready' && viewing.type !== 'application/pdf' && (!viewing.type.startsWith('image/') || viewing.type === 'image/heic' || viewing.type === 'image/heif') && (
              <p className="py-16 text-center text-muted-foreground">This kind of file can’t be shown here. Download it to open it.</p>
            )}
          </div>
          <div className="flex justify-end">
            <Button variant="outline" onClick={save}>
              <Download /> Download
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </>
  )
}
