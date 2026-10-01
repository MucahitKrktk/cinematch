import { createContext, useContext } from 'react'

export interface SearchPaletteContextValue {
  open: (initialQuery?: string) => void
  close: () => void
  isOpen: boolean
}

export const SearchPaletteContext = createContext<SearchPaletteContextValue | null>(null)

export function useSearchPalette() {
  const context = useContext(SearchPaletteContext)
  if (!context) throw new Error('useSearchPalette must be used within <SearchPaletteProvider>')
  return context
}
