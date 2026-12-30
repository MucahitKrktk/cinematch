import { Link } from 'react-router'
import type { MediaSummary } from '@/entities/media/model'
import { Artwork } from '@/shared/ui/Artwork'
import type { Taste } from '../api/profileApi'
import { packSpheres, SPHERES_WIDTH, sphereSizes } from '../model/spheres'

const pct = (value: number, of: number) => `${(value / of) * 100}%`

/** The favourite genres as balls of glass, each holding a still and as big as the genre weighs in the taste. */
export function GenreSpheres({ genres, stills }: { genres: Taste['topGenres']; stills: readonly MediaSummary[] }) {
  const { spheres, height } = packSpheres(sphereSizes(genres.map((g) => g.share)))
  const used = new Set<string>()
  const pictureOf = (genre: string) => {
    const free = stills.filter((m) => !used.has(m.id))
    const media = free.find((m) => m.genres.includes(genre)) ?? free[0] ?? stills.find((m) => m.genres.includes(genre))
    if (media) used.add(media.id)
    return media?.backdropSmallUrl ?? media?.posterSmallUrl
  }

  return (
    <ul aria-label="Öne çıkan türlerin" data-theme="dark" className="@container relative mx-auto w-full" style={{ aspectRatio: `${SPHERES_WIDTH} / ${height}` }}>
      {genres.map((genre, i) => {
        const s = spheres[i]
        if (!s) return null
        return (
          <li
            key={genre.slug}
            className="absolute -translate-1/2"
            style={{ left: pct(s.x, SPHERES_WIDTH), top: pct(s.y, height), width: pct(s.d, SPHERES_WIDTH), aspectRatio: '1' }}
          >
            <Link
              to={`/discover?genre=${genre.slug}`}
              aria-label={`${genre.name} yapımlarını keşfet`}
              className="group relative isolate grid size-full place-items-center overflow-hidden rounded-full bg-surface shadow-[0_14px_30px_rgb(0_0_0/0.35)] transition-transform duration-(--motion-base) ease-standard hover:scale-[1.03]"
            >
              <Artwork src={pictureOf(genre.name)} alt="" className="absolute inset-0 -z-10 size-full scale-110" />
              {/* The curve of the ball: dark towards the edge, light from the upper left. */}
              <span aria-hidden className="absolute inset-0 -z-10 bg-[radial-gradient(circle_at_45%_42%,rgb(0_0_0/0.28)_0%,rgb(0_0_0/0.24)_44%,rgb(0_0_0/0.6)_64%,rgb(255_255_255/0.35)_72%)]" />
              <span aria-hidden className="absolute inset-0 -z-10 bg-[radial-gradient(circle_at_26%_14%,rgb(255_255_255/0.55),transparent_30%)]" />
              <span
                className="max-w-full truncate px-[9%] font-bold tracking-[-0.02em] text-white [text-shadow:0_1px_10px_rgb(0_0_0/0.6)]"
                style={{ fontSize: `max(12px, ${((Math.min(s.d * 0.135, 25) / SPHERES_WIDTH) * 100).toFixed(2)}cqw)` }}
              >
                {genre.name}
              </span>
            </Link>
          </li>
        )
      })}
    </ul>
  )
}
