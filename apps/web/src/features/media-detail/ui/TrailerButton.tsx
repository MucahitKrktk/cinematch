import { useQuery } from '@tanstack/react-query'
import { Play, X } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { cn } from '@/shared/lib/cn'
import { useFocusTrap } from '@/shared/lib/useFocusTrap'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { fetchTrailer, mediaDetailKeys } from '../api/mediaDetailApi'

/**
 * "Fragman" appears only when the title has a trailer. The player is YouTube's privacy-enhanced embed and is created on
 * click, never before: opening a detail page alone sends nothing to YouTube.
 */
export function TrailerButton({ mediaId, title, className }: { mediaId: string; title: string; className?: string }) {
  const [open, setOpen] = useState(false)
  const { data } = useQuery({
    queryKey: mediaDetailKeys.trailer(mediaId),
    queryFn: ({ signal }) => fetchTrailer(mediaId, signal),
    staleTime: 60 * 60 * 1000,
  })
  const key = data?.status === 'Available' ? data.youTubeKey : null
  if (!key) return null

  return (
    <>
      <button type="button" onClick={() => setOpen(true)} className={cn(buttonVariants({ variant: 'secondary' }), className)}>
        <Play aria-hidden className="fill-current" />
        Fragman
      </button>
      {open && <TrailerPlayer youTubeKey={key} title={title} turkish={data?.language === 'tr'} onClose={() => setOpen(false)} />}
    </>
  )
}

function TrailerPlayer({ youTubeKey, title, turkish, onClose }: { youTubeKey: string; title: string; turkish: boolean; onClose: () => void }) {
  const panelRef = useRef<HTMLDivElement>(null)
  const closeRef = useRef<HTMLButtonElement>(null)
  useFocusTrap(panelRef, true)

  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null
    closeRef.current?.focus()
    const onKeyDown = (e: KeyboardEvent) => e.key === 'Escape' && onClose()
    window.addEventListener('keydown', onKeyDown)
    const overflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      window.removeEventListener('keydown', onKeyDown)
      document.body.style.overflow = overflow
      previous?.focus()
    }
  }, [onClose])

  // Portalled to <body>, like Dialog: the route's entrance transform must not become this overlay's containing block.
  return createPortal(
    <div className="fixed inset-0 z-50 grid place-items-center p-4 sm:p-8">
      <div aria-hidden className="absolute inset-0 animate-fade-in bg-media-scrim/88 backdrop-blur-md" onClick={onClose} />
      <div ref={panelRef} role="dialog" aria-modal="true" aria-label={`${title} fragmanı`} className="relative w-full max-w-[min(72rem,calc((100dvh-9rem)*16/9))] animate-rise-in">
        <div className="mb-3 flex items-center justify-between gap-4">
          <p className="min-w-0 truncate font-display text-[1.35rem] leading-tight font-semibold text-media-fg">
            {title} <span className="font-sans text-[13px] font-normal text-media-muted">· Fragman{turkish ? '' : ' (özgün dilinde)'}</span>
          </p>
          <button ref={closeRef} type="button" onClick={onClose} aria-label="Fragmanı kapat" className="grid size-10 shrink-0 place-items-center rounded-full border border-white/15 bg-media-scrim/60 text-media-fg hover:border-white/30">
            <X aria-hidden className="size-5" />
          </button>
        </div>
        <div className="aspect-video overflow-hidden rounded-[14px] border border-white/12 bg-black shadow-lift">
          <iframe
            src={`https://www.youtube-nocookie.com/embed/${youTubeKey}?autoplay=1&rel=0&hl=tr&playsinline=1`}
            title={`${title} fragmanı`}
            allow="autoplay; encrypted-media; picture-in-picture; fullscreen"
            allowFullScreen
            referrerPolicy="strict-origin-when-cross-origin"
            className="size-full"
          />
        </div>
        <p className="mt-2.5 text-[12px] text-media-muted">Video YouTube’dan oynatılır.</p>
      </div>
    </div>,
    document.body,
  )
}
