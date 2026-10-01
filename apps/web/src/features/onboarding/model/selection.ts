/** Mirrors the API's OnboardingPreference. "None" = watched, no opinion. */
export type Preference = 'None' | 'Like' | 'Dislike' | 'Favorite'

/** Selected media ids (in pick order) mapped to the optional preference. */
export type Selection = ReadonlyMap<string, Preference>

export interface OnboardingSelection {
  mediaId: string
  preference: Preference
}

export const emptySelection: Selection = new Map()

export function toggleWatched(selection: Selection, mediaId: string): Selection {
  const next = new Map(selection)
  if (next.has(mediaId)) next.delete(mediaId)
  else next.set(mediaId, 'None')
  return next
}

/** Choosing the active preference again clears it back to "None". */
export function choosePreference(selection: Selection, mediaId: string, preference: Exclude<Preference, 'None'>): Selection {
  const current = selection.get(mediaId)
  if (current === undefined) return selection
  const next = new Map(selection)
  next.set(mediaId, current === preference ? 'None' : preference)
  return next
}

export function toRequest(selection: Selection): OnboardingSelection[] {
  return [...selection].map(([mediaId, preference]) => ({ mediaId, preference }))
}
