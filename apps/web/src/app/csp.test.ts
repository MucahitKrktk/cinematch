import { describe, expect, it } from 'vitest'
import html from '../../index.html?raw'
import csp from '../../nginx-security-headers.conf?raw'

const sha256 = async (text: string) => {
  const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text)))
  return btoa(String.fromCharCode(...digest))
}

describe('production Content-Security-Policy', () => {
  it('allows exactly the inline scripts in index.html', async () => {
    const inline = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)].map((m) => m[1] ?? '')

    expect(inline.length).toBeGreaterThan(0)
    for (const body of inline) expect(csp).toContain(`'sha256-${await sha256(body)}'`)
  })
})
