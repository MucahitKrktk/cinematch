import type { InfiniteData } from '@tanstack/react-query'
import { timeAgo } from '@/shared/lib/relativeTime'
import { LIST_LIMITS, type ListDetail, type ListInput, type ListItemChange, type ListPage } from '../api/listsApi'

export { initialOptimistic, optimisticReducer, shownValue, type OptimisticAction, type OptimisticState } from '@/shared/lib/optimistic'

/** The picker's cache after a confirmed add/remove. */
export function applyChangeToPage(page: ListPage, change: ListItemChange): ListPage {
  return {
    ...page,
    items: page.items.map((list) =>
      list.id === change.listId ? { ...list, containsMedia: change.inList, itemCount: change.itemCount, updatedAtUtc: change.updatedAtUtc } : list,
    ),
  }
}

/** A list's loaded pages after a confirmed removal. */
export function removeFromDetail(data: InfiniteData<ListDetail>, change: ListItemChange): InfiniteData<ListDetail> {
  return {
    ...data,
    pages: data.pages.map((page) => ({
      ...page,
      totalCount: change.itemCount,
      list: { ...page.list, itemCount: change.itemCount, updatedAtUtc: change.updatedAtUtc },
      items: page.items.filter((item) => item.media.id !== change.mediaId),
    })),
  }
}

export const countLabel = (count: number) => (count === 0 ? 'Henüz yapım yok' : `${new Intl.NumberFormat('tr-TR').format(count)} yapım`)

/** "12 yapım · 3 saat önce güncellendi". */
export const listMeta = (count: number, updatedAtUtc: string, now = Date.now()) => `${countLabel(count)} · ${timeAgo(updatedAtUtc, now)} güncellendi`

export interface ListFormErrors {
  name?: string
  description?: string
}

export function validateListInput(name: string, description: string): ListFormErrors {
  const errors: ListFormErrors = {}
  if (!name.trim()) errors.name = 'Listene bir ad ver.'
  else if (name.trim().length > LIST_LIMITS.name) errors.name = `Ad en fazla ${LIST_LIMITS.name} karakter olabilir.`
  if (description.trim().length > LIST_LIMITS.description) errors.description = `Açıklama en fazla ${LIST_LIMITS.description} karakter olabilir.`
  return errors
}

export const toListInput = (name: string, description: string): ListInput => ({ name: name.trim(), description: description.trim() || null })

/** Starting points for a first list (they only prefill the form). */
export const exampleNames = ['Hafta sonu izleyeceklerim', 'En sevdiğim bilim kurgular', 'Nolan', 'Arkadaşlarla izlenecekler'] as const
