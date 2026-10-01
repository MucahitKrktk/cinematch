import { useQueryClient } from '@tanstack/react-query'
import { Check, ListPlus, Plus } from 'lucide-react'
import { useReducer, useRef, useState, type FormEvent } from 'react'
import { useLocation, useNavigate } from 'react-router'
import { loginPathFor } from '@/features/auth/model/returnTo'
import { useSession, useViewerKey } from '@/features/auth/model/useSession'
import { ApiError } from '@/shared/api/httpClient'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import { Button } from '@/shared/ui/Button'
import { Dialog } from '@/shared/ui/Dialog'
import { ErrorState } from '@/shared/ui/ErrorState'
import { FormAlert } from '@/shared/ui/FormAlert'
import { Skeleton } from '@/shared/ui/Skeleton'
import { addToList, LIST_LIMITS, listKeys, removeFromList, type ListPage, type ListSummary } from '../api/listsApi'
import { useListMutations, useMembership } from '../hooks/useLists'
import { applyChangeToPage, countLabel, initialOptimistic, optimisticReducer, shownValue, validateListInput } from '../model/lists'

interface AddToListButtonProps {
  mediaId: string
  title: string
  /** `hero`: glass disc on the detail artwork; `row`: small outline button in list rows. */
  variant: 'hero' | 'row'
}

/** "Listeye ekle": opens the picker (guests go to login first). Separate from the watchlist "+", which it never touches. */
export function AddToListButton({ mediaId, title, variant }: AddToListButtonProps) {
  const session = useSession()
  const navigate = useNavigate()
  const location = useLocation()
  const [open, setOpen] = useState(false)

  const openPicker = () =>
    session.status === 'authenticated' ? setOpen(true) : navigate(loginPathFor(location.pathname + location.search))

  return (
    <>
      <button
        type="button"
        onClick={openPicker}
        aria-haspopup="dialog"
        aria-label={`${title} için listeye ekle`}
        title="Listeye ekle"
        className={cn(
          'grid place-items-center rounded-full border transition-[background-color,border-color,color,transform] duration-(--motion-fast) ease-standard active:scale-95',
          variant === 'hero'
            ? 'size-11 border-white/15 bg-media-scrim/55 text-media-fg backdrop-blur-md hover:border-white/30 hover:bg-media-scrim/75'
            : 'size-9 border-line text-fg-muted hover:border-line-strong hover:text-fg',
        )}
      >
        <ListPlus aria-hidden className={variant === 'hero' ? 'size-[18px]' : 'size-4'} />
      </button>
      <AddToListDialog open={open} onClose={() => setOpen(false)} mediaId={mediaId} title={title} />
    </>
  )
}

export function AddToListDialog({ open, onClose, mediaId, title }: { open: boolean; onClose: () => void; mediaId: string; title: string }) {
  return (
    <Dialog open={open} onClose={onClose} title="Listeye ekle" description={<>“{title}” hangi listelerinde olsun?</>}>
      {open && <Picker mediaId={mediaId} onClose={onClose} />}
    </Dialog>
  )
}

