# CineMatch Design System

Source of truth: the Home and Film Swipe reference designs. Tokens live in
`apps/web/src/shared/styles/index.css` (CSS) and `apps/web/src/shared/motion/tokens.ts` (JS).
Always use tokens; never hard-code colours, durations or easings in components.

## Principles
- **Artwork carries the colour.** UI stays near-black, warm off-white and quiet.
- Editorial hierarchy: bold sans display headlines, compact sans UI text.
- Restrained transparency (glass only on controls over artwork), subtle 1px borders, no neon, no heavy gradients.
- Motion is slow-in, soft-out and short. Nothing bounces.

## Colour
| Token (Tailwind) | Dark | Light | Use |
|---|---|---|---|
| `canvas` | `#0a0b0d` | `#f5f2ec` | page background |
| `sidebar` | `#0c0d10` | `#efebe4` | navigation rail |
| `surface` / `surface-raised` | `#131418` / `#1b1c21` | `#fff` / `#f9f7f3` | cards, inputs / active controls |
| `line` / `line-strong` | white 7% / 13% | ink 8% / 15% | borders, dividers |
| `fg` / `fg-muted` / `fg-subtle` | `#f3ece1` / `#a39d94` / `#8c867e` | `#1c1915` / `#5f5850` / `#706a62` | text (subtle ≥ 4.5:1 on every surface, WCAG AA) |
| `overlay-hover` / `overlay-active` | white 4.5% / 7.5% | ink 4% / 7% | nav + ghost states |
| `glass` | `#121317` @ 62% | white 70% | search / translucent controls |

Theme-independent (text and controls placed on artwork):
`media-fg #f5efe6`, `media-muted #c9c1b6`, `media-scrim #08090b`, `cream #f3e9da` (primary CTA) / `cream-fg`,
`media-emphasis #d9c7ad` (accent on artwork); on the page background use `emphasis` (themed: `#d9c7ad` dark, `#7d5f36` light), `match #6fdc9c` on `match-bg`, `star #f4b740`, `alert #e5484d`.
Swipe actions (reserved): `like #3fbf7f`, `dislike #e5484d`, `watchlist #4c8dff`, `star` gold for watched (`skip #9a948c` is no longer used in Swipe).

Film grain: the `film-grain` utility lays a static, fine noise (overlay, 16%) over full-bleed artwork only — Home hero, Detail hero, auth backdrop, "Bu akşam" stage. It hides gradient banding in the scrims; never use it on cards or the canvas.

Ambient colour: `useAmbientColor(url)` samples the active artwork, clamps saturation/lightness and exposes it as
`--ambient` for a faint radial tint (≤ 60% mix, 25% in light theme). Never use it for text.

## Typography
- Display: **Plus Jakarta Sans** 600/700, never italic (`font-display`). Hero pattern: first line in `fg`, second line in `emphasis`; the colour alone carries the accent. Numbers and body copy stay in Inter.
- UI: **Inter** 400/500/600 (`font-sans`).
- While the web fonts load, metric-matched fallbacks (`size-adjust` on local Georgia/Times and Arial) keep line breaks stable — no layout shift when the fonts swap in.

| Role | Spec |
|---|---|
| Display (`text-display`) | clamp(2.5rem, 3.7vw, 3.75rem), lh 0.98, -0.01em |
| Eyebrow (`text-eyebrow`) | 12px, 500, uppercase, 0.3em tracking, `fg-muted` |
| Section title (`text-section`) | 22px, 600, followed by a chevron link |
| Card title | 16.5px / 600 |
| Body / subtitle | 17px hero, 14.5px nav, 13px meta, 12.5px genres |
| Sidebar quote | display 15px, `fg-muted` |

Numbers use `tabular-nums`. Ratings: one decimal with a dot (`8.5`). Runtime: `2s 49dk`. Meta separator: ` · `.

## Spacing & layout
- Sidebar `--sidebar-w: 196px` (≥ `lg`), sticky full height. Below `lg` it becomes an off-canvas drawer.
- Top bar `--topbar-h: 76px`, sticky; transparent over the hero, glass (`canvas/80` + blur) after scroll.
- Page gutter `--gutter`: 20px mobile, 34px ≥ `lg`. Rows bleed to the right edge (`ScrollRow`).
- Vertical rhythm: 40px between home sections, 16px header→content, 14px (`gap-3.5`) between cards.
- Hero: full-bleed, pulled under the top bar (`-mt-(--topbar-h)`), min 27rem.

