const API = 'http://localhost:5081/api/v1'
const login = async (email) => (await (await fetch(API + '/auth/login', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ email, password: 'Passw0rd!' }) })).json()).accessToken
// perf-* users are created by seed-perf.sql (see README)
const heavy = await login('perf-heavy@example.com'), mature = await login('perf-mature@example.com')
const get = async (path, token) => (await fetch(API + path, { headers: token ? { authorization: 'Bearer ' + token } : {} })).json()
async function walk(base, token, key = (i) => i.media.id) {
  const seen = new Set(); let dupes = 0, total = 0, page = 1, pages = 0
  for (;;) {
    const r = await get(`${base}&page=${page}&pageSize=48`, token); total = r.totalCount; pages++
    for (const i of r.items) { const k = key(i); if (seen.has(k)) dupes++; seen.add(k) }
    if (!r.hasMore) break; page++
  }
  return `${base.padEnd(62)} pages ${String(pages).padStart(3)} items ${String(seen.size).padStart(5)} / total ${String(total).padStart(5)} dupes ${dupes} ${seen.size === total && dupes === 0 ? '✔' : '✘'}`
}
for (const sort of ['Popularity', 'Rating', 'Newest']) console.log(await walk(`/catalog?genre=drama&sort=${sort}`))
console.log(await walk('/catalog?q=silent&sort=Relevance'))
console.log(await walk('/catalog?q=g%C3%B6lge'))
console.log(await walk('/catalog?type=TvShow&country=TR&sort=Rating'))
console.log(await walk('/catalog?genre=drama&sort=Match', mature))
for (const view of ['Watchlist', 'Watched', 'Favorites', 'Liked']) for (const sort of ['Recent', 'Rating', 'Year', 'Title']) console.log(await walk(`/library?view=${view}&sort=${sort}`, heavy))
console.log(await walk('/library?view=Watched&sort=Match', heavy))
const p = await get('/profile', heavy); console.log('heavy counts', JSON.stringify(p.counts))
