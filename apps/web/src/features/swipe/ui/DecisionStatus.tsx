import type { DeckState, SwipeDecision } from '../model/deck'
import { decisionLook } from '../model/look'

const directions: SwipeDecision[] = ['like', 'dislike', 'watched']
const tone: Record<SwipeDecision, string> = { like: 'text-like', dislike: 'text-dislike', watched: 'text-star', watchlist: 'text-watchlist' }

/**
 * One line between the card and the buttons: how to start, then what the last decision did. While dragging it says what letting go
 * will do; that part follows the page's `--armed-*` variables, so pointer moves never re-render React.
 */
export function DecisionStatus({ last }: { last: DeckState['last'] }) {
  const look = last && decisionLook[last.decision]
  return (
    <div className="relative grid h-5 w-full max-w-md place-items-center text-[13.5px] text-fg-muted">
      <p
        role="status"
        className="flex max-w-full min-w-0 items-center gap-1.5 opacity-[calc(1-10*(var(--armed-like,0)+var(--armed-dislike,0)+var(--armed-watched,0)))]"
      >
        {last && look ? (
          <>
            <look.Icon aria-hidden className={`size-4 shrink-0 ${tone[last.decision]}`} />
            <span className="truncate text-fg">{last.title}</span>
            <span className="shrink-0">{look.done}</span>
          </>
        ) : (
          'Kartı bir yöne kaydır ya da aşağıdan seç'
        )}
      </p>
      {directions.map((d) => (
        <p key={d} aria-hidden className="absolute whitespace-nowrap text-fg" style={{ opacity: `calc(10 * var(--armed-${d}, 0) - 1)` }}>
          {decisionLook[d].outcome}
        </p>
      ))}
    </div>
  )
}
