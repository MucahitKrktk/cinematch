-- Deterministic synthetic catalog for Phase 9 load tests. Same input → same rows (md5-based pseudo randomness).
\set ON_ERROR_STOP on
SET client_min_messages = warning;
CREATE OR REPLACE FUNCTION pr(i int, k int) RETURNS double precision LANGUAGE sql IMMUTABLE AS
$$ SELECT ('x' || lpad(substr(md5(i::text || ':' || k::text), 1, 8), 16, '0'))::bit(64)::bigint / 4294967296.0 $$;
CREATE OR REPLACE FUNCTION norm(t text) RETURNS text LANGUAGE sql IMMUTABLE AS
$$ SELECT trim(regexp_replace(lower(translate(t, 'İIıŞşĞğÜüÖöÇçÂâÉéÈèÀàÑñ', 'iiissgguuooccaaeeeeaann')), '[^a-z0-9]+', ' ', 'g')) $$;
CREATE OR REPLACE FUNCTION did(prefix text, i int) RETURNS uuid LANGUAGE sql IMMUTABLE AS $$ SELECT md5(prefix || i)::uuid $$;

TRUNCATE interaction_events, user_media_interactions, refresh_tokens, reviews, users, media_credits, people, media_external_ids, media_ratings, media_genres, media, genres CASCADE;

INSERT INTO genres (id, slug, name)
SELECT did('genre', n), slug, name FROM (VALUES
 (1,'action','Aksiyon'),(2,'adventure','Macera'),(3,'animation','Animasyon'),(4,'comedy','Komedi'),(5,'crime','Suç'),(6,'documentary','Belgesel'),
 (7,'drama','Dram'),(8,'family','Aile'),(9,'fantasy','Fantastik'),(10,'history','Tarih'),(11,'horror','Korku'),(12,'music','Müzik'),
 (13,'mystery','Gizem'),(14,'romance','Romantik'),(15,'science-fiction','Bilim Kurgu'),(16,'thriller','Gerilim'),(17,'war','Savaş'),
 (18,'western','Vahşi Batı'),(19,'tv-movie','TV Filmi')) g(n, slug, name);

-- 12,000 media: 70% movies, 30% TV; skewed to recent years; heavy-tailed popularity.
WITH words AS (
  SELECT ARRAY['Dark','Silent','Last','Hidden','Broken','Golden','Lost','Wild','Cold','Burning','Endless','Secret','Crimson','Quiet','Final','Midnight','Iron','Glass','Paper','Electric'] AS a,
         ARRAY['River','Empire','Night','City','Garden','Signal','Mirror','Harbor','Kingdom','Storm','Echo','Frontier','Voyage','Winter','Promise','Machine','Island','Letter','Horizon','Circle'] AS b,
         ARRAY['Gölge','Işık','Şehir','Yıldız','Çığlık','Kış','Deniz','Güneş','Rüzgâr','Sır','Ölüm','Ağaç','Göç','İz','Uçurum'] AS tr,
         ARRAY['US','GB','FR','KR','JP','TR','DE','ES','IT','IN'] AS countries,
         ARRAY['en','en','en','fr','ko','ja','tr','de','es','it','hi'] AS langs
), base AS (
  SELECT i,
    CASE WHEN pr(i,1) < 0.7 THEN 'Movie' ELSE 'TvShow' END AS type,
    2025 - floor(power(pr(i,2), 2.2) * 75)::int AS year,
    pr(i,3) AS r3, pr(i,4) AS r4, pr(i,5) AS r5, pr(i,6) AS r6, pr(i,7) AS r7
  FROM generate_series(1, 12000) i
)
INSERT INTO media (id, type, title, original_title, localized_title, overview, tagline, release_year, release_date, runtime_minutes, poster_path, backdrop_path,
  popularity, is_adult, origin_countries, original_language, status, search_text, created_at_utc, updated_at_utc, last_synced_at_utc, details_synced_at_utc)
SELECT did('media', i), type,
  t.title, t.title, t.title,
  'Sentetik açıklama ' || i || ': ' || t.title || ' hakkında kısa bir özet.',
  CASE WHEN r7 < 0.3 THEN 'Tagline ' || i END,
  year, make_date(year, 1 + (i % 12), 1 + (i % 28)),
  CASE WHEN type = 'Movie' THEN CASE WHEN r3 < 0.03 THEN NULL ELSE 75 + floor(r3 * 115)::int END
       ELSE CASE WHEN r3 < 0.10 THEN NULL ELSE 20 + floor(r3 * 50)::int END END,
  CASE WHEN r4 < 0.95 THEN '/syn/p' || i || '.jpg' END,
  CASE WHEN r5 < 0.85 THEN '/syn/b' || i || '.jpg' END,
  round((0.5 + 1500 * power(r6, 8))::numeric, 3)::double precision,
  i % 100 = 0,
  CASE WHEN r7 < 0.8 THEN ARRAY[countries[1 + (i % 10)]] ELSE ARRAY[countries[1 + (i % 10)], countries[1 + ((i / 10) % 10)]] END,
  langs[1 + (i % 11)], 'Released',
  norm(t.title), now(), now(), now(), now()
