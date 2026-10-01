import { useEffect, useState } from 'react'

const cache = new Map<string, string>()

/**
 * Average colour of an image, muted so it can tint surfaces without competing with artwork.
 * Requires the image host to allow CORS; resolves to `undefined` otherwise.
 */
export function useAmbientColor(src: string | null | undefined) {
  const [sampled, setSampled] = useState<{ src: string; color: string }>()

  useEffect(() => {
    if (!src || cache.has(src)) return

    let cancelled = false
    const image = new Image()
    image.crossOrigin = 'anonymous'
    image.decoding = 'async'
    image.src = src
    image
      .decode()
      .then(() => {
        const color = sampleMutedColor(image)
        if (!color) return
        cache.set(src, color)
        if (!cancelled) setSampled({ src, color })
      })
      .catch(() => undefined)

    return () => {
      cancelled = true
    }
  }, [src])

  if (!src) return undefined
  return cache.get(src) ?? (sampled?.src === src ? sampled.color : undefined)
}

function sampleMutedColor(image: HTMLImageElement) {
  const size = 12
  const canvas = document.createElement('canvas')
  canvas.width = size
  canvas.height = size
  const context = canvas.getContext('2d', { willReadFrequently: true })
  if (!context) return undefined

  try {
    context.drawImage(image, 0, 0, size, size)
    const { data } = context.getImageData(0, 0, size, size)
    let r = 0
    let g = 0
    let b = 0
    for (let i = 0; i < data.length; i += 4) {
      r += data[i] ?? 0
      g += data[i + 1] ?? 0
      b += data[i + 2] ?? 0
    }
    const pixels = data.length / 4
    return mute(r / pixels, g / pixels, b / pixels)
  } catch {
    return undefined // tainted canvas
  }
}

/** Clamp saturation/lightness so the tint stays quiet on a near-black canvas. */
function mute(r: number, g: number, b: number) {
  const max = Math.max(r, g, b)
  const min = Math.min(r, g, b)
  const lightness = (max + min) / 2 / 255
  const scale = lightness > 0 ? Math.min(1, 0.32 / lightness) : 1
  const gray = (r + g + b) / 3
  const desaturate = (channel: number) => Math.round((gray + (channel - gray) * 0.8) * scale)
  return `rgb(${desaturate(r)} ${desaturate(g)} ${desaturate(b)})`
}
