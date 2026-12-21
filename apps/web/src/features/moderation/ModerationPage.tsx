import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Flag, ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import { useViewerKey } from '@/features/auth/model/useSession'
import { ApiError } from '@/shared/api/httpClient'
import { timeAgo } from '@/shared/lib/relativeTime'
import { Button } from '@/shared/ui/Button'
import { Dialog } from '@/shared/ui/Dialog'
import { ErrorState } from '@/shared/ui/ErrorState'
import { SegmentedControl } from '@/shared/ui/SegmentedControl'
import { Skeleton } from '@/shared/ui/Skeleton'
import { fetchQueue, moderate, moderationKeys, type ModerationAction, type ModerationItem, type ModerationView } from './moderationApi'

const reasonLabels: Record<ModerationItem['reports'][number]['reason'], string> = {
  Spam: 'Spam veya reklam',
  Abuse: 'Hakaret ya da taciz',
  Spoiler: 'İşaretlenmemiş spoiler',
  Other: 'Diğer',
}

const views = [
  { value: 'Open', label: 'Bekleyenler' },
  { value: 'Removed', label: 'Kaldırılanlar' },
] as const

const isForbidden = (error: unknown) => error instanceof ApiError && error.status === 403

/** Reported reviews and members, for moderators. The API decides who is one; anyone else sees a short refusal here. */
export function ModerationPage() {
  const viewer = useViewerKey()
  const [view, setView] = useState<ModerationView>('Open')
  const query = useQuery({
    queryKey: moderationKeys.queue(viewer, view),
    queryFn: ({ signal }) => fetchQueue(view, signal),
    retry: (count, error) => !isForbidden(error) && count < 2,
    staleTime: 0,
  })

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <header className="animate-rise-in">
        <p className="text-eyebrow font-medium text-fg-muted uppercase">Moderasyon</p>
        <h1 className="mt-4 font-display text-display font-semibold text-fg">
          Bekleyen <em className="font-medium text-emphasis">şikâyetler</em>
        </h1>
        <p className="mt-4 max-w-xl text-[16px] text-fg-muted">Şikâyetler 24 saat içinde sonuçlandırılmalı. Kaldırdığın her şeyi geri alabilirsin.</p>
      </header>

      {isForbidden(query.error) ? (
        <p className="mt-9 max-w-3xl rounded-card border border-dashed border-line-strong px-6 py-12 text-center text-[14.5px] text-fg-muted">Bu sayfa yalnızca moderatörlere açık.</p>
      ) : (
        <div className="mt-9 max-w-3xl">
          <SegmentedControl label="Görünüm" value={view} options={views} onChange={setView} className="w-fit" />
          <div className="mt-6">
            {query.isPending ? (
              <div className="space-y-3" aria-busy="true" aria-label="Yükleniyor">{[0, 1, 2].map((i) => <Skeleton key={i} className="h-40" />)}</div>
            ) : query.isError ? (
              <ErrorState title="Şikâyetler şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
            ) : query.data.items.length === 0 ? (
              <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
                <ShieldCheck aria-hidden className="size-7 text-fg-subtle" strokeWidth={1.5} />
                <p className="mt-5 font-display text-[1.8rem] leading-tight font-semibold text-fg">
                  {view === 'Open' ? 'Bekleyen şikâyet yok.' : 'Kaldırılmış bir şey yok.'}
                </p>
              </div>
            ) : (
              <>
                <ul className="space-y-4">{query.data.items.map((item) => <QueueItem key={`${item.target}-${item.id}`} item={item} />)}</ul>
                {query.data.hasMore && <p className="mt-6 text-[13.5px] text-fg-muted">Daha fazlası var; bunları sonuçlandırdıkça görünür.</p>}
              </>
            )}
          </div>
        </div>
      )}
    </div>
  )
}

