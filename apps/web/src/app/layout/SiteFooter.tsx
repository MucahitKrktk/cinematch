import { Link } from 'react-router'
import { ThemeToggle } from '@/features/theme/ThemeToggle'
import { routes } from '@/shared/config/routes'

/** Global attribution. TMDB requires crediting it without implying endorsement. */
export function SiteFooter() {
  return (
    <footer className="border-t border-line px-(--gutter) pt-8 pb-[calc(2rem+var(--tabbar-h))] text-[12.5px] text-fg-subtle">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex flex-wrap items-center gap-x-5 gap-y-2">
          <p>© {new Date().getFullYear()} CineMatch</p>
          <nav aria-label="Yasal" className="flex gap-5">
            <Link to={routes.privacy} className="rounded transition-colors duration-(--motion-fast) hover:text-fg-muted">Gizlilik</Link>
            <Link to={routes.terms} className="rounded transition-colors duration-(--motion-fast) hover:text-fg-muted">Koşullar</Link>
          </nav>
          <ThemeToggle />
        </div>
        <a
          href="https://www.themoviedb.org/"
          target="_blank"
          rel="noreferrer"
          className="flex items-center gap-3 rounded transition-colors duration-(--motion-fast) hover:text-fg-muted"
        >
          <img src="/tmdb-logo.svg" alt="The Movie Database (TMDB)" className="h-2.5 w-auto opacity-80" loading="lazy" />
          <span className="max-w-[34rem]">
            Film ve dizi verileri ile görseller TMDB’den alınır. Bu ürün TMDB API’sini kullanır ancak TMDB tarafından
            desteklenmez veya onaylanmaz.
          </span>
        </a>
      </div>
    </footer>
  )
}