## Radius, borders, shadows
- `rounded-card` 10px (cards, tiles, skeletons); nav items 10px; buttons, chips, search, avatar: fully round.
- Borders are 1px `line` / `line-strong`; hover lifts to white 25% on artwork cards.
- `shadow-card` (resting) and `shadow-lift` (hover / drawer). No coloured glows except the cream CTA's soft halo.

## Artwork ratios
| Surface | Ratio | Image |
|---|---|---|
| Recommendation card | 1.18 : 1 | backdrop |
| Trending card | 1.37 : 1 | backdrop, large rank numeral |
| Discover tile | 2.1 : 1 | backdrop, label + chevron |
| Poster (Swipe, detail) | 2 : 3 | poster |
| Hero | full-bleed, `object-position: center 28%` | backdrop + left/top/bottom scrims |

Text over artwork always sits on a scrim gradient (`media-scrim`) and uses `media-*` colours.
Use the API's `*SmallUrl` artwork for cards, grids and thumbnails (and ambient sampling); large URLs only for hero, auth backdrop and the swipe card.

## Components
- **Button** (`shared/ui/Button`, `buttonVariants` for links): `primary` (cream, one per view), `secondary` (dark glass), `ghost`, `chip` (mood filters); sizes `sm` 32px, `md` 44px, `icon` 40px.
- **Badges**: `MatchBadge` (“%96 eşleşme”; on artwork it carries its own dark green ground so it stays legible over bright stills; `surface` when it sits on the page background so the light theme gets dark-green ink), `RatingBadge` (gold star + value).
- **Cards**: `RecommendationCard`, `TrendingCard`, `DiscoverTile` — artwork + scrim + text, whole card is a link; secondary actions (watchlist `+`) sit outside the link.
- **Navigation**: active item = `overlay-active` background + medium weight + a 2px cream rule at the left edge; selected glyphs may fill (`fillWhenActive`).
- **SectionHeader**: title + chevron link; optional right action (“Tümünü Gör ›”).
- **Skeleton**: same dimensions as final content (no layout shift), shimmer disabled under reduced motion.

### Forms, auth & onboarding
- **TextField**: 48px, `rounded-control`, `surface/70` + blur, label above (13px `fg-muted`), error text below in soft red; `aria-invalid` / `aria-describedby` wired. **FormAlert** for form-level errors/notices.
- **Auth layout**: editorial split — featured backdrop (from the public home feed) with scrims and the display line “İyi filmler / *doğru insanları bulur.*”; form column max 25rem with eyebrow + display title (`emphasis` accent). Mobile: artwork band on top.
- **Onboarding**: full-screen, header with logo, 2-step indicator (hero-style bars) and “Şimdilik atla”; 2:3 poster toggles (cream ring + check when selected); preference pills use `like` / `dislike` / `cream` tints; sticky glass action bar; closing line “Film zevkini *tanımaya başladık.*”. Steps enter with `animate-page-in`.

### Guests
- **GuestPromise** (Home, guests only, right under the hero): “10 film kaydır, seni tanısın. Sonra ne izleyeceğini sen aramazsın.” with three numbered steps and one cream “Kaydırmaya başla”.
- **MemberGate** (a members-only route seen by a guest; the address and sidebar stay): 48px icon disc, eyebrow, display title with `emphasis` accent, one paragraph on what the area does, outline pills naming its parts, then one cream "Ücretsiz hesap oluştur", secondary "Giriş yap" and ghost "Hesapsız göz at".
- **SignInPrompt** (a guest used a members-only control): the standard `Dialog` with a reason-specific title and sentence, the same two actions (both return to the page) and a text button to keep browsing. Never a silent redirect.
- Guests never see match percentages: no `MatchBadge`, Home's shelf is "Çok Sevilenler", the hero's second action is "Keşfet", and the detail page offers "Sana uygun mu?" with a sign-in button instead of a number.

