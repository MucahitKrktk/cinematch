import { Link } from 'react-router'
import { moods } from '@/entities/mood/moods'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'

export function MoodChips() {
  return (
    <nav aria-label="Ruh haline göre keşfet" className="flex flex-wrap items-center gap-2">
      <span className="mr-2 text-[13px] text-media-muted">Ruh Haline Göre:</span>
      {moods.map((mood) => (
        <Link
          key={mood.key}
          to={routes.discoverBy({ mood: mood.key })}
          className={buttonVariants({ variant: 'chip', size: 'sm', className: 'px-[1.1rem]' })}
        >
          {mood.label}
        </Link>
      ))}
    </nav>
  )
}
