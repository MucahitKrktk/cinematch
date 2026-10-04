import { describe, expect, it } from 'vitest'
import { isValidElement, type ReactElement, type ReactNode } from 'react'
import { countFontPx, formatCount } from '../model/count'
import { EvaluationCount } from './SessionProgress'

const render = (value: number, compact = false) => EvaluationCount({ value, compact }) as ReactElement<{ children: ReactNode[]; className: string }>
const parts = (value: number, compact = false) => render(value, compact).props.children as ReactElement<{ children?: ReactNode; className?: string; style?: { fontSize: number } }>[]

/** The circle is decoration around a plain count: nothing in it can read as a goal, a percentage or progress. */
describe('EvaluationCount', () => {
  it('shows the total with the small "değerlendirme" label, grouped, with no "/N"', () => {
    for (const value of [0, 6, 20, 21, 137, 1234, 123456]) {
      const [, number, label] = parts(value)
      expect(number?.props.children).toBe(formatCount(value))
      expect(label?.props.children).toBe('değerlendirme')
    }
    expect(formatCount(1234)).toBe('1.234')
    expect(JSON.stringify(render(1234))).not.toMatch(/progressbar|aria-valuenow|strokeDash|"svg"/)
    expect(JSON.stringify(parts(1234).slice(1))).not.toMatch(/\/\s*\d/) // the visible text has no "/N" (class names like border-like/70 are not text)
  })

  it('has a thin green decorative circle that is identical for every count (it never fills, resets or changes)', () => {
    const [ringA] = parts(0)
    const [ringB] = parts(7)
    const [ringC] = parts(98765)
    expect(isValidElement(ringA)).toBe(true)
    expect(ringA?.props.className).toContain('rounded-full')
    expect(ringA?.props.className).toContain('border-like')
    expect(ringA?.props).toHaveProperty('aria-hidden', true)
    expect(JSON.stringify(ringA)).toBe(JSON.stringify(ringB))
    expect(JSON.stringify(ringA)).toBe(JSON.stringify(ringC))
    expect(ringA?.props).not.toHaveProperty('style') // nothing animated or proportional
  })

  it('is not a progressbar, and the compact (phone) form follows the same principle in a smaller circle', () => {
    const full = render(25)
    const compact = render(25, true)
    expect(full.props).not.toHaveProperty('role')
    expect(compact.props).not.toHaveProperty('role')
    expect(full.props.className).toContain('size-20')
    expect(compact.props.className).toContain('size-[4.25rem]')
    expect(parts(25, true)[0]?.props.className).toBe(parts(25)[0]?.props.className) // the same ring
  })

  it('keeps the text inside the circle: the number shrinks as it grows, in both sizes', () => {
    for (const compact of [false, true]) {
      const sizes = [0, 25, 999, 1234, 12345, 123456, 1234567, 12345678].map((v) => countFontPx(formatCount(v), compact))
      expect(sizes).toEqual([...sizes].sort((a, b) => b - a)) // never grows with the count
      expect(sizes[0]).toBeGreaterThan(sizes.at(-1) ?? 0)
      expect(Math.min(...sizes)).toBeGreaterThanOrEqual(9)
    }
    expect(countFontPx(formatCount(25), false)).toBe(24)
    expect(countFontPx(formatCount(1234), false)).toBeLessThan(countFontPx(formatCount(999), false))
    expect(countFontPx(formatCount(1234), true)).toBeLessThan(countFontPx(formatCount(999), true))
    expect(parts(1234)[1]?.props.style?.fontSize).toBe(countFontPx('1.234', false))
  })

  it('counts without limit (the count is only formatted, never capped)', () => {
    expect(formatCount(20)).toBe('20')
    expect(formatCount(21)).toBe('21')
    expect(formatCount(1_000_000)).toBe('1.000.000')
    expect(formatCount(-3)).toBe('0')
  })
})
