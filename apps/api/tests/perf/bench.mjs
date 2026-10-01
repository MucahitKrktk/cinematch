// Latency benchmark against the 12k synthetic dataset API (:5081). Sequential requests, warm-up excluded.
const API = process.env.API ?? 'http://localhost:5081/api/v1'
const N = +(process.env.N ?? 12)
const only = process.env.ONLY
const login = async (email) => (await (await fetch(API + '/auth/login', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ email, password: 'Passw0rd!' }) })).json()).accessToken
const users = { anon: null }
for (const u of ['new', 'light', 'mature', 'heavy']) users[u] = await login(`perf-${u}@example.com`)
const catalog = await (await fetch(API + '/catalog?pageSize=5')).json()
const top = catalog.items[0].media.id
const tail = (await (await fetch(API + '/catalog?sort=Rating&page=150&pageSize=48')).json()).items[0].media.id
const person = (await (await fetch(API + '/search?q=ayse%20yilmaz')).json()).people[0]?.id
const call = async (method, path, token, body) => {
  const t0 = performance.now()
  const res = await fetch(API + path, { method, headers: { ...(token ? { authorization: 'Bearer ' + token } : {}), ...(body ? { 'content-type': 'application/json' } : {}) }, body: body ? JSON.stringify(body) : undefined })
  const text = await res.text()
  return { ms: performance.now() - t0, status: res.status, bytes: text.length }
}
const cases = [
  ['home anon', 'GET', '/home', 'anon'], ['home new', 'GET', '/home', 'new'], ['home mature', 'GET', '/home', 'mature'], ['home heavy', 'GET', '/home', 'heavy'],
  ['search "dark"', 'GET', '/search?q=dark', 'anon'], ['search "gölge" (tr)', 'GET', '/search?q=g%C3%B6lge', 'mature'], ['search multi "silent river"', 'GET', '/search?q=silent%20river', 'anon'],
  ['search person "ayşe yılmaz"', 'GET', '/search?q=ay%C5%9Fe%20y%C4%B1lmaz', 'anon'], ['search miss "qzx"', 'GET', '/search?q=qzx', 'anon'], ['search 1 char "a"', 'GET', '/search?q=ab', 'anon'],
  ['catalog default', 'GET', '/catalog', 'anon'], ['catalog default mature', 'GET', '/catalog', 'mature'], ['catalog sort Rating', 'GET', '/catalog?sort=Rating', 'anon'],
  ['catalog sort Newest', 'GET', '/catalog?sort=Newest', 'anon'], ['catalog q=dark Relevance', 'GET', '/catalog?q=dark', 'anon'], ['catalog sort Match mature', 'GET', '/catalog?sort=Match', 'mature'],
  ['catalog 2 genres', 'GET', '/catalog?genre=drama&genre=thriller', 'anon'], ['catalog years+rating+runtime', 'GET', '/catalog?yearFrom=1990&yearTo=2010&rating=7&runtimeMin=90&runtimeMax=130', 'anon'],
  ['catalog lang+country', 'GET', '/catalog?lang=tr&country=TR', 'anon'], ['catalog person', 'GET', '/catalog?person=' + person, 'anon'], ['catalog mood dark', 'GET', '/catalog?mood=dark', 'anon'],
  ['catalog combined + Match', 'GET', '/catalog?type=Movie&genre=drama&mood=thoughtful&yearFrom=2000&rating=6&sort=Match', 'mature'],
  ['catalog hidden-gems', 'GET', '/catalog?collection=hidden-gems', 'anon'], ['catalog new', 'GET', '/catalog?collection=new', 'anon'], ['catalog for-you', 'GET', '/catalog?collection=for-you', 'heavy'],
  ['catalog deep page 150×48', 'GET', '/catalog?sort=Rating&page=150&pageSize=48', 'anon'], ['facets', 'GET', '/catalog/facets', 'anon'],
  ['swipe new', 'GET', '/swipe?limit=10', 'new'], ['swipe mature', 'GET', '/swipe?limit=10', 'mature'], ['swipe heavy', 'GET', '/swipe?limit=10', 'heavy'],
  ['detail anon', 'GET', '/media/' + top, 'anon'], ['detail mature', 'GET', '/media/' + tail, 'mature'], ['similar anon', 'GET', `/media/${top}/similar?limit=12`, 'anon'], ['similar heavy', 'GET', `/media/${tail}/similar?limit=12`, 'heavy'],
  ['library watchlist heavy', 'GET', '/library?view=Watchlist', 'heavy'], ['library watched heavy', 'GET', '/library?view=Watched', 'heavy'], ['library liked heavy sort Title', 'GET', '/library?view=Liked&sort=Title', 'heavy'],
  ['library watched heavy sort Match', 'GET', '/library?view=Watched&sort=Match', 'heavy'], ['library heavy q+genre', 'GET', '/library?view=Watched&q=dark&genre=drama', 'heavy'], ['library heavy page 20', 'GET', '/library?view=Watched&page=20', 'heavy'],
  ['profile mature', 'GET', '/profile', 'mature'], ['profile heavy', 'GET', '/profile', 'heavy'], ['onboarding catalog', 'GET', '/onboarding/catalog', 'new'],
  ['tonight anon', 'POST', '/recommendations/tonight', 'anon', { mood: 'dark', type: 'All', time: 'Medium', round: 1 }],
  ['tonight mature movie short', 'POST', '/recommendations/tonight', 'mature', { mood: 'thoughtful', type: 'Movie', time: 'Short', round: 1 }],
  ['tonight heavy tv', 'POST', '/recommendations/tonight', 'heavy', { mood: 'fun', type: 'TvShow', time: 'Short', round: 1 }],
  ['tonight heavy refined era', 'POST', '/recommendations/tonight', 'heavy', { mood: 'dark', type: 'All', time: 'Any', genre: 'crime', era: '1980-1999', round: 1 }],
  ['interaction toggle mature', 'POST', '/interactions', 'mature', null],
]
const pct = (xs, p) => xs[Math.min(xs.length - 1, Math.floor(p * xs.length))]
const out = []
for (const [label, method, path, user, body] of cases) {
  if (only && !label.includes(only)) continue
  const runs = []
  for (let i = 0; i < N + 2; i++) {
    const b = path === '/interactions' ? { mediaId: top, action: i % 2 ? 'WatchlistRemove' : 'WatchlistAdd', source: 'Detail' } : body
    const r = await call(method, path, users[user], b)
    if (r.status >= 400) { runs.length = 0; out.push(`${label.padEnd(36)} HTTP ${r.status}`); break }
    if (i >= 2) runs.push(r)
  }
  if (!runs.length) continue
  const ms = runs.map((r) => r.ms).sort((a, b) => a - b)
  out.push(`${label.padEnd(36)} p50 ${pct(ms, 0.5).toFixed(1).padStart(7)} ms  p95 ${pct(ms, 0.95).toFixed(1).padStart(7)} ms  max ${ms.at(-1).toFixed(1).padStart(7)} ms  ${(runs[0].bytes / 1024).toFixed(1)} KB`)
}
console.log(out.join('\n'))
