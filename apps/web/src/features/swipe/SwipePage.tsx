import { useCallback, useLayoutEffect, useMemo, useRef, type CSSProperties } from 'react'
import { useAmbientColor } from '@/shared/lib/useAmbientColor'
import { SegmentedControl } from '@/shared/ui/SegmentedControl'
import { useSwipeKeyboard } from './hooks/useSwipeKeyboard'
import { useSwipeSession } from './hooks/useSwipeSession'
import type { SwipeDecision } from './model/deck'
import { swipeTypeOptions } from './model/type'
import type { SwipeCommand } from './model/keyboard'
import { CardStack } from './ui/CardStack'
import { DecisionNotice } from './ui/DecisionNotice'
import { DecisionStatus } from './ui/DecisionStatus'
import { FirstSummary } from './ui/FirstSummary'
import { KeyboardHints } from './ui/KeyboardHints'
import { RecentEvaluations } from './ui/RecentEvaluations'
import { EvaluationCount, SessionProgress } from './ui/SessionProgress'
import { SwipeActions } from './ui/SwipeActions'
import type { SwipeCardHandle } from './ui/SwipeCard'
import { SwipeBackdrop } from './ui/SwipeBackdrop'
import { SwipeGuide } from './ui/SwipeGuide'
import { StackEmpty, StackError, StackSkeleton } from './ui/SwipeStates'

const decisions: SwipeDecision[] = ['like', 'dislike', 'watched', 'watchlist']

/* Layout variables: card width fits the viewport height; fan offsets tighten on touch screens. */
const layoutVars =
  '[--promote:0] [--card-w:min(calc(100vw-2*var(--gutter)),calc((100dvh-var(--topbar-h)-17.5rem)*2/3))] [--fan-x:-7%] [--fan-r:-3deg] [--rest-rot:0deg] ' +
  'lg:[--card-w:min(27.5rem,calc((100dvh-var(--topbar-h)-20rem)*2/3))] lg:[--fan-x:-36%] lg:[--fan-r:-7deg] lg:[--rest-rot:-1.5deg]'

