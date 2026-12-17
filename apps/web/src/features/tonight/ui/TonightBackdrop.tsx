import { useState } from 'react'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'

/**
 * Full-bleed stage artwork. A new image fades in over the previous one (cross-fade), so a new decision
 * never cuts; `quiet` blurs and dims it behind the choice steps. Scrims keep copy legible in both themes.
 */
export function TonightBackdrop({ src, quiet = false }: { src: string | null | undefined; quiet?: boolean }) {
  const [layers, setLayers] = useState<string[]>(src ? [src] : [])
  if (src && layers.at(-1) !== src) setLayers([...layers.filter((l) => l !== src).slice(-1), src])

  return (
    <div aria-hidden className="film-grain absolute inset-0 -z-10 overflow-hidden bg-media-scrim">
      {layers.map((layer) => (
        <div key={layer} className="absolute inset-0 animate-[fade-in_var(--motion-crossfade)_var(--ease-standard)_both]">
          <Artwork
            src={layer}
            alt=""
            loading="eager"
            fetchPriority="high"
            className={cn('size-full object-[center_25%]', quiet && 'scale-110 blur-2xl')}
          />
        </div>
      ))}
      {quiet ? (
        <div className="absolute inset-0 bg-media-scrim/72" />
      ) : (
        <>
          <div className="absolute inset-0 bg-[linear-gradient(90deg,rgb(8_9_11/0.9)_0%,rgb(8_9_11/0.62)_34%,rgb(8_9_11/0.12)_66%,transparent_85%)] max-md:bg-media-scrim/40" />
          <div className="absolute inset-0 bg-[radial-gradient(55%_60%_at_18%_72%,color-mix(in_oklab,var(--ambient)_45%,transparent),transparent_75%)] opacity-70 light:opacity-40" />
        </>
      )}
      <div className="absolute inset-x-0 top-0 h-40 bg-[linear-gradient(180deg,rgb(8_9_11/0.6),transparent)]" />
      <div className="absolute inset-x-0 bottom-0 h-3/5 bg-[linear-gradient(0deg,var(--canvas)_3%,color-mix(in_oklab,var(--canvas)_55%,transparent)_45%,transparent)] light:bg-[linear-gradient(0deg,rgb(8_9_11/0.92),transparent)]" />
    </div>
  )
}
