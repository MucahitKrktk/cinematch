import { ArrowUpRight } from 'lucide-react'
import { formatRating, formatRuntime } from '@/entities/media/format'
import type { MediaDetail } from '../api/mediaDetailApi'
import { countryNames, externalLinks, formatVotes, languageName, releaseDateLabel, statusLabel } from '../model/format'
import { DetailSection } from './DetailSection'

/** Secondary metadata as a compact definition list, never a table. */
export function FactsSection({ detail }: { detail: MediaDetail }) {
  const facts = [
    ['Orijinal ad', detail.originalTitle],
    ['Yayın tarihi', releaseDateLabel(detail.releaseDate) ?? detail.year?.toString()],
    ['Süre', formatRuntime(detail.runtimeMinutes)],
    ['Dil', languageName(detail.originalLanguage)],
    ['Ülke', countryNames(detail.countries).join(', ') || null],
    ['Durum', statusLabel(detail.status)],
    ['Puan', detail.rating ? `${formatRating(detail.rating.value)} ${detail.rating.source}${detail.voteCount ? ` · ${formatVotes(detail.voteCount)}` : ''}` : null],
  ].filter((fact): fact is [string, string] => Boolean(fact[1]))
  const links = externalLinks(detail.externalIds)

  return (
    <DetailSection id="detail-facts" title="Detaylar">
      <dl className="grid grid-cols-2 gap-x-6 gap-y-5 sm:grid-cols-3">
        {facts.map(([label, value]) => (
          <div key={label} className="min-w-0">
            <dt className="text-[11.5px] font-medium tracking-[0.12em] text-fg-subtle uppercase">{label}</dt>
            <dd className="mt-1.5 text-[15px] text-fg">{value}</dd>
          </div>
        ))}
      </dl>
      {links.length > 0 && (
        <div className="mt-6 flex flex-wrap gap-4 text-[13.5px]">
          {links.map((link) => (
            <a key={link.label} href={link.href} target="_blank" rel="noreferrer" className="inline-flex items-center gap-1 text-fg-muted underline-offset-4 hover:text-fg hover:underline">
              {link.label}
              <ArrowUpRight aria-hidden className="size-3.5" />
              <span className="sr-only">(yeni sekmede açılır)</span>
            </a>
          ))}
        </div>
      )}
    </DetailSection>
  )
}
