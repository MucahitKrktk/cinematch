import { useId, useRef, useState, type FormEvent, type RefObject } from 'react'
import { REFUSED_TEXT_COPY, refusedFields } from '@/shared/api/contentPolicy'
import { ApiError } from '@/shared/api/httpClient'
import { cn } from '@/shared/lib/cn'
import { Button } from '@/shared/ui/Button'
import { Dialog } from '@/shared/ui/Dialog'
import { FormAlert } from '@/shared/ui/FormAlert'
import { TextField } from '@/shared/ui/TextField'
import { LIST_LIMITS, type ListSummary } from '../api/listsApi'
import { useListMutations } from '../hooks/useLists'
import { toListInput, validateListInput, type ListFormErrors } from '../model/lists'

interface ListFormDialogProps {
  open: boolean
  onClose: () => void
  /** Edit this list; otherwise create a new one. */
  list?: ListSummary | undefined
  /** Prefill for a new list (e.g. a suggestion from the empty state). */
  initialName?: string
  onSaved?: ((list: ListSummary) => void) | undefined
}

/** Create or edit a list: name + optional description. The button locks while saving, so a double tap creates one list. */
export function ListFormDialog({ open, onClose, list, initialName = '', onSaved }: ListFormDialogProps) {
  const nameRef = useRef<HTMLInputElement>(null)
  return (
    <Dialog open={open} onClose={onClose} initialFocus={nameRef} title={list ? 'Listeyi düzenle' : 'Yeni liste'} description={list ? undefined : 'Adını koy; yapımları film sayfalarından eklersin.'}>
      {/* Remounted per opening, so the fields start from the list (or the suggestion) every time. */}
      {open && <ListForm list={list} initialName={initialName} onClose={onClose} onSaved={onSaved} nameRef={nameRef} />}
    </Dialog>
  )
}

function ListForm({ list, initialName, onClose, onSaved, nameRef }: Omit<ListFormDialogProps, 'open'> & { nameRef: RefObject<HTMLInputElement | null> }) {
  const { create, update } = useListMutations()
  const [name, setName] = useState(list?.name ?? initialName ?? '')
  const [description, setDescription] = useState(list?.description ?? '')
  const [isPublic, setIsPublic] = useState(list?.isPublic ?? false)
  const [errors, setErrors] = useState<ListFormErrors>({})
  const [failure, setFailure] = useState<string | null>(null)
  const descriptionId = useId()
  const saving = create.isPending || update.isPending
  // Synchronous lock: a second Enter/tap can arrive before the "saving" render, and must not create a second list.
  const inFlight = useRef(false)

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (inFlight.current) return
    const found = validateListInput(name, description)
    setErrors(found)
    if (found.name || found.description) return
    setFailure(null)
    inFlight.current = true
    const input = { ...toListInput(name, description), isPublic }
    const onError = (error: unknown) => {
      inFlight.current = false
      const refused = refusedFields(error)
      if (refused.length > 0) {
        setErrors({ ...(refused.includes('name') && { name: REFUSED_TEXT_COPY }), ...(refused.includes('description') && { description: REFUSED_TEXT_COPY }) })
        return
      }
      setFailure(
        error instanceof ApiError && error.status === 422
          ? `En fazla ${LIST_LIMITS.lists} liste oluşturabilirsin.`
          : error instanceof ApiError && error.status === 404
            ? 'Bu liste artık yok.'
            : 'Liste kaydedilemedi. Tekrar dene.',
      )
    }
    const onSuccess = (saved: ListSummary) => {
      onSaved?.(saved)
      onClose()
    }
    if (list) update.mutate({ id: list.id, input }, { onSuccess, onError })
    else create.mutate(input, { onSuccess, onError })
  }

  return (
    <form onSubmit={submit} noValidate className="space-y-5">
      <TextField
        ref={nameRef}
        label="Liste adı"
        value={name}
        onChange={(e) => setName(e.target.value)}
        maxLength={LIST_LIMITS.name}
        placeholder="Örn. Hafta sonu izleyeceklerim"
        autoComplete="off"
        error={errors.name}
      />
      <div className="flex flex-col gap-2">
        <label htmlFor={descriptionId} className="text-[13px] font-medium text-fg-muted">
          Açıklama <span className="font-normal text-fg-subtle">(isteğe bağlı)</span>
        </label>
        <textarea
          id={descriptionId}
          value={description}
          onChange={(e) => setDescription(e.target.value)}
          maxLength={LIST_LIMITS.description}
          rows={3}
          aria-invalid={Boolean(errors.description)}
          aria-describedby={`${descriptionId}-hint`}
          placeholder="Bu liste ne için?"
          className={cn(
            'w-full resize-none rounded-control border bg-surface/70 px-4 py-3 text-[15px] text-fg backdrop-blur-md placeholder:text-fg-subtle',
            'transition-[border-color,background-color] duration-(--motion-fast) ease-standard hover:border-line-strong focus:border-fg-muted focus:bg-surface focus:outline-none',
            errors.description ? 'border-dislike/70' : 'border-line',
          )}
        />
        <p id={`${descriptionId}-hint`} className={cn('text-[12.5px]', errors.description ? 'text-[#f08b8e] light:text-[#b42328]' : 'text-fg-subtle')}>
          {errors.description ?? `${description.trim().length} / ${LIST_LIMITS.description}`}
        </p>
      </div>
      <label className="flex cursor-pointer items-start gap-3 rounded-control border border-line bg-surface/50 px-4 py-3 hover:border-line-strong">
        <input
          type="checkbox"
          role="switch"
          checked={isPublic}
          onChange={(e) => setIsPublic(e.target.checked)}
          className="peer sr-only"
        />
        <span aria-hidden className="relative mt-0.5 h-6 w-10 shrink-0 rounded-full bg-line-strong transition-colors duration-(--motion-fast) peer-checked:bg-cream peer-focus-visible:outline-2 peer-focus-visible:outline-offset-2 peer-focus-visible:outline-fg after:absolute after:top-0.5 after:left-0.5 after:size-5 after:rounded-full after:bg-fg after:transition-transform after:duration-(--motion-fast) peer-checked:after:translate-x-4 peer-checked:after:bg-cream-fg" />
        <span className="min-w-0">
          <span className="block text-[14.5px] font-medium text-fg">Bağlantıyla paylaş</span>
          <span className="mt-0.5 block text-[12.5px] leading-snug text-fg-muted">
            {isPublic ? 'Bağlantıyı bilen herkes listeyi ve adını görebilir; yalnızca sen düzenleyebilirsin.' : 'Kapalıyken liste yalnızca sana görünür.'}
          </span>
        </span>
      </label>
      {failure && <FormAlert>{failure}</FormAlert>}
      <div className="flex flex-col-reverse gap-2.5 sm:flex-row sm:justify-end">
        <Button type="button" variant="ghost" onClick={onClose}>Vazgeç</Button>
        <Button type="submit" variant="primary" disabled={saving} aria-busy={saving || undefined}>
          {saving ? 'Kaydediliyor…' : list ? 'Kaydet' : 'Listeyi oluştur'}
        </Button>
      </div>
    </form>
  )
}
