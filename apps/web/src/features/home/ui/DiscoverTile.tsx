import { ChevronRight } from 'lucide-react'
import { Link } from 'react-router'
import { Artwork } from '@/shared/ui/Artwork'
import type { DiscoveryTile } from '../model/discoveryTiles'

export function DiscoverTile({ tile }: { tile: DiscoveryTile }) {
  return (
    <Link
      to={tile.to}
      className="group relative flex aspect-[2.1] items-end overflow-hidden rounded-card border border-line bg-surface transition-[border-color] duration-(--motion-base) ease-standard hover:border-white/25"
    >
      <Artwork
        src={tile.imageUrl}
        alt=""
        className="absolute inset-0 size-full transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.05]"
      />
      <div className="absolute inset-0 bg-[linear-gradient(180deg,rgb(8_9_11/0.1)_0%,rgb(8_9_11/0.78)_100%)]" />
      <span className="relative flex w-full items-center justify-between gap-2 p-4 text-[15px] font-semibold text-media-fg">
        {tile.label}
        <ChevronRight
          aria-hidden
          className="size-4 shrink-0 text-media-muted transition-transform duration-(--motion-fast) ease-standard group-hover:translate-x-0.5 group-hover:text-media-fg"
        />
      </span>
    </Link>
  )
}
