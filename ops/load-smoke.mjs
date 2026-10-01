// Load smoke against a running stack (staging or the disposable one from ops/stack.sh): a mixed, authenticated read/write
// workload through the real web proxy. Fails (exit 1) on any 5xx or if p95 exceeds the budget. Not a benchmark — see
// apps/api/tests/perf for the 12k-title measurements.
//
//   BASE=http://localhost:8088 HEALTH=http://127.0.0.1:5080/health node ops/load-smoke.mjs
const BASE = process.env.BASE ?? 'http://localhost:8088'
const HEALTH = process.env.HEALTH ?? 'http://127.0.0.1:5080/health'
const USERS = Number(process.env.USERS ?? 20)
const REQUESTS = Number(process.env.REQUESTS ?? 1200)
const CONCURRENCY = Number(process.env.CONCURRENCY ?? 25)
const P95_BUDGET_MS = Number(process.env.P95_BUDGET_MS ?? 2500)
const api = (path) => `${BASE}/api/v1${path}`
const json = { 'content-type': 'application/json' }
const run = Date.now().toString(36)

const members = await Promise.all(Array.from({ length: USERS }, async (_, i) => {
  const r = await fetch(api('/auth/register'), { method: 'POST', headers: json, body: JSON.stringify({ email: `load-${run}-${i}@example.com`, displayName: `Yük ${i}`, password: 'Passw0rd!x' }) })
  if (!r.ok) throw new Error(`register failed: ${r.status} (are the stack's rate limits raised?)`)
  const body = await r.json()
  await fetch(api('/onboarding/complete'), { method: 'POST', headers: { ...json, authorization: `Bearer ${body.accessToken}` }, body: JSON.stringify({ selections: [] }) })
  return body.accessToken
}))

const catalog = await (await fetch(api('/catalog?pageSize=24'))).json()
const ids = catalog.items.map((i) => i.media.id)
if (ids.length < 5) throw new Error('the catalog is empty')

const mix = [
  ({ id }) => ['GET', '/home'],
  ({ id }) => ['GET', '/catalog?sort=Match'],
  ({ id }) => ['GET', '/search?q=du'],
  ({ id }) => ['GET', '/swipe?limit=10'],
  ({ id }) => ['GET', `/media/${id}`],
  ({ id }) => ['GET', `/media/${id}/similar`],
  ({ id }) => ['GET', `/media/${id}/availability`],
  ({ id }) => ['GET', `/media/${id}/community`],
  ({ id }) => ['GET', `/media/${id}/reviews`],
  ({ id }) => ['GET', '/library?view=Watched'],
  ({ id }) => ['GET', '/profile'],
  ({ id }) => ['GET', '/trends'],
  ({ id }) => ['POST', '/interactions', { mediaId: id, action: 'WatchlistAdd', source: 'Detail' }],
  ({ id }) => ['PUT', `/media/${id}/rating`, { rating: 7 }],
  ({ id }) => ['POST', '/recommendations/tonight', { mood: 'dark', type: 'All', time: 'Medium', round: 1 }],
]

const latencies = []; const statuses = {}; let next = 0
const started = performance.now()
await Promise.all(Array.from({ length: CONCURRENCY }, async () => {
  while (next < REQUESTS) {
    const n = next++
    const [method, path, body] = mix[n % mix.length]({ id: ids[n % ids.length] })
    const t0 = performance.now()
    const res = await fetch(api(path), { method, headers: { ...(body ? json : {}), authorization: `Bearer ${members[n % members.length]}` }, body: body ? JSON.stringify(body) : undefined })
    await res.arrayBuffer()
    latencies.push(performance.now() - t0)
    statuses[res.status] = (statuses[res.status] ?? 0) + 1
  }
}))
const seconds = (performance.now() - started) / 1000
latencies.sort((a, b) => a - b)
const pct = (p) => latencies[Math.min(latencies.length - 1, Math.floor(latencies.length * p))]
const serverErrors = Object.entries(statuses).filter(([s]) => Number(s) >= 500).reduce((n, [, c]) => n + c, 0)
const unexpected4xx = Object.entries(statuses).filter(([s]) => Number(s) >= 400 && Number(s) < 500).reduce((n, [, c]) => n + c, 0)

const health = await (await fetch(HEALTH)).json()
console.log(`${REQUESTS} requests, ${CONCURRENCY} concurrent, ${USERS} members in ${seconds.toFixed(1)}s → ${(REQUESTS / seconds).toFixed(0)} req/s`)
console.log(`latency p50 ${pct(0.5).toFixed(0)} ms, p95 ${pct(0.95).toFixed(0)} ms, p99 ${pct(0.99).toFixed(0)} ms (budget p95 ${P95_BUDGET_MS} ms)`)
console.log(`statuses ${JSON.stringify(statuses)}`)
console.log(`health after load: ${health.status}; operations ${JSON.stringify(health.checks?.operations?.data)}`)

const problems = []
if (serverErrors > 0) problems.push(`${serverErrors} server error(s)`)
if (unexpected4xx > 0) problems.push(`${unexpected4xx} unexpected 4xx (rate limits? set RATE_LIMIT_* for the run)`)
if (pct(0.95) > P95_BUDGET_MS) problems.push(`p95 ${pct(0.95).toFixed(0)} ms is over the ${P95_BUDGET_MS} ms budget`)
if (health.status === 'Unhealthy') problems.push('health is Unhealthy after the run')
if (problems.length) { console.error('LOAD SMOKE FAILED: ' + problems.join('; ')); process.exit(1) }
console.log('load smoke ok')