### Movie Swipe
- Three-column desktop layout from the reference: left rail (eyebrow, display title, progress ring card, “Son Değerlendirdiklerin” thumbnails with like/dislike/watched/watchlist badges), centre deck, right rail (quote, gesture legend, “Önerilerimi Yenile”, “Bugünün Önerisi”). Right rail from `xl`, left rail from `lg`; mobile is a single touch-first column (compact header + ring, full-width card sized to the viewport height, thumb-reachable buttons).
- Card: 2:3 poster, radius 18px, genres as plain text + rating (source shown, e.g. TMDB), display title, meta, 2-line overview, match panel (“%92 sana uygun” + reason). Waiting cards fan out (`--fan-x` −36% / `--fan-r` −7° desktop, tight on mobile) at 0.78–0.82 scale and dimmed; the next card rises with drag progress (`--promote`).
- Actions: three rounded-[22px] tiles laid out like the gestures, each with icon and word — "← Beğenmedim" (red), "↑ İzledim" (gold), "Beğendim →" (green); they brighten as a drag approaches their threshold. A line above them says what letting go will do and then what the last decision did. "Listeme ekle" (blue text button, toggles to ✓) sits below. Drag feedback grows with the distance: the direction's colour washes over the card, a disc with the icon (heart with **+**, thumb-down with **−**, eye) scales up over it with the word below, and the matching tile grows and glows; reduced motion keeps only the colour and the word. After the first ten decisions “Seni tanımaya başladım” shows up to two liked titles and three fresh suggestions (not for members already known well).
- Commit: 120px sideways or upwards, or a 0.6px/ms flick (≥28px); downward drags always spring back; rotation ≤ 8° while dragging, 16° on exit.

### Movie Detail
- Hero: full-bleed large backdrop (pulled under the top bar), left + bottom scrims, ambient tint inside the hero only (no seam). Copy column max 3xl: eyebrow (Film/Dizi · year), display title clamp(2.6rem, 5.2vw, 4.9rem), italic original title in `emphasis`, meta line, genres as one plain text line (“Dram · Suç”: they are not buttons, so they must not look like them), rating (source + votes) and `MatchBadge`.
- Actions: primary cream "İzleme Listesine Ekle" (→ secondary "İzleme Listemde"; it is the watchlist — the custom-list picker is the separate "Listeye ekle" button), secondary "İzledim" (green when on), round glass toggles for like (heart) / dislike (like / dislike tints, `aria-pressed`). Mobile: primary buttons full width, toggles centred below.
- "Fragman" (secondary button with a filled play glyph) appears in the action row only when a trailer exists. It opens a full-viewport player: `media-scrim/88` + blur, title line, 16:9 frame (radius 14px, max 72rem, never taller than the viewport), close button top-right, Esc/scrim close, focus trapped and returned. The YouTube embed is created on click only.
- Sections share Home's 22px headings with 64px rhythm: Özet (poster 13.5rem on lg + tagline + overview), Neden sana uygun? (big display % + reason + 3-step confidence), Oyuncular ve Ekip (2:3 portraits, initials when no photo), Detaylar (uppercase-label definition list), Nerede izlenir?, İzleyenler ne düşünüyor? (dashed empty state), Sana Benzer Öneriler (`MatchCard` row).

### Person (`/kisi/:id`)
- Back link, then portrait (2:3, radius 14px, 9rem → 14rem; display initials when there is no photo) beside the copy: eyebrow with the catalog roles ("Yönetmen · Senarist"), display name, one meta line (birth date and age, or life span; birthplace), biography capped to ~520 characters with "Devamını oku" (a note when it is not in Turkish). Below, "Yapımları · N" with a "Keşfet'te filtrele" link and the standard `PosterCard` grid.

### Discover & Search
- Discover header follows the editorial pattern ("Ne izlemek *istiyorsun?*"). Shortcut chips (cream when active) → type segmented control + filter pills with popovers (`Popover`, cream tint when a value is set) → removable active-filter chips → count line → 2:3 `PosterCard` grid (2/3/4/5/6 columns). Mobile: one "Filtreler · n" button opening a bottom sheet; shortcuts scroll horizontally.
- `PosterCard`: small poster, match badge top-left (members only), rating bottom-right on a scrim, title + year · type below. Loading = same-geometry skeletons; while a filter changes the old grid dims to 55%.
- Search palette: centred glass panel (max 42rem, radius 18px) over a blurred scrim, 64px input, uppercase group labels, rows with 40×60 posters or round portraits, keyboard hint footer; entrance `animate-rise-in`.

