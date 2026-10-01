import { useEffect } from 'react'
import { useMatches } from 'react-router'
import { routeFlag, routeTitle } from '../routes/routeHandle'

export function useDocumentTitle() {
  const matches = useMatches()
  const title = matches.map(routeTitle).filter(Boolean).at(-1)
  const pageManaged = matches.some((m) => routeFlag(m, 'managesDocumentMeta'))

  useEffect(() => {
    if (pageManaged) return
    document.title = title ? `${title} · CineMatch` : 'CineMatch'
  }, [title, pageManaged])
}
