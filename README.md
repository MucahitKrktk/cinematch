# CineMatch

[![CI](https://github.com/MucahitKrktk/cinematch/actions/workflows/ci.yml/badge.svg)](https://github.com/MucahitKrktk/cinematch/actions/workflows/ci.yml)

A movie and TV platform for people who cannot decide what to watch. It learns your taste from your likes and ratings and recommends what to watch next. A React web app and a Flutter mobile app share one .NET 8 API.

## Features

- **Personal recommendations** based on a taste profile built from likes and ratings
- **Swipe discovery** for quick decisions
- **Library**: titles to watch, watched titles with hearts, ratings and shareable lists
- **Community**: reviews with spoiler flags, and following other members
- **Catalog** kept up to date from TMDB by a background worker

## Tech stack

| Part | Technologies |
|---|---|
| API | C#, ASP.NET Core (.NET 8), Entity Framework Core, FluentValidation, JWT |
| Web | React, TypeScript, Vite, TanStack Query |
| Mobile | Flutter, go_router |
| Data | PostgreSQL 16 |
| Quality | Unit and integration tests, Playwright, GitHub Actions |

## Architecture

```text
apps/
  api/      .NET 8 Web API (Clean Architecture)
  web/      React and TypeScript single-page app
  mobile/   Flutter app
docs/       architecture, operations and design system
ops/        smoke test, backup and restore scripts
```

Dependencies point inward: `Api → Infrastructure → Application → Domain`. Only the sync layer talks to TMDB, so the stored catalog stays available if TMDB is down. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for details.

## Run locally

You need Docker.

```sh
cp .env.example .env
# Set POSTGRES_PASSWORD and JWT_SIGNING_KEY in .env
docker compose up --build
```

Open http://localhost:8088. A TMDB key is optional: with `CATALOG_ALLOW_DEVELOPMENT=true`, the app uses a small built-in catalog.

## Tests

```sh
dotnet test apps/api/CineMatch.sln
cd apps/web && npm ci && npm test
```

## Credits

This product uses the TMDB API but is not endorsed or certified by TMDB.
