const API = 'http://localhost:5081/api/v1'
const login = async (email) => (await (await fetch(API + '/auth/login', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ email, password: 'Passw0rd!' }) })).json()).accessToken
const tokens = await Promise.all(Array.from({ length: 40 }, (_, i) => login(`perf-user-${10 + i}@example.com`)))
tokens.push(await login('perf-heavy@example.com'), await login('perf-mature@example.com'))
const id = (await (await fetch(API + '/catalog?pageSize=1')).json()).items[0].media.id
const mix = [
  ['GET', '/home'], ['GET', '/catalog?sort=Match'], ['GET', '/catalog?genre=drama&sort=Rating'], ['GET', '/search?q=silent'], ['GET', '/swipe?limit=10'],
  ['GET', `/media/${id}`], ['GET', `/media/${id}/similar`], ['GET', '/library?view=Watched'], ['GET', '/profile'],
  ['POST', '/recommendations/tonight', { mood: 'dark', type: 'All', time: 'Medium', round: 1 }],
]
for (const concurrency of [10, 25, 50]) {
  const total = 600; let next = 0; const lat = []; const errors = {}
  const t0 = performance.now()
  await Promise.all(Array.from({ length: concurrency }, async () => {
    while (next < total) {
      const n = next++; const [method, path, body] = mix[n % mix.length]; const token = tokens[n % tokens.length]
      const s = performance.now()
      const res = await fetch(API + path, { method, headers: { authorization: 'Bearer ' + token, ...(body ? { 'content-type': 'application/json' } : {}) }, body: body ? JSON.stringify(body) : undefined })
      await res.arrayBuffer(); lat.push(performance.now() - s)
      if (res.status >= 400) errors[res.status] = (errors[res.status] ?? 0) + 1
    }
  }))
  const secs = (performance.now() - t0) / 1000; lat.sort((a, b) => a - b)
  console.log(`concurrency ${concurrency}: ${total} req in ${secs.toFixed(1)}s → ${(total / secs).toFixed(0)} req/s | p50 ${lat[total / 2 | 0].toFixed(0)} ms p95 ${lat[total * 0.95 | 0].toFixed(0)} ms p99 ${lat[total * 0.99 | 0].toFixed(0)} ms | errors ${JSON.stringify(errors)}`)
}