### Library & Profile
- Library: editorial title per view (`emphasis` accent), underline tabs with counts, compact toolbar (search, type segmented, genre/decade selects → bottom sheet on mobile, sort). Rows, not a poster grid: 2:3 poster, display title, year · type · genres, rating + "… listene eklendi", 36px round toggles (watched, watchlist, like, dislike) with tinted pressed states; a row that leaves the view collapses into a dashed "… Geri al" line. 1 column, 2 from `xl`.
- Profile: hero with blurred representative backdrop, 96px display initials avatar, display name, member-since line, counts as inline display numbers linking to Library (no KPI cards).
- Film DNA: eyebrow + stage headline ("Zevk profilin *şekilleniyor*"), "N film tercihini…" line, summary; dimensions as thin cream gradient bars relative to the strongest row (no percentages except the movie/TV split), each row linking to Discover; muted "daha az yöneldiklerin" line; representative `PosterCard`s. Starting profiles show guidance (Swipe / Keşfet) instead of empty charts.

### Bu Akşam Ne İzlesem? (`/tonight`)
- Full-viewport stage pulled under the top bar. Choice steps: blurred, dimmed home artwork; "1 / 3" + three cream progress bars, display question with `emphasis` accent, 16px-radius glass option tiles (icon disc + label + optional hint; 2 columns on mobile for moods, stacked on mobile for 3 options) that answer on tap. Content sits low on mobile (thumb reach), centred from `md`.
- Decision: sharp backdrop cross-fading between decisions (`--motion-crossfade`), editorial scrims + ambient tint, editable choice chips + "İnce ayar" glass panel on top, then eyebrow "Bu akşam için seçimimiz", display title clamp(2.7rem, 5.8vw, 5.4rem), meta · rating · `MatchBadge` (members), genres as one plain text line (“Dram · Suç”: they are not buttons, so they must not look like them), "Neden bu?" block with a cream left rule, disclosure line with an info icon, 2-line overview (≥ `sm`), actions: cream "Bunu İzle" (full width on mobile), secondary "Detayları Gör" + watchlist, text button "Başka Bir Şey Seç". Poster (2:3, radius 14px) on the right from `lg`.
- Alternatives below the stage, deliberately quieter: "Ya da *bunlardan biri*", two horizontal surface rows (16:9 thumbnail, title, meta, rating, match). Entrance: staggered `rise-in` (delays scale with `--motion-slow`, so reduced motion removes them). No shuffle/slot animation.

### Takip Ettiklerim (`/following`, `/users/:id`)
- A quiet companion to deciding what to watch — no feed, no social chrome. Header: eyebrow, "Zevkine *yakın insanlar*", one sentence, own counts as inline display numbers ("6 takip ettiğin · 1 takipçin"). Pill search field (48px, `surface/70`) → "Arama sonuçları" or "Takip ettiklerin".
- Member rows (1 column, 2 from `xl`): 44px initials disc, display name (opens the profile), "N takipçi", compact follow button (outline "Takip et" / muted "Takip ediliyor" with check).
- Public profile: back link, 80/96px display initials avatar, eyebrow "CineMatch üyesi", display name, counts; one follow action (cream when not following, full width on phones); own profile links to Film DNA instead. "Zevk özeti": third-person stage headline ("Belirgin bir *zevki var*"), `ShareBars` of liked genres (→ Discover), outline pills for movie/series lean and favourite era; a dashed note while the taste is still forming.

### Bildirimler & akış
- Top bar bell (members only): 40px round ghost button; unread count in a cream pill (18px, tabular, "99+" cap). `/notifications`: editorial header ("Senden sonra *neler oldu?*"), rows like member rows — 44px initials disc, one sentence with the member and title as links, time below, a cream "Yeni" pill and `surface` + `line-strong` border on rows that were unread when the page opened.
- "Son paylaşımlar" on `/following` (hidden when empty): cards with a 68px poster, author line (24px initials, name, time), display title + year + gold star rating, then the review (600 characters, "Devamı" to the title; spoilers behind a tap).

