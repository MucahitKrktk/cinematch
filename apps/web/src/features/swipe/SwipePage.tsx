import { useCallback, useLayoutEffect, useMemo, useRef } from 'react'
import { Menu } from '@/shared/ui/Menu'
import { SegmentedControl } from '@/shared/ui/SegmentedControl'
import { useSwipeKeyboard } from './hooks/useSwipeKeyboard'
import { useSwipeSession } from './hooks/useSwipeSession'
import type { SwipeDecision } from './model/deck'
import { formatCount } from './model/count'
import { decisionLook } from './model/look'
import { swipeTypeOptions } from './model/type'
import { CardStack } from './ui/CardStack'
import { DecisionNotice } from './ui/DecisionNotice'
import { DecisionStatus } from './ui/DecisionStatus'
import { FirstSummary } from './ui/FirstSummary'
import { KeyboardHints } from './ui/KeyboardHints'
import { RecentEvaluations } from './ui/RecentEvaluations'
import { SessionProgress } from './ui/SessionProgress'
import type { SwipeCardHandle } from './ui/SwipeCard'
import { SwipeBackdrop } from './ui/SwipeBackdrop'
import { SwipeGuide } from './ui/SwipeGuide'
import { StackEmpty, StackError, StackSkeleton } from './ui/SwipeStates'

/** The same answers without a gesture, in the card's menu. */
const menuDecisions: SwipeDecision[] = ['like', 'dislike', 'watchlist']

/* Layout variables: card width fits the viewport height; fan offsets tighten on touch screens. */
const layoutVars =
  '[--promote:0] [--card-ar:0.67] [--card-w:min(calc(100vw-2*var(--gutter)),calc((100dvh-var(--topbar-h)-var(--tabbar-h)-8.5rem)*0.67))] [--fan-x:-7%] [--fan-r:-3deg] [--rest-rot:0deg] ' +
  'lg:[--card-ar:calc(2/3)] lg:[--card-w:min(30rem,calc((100dvh-var(--topbar-h)-10.5rem)*2/3))] lg:[--fan-x:-36%] lg:[--fan-r:-7deg] lg:[--rest-rot:-1.5deg]'

export function SwipePage() {
  const session = useSwipeSession()
  const rootRef = useRef<HTMLDivElement>(null)
  const topRef = useRef<SwipeCardHandle>(null)
  const top = session.deck[0]
  const current = top ?? session.exiting?.card

  /** Drag feedback is written to CSS variables so pointer moves never re-render React. */
  const setDragVars = useCallback((decision: SwipeDecision | null, strength: number) => {
    const node = rootRef.current
    if (!node) return
    node.style.setProperty('--promote', String(decision === 'watchlist' || decision === 'watched' ? strength * 0.6 : strength))
    node.dataset.dragging = strength > 0 ? 'true' : 'false'
  }, [])

  // Reset before paint when a new card reaches the top, so it settles with a transition.
  useLayoutEffect(() => setDragVars(null, 0), [top?.media.id, setDragVars])

  const { decide } = session
  const commit = useCallback(
    (decision: SwipeDecision) => {
      if (!top) return
      if (decide(top, decision)) topRef.current?.exit(decision)
      else topRef.current?.springBack()
    },
    [top, decide],
  )

  const interactive = Boolean(top) && !session.summary
  useSwipeKeyboard(commit, interactive)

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
      onWatched={() => commit('watched')}
    />
  )

  return (
    <div
      ref={rootRef}
      data-theme="dark"
      className={`group/swipe relative isolate -mt-(--topbar-h) flex h-dvh flex-col overflow-hidden bg-canvas pt-(--topbar-h) pb-(--tabbar-h) ${layoutVars}`}
    >
      <SwipeBackdrop items={backdropItems} activeId={current?.media.id} />
      <p className="sr-only" aria-live="polite">
        {top ? `${top.media.title}, yüzde ${top.matchPercent} sana uygun` : ''}
      </p>

      <div className="grid min-h-0 flex-1 grid-cols-1 gap-6 px-(--gutter) pt-1 pb-5 lg:grid-cols-[minmax(15rem,21rem)_minmax(0,1fr)] lg:pt-6 xl:grid-cols-[minmax(16rem,22rem)_minmax(0,1fr)_minmax(15rem,18rem)]">
        {/* Left rail (desktop) */}
        <aside aria-label="Kaydırma ilerlemesi" className="relative z-40 hidden flex-col justify-between gap-8 lg:flex">
          <div>
            <h1 className="text-display font-bold text-fg">Kaydır</h1>
            <p className="mt-4 max-w-[20rem] text-[17px] leading-snug text-fg-muted">
              Bu tarz filmler sana göre mi? Her cevabında seni biraz daha tanıyor, sana uyanları öne alıyoruz.
            </p>
            <SegmentedControl className="mt-6 w-fit" label="İçerik türü" value={session.type} options={swipeTypeOptions} onChange={session.changeType} />
            <div className="mt-6">
              <SessionProgress evaluated={session.evaluated} confidence={session.confidence} />
            </div>
          </div>
          <RecentEvaluations items={session.recent} />
        </aside>

        {/* Centre: the deck */}
        <section aria-label="Film kartları" className="flex min-h-0 flex-col items-center justify-center gap-3 lg:justify-start lg:gap-6">
          <div className="flex w-(--card-w) items-center justify-between lg:hidden">
            <SegmentedControl className="w-fit" label="İçerik türü" value={session.type} options={swipeTypeOptions} onChange={session.changeType} />
            <p className="text-[13.5px] text-fg-muted">
              <span className="font-semibold text-fg tabular-nums">{formatCount(session.evaluated)}</span> kaydırma
            </p>
          </div>

          <div className="relative">
            {stack}
            {/* Stays put while cards come and go, so the keyboard focus on it does too. */}
            {interactive && (
              <div className="absolute top-4 left-4 z-40 transition-opacity duration-(--motion-fast) group-data-[dragging=true]/swipe:pointer-events-none group-data-[dragging=true]/swipe:opacity-0">
                <Menu
                  label="Kaydırmadan karar ver"
                  align="start"
                  className="glass-piece size-11 text-media-fg hover:bg-white/20"
                  items={menuDecisions.map((d) => ({ label: decisionLook[d].label, Icon: decisionLook[d].Icon, onSelect: () => commit(d) }))}
                />
              </div>
            )}
          </div>

          {session.notice && <div className="relative z-40 flex w-full justify-center"><DecisionNotice notice={session.notice} onDismiss={session.dismissNotice} /></div>}
          <div className={`relative z-40 w-full flex-col items-center gap-3 ${session.summary ? 'hidden' : 'flex'}`}>
            <DecisionStatus last={session.last} onLove={session.toggleLoved} />
          </div>
          <KeyboardHints />
        </section>

        <SwipeGuide onRefresh={session.refreshCandidates} refreshing={session.status === 'loading'} />
      </div>
    </div>
  )
}
