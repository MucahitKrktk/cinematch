import { describe, expect, it } from 'vitest'
import bottomSheet from './BottomSheet.tsx?raw'
import dialog from './Dialog.tsx?raw'

/**
 * Route content is wrapped in <main class="animate-page-in">, whose animation leaves a transform behind; a transformed
 * ancestor becomes the containing block of `position: fixed`. Overlays opened from inside a page must therefore render
 * into <body>, or the sheet lands below the viewport and the scrim covers only the page (seen on Discover at 390/360).
 */
describe('page-level overlays', () => {
  it.each([
    ['BottomSheet', bottomSheet],
    ['Dialog', dialog],
  ])('%s is portalled to <body>', (_, source) => {
    expect(source).toMatch(/return createPortal\(\s*<div className="fixed inset-0/)
    expect(source).toMatch(/,\s*document\.body,?\s*\)/)
  })
})