FROM base, words,
LATERAL (SELECT CASE WHEN i % 5 = 0 THEN tr[1 + (i % 15)] || ' ' || b[1 + ((i / 15) % 20)]
                     WHEN i % 7 = 0 THEN a[1 + (i % 20)] || ' ' || tr[1 + ((i / 20) % 15)]
                     ELSE a[1 + (i % 20)] || ' ' || b[1 + ((i / 20) % 20)] END
                || CASE WHEN i > 400 THEN ' ' || (i % 97 + 1) ELSE '' END AS title) t;

-- 1–3 genres per title, distinct, provider order.
INSERT INTO media_genres (media_id, genre_id, position)
SELECT did('media', i), did('genre', g), p FROM (
  SELECT i, 0 AS p, 1 + floor(pr(i,10) * 19)::int AS g FROM generate_series(1,12000) i
  UNION ALL SELECT i, 1, 1 + ((floor(pr(i,10) * 19)::int + 1 + floor(pr(i,11) * 18)::int) % 19) FROM generate_series(1,12000) i WHERE pr(i,12) < 0.8
  UNION ALL SELECT i, 2, 1 + ((floor(pr(i,10) * 19)::int + 1 + ((floor(pr(i,11) * 18)::int + 1 + floor(pr(i,13) * 17)::int) % 18)) % 19) FROM generate_series(1,12000) i WHERE pr(i,12) < 0.8 AND pr(i,14) < 0.6
) x ON CONFLICT DO NOTHING;

INSERT INTO media_ratings (media_id, source, value, vote_count, updated_at_utc)
SELECT did('media', i), 'TMDB', round((4 + 5 * (pr(i,20) + pr(i,21)) / 2)::numeric, 1), 20 + floor(pr(i,22) * 20000)::int, now() FROM generate_series(1,12000) i WHERE pr(i,23) < 0.9;
INSERT INTO media_ratings (media_id, source, value, vote_count, updated_at_utc)
SELECT did('media', i), 'IMDb', round((4.5 + 4.5 * (pr(i,24) + pr(i,25)) / 2)::numeric, 1), 100 + floor(pr(i,26) * 500000)::int, now() FROM generate_series(1,12000) i WHERE pr(i,27) < 0.4;

INSERT INTO media_external_ids (provider, external_id, media_id)
SELECT 'tmdb', CASE WHEN pr(i,1) < 0.7 THEN 'movie:' ELSE 'tv:' END || (900000 + i), did('media', i) FROM generate_series(1,12000) i;

-- 30,000 people with Turkish and Latin names; ~9 credits per title.
WITH n AS (SELECT ARRAY['Ahmet','Ayşe','Mehmet','Zeynep','Can','Elif','Oğuz','Şule','İlker','Gül','John','Anna','Pierre','Min-jun','Yuki','Hans','Lucía','Marco','Priya','Olga'] AS f,
                  ARRAY['Yılmaz','Kaya','Demir','Çelik','Şahin','Öztürk','Aydın','Arslan','Smith','Dubois','Kim','Tanaka','Müller','García','Rossi','Patel','Ivanova','Brown','Lee','Koç'] AS l)
INSERT INTO people (id, name, profile_image_url, external_provider, external_id, created_at_utc, updated_at_utc, search_text)
SELECT did('person', i), f[1 + (i % 20)] || ' ' || l[1 + ((i / 20) % 20)] || CASE WHEN i > 400 THEN ' ' || i ELSE '' END,
  CASE WHEN pr(i,30) < 0.7 THEN '/syn/pp' || i || '.jpg' END, 'tmdb', 'person:' || i, now(), now(),
  norm(f[1 + (i % 20)] || ' ' || l[1 + ((i / 20) % 20)] || CASE WHEN i > 400 THEN ' ' || i ELSE '' END)
FROM generate_series(1, 30000) i, n;

INSERT INTO media_credits (id, media_id, person_id, role, character, "order")
SELECT did('credit', i * 10 + k), did('media', i), did('person', 1 + floor(pr(i, 40 + k) * 30000)::int),
  CASE WHEN k = 0 THEN CASE WHEN pr(i,1) < 0.7 THEN 'Director' ELSE 'Creator' END WHEN k = 9 THEN 'Writer' ELSE 'Cast' END,
  CASE WHEN k BETWEEN 1 AND 8 THEN 'Karakter ' || k END, k
FROM generate_series(1,12000) i, generate_series(0,9) k;

