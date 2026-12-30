import { Plus } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { routes } from '@/shared/config/routes'
import { ScrollRow } from '@/shared/ui/ScrollRow'
import { SectionLink } from '@/shared/ui/SectionHeader'
import { useLists } from '../hooks/useLists'
import { countLabel } from '../model/lists'
import { ListCover } from './ListCard'
import { ListFormDialog } from './ListFormDialog'

/** The member's own lists as folders at the top of Listem, with "Yeni liste" first. */
export function ListFolders() {
  const navigate = useNavigate()
  const query = useLists()
  const [creating, setCreating] = useState(false)
  const lists = query.data?.pages.flatMap((p) => p.items) ?? []

  return (
    <section aria-label="Listelerin">
      <ScrollRow label="Listelerin" className="auto-cols-[9rem] sm:auto-cols-[11rem]">
        <div role="listitem">
          <button type="button" onClick={() => setCreating(true)} className="group block w-full text-left">
            <span className="grid aspect-[1.55] w-full place-items-center rounded-[20px] bg-overlay-active shadow-[inset_0_0_0_1px_var(--line-strong)] transition-colors duration-(--motion-fast) group-hover:bg-overlay-hover">
              <Plus aria-hidden className="size-6 text-fg" />
            </span>
            <span className="mt-2 block text-[15px] font-semibold text-fg">Yeni liste</span>
          </button>
        </div>
        {lists.slice(0, 12).map((list) => (
          <div role="listitem" key={list.id}>
            <Link to={routes.list(list.id)} className="block">
              <ListCover posters={list.previewPosters} className="aspect-[1.55] w-full overflow-hidden rounded-[20px]" />
              <span className="mt-2 block truncate text-[15px] font-semibold text-fg">{list.name}</span>
              <span className="block text-[13.5px] text-fg-muted">{countLabel(list.itemCount)}</span>
            </Link>
          </div>
        ))}
      </ScrollRow>
      {lists.length > 5 && (
        <div className="mt-3">
          <SectionLink to={routes.lists}>Tüm listelerin</SectionLink>
        </div>
      )}
      <ListFormDialog open={creating} onClose={() => setCreating(false)} onSaved={(list) => navigate(routes.list(list.id))} />
    </section>
  )
}