export function SwipePage() {
  const session = useSwipeSession()
  const rootRef = useRef<HTMLDivElement>(null)
  const topRef = useRef<SwipeCardHandle>(null)
  const top = session.deck[0]
  const current = top ?? session.exiting?.card
  const ambient = useAmbientColor(current?.media.backdropSmallUrl)

  /** Drag feedback is written to CSS variables so pointer moves never re-render React. */
  const setDragVars = useCallback((decision: SwipeDecision | null, strength: number) => {
    const node = rootRef.current
    if (!node) return
    node.style.setProperty('--promote', String(decision === 'watchlist' || decision === 'watched' ? strength * 0.6 : strength))
    for (const d of decisions) node.style.setProperty(`--armed-${d}`, d === decision ? String(strength) : '0')
    node.dataset.dragging = strength > 0 ? 'true' : 'false'
  }, [])

  // Reset before paint when a new card reaches the top, so it settles with a transition.
  useLayoutEffect(() => setDragVars(null, 0), [top?.media.id, setDragVars])

  const { decide, toggleWatchlist, watchlist } = session
  const commit = useCallback(
    (decision: SwipeDecision) => {
      if (!top) return
      if (decide(top, decision)) topRef.current?.exit(decision)
      else topRef.current?.springBack()
    },
    [top, decide],
  )

  // "Listeme ekle" adds and moves on through the shared pipeline; a card already in the watchlist keeps the remove toggle.
  const onCommand = useCallback(
    (command: SwipeCommand) => (command === 'watchlist' && top && watchlist[top.media.id] ? toggleWatchlist(top) : commit(command)),
    [top, watchlist, toggleWatchlist, commit],
  )

  const interactive = Boolean(top) && !session.summary
  useSwipeKeyboard(onCommand, interactive)

  const backdropItems = useMemo(
    () => [session.exiting?.card, ...session.deck.slice(0, 2)].flatMap((c) => (c ? [c.media] : [])),
    [session.exiting, session.deck],
  )

  const stack = session.status === 'loading' ? (
    <StackSkeleton />
  ) : session.status === 'error' || session.fetchFailed ? (
    <StackError onRetry={session.retry} />
  ) : session.summary ? (
    <FirstSummary sessionId={session.sessionId} liked={session.liked} decidedIds={session.decidedIds} onContinue={session.closeSummary} />
  ) : session.exhausted ? (
    <StackEmpty />
  ) : (
    <CardStack
      deck={session.deck}
      exiting={session.exiting?.card ?? null}
      topRef={topRef}
      onGesture={commit}
      onDrag={setDragVars}
      onExited={session.exited}
    />
  )

  return (
    <div
      ref={rootRef}
      className={`ambient-transition relative isolate -mt-(--topbar-h) flex h-dvh flex-col overflow-hidden pt-(--topbar-h) ${layoutVars}`}
      style={ambient ? ({ '--ambient': ambient } as CSSProperties) : undefined}
    >
      <SwipeBackdrop items={backdropItems} activeId={current?.media.id} />
      <p className="sr-only" aria-live="polite">
        {top ? `${top.media.title}, yüzde ${top.matchPercent} sana uygun` : ''}
      </p>

      <div className="grid min-h-0 flex-1 grid-cols-1 gap-6 px-(--gutter) pt-3 pb-5 lg:grid-cols-[minmax(15rem,21rem)_minmax(0,1fr)] lg:pt-10 xl:grid-cols-[minmax(16rem,22rem)_minmax(0,1fr)_minmax(15rem,18rem)]">
        {/* Left rail (desktop) */}
        <aside aria-label="Swipe ilerlemesi" className="relative z-40 hidden flex-col justify-between gap-8 lg:flex">
          <div>
            <p className="text-eyebrow font-medium text-fg-muted uppercase">Film Swipe</p>
            <h1 className="mt-4 font-display text-[clamp(1.92rem,2.56vw,2.56rem)] leading-[1.1] font-semibold text-fg">
              İyi filmler
              <br />
              <em className="whitespace-nowrap text-emphasis">doğru insanları bulur.</em>
            </h1>
            <p className="mt-5 max-w-[20rem] text-[16px] leading-snug text-fg-muted">
              Beğendiklerini sağa, beğenmediklerini sola, izlediklerini yukarı kaydır. Zevkini öğrendikçe sana daha iyi öneriler sunuyoruz.
            </p>
            <SegmentedControl className="mt-6 w-fit" label="İçerik türü" value={session.type} options={swipeTypeOptions} onChange={session.changeType} />
            <div className="mt-6">
              <SessionProgress evaluated={session.evaluated} confidence={session.confidence} />
            </div>
          </div>
          <RecentEvaluations items={session.recent} />
        </aside>

        {/* Centre: the deck */}
        <section aria-label="Film kartları" className="flex min-h-0 flex-col items-center justify-center gap-5 lg:justify-start lg:gap-6">
          <div className="flex w-(--card-w) items-center justify-between lg:hidden">
            <div>
              <p className="text-eyebrow font-medium text-fg-muted uppercase">Film Swipe</p>
              <SegmentedControl className="mt-2 w-fit" label="İçerik türü" value={session.type} options={swipeTypeOptions} onChange={session.changeType} />
            </div>
            <EvaluationCount value={session.evaluated} compact />
          </div>

          {stack}

          {session.notice && <div className="relative z-40 flex w-full justify-center"><DecisionNotice notice={session.notice} onDismiss={session.dismissNotice} /></div>}
          <div className={`relative z-40 w-full flex-col items-center gap-3 ${session.summary ? 'hidden' : 'flex'}`}>
            <DecisionStatus last={session.last} />
            <SwipeActions
              disabled={!interactive}
              inWatchlist={Boolean(top && session.watchlist[top.media.id])}
              onCommand={onCommand}
            />
          </div>
          <KeyboardHints />
        </section>

        <SwipeGuide onRefresh={session.refreshCandidates} refreshing={session.status === 'loading'} />
      </div>
    </div>
  )
}