### Listelerim (`/lists`, `/lists/:id`)
- Header like Library/Discover: eyebrow, "Kendi *koleksiyonların*", one sentence; cream "Yeni liste" (right) once lists exist.
- List cards (1 / 2 / 3 / 4 columns): cover of the first four posters side by side (2.2:1 on phones, 16:9 from `sm`; empty list = quiet icon), display name, two-line description, "12 yapım · 3 saat önce güncellendi". Whole card links.
- Sharing: the list form has a "Bağlantıyla paylaş" switch (cream when on) with one line saying who can see it; a public list shows "herkese açık" in its eyebrow and a "Bağlantıyı kopyala" button. The shared page `/liste/:id` is read-only: eyebrow "Paylaşılan liste", title, description, "Hazırlayan: …", the standard `PosterCard` grid; guests get one cream "Kendi listeni oluştur".
- Empty state: dashed panel with three tilted blank poster frames, display "İlk listeni oluştur", one cream action and suggestion pills that prefill the name.
- List page: back link, eyebrow (size · freshness), display title, description, "Düzenle" (secondary) / "Sil" (ghost, red on hover). Rows reuse the Library row language (2:3 poster, display title, meta, rating, `MatchBadge`, "… eklendi") with a "Listeden çıkar" pill.
- `Dialog`: `sidebar` panel, 18px radius (22px top on phones), display title, `animate-rise-in`, scrim `black/60`. Picker rows: 2:3 thumb, name, count, round check (cream when included). "Listeye ekle" = `ListPlus` glass disc on Detail (after a hairline divider), 36px outline button in Library rows.

### Trendler (`/trends`)
- Editorial header like Discover: eyebrow with the source and freshness ("TMDB verisi · 2 saat önce güncellendi"), display "Trendler" + `emphasis` line ("bu hafta yükselenler" / "bugün konuşulanlar"), one sentence separating TMDB's order from the personal match. Two `SegmentedControl`s: Bugün / Bu Hafta and Genel / Filmler / Diziler.
- Ranks 1–3 as a spread: the leader large (large backdrop, left + bottom scrims, "Haftanın bir numarası" eyebrow, display title, tagline from `md`), two and three stacked beside it (from `lg`; below it they sit side by side under the leader, 4:5 on phones). Rank numerals are display type; title, year · Film/Dizi · genres, TMDB rating, `MatchBadge` for members, glass "+" top-right.
- Rank 4 on: "Sıralamanın devamı" rows (1 column, 2 from `xl`) — rank, 16:9 thumbnail with the "+" on its corner, title, meta, rating + match. The whole row opens the detail (stretched title link).
- Staggered `rise-in` (scaled by `--motion-slow`, so reduced motion removes it); skeletons match the final geometry; empty (dashed, link to Discover) and error states.

## Motion
| Token | Value | Use |
|---|---|---|
| `--motion-instant` | 90ms | press feedback |
| `--motion-fast` | 160ms | hover colour, icon nudge |
| `--motion-base` | 240ms | borders, top bar, drawer overlay |
| `--motion-slow` | 420ms | image fade-in, drawer, indicators |
| `--motion-page` | 380ms | route enter (`animate-page-in`, 6px rise + fade) |
| `--motion-poster` | 640ms | artwork zoom on hover (max scale 1.05) |
| `--motion-crossfade` | 1100ms | hero backdrop + ambient colour |

Easing: `ease-standard` (0.2,0,0,1) default · `ease-emphasized` (0.16,1,0.3,1) entrances · `ease-exit` (0.4,0,1,1) dismissals.
Buttons scale to 0.98 on press. Hero auto-advances every 9s, pausing on hover/focus/hidden tab. Hero backdrops load progressively (shown + next), never all up front.
Swipe (future): commit at 120px or 0.6px/ms, max rotation 8° (`motion/tokens.ts#swipe`).
`prefers-reduced-motion`: durations collapse to ~0, carousel stops, shimmer stops.

## Responsive
Desktop-first; breakpoints are Tailwind defaults.
- Recommendations: 5 columns ≥ `xl`, 4 `lg`, 3 `md`, 2 `sm`, 78% peek on mobile (horizontal scroll, snap).
- Trending: fixed clamp(10.5rem, 12.6vw, 14rem) cards, scrolls.
- Discover: 6 / 3 / 2 columns.
- Hero caption (tagline + indicators) hidden below `md`; greeting text hidden below `sm`.