function QueueItem({ item }: { item: ModerationItem }) {
  const queryClient = useQueryClient()
  const [suspending, setSuspending] = useState(false)
  const act = useMutation({
    mutationFn: ({ target, id, action }: { target: ModerationItem['target']; id: string; action: ModerationAction }) => moderate(target, id, action),
    onSuccess: () => {
      setSuspending(false)
      return queryClient.invalidateQueries({ queryKey: moderationKeys.all })
    },
  })
  const run = (action: ModerationAction) => act.mutate({ target: item.target, id: item.id, action })
  const secondary = 'border-line-strong bg-surface text-fg'

  return (
    <li className="rounded-card border border-line bg-surface/50 p-5" data-testid="moderation-item">
      <p className="text-[12.5px] text-fg-subtle">{item.target === 'Review' ? `Yorum · ${item.mediaTitle ?? ''}` : 'Üye'}</p>
      <p className="mt-1 text-[15px] font-medium break-words text-fg">
        {item.memberName}
        {item.memberSuspended && <span className="ml-2 rounded-full border border-line-strong px-2 py-0.5 text-[11.5px] font-normal text-fg-muted">Askıda</span>}
      </p>
      {item.body && <p className="mt-3 text-[14.5px] leading-relaxed break-words whitespace-pre-line text-fg/90">{item.body}</p>}

      {item.reports.length > 0 && (
        <ul className="mt-4 space-y-2 border-t border-line pt-4">
          {item.reports.map((report, i) => (
            <li key={i} className="flex gap-2.5 text-[13.5px] text-fg-muted">
              <Flag aria-hidden className="mt-0.5 size-3.5 shrink-0" />
              <span className="min-w-0 break-words">
                <span className="text-fg">{reasonLabels[report.reason]}</span> · {timeAgo(report.createdAtUtc)}
                {report.note && <span className="block">“{report.note}”</span>}
                {report.listName && <span className="block">Liste: {report.listName}{report.listDescription && ` — ${report.listDescription}`}</span>}
              </span>
            </li>
          ))}
        </ul>
      )}

      <div className="mt-5 flex flex-wrap gap-2.5">
        {item.isRemoved ? (
          <Button size="sm" variant="secondary" className={secondary} disabled={act.isPending} onClick={() => run('Restore')}>Geri al</Button>
        ) : (
          <>
            {item.target === 'Review' && <Button size="sm" variant="primary" disabled={act.isPending} onClick={() => run('Remove')}>Yorumu kaldır</Button>}
            {!item.memberSuspended && (
              <Button size="sm" variant={item.target === 'Member' ? 'primary' : 'secondary'} className={item.target === 'Member' ? undefined : secondary} disabled={act.isPending} onClick={() => setSuspending(true)}>
                Üyeyi askıya al
              </Button>
            )}
            <Button size="sm" variant="ghost" disabled={act.isPending} onClick={() => run('Dismiss')}>Sorun yok</Button>
          </>
        )}
      </div>
      {act.isError && !suspending && <ActionError error={act.error} />}

      <Dialog
        open={suspending}
        onClose={() => setSuspending(false)}
        title={`${item.memberName} askıya alınsın mı?`}
        description="Üye giriş yapamaz; yorumları, profili ve paylaştığı listeler herkese kapanır. İstediğinde geri alabilirsin."
      >
        {act.isError && <ActionError error={act.error} />}
        <div className="mt-5 flex justify-end gap-2.5">
          <Button variant="ghost" disabled={act.isPending} onClick={() => setSuspending(false)}>Vazgeç</Button>
          <Button variant="primary" disabled={act.isPending} onClick={() => act.mutate({ target: 'Member', id: item.memberId, action: 'Remove' })}>
            {act.isPending ? 'Kaydediliyor…' : 'Askıya al'}
          </Button>
        </div>
      </Dialog>
    </li>
  )
}

function ActionError({ error }: { error: unknown }) {
  return (
    <p role="alert" className="mt-3 text-[13px] text-[#f08b8e] light:text-[#b42328]">
      {error instanceof ApiError && error.status === 422 ? 'Bir moderatör askıya alınamaz.' : error instanceof ApiError && error.status === 404 ? 'Bu içerik artık yok.' : 'Kaydedilemedi. Tekrar dene.'}
    </p>
  )
}