-- 2,000 users (password Passw0rd!); u1 new, u2 light (8), u3 mature (300), u4 heavy (3,000), others 5–155.
INSERT INTO users (id, email, display_name, password_hash, created_at_utc, updated_at_utc, onboarding_completed_at_utc)
SELECT did('user', u), CASE u WHEN 1 THEN 'perf-new@example.com' WHEN 2 THEN 'perf-light@example.com' WHEN 3 THEN 'perf-mature@example.com' WHEN 4 THEN 'perf-heavy@example.com' ELSE 'perf-user-' || u || '@example.com' END,
  'Perf ' || u, :'pwhash', now() - interval '200 days', now(), now() - interval '200 days'
FROM generate_series(1, 2000) u;

WITH plan AS (
  SELECT u, CASE u WHEN 1 THEN 0 WHEN 2 THEN 8 WHEN 3 THEN 300 WHEN 4 THEN 3000 ELSE 5 + floor(power(pr(u,50), 2) * 150)::int END AS n FROM generate_series(1,2000) u
), picks AS (
  SELECT u, j, 1 + floor(pr(u * 10000 + j, 51) * 12000)::int AS m, pr(u * 10000 + j, 52) AS r, pr(u * 10000 + j, 53) AS r2, pr(u * 10000 + j, 54) AS r3, pr(u * 10000 + j, 55) AS r4
  FROM plan, generate_series(1, n) j
), rows AS (
  SELECT DISTINCT ON (u, m) u, m, j,
    r < 0.55 AS watched, r >= 0.55 AND r < 0.75 AS watchlist,
    CASE WHEN r < 0.55 THEN CASE WHEN r2 < 0.55 THEN 'Like' WHEN r2 < 0.7 THEN 'Dislike' ELSE 'None' END
         WHEN r >= 0.75 THEN CASE WHEN r2 < 0.6 THEN 'Like' ELSE 'Dislike' END ELSE 'None' END AS reaction,
    r3, r4
  FROM picks ORDER BY u, m, j
)
INSERT INTO user_media_interactions (user_id, media_id, is_watched, watched_at_utc, in_watchlist, watchlisted_at_utc, is_favorite, favorited_at_utc, reaction, reacted_at_utc, rating, rated_at_utc, created_at_utc, updated_at_utc)
SELECT did('user', u), did('media', m),
  watched, CASE WHEN watched THEN now() - make_interval(mins => j * 37) END,
  watchlist, CASE WHEN watchlist THEN now() - make_interval(mins => j * 37) END,
  watched AND reaction = 'Like' AND r3 < 0.2, CASE WHEN watched AND reaction = 'Like' AND r3 < 0.2 THEN now() - make_interval(mins => j * 37) END,
  reaction, CASE WHEN reaction <> 'None' THEN now() - make_interval(mins => j * 37) END,
  CASE WHEN watched AND r4 < 0.15 THEN 1 + floor(r4 / 0.15 * 10)::int END, CASE WHEN watched AND r4 < 0.15 THEN now() - make_interval(mins => j * 37) END,
  now() - make_interval(mins => j * 37), now() - make_interval(mins => j * 37)
FROM rows;

INSERT INTO interaction_events (id, user_id, media_id, type, source, rating, occurred_at_utc)
SELECT md5(i.user_id::text || i.media_id::text || e.type)::uuid, i.user_id, i.media_id, e.type, 'Swipe', CASE WHEN e.type = 'Rated' THEN i.rating END, i.created_at_utc
FROM user_media_interactions i
CROSS JOIN LATERAL (VALUES ('Watched', i.is_watched), ('WatchlistAdded', i.in_watchlist), ('Liked', i.reaction = 'Like'), ('Disliked', i.reaction = 'Dislike'),
  ('Favorited', i.is_favorite), ('Rated', i.rating IS NOT NULL)) e(type, applies)
WHERE e.applies;

-- Skip events (no state), some repeated.
INSERT INTO interaction_events (id, user_id, media_id, type, source, rating, occurred_at_utc)
SELECT did('skip', u * 1000 + k), did('user', u), did('media', 1 + floor(pr(u * 1000 + (k % 25), 60) * 12000)::int), 'Skipped', 'Swipe', NULL, now() - make_interval(days => k % 30)
FROM generate_series(2, 2000) u, generate_series(1, 30) k WHERE pr(u, 61) < 0.5;

ANALYZE;
SELECT (SELECT count(*) FROM media) media, (SELECT count(*) FROM media WHERE type='TvShow') tv, (SELECT count(*) FROM media_genres) media_genres, (SELECT count(*) FROM people) people,
  (SELECT count(*) FROM media_credits) credits, (SELECT count(*) FROM media_ratings) ratings, (SELECT count(*) FROM users) users,
  (SELECT count(*) FROM user_media_interactions) interactions, (SELECT count(*) FROM interaction_events) events;