function Picker({ mediaId, onClose }: { mediaId: string; onClose: () => void }) {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const membership = useMembership(mediaId, true)
  const [state, dispatch] = useReducer(optimisticReducer, initialOptimistic)
  // Synchronous: a double tap arrives before React re-renders the pending state.
  const inFlight = useRef(new Set<string>())
  const lists = membership.data?.items ?? []

  const toggle = (list: ListSummary) => {
    if (inFlight.current.has(list.id)) return
    inFlight.current.add(list.id)
    const next = !shownValue(state, list.id, Boolean(list.containsMedia))
    dispatch({ type: 'start', key: list.id, next })
    ;(next ? addToList(list.id, mediaId) : removeFromList(list.id, mediaId))
      .then((change) => {
        queryClient.setQueryData<ListPage>(listKeys.membership(viewer, mediaId), (page) => page && applyChangeToPage(page, change))
        dispatch({ type: 'settle', key: list.id })
        void queryClient.invalidateQueries({ queryKey: listKeys.pages(viewer) })
        void queryClient.invalidateQueries({ queryKey: listKeys.detail(viewer, list.id) })
      })
      .catch(() => {
        dispatch({ type: 'fail', key: list.id })
        void membership.refetch()
      })
      .finally(() => inFlight.current.delete(list.id))
  }

  if (membership.isPending) {
    return (
      <div aria-busy="true" aria-label="Listeler yükleniyor" className="space-y-2">
        {Array.from({ length: 3 }, (_, i) => <Skeleton key={i} className="h-[4.25rem]" />)}
      </div>
    )
  }
  if (membership.isError) {
    return <ErrorState title="Listelerin yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void membership.refetch()} />
  }

  const failedName = state.failed ? lists.find((l) => l.id === state.failed)?.name : null
  return (
    <div className="space-y-4">
      {lists.length > 0 ? (
        <ul className="space-y-2" aria-label="Listelerin">
          {lists.map((list) => {
            const inList = shownValue(state, list.id, Boolean(list.containsMedia))
            const count = list.itemCount + (inList === Boolean(list.containsMedia) ? 0 : inList ? 1 : -1)
            return (
              <li key={list.id}>
                <button
                  type="button"
                  aria-pressed={inList}
                  aria-busy={Boolean(state.pending[list.id]) || undefined}
                  onClick={() => toggle(list)}
                  className={cn(
                    'flex w-full items-center gap-3.5 rounded-card border p-2.5 text-left transition-[background-color,border-color] duration-(--motion-fast) ease-standard',
                    inList ? 'border-cream/45 bg-cream/[0.07]' : 'border-line bg-surface/50 hover:border-line-strong hover:bg-surface',
                  )}
                >
                  <Artwork src={list.previewPosters[0]} alt="" className="aspect-[2/3] w-10 shrink-0 rounded-[6px] border border-line" />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-[15px] font-medium text-fg">{list.name}</span>
                    <span className="block text-[12.5px] text-fg-muted">{countLabel(Math.max(0, count))}</span>
                  </span>
                  <span
                    aria-hidden
                    className={cn(
                      'grid size-7 shrink-0 place-items-center rounded-full border transition-colors duration-(--motion-fast)',
                      inList ? 'border-cream bg-cream text-cream-fg' : 'border-line-strong text-transparent',
                    )}
                  >
                    <Check className="size-4" strokeWidth={2.4} />
                  </span>
                </button>
              </li>
            )
          })}
        </ul>
      ) : (
        <p className="rounded-card border border-dashed border-line-strong px-4 py-5 text-center text-[14px] text-fg-muted">
          Henüz bir listen yok. İlk listeni oluştur; bu yapım içine eklensin.
        </p>
      )}

      {failedName && (
        <FormAlert>
          “{failedName}” güncellenemedi; önceki durum geri getirildi.{' '}
          <button type="button" className="underline underline-offset-2" onClick={() => dispatch({ type: 'dismiss' })}>Tamam</button>
        </FormAlert>
      )}

      <CreateAndAdd mediaId={mediaId} startOpen={lists.length === 0} atLimit={lists.length >= LIST_LIMITS.lists} />

      <div className="flex justify-end pt-1">
        <Button variant="primary" onClick={onClose}>Bitti</Button>
      </div>
    </div>
  )
}

/** Inline "Yeni liste": creates the list and puts the title in it straight away. */
function CreateAndAdd({ mediaId, startOpen, atLimit }: { mediaId: string; startOpen: boolean; atLimit: boolean }) {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const { create } = useListMutations()
  const [open, setOpen] = useState(startOpen)
  const [name, setName] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const inFlight = useRef(false)

  if (atLimit) return <p className="text-[12.5px] text-fg-subtle">En fazla {LIST_LIMITS.lists} liste oluşturabilirsin.</p>

  if (!open) {
    return (
      <Button variant="ghost" size="sm" className="-ml-2" onClick={() => setOpen(true)}>
        <Plus aria-hidden /> Yeni liste oluştur
      </Button>
    )
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (inFlight.current) return
    const invalid = validateListInput(name, '').name
    if (invalid) {
      setError(invalid)
      return
    }
    inFlight.current = true
    setBusy(true)
    setError(null)
    try {
      const list = await create.mutateAsync({ name: name.trim(), description: null })
      await addToList(list.id, mediaId)
      setName('')
      await queryClient.invalidateQueries({ queryKey: listKeys.viewer(viewer) })
    } catch (e) {
      setError(e instanceof ApiError && e.status === 422 ? `En fazla ${LIST_LIMITS.lists} liste oluşturabilirsin.` : 'Liste oluşturulamadı. Tekrar dene.')
    } finally {
      inFlight.current = false
      setBusy(false)
    }
  }

  return (
    <form onSubmit={(e) => void submit(e)} noValidate className="space-y-2">
      <label htmlFor="new-list-name" className="text-[13px] font-medium text-fg-muted">Yeni liste</label>
      <div className="flex gap-2">
        <input
          id="new-list-name"
          value={name}
          onChange={(e) => setName(e.target.value)}
          maxLength={LIST_LIMITS.name}
          placeholder="Örn. Arkadaşlarla izlenecekler"
          autoComplete="off"
          aria-invalid={Boolean(error)}
          aria-describedby={error ? 'new-list-error' : undefined}
          className="h-11 min-w-0 flex-1 rounded-control border border-line bg-surface/70 px-4 text-[15px] text-fg placeholder:text-fg-subtle hover:border-line-strong focus:border-fg-muted focus:bg-surface focus:outline-none"
        />
        <Button type="submit" variant="secondary" className="h-11 border-line-strong bg-surface text-fg" disabled={busy} aria-busy={busy || undefined}>
          {busy ? 'Ekleniyor…' : 'Oluştur ve ekle'}
        </Button>
      </div>
      {error && <p id="new-list-error" role="alert" className="text-[12.5px] text-[#f08b8e] light:text-dislike">{error}</p>}
    </form>
  )
}
