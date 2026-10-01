import { skipToken, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useViewerKey } from '@/features/auth/model/useSession'
import { decideTonight, tonightQueryKeys } from '../api/tonightApi'
import { toSearchParams, type CompleteChoices } from '../model/choices'

interface Session {
  key: string
  round: number
  /** Everything shown in this decision session; the server never shows it again. */
  shown: string[]
}

/**
 * One decision session per set of choices. "Başka Bir Şey Seç" asks the server for the next best decision with
 * every shown title excluded; the server caps the rounds (`canReroll`). Decisions never refetch on their own,
 * so a result cannot change under the viewer.
 */
export function useTonightDecision(choices: CompleteChoices | null) {
  const viewer = useViewerKey()
  const key = choices ? toSearchParams(choices).toString() : ''
  const [stored, setSession] = useState<Session>({ key, round: 1, shown: [] })
  const session = stored.key === key ? stored : { key, round: 1, shown: [] }

  const query = useQuery({
    queryKey: tonightQueryKeys.decision(viewer, key, session.round, session.shown),
    queryFn: choices ? ({ signal }) => decideTonight(choices, session.shown, session.round, signal) : skipToken,
    staleTime: Infinity,
    refetchOnWindowFocus: false,
    // Keep the current decision on screen while the next one loads (same choices only).
    placeholderData: (previous, previousQuery) => (previousQuery?.queryKey[2] === key ? previous : undefined),
  })

  const reroll = () => {
    const data = query.data
    if (!data?.canReroll || !data.primary || query.isPlaceholderData) return
    const ids = [data.primary, ...data.alternatives].map((p) => p.media.id)
    setSession({ key, round: session.round + 1, shown: [...session.shown, ...ids] })
  }

  return { ...query, reroll, rerolling: query.isPlaceholderData }
}
