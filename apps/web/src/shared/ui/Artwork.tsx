import { useCallback, useState, type ImgHTMLAttributes } from 'react'
import { cn } from '@/shared/lib/cn'

type ArtworkProps = Omit<ImgHTMLAttributes<HTMLImageElement>, 'src' | 'alt'> & {
  src: string | null | undefined
  alt: string
}

/**
 * Poster/backdrop image that fades in once decoded and degrades to a quiet placeholder.
 * Artwork is the primary colour source of the interface, so it never pops in abruptly.
 */
export function Artwork({ src, alt, className, loading = 'lazy', ...props }: ArtworkProps) {
  // Outcome is tracked per source so a late-arriving or changed `src` starts from "loading" again.
  const [result, setResult] = useState<{ src: string; status: 'loaded' | 'error' }>()
  const status = !src ? 'error' : result?.src === src ? result.status : 'loading'

  // Cached images can finish before React attaches onLoad.
  const ref = useCallback(
    (node: HTMLImageElement | null) => {
      if (src && node?.complete && node.naturalWidth > 0) setResult({ src, status: 'loaded' })
    },
    [src],
  )

  if (!src || status === 'error') {
    return (
      <div
        {...(alt ? { role: 'img', 'aria-label': alt } : { 'aria-hidden': true })}
        className={cn('bg-[radial-gradient(120%_90%_at_30%_20%,#26272c,#0d0e11)]', className)}
      />
    )
  }

  return (
    <img
      ref={ref}
      src={src}
      alt={alt}
      loading={loading}
      decoding="async"
      onLoad={() => setResult({ src, status: 'loaded' })}
      onError={() => setResult({ src, status: 'error' })}
      className={cn(
        'object-cover transition-opacity duration-(--motion-slow) ease-standard',
        status === 'loaded' ? 'opacity-100' : 'opacity-0',
        className,
      )}
      {...props}
    />
  )
}
