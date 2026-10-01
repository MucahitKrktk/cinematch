import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { SearchPaletteContext } from '../model/searchPalette'
import { SearchPalette } from './SearchPalette'

/** One search implementation for the whole app: top bar (desktop + mobile), ⌘K / Ctrl+K and the /search page link. */
export function SearchPaletteProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<{ open: boolean; initialQuery: string; session: number }>({ open: false, initialQuery: '', session: 0 })

  const open = useCallback((initialQuery = '') => setState((s) => ({ open: true, initialQuery, session: s.open ? s.session : s.session + 1 })), [])
  const close = useCallback(() => setState((s) => ({ ...s, open: false })), [])

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key.toLowerCase() === 'k' && (event.metaKey || event.ctrlKey)) {
        event.preventDefault()
        open()
      }
    }
    window.addEventListener('keydown', onKeyDown)
    return () => window.removeEventListener('keydown', onKeyDown)
  }, [open])

  const value = useMemo(() => ({ open, close, isOpen: state.open }), [open, close, state.open])

  return (
    <SearchPaletteContext value={value}>
      {children}
      {state.open && <SearchPalette key={state.session} initialQuery={state.initialQuery} onClose={close} />}
    </SearchPaletteContext>
  )
}
