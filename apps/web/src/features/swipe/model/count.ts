const number = new Intl.NumberFormat('tr-TR')

/** The number of answers, grouped and never negative; no limit and no "/N". */
export const formatCount = (value: number) => number.format(Math.max(0, Math.floor(value)))
