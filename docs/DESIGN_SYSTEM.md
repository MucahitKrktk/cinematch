# CineMatch Design System

One idea: **every screen is lit by the film that is on it.** The still fills the screen or its blurred colours light the page; the
interface itself has almost no colour. Tokens live in `apps/web/src/shared/styles/index.css` (CSS) and
`apps/web/src/shared/motion/tokens.ts` (JS). Always use tokens; never hard-code colours, durations or easings in components.

## Principles
- **Artwork carries the colour.** The interface is white on film, ink on light; no brand tint, no coloured buttons.
- One large title per screen, one filled button, everything else is glass or plain text.
- No uppercase labels, no letter-spaced eyebrows, no decorative icons in circles where a word does the job.
- Navigation is one floating piece of clear glass (Apple's current tab bar); the selected tab is a second piece of glass, not a colour.
- Motion is slow-in, soft-out and short. Nothing bounces.

## Colour
| Token (Tailwind) | Dark | Light | Use |
|---|---|---|---|
| `canvas` | `#0a0b0d` | `#f5f5f7` | page background |
| `surface` / `surface-raised` | `#131418` / `#1b1c21` | `#fff` / `#f9f9fb` | panels, inputs / active controls |
| `line` / `line-strong` | white 7% / 13% | ink 8% / 15% | borders, dividers |
| `fg` / `fg-muted` / `fg-subtle` | `#f5f5f7` / `#a9a9af` / `#8e8e94` | `#1c1c1e` / `#5b5b61` / `#6c6c72` | text (subtle ≥ 4.5:1 on every surface, WCAG AA) |
| `emphasis` | `#c9c9cf` | `#4a4a50` | second half of a two-part headline |
| `solid` / `on-solid` | white / `#111113` | `#1c1c1e` / white | the one filled control of a view, and its text |
| `overlay-hover` / `overlay-active` | white 4.5% / 7.5% | ink 4% / 7% | quiet buttons, panels, ghost states |

On artwork: `media-fg` (white), `media-muted` (white 80%), `media-scrim #08090b`. Semantic accents, used sparingly: `star #f4b740` (a
rating someone gave), `alert #e5484d`, `like` / `dislike` (forms and errors only). The swipe verdicts have their own, used only on the swipe page: green `#14a35a`, red `#f23f4c`, blue `#2f7cf6` (`features/swipe/model/look.ts`).

**Light theme on artwork:** anything placed on a still is wrapped in `data-theme="dark"`, so it keeps light ink in both themes. Routes
that open on artwork set `onArtwork` (top bar), pages that are dark in both themes set `alwaysDark` (bottom bar too).

**Page light:** `shared/ui/Ambient` lays the title's still, blurred to its colours, behind the page and lets it fade into the canvas.
A hero still is masked at its lower edge, so it dissolves into that light instead of ending. `film-grain` covers full-bleed stills only.
`useAmbientColor` (`--ambient`) remains for the auth, trends and "Bu akşam" tints.

**Glass:** `glass-bar` (floating bars), `glass-piece` (round buttons and quiet pills on artwork, the selected tab).

## Typography
- Apple devices use the system face (SF); everywhere else **Inter**. SF is never served as a web font: its licence covers Apple platforms only.
- Weight and size make the hierarchy: titles 700 with tight tracking, controls 600, text 400.

| Role | Spec |
|---|---|
| Hero title (Home, Detail) | clamp(2.75rem, 7vw, 6rem), 700, -0.035em |
| Page title (`text-display`) | clamp(2.5rem, 4.4vw, 4rem), 700, -0.03em |
| Section title (`text-section`) | 24px, 600, sentence case |
| Small heading (`text-eyebrow`) | 15px, 600, sentence case, `fg-muted` |
| Body / meta | 16.5–18px / 13–15px |

Numbers use `tabular-nums`. Ratings: one decimal with a dot (`8.5`). Runtime: `2s 49dk`. Meta separator: ` · `.

## Spacing & layout
- No sidebar. From `lg` the bar floats at the top centre (Ana Sayfa, Keşfet, Kaydır, Filmlerim, Profil + round search), name left, account right, all sticky.
  On phones a glass capsule with four tabs and a round Keşfet/search button float at the bottom (`--tabbar-h`); the top row scrolls away.
- `--topbar-h: 76px`; page gutter `--gutter`: 20px mobile, 40px ≥ `lg`. Rows bleed to the right edge (`ScrollRow`).
- Heroes are full-bleed and pulled under the top bar (`-mt-(--topbar-h)`).

## Radius, borders, shadows
- `rounded-card` 18px, still cards 22px, wallet cards 28–32px, the swipe card 34px; buttons, chips, search: fully round.
- Cards on artwork have a 1px inner white edge instead of a border. `shadow-card` resting, `shadow-lift` floating.

## Artwork ratios
| Surface | Ratio | Image |
|---|---|---|
| `StillCard` (Home row, similar titles) | 1.28 : 1 | backdrop, name at the top |
| Filmlerim card | 248px high on phones, 1.55 : 1 from `md` | backdrop, name at the top |
| Trending card | 1.37 : 1 | backdrop, large rank numeral |
| Poster | 2 : 3 (swipe card on phones 0.67) | poster |
| Hero | full-bleed, `object-position: center 22%` | backdrop |

Text over artwork always sits on a scrim. Use the API's `*SmallUrl` artwork for cards, grids and thumbnails; large URLs only for heroes,
the feeling bands and the swipe card.

## Components
- **Button** (`shared/ui/Button`, `buttonVariants` for links): `primary` (solid, one per view), `secondary` and `chip` (glass, on artwork), `quiet` (the same on the page), `ghost`; sizes `sm` 32px, `md` 44px, `lg` 52px, `icon` 40px.
- **Menu** (`shared/ui/Menu`): the round "…" with a title's quieter actions; arrows, Esc, outside press; stays inside the screen.
- **Badges**: `MatchBadge` and `RatingBadge` are neutral.
- **SectionHeader**: title + chevron link; optional right action. **Skeleton**: same dimensions as the final content.

### Words
One name per thing, the same on web and mobile:

| Place or action | Word |
|---|---|
| Will watch | **Listem** — "Listeme ekle" / "Listende" / "Listemden çıkar" |
| Has watched | **Kütüphanem** — "Kütüphaneme ekle" / "Kütüphanende" |
| Both | **Filmlerim** |
| Loved, watched titles only | heart, "Sevdin mi?" / "Sevdin", filter "Sevdiklerim" |
| Swipe right / up / left / corner | "Bana göre" / "Sonra izle" / "Bana göre değil" / "Zaten izledim" |
| Titles swiped right | "Zevkini oluşturanlar" |

"Favori", "Beğendim" and the old name of the watchlist are not used.

### Home
- Hero: "Bugün öne çıkanlar", six of the day's most watched films and series (at most four of one type, never one the member already judged): title, "Film · 2024 · Dram", "Listeme ekle" → listed titles offer "Nerede izlenir?", and a round open button. Moved by swipe or its dots only, never by itself.
- Tonight card (members, under the first row): "Bu akşam senin filmin" (series: "dizin"), title, why it is here ("Listende seni bekliyor", "Bana göre dediklerinden, daha izlemedin", or the engine's reason), "Bunu izleyeceğim" / "Nerede izlenir?", shuffle, open.
- Kaydır has our own glyph (`shared/ui/SwipeIcon`, the same drawing as the app's icon font): a film card pushed aside from the one behind it.
- Then stills in a row, mood chips led by "Bana bir şey seç", the guest promise, trends, discover tiles.

### Forms, auth & onboarding
- **TextField**: 48px, `rounded-control`, label above (13px `fg-muted`), error text below in soft red; `aria-invalid` / `aria-describedby` wired. **FormAlert** for form-level errors/notices.
- **Auth layout**: split — featured still with scrims and the line “İyi filmler / *doğru insanları bulur.*”; form column max 25rem. Mobile: artwork band on top.
- **Onboarding**: full-screen, 2-step indicator and “Şimdilik atla”; 2:3 poster toggles (white ring + check when selected); sticky glass action bar.

### Guests
- **GuestPromise** (Home, guests only): “10 film kaydır, seni tanısın. Sonra ne izleyeceğini sen aramazsın.” with three numbered steps and one “Kaydırmaya başla”.
- **MemberGate** (a members-only route seen by a guest; the address and bars stay): title, one paragraph on what the area does, its parts as plain lines, then "Ücretsiz hesap oluştur", "Giriş yap" and "Hesapsız göz at".
- **SignInPrompt** (a guest used a members-only control): the standard `Dialog` with a reason-specific title and sentence, the same two actions (both return to the page) and a text button to keep browsing. Never a silent redirect.
- Guests never see match percentages: the first Home row is "Çok sevilenler" and Detail offers "Sana uygun mu?" with a sign-in button instead of a number.

### Kaydır (`/swipe`)
- The page is dark in both themes and lit by the poster on top. Phone: type switch, card, one status line, no decision buttons. From `lg` a left rail (title, type, count, "Son kaydırdıkların"), from `xl` a right rail saying what each answer does.
- While dragging, the verdict is stamped on the card itself, as on any deck of cards: right floods it green with a thumb ("Bana göre"), left red with a cross ("Bana göre değil"), up blue with a bookmark ("Sonra izle"). The stamp sits tilted on the side that stays in view, grows with the drag and turns white once letting go counts.
- Without a gesture: the card's "…" menu (outside the cards, so focus survives a decision) and the arrow keys.
- Card: poster, title, year · runtime · genres, "Sana %92 uygun." + reason, "Ayrıntılar", and "Zaten izledim" in the corner — the one answer that is not a direction.
- While dragging, a drop of glass grows on the side that stays in view with the icon, the word and what letting go does; the matching button fills with white. No colour washes. Reduced motion only fades it in.
- After the decision the status line says what happened; after "Zaten izledim" it asks "Sevdin mi?" with a heart. After the first ten decisions “Seni tanımaya başladım” shows up to two titles and three fresh suggestions.
- Commit: 120px sideways or upwards, or a 0.6px/ms flick (≥28px); downward drags always spring back; rotation ≤ 8° while dragging, 16° on exit. Keys: ← → ↑.

### Film page
- Hero: title, original title, one line of facts, one of genres and rating. "Listeme ekle" (primary), "Kütüphaneme ekle", "Sevdin mi?" once watched, "Fragman" when there is one, "…" (Bana göre, Bana göre değil, Bir listeme koy).
- The trailer opens a full-viewport player (focus trapped); the YouTube embed is created on click only.
- Below, lit by the still: the match as one large number with its reason and confidence, Özet, Oyuncular ve ekip, Detaylar, Nerede izlenir?, İzleyenler ne düşünüyor?, Sana benzer öneriler.

### Person (`/kisi/:id`)
- Back link, then portrait (2:3, radius 18px, 9rem → 14rem; display initials when there is no photo) beside the copy: a line with the catalog roles ("Yönetmen · Senarist"), display name, one meta line (birth date and age, or life span; birthplace), biography capped to ~520 characters with "Devamını oku" (a note when it is not in Turkish). Below, "Yapımları · N" with a "Keşfet'te filtrele" link and the standard `PosterCard` grid.

### Keşfet & search
- `/discover` asks "Canın ne çekiyor?" and answers with five strips of film from edge to edge (Tuhaf, Nefes kesen, Âşık eden, Kaybolmalık, Karanlık), each a plain genre filter (`features/discover/model/feelings.ts`); shortcuts and "Tüm katalog" below.
- With any parameter it is the catalogue, titled by the feeling or "Katalog": shortcuts → type control + filter pills with popovers → removable chips → count → 2:3 `PosterCard` grid. Mobile: one "Filtreler · n" button opening a bottom sheet. Removing the last filter keeps the reader there (`?browse=all`).
- `PosterCard`: poster, match top-left (members only), rating bottom-right, title + year · type below. While a filter changes the old grid dims to 55%.
- Search palette: centred glass panel over a blurred scrim, rows with 40×60 posters or round portraits, keyboard hint footer.

### Filmlerim & Profil
- Filmlerim: title, then the two places as words with counts (Listem 9 · Kütüphanem 7). Listem starts with the member's own lists as folders; Kütüphanem has the "Sevdiklerim" filter. Titles are stills with the name at the top: overlapping like wallet cards on a phone, a grid from `md`. "…" holds the rest, the heart sits on watched titles; a title that leaves the view becomes a "… Geri al" line.
- Profil: the favourite genres as glass spheres holding stills, as big as each genre weighs (`model/spheres.ts`), the name, one sentence, three counts linking to Filmlerim. Then "Zevkini oluşturanlar" (→ `/profile/taste`, where each can be taken out), eras, type split, runtimes, ratings, representative titles, own reviews. A starting profile shows guidance instead of empty charts.

### Bu Akşam Ne İzlesem? (`/tonight`)
- Full-viewport stage pulled under the top bar. Choice steps: blurred, dimmed home artwork; "1 / 3" + three solid progress bars, display question with `emphasis` accent, 16px-radius glass option tiles (icon disc + label + optional hint; 2 columns on mobile for moods, stacked on mobile for 3 options) that answer on tap. Content sits low on mobile (thumb reach), centred from `md`.
- Decision: sharp backdrop cross-fading between decisions (`--motion-crossfade`), editorial scrims + ambient tint, editable choice chips + "İnce ayar" glass panel on top, then eyebrow "Bu akşam için seçimimiz", display title clamp(2.7rem, 5.8vw, 5.4rem), meta · rating · `MatchBadge` (members), genres as one plain text line, "Neden bu?" block with a solid left rule, disclosure line with an info icon, 2-line overview (≥ `sm`), actions: solid "Bunu İzle" (full width on mobile), secondary "Detayları Gör" + watchlist, text button "Başka Bir Şey Seç". Poster (2:3, radius 14px) on the right from `lg`.
- Alternatives below the stage, deliberately quieter: "Ya da *bunlardan biri*", two horizontal surface rows (16:9 thumbnail, title, meta, rating, match). Entrance: staggered `rise-in` (delays scale with `--motion-slow`, so reduced motion removes them). No shuffle/slot animation.

### Takip Ettiklerim (`/following`, `/users/:id`)
- A quiet companion to deciding what to watch — no feed, no social chrome. Header: "Zevkine *yakın insanlar*", one sentence, own counts as inline display numbers ("6 takip ettiğin · 1 takipçin"). Pill search field (48px, `surface/70`) → "Arama sonuçları" or "Takip ettiklerin".
- Member rows (1 column, 2 from `xl`): 44px initials disc, display name (opens the profile), "N takipçi", compact follow button (outline "Takip et" / muted "Takip ediliyor" with check).
- Public profile: back link, 80/96px display initials avatar, eyebrow "CineMatch üyesi", display name, counts; one follow action (solid when not following, full width on phones); own profile links to Profil instead. "Zevk özeti": third-person stage headline ("Belirgin bir *zevki var*"), `ShareBars` of liked genres (→ Discover), outline pills for movie/series lean and favourite era; a dashed note while the taste is still forming.

### Bildirimler & akış
- Top bar bell (members only): 40px round ghost button; unread count in a solid pill (18px, tabular, "99+" cap). `/notifications`: editorial header ("Senden sonra *neler oldu?*"), rows like member rows — 44px initials disc, one sentence with the member and title as links, time below, a solid "Yeni" pill and `surface` + `line-strong` border on rows that were unread when the page opened.
- "Son paylaşımlar" on `/following` (hidden when empty): cards with a 68px poster, author line (24px initials, name, time), display title + year + star rating, then the review (600 characters, "Devamı" to the title; spoilers behind a tap).

### Own lists (`/lists`, `/lists/:id`)
- Header like Library/Discover: "Kendi *koleksiyonların*", one sentence; solid "Yeni liste" (right) once lists exist.
- List cards (1 / 2 / 3 / 4 columns): cover of the first four posters side by side (2.2:1 on phones, 16:9 from `sm`; empty list = quiet icon), display name, two-line description, "12 yapım · 3 saat önce güncellendi". Whole card links.
- Sharing: the list form has a "Bağlantıyla paylaş" switch (solid when on) with one line saying who can see it; a public list shows "herkese açık" in its eyebrow and a "Bağlantıyı kopyala" button. The shared page `/liste/:id` is read-only: eyebrow "Paylaşılan liste", title, description, "Hazırlayan: …", the standard `PosterCard` grid; guests get one solid "Kendi listeni oluştur".
- Empty state: panel with three tilted blank poster frames, display "İlk listeni oluştur", one solid action and suggestion pills that prefill the name.
- List page: back link, eyebrow (size · freshness), display title, description, "Düzenle" (secondary) / "Sil" (ghost, red on hover). Rows reuse the Library row language (2:3 poster, display title, meta, rating, `MatchBadge`, "… eklendi") with a "Listeden çıkar" pill.
- `Dialog`: `sidebar` panel, 18px radius (22px top on phones), display title, `animate-rise-in`, scrim `black/60`. Picker rows: 2:3 thumb, name, count, round check (solid when included). "Bir listeme koy" opens it from the "…" menu of a film page or a Filmlerim card.

### Trendler (`/trends`)
- Editorial header like Discover: eyebrow with the source and freshness ("TMDB verisi · 2 saat önce güncellendi"), display "Trendler" + `emphasis` line ("bu hafta yükselenler" / "bugün konuşulanlar"), one sentence separating TMDB's order from the personal match. Two `SegmentedControl`s: Bugün / Bu Hafta and Genel / Filmler / Diziler.
- Ranks 1–3 as a spread: the leader large (large backdrop, left + bottom scrims, "Haftanın bir numarası" display title, tagline from `md`), two and three stacked beside it (from `lg`; below it they sit side by side under the leader, 4:5 on phones). Rank numerals are display type; title, year · Film/Dizi · genres, TMDB rating, `MatchBadge` for members, glass "+" top-right.
- Rank 4 on: "Sıralamanın devamı" rows (1 column, 2 from `xl`) — rank, 16:9 thumbnail with the "+" on its corner, title, meta, rating + match. The whole row opens the detail (stretched title link).
- Staggered `rise-in` (scaled by `--motion-slow`, so reduced motion removes it); skeletons match the final geometry; empty (dashed, link to Discover) and error states.

## Motion
| Token | Value | Use |
|---|---|---|
| `--motion-instant` | 90ms | press feedback |
| `--motion-fast` | 160ms | hover colour, icon nudge |
| `--motion-base` | 240ms | borders, top bar, overlays |
| `--motion-slow` | 420ms | image fade-in, indicators |
| `--motion-page` | 380ms | route enter (`animate-page-in`, 6px rise + fade) |
| `--motion-poster` | 640ms | artwork zoom on hover (max scale 1.05) |
| `--motion-crossfade` | 1100ms | hero backdrop + ambient colour |

Easing: `ease-standard` (0.2,0,0,1) default · `ease-emphasized` (0.16,1,0.3,1) entrances · `ease-exit` (0.4,0,1,1) dismissals.
Buttons scale to 0.98 on press. The Home hero never advances by itself. The web has no opening animation (it would delay people arriving from a search); the app has one, see `apps/mobile/DESIGN.md`.
Swipe: commit at 120px or 0.6px/ms, max rotation 8° (`motion/tokens.ts#swipe`).
`prefers-reduced-motion`: durations collapse to ~0, shimmer stops.

## Responsive
Desktop-first; breakpoints are Tailwind defaults.
- Still rows: about 5 across ≥ `xl`, 4 `lg`, 3 `md`, 62% peek on phones (horizontal scroll, snap).
- Trending: fixed clamp(10.5rem, 12.6vw, 14rem) cards, scrolls.
- Discover: 6 / 3 / 2 columns.
