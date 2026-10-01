import { useEffect } from 'react'

interface DocumentMeta {
  title: string
  description?: string
  image?: string | null
  type?: string
}

function setMeta(attribute: 'name' | 'property', key: string, content: string | undefined) {
  let element = document.head.querySelector<HTMLMetaElement>(`meta[${attribute}="${key}"]`)
  const previous = element?.content
  if (content === undefined) return () => undefined
  if (!element) {
    element = document.createElement('meta')
    element.setAttribute(attribute, key)
    document.head.appendChild(element)
  }
  element.content = content
  const node = element
  return () => {
    if (previous === undefined) node.remove()
    else node.content = previous
  }
}

/**
 * Title, description and Open Graph tags for client-rendered pages. Crawlers that do not run JS need
 * server/edge rendering later; the tag structure is already the one they expect.
 */
export function useDocumentMeta({ title, description, image, type = 'website' }: DocumentMeta) {
  useEffect(() => {
    const previousTitle = document.title
    document.title = `${title} · CineMatch`
    const restore = [
      setMeta('name', 'description', description),
      setMeta('property', 'og:title', title),
      setMeta('property', 'og:description', description),
      setMeta('property', 'og:image', image ?? undefined),
      setMeta('property', 'og:type', type),
      setMeta('property', 'og:site_name', 'CineMatch'),
    ]
    return () => {
      document.title = previousTitle
      restore.reverse().forEach((undo) => undo())
    }
  }, [title, description, image, type])
}
