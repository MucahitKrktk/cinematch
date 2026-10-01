import type { TonightDecision, TonightPick } from '../api/tonightApi'

/** Primary first; a viewer-promoted alternative takes its place without a new request. */
export function arrangePicks(decision: TonightDecision, selectedId: string | null): TonightPick[] {
  const picks = decision.primary ? [decision.primary, ...decision.alternatives] : []
  const selected = picks.find((p) => p.media.id === selectedId)
  return selected ? [selected, ...picks.filter((p) => p !== selected)] : picks
}

/** Writes a confirmed watchlist change into a cached decision. */
export function markWatchlist(decision: TonightDecision, mediaId: string, inWatchlist: boolean): TonightDecision {
  const patch = (pick: TonightPick): TonightPick => (pick.media.id === mediaId ? { ...pick, inWatchlist } : pick)
  return { ...decision, primary: decision.primary && patch(decision.primary), alternatives: decision.alternatives.map(patch) }
}
