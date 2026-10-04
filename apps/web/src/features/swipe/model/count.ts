const number = new Intl.NumberFormat('tr-TR')

/** The evaluation count as shown: grouped like every number in the app ("1.234"). */
export const formatCount = (value: number) => number.format(Math.max(0, Math.floor(value)))

/**
 * Font size (px) that keeps the number inside the decorative circle: it shrinks as the number grows
 * ("25" is large, "1.234" smaller, a six-figure count smaller still) and never grows beyond the base size.
 */
export function countFontPx(text: string, compact: boolean): number {
  const steps = compact ? [17, 17, 17, 17, 14, 12, 10.5, 9] : [24, 24, 24, 22, 17, 15, 13, 11] // by length 1…8+
  return steps[Math.min(Math.max(text.length, 1), steps.length) - 1] ?? 9
}
