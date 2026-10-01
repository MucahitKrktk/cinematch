import { Plus } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Button } from '@/shared/ui/Button'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'
import { LIST_LIMITS } from './api/listsApi'
import { useLists } from './hooks/useLists'
import { exampleNames } from './model/lists'
import { ListCard } from './ui/ListCard'
import { ListFormDialog } from './ui/ListFormDialog'

const grid = 'grid grid-cols-1 gap-3.5 sm:grid-cols-2 lg:grid-cols-3 2xl:grid-cols-4'

/** "Listelerim": the viewer's own collections, most recently changed first. */
export function ListsPage() {
  const navigate = useNavigate()
  const query = useLists()
  const [form, setForm] = useState<{ name: string } | null>(null)
  const lists = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0
  const openCreate = (name = '') => setForm({ name })

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <header className="flex flex-wrap items-end justify-between gap-x-6 gap-y-5 animate-rise-in">
        <div>
          <p className="text-eyebrow font-medium text-fg-muted uppercase">Listelerim</p>
          <h1 className="mt-4 font-display text-display font-semibold text-fg">
            Kendi <em className="font-medium text-emphasis">koleksiyonların</em>
          </h1>
          <p className="mt-4 max-w-xl text-[16px] text-fg-muted">Bir ruh hali, bir yönetmen, bir hafta sonu planı — izlemek istediklerini kendi listelerinde topla.</p>
        </div>
        {total > 0 && (
          <Button variant="primary" onClick={() => openCreate()} disabled={total >= LIST_LIMITS.lists}>
            <Plus aria-hidden /> Yeni liste
          </Button>
        )}
      </header>

      <div className="mt-9">
        {query.isPending ? (
          <div className={grid} aria-busy="true" aria-label="Listeler yükleniyor">
            {Array.from({ length: 6 }, (_, i) => (
              <div key={i} className="overflow-hidden rounded-card border border-line">
                <Skeleton className="aspect-[2.2/1] rounded-none sm:aspect-[16/9]" />
                <div className="space-y-2 p-4"><Skeleton className="h-6 w-2/3" /><Skeleton className="h-3.5 w-1/2" /></div>
              </div>
            ))}
          </div>
        ) : query.isError && lists.length === 0 ? (
          <ErrorState title="Listelerin şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
        ) : lists.length === 0 ? (
          <FirstListInvite onCreate={openCreate} />
        ) : (
          <>
            <ul className={grid}>
              {lists.map((list, i) => (
                <li key={list.id} className="animate-rise-in" style={{ animationDelay: `calc(var(--motion-slow) * ${Math.min(i, 8) * 0.05})` }}>
                  <ListCard list={list} />
                </li>
              ))}
            </ul>
            <div className="mt-10 flex justify-center">
              {query.hasNextPage && (
                <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
                  {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
                </Button>
              )}
            </div>
          </>
        )}
      </div>

      <ListFormDialog
        open={form !== null}
        onClose={() => setForm(null)}
        initialName={form?.name ?? ''}
        onSaved={(list) => navigate(routes.list(list.id))}
      />
    </div>
  )
}

/** Empty state: one clear action, plus a few starting points that only prefill the name. */
function FirstListInvite({ onCreate }: { onCreate: (name?: string) => void }) {
  return (
    <section aria-labelledby="first-list" className="relative overflow-hidden rounded-card border border-dashed border-line-strong px-6 py-14 text-center sm:py-16">
      <div aria-hidden className="mx-auto flex w-fit items-end">
        {[-8, 0, 8].map((rotate, i) => (
          <span
            key={rotate}
            className="-mx-1.5 block aspect-[2/3] w-14 rounded-[8px] border border-line-strong bg-[radial-gradient(120%_90%_at_30%_20%,var(--surface-raised),var(--surface))] shadow-card sm:w-16"
            style={{ transform: `rotate(${rotate}deg) translateY(${i === 1 ? -6 : 0}px)` }}
          />
        ))}
      </div>
      <h2 id="first-list" className="mt-7 font-display text-[2rem] leading-tight font-semibold text-fg">İlk listeni oluştur</h2>
      <p className="mx-auto mt-2 max-w-md text-[14.5px] text-fg-muted">Listeler yalnızca senin. Yapımları film sayfalarındaki “Listeye ekle” ile toplarsın; izleme listen ayrı kalır.</p>
      <div className="mt-7">
        <Button variant="primary" onClick={() => onCreate()}>
          <Plus aria-hidden /> Liste oluştur
        </Button>
      </div>
      <div className="mt-6 flex flex-wrap justify-center gap-2" aria-label="Örnek liste adları">
        {exampleNames.map((name) => (
          <button
            key={name}
            type="button"
            onClick={() => onCreate(name)}
            className="h-8 rounded-full border border-line px-3.5 text-[13px] text-fg-muted transition-colors duration-(--motion-fast) hover:border-line-strong hover:text-fg"
          >
            {name}
          </button>
        ))}
      </div>
    </section>
  )
}
