namespace CineMatch.UnitTests.Infrastructure;

/// <summary>Trimmed real-shaped TMDB payloads (no live calls in tests).</summary>
internal static class TmdbFixtures
{
    public const string TrendingPage = """
    {
      "page": 1, "total_pages": 1000, "total_results": 20000,
      "results": [
        { "id": 157336, "media_type": "movie", "title": "Yıldızlararası", "original_title": "Interstellar", "overview": "Solucan deliği…",
          "release_date": "2014-11-05", "genre_ids": [12, 18, 878], "original_language": "en", "poster_path": "/gEU2Q.jpg",
          "backdrop_path": "/xJHok.jpg", "popularity": 145.2, "vote_average": 8.417, "vote_count": 36000, "adult": false },
        { "id": 496243, "media_type": "movie", "title": "Parazit", "original_title": "기생충", "overview": "",
          "release_date": "2019-05-30", "genre_ids": [35, 53, 18], "original_language": "ko", "poster_path": "/7Ii.jpg",
          "backdrop_path": null, "popularity": 80.1, "vote_average": 8.5, "vote_count": 19000, "adult": false },
        { "id": 106379, "media_type": "tv", "name": "Fallout", "original_name": "Fallout", "first_air_date": "2024-04-10",
          "genre_ids": [10759, 10765, 18], "original_language": "en", "origin_country": ["US"], "poster_path": "/c15.jpg",
          "backdrop_path": "/coa.jpg", "popularity": 300.5, "vote_average": 8.2, "vote_count": 5, "adult": false },
        { "id": 999, "media_type": "person", "name": "Someone", "popularity": 50, "vote_average": 0, "vote_count": 0, "adult": false },
        { "id": 1, "media_type": "movie", "title": "Adult", "original_title": "Adult", "genre_ids": [], "poster_path": "/a.jpg",
          "popularity": 1, "vote_average": 0, "vote_count": 0, "adult": true },
        { "id": 2, "media_type": "movie", "title": "No Art", "original_title": "No Art", "genre_ids": [18],
          "poster_path": null, "backdrop_path": null, "popularity": 1, "vote_average": 0, "vote_count": 0, "adult": false },
        { "id": 3, "media_type": "tv", "name": "Talk", "original_name": "Talk", "genre_ids": [10767], "poster_path": "/t.jpg",
          "popularity": 1, "vote_average": 0, "vote_count": 0, "adult": false }
      ]
    }
    """;

    public const string MovieDetails = """
    {
      "id": 157336, "title": "Yıldızlararası", "original_title": "Interstellar", "overview": "", "tagline": "Zamanın ötesinde bir yolculuk.",
      "release_date": "2014-11-05", "runtime": 169, "genres": [{ "id": 12, "name": "Macera" }, { "id": 878, "name": "Bilim-Kurgu" }],
      "original_language": "en", "origin_country": [], "production_countries": [{ "iso_3166_1": "US", "name": "USA" }, { "iso_3166_1": "GB", "name": "UK" }],
      "poster_path": "/gEU2Q.jpg", "backdrop_path": "/xJHok.jpg", "popularity": 145.2, "vote_average": 8.4, "vote_count": 36000,
      "adult": false, "status": "Released", "imdb_id": "tt0816692",
      "credits": {
        "cast": [ { "id": 10297, "name": "Matthew McConaughey", "character": "Cooper", "order": 0, "profile_path": "/m.jpg" },
                  { "id": 1813, "name": "Anne Hathaway", "character": "Brand", "order": 1, "profile_path": null } ],
        "crew": [ { "id": 525, "name": "Christopher Nolan", "job": "Director" }, { "id": 525, "name": "Christopher Nolan", "job": "Writer" },
                  { "id": 527, "name": "Jonathan Nolan", "job": "Writer" }, { "id": 9, "name": "Hans Zimmer", "job": "Original Music Composer" } ]
      }
    }
    """;

    public const string MovieDetailsEnglish = """{ "id": 157336, "overview": "The adventures of a group of explorers…", "popularity": 1, "vote_average": 0, "vote_count": 0, "adult": false }""";

    public const string TvDetails = """
    {
      "id": 106379, "name": "Fallout", "original_name": "Fallout", "overview": "Nükleer sonrası…", "tagline": null,
      "first_air_date": "2024-04-10", "episode_run_time": [], "last_episode_to_air": { "runtime": 61 },
      "genres": [{ "id": 10759, "name": "Aksiyon & Macera" }], "original_language": "en", "origin_country": ["US"],
      "poster_path": "/c15.jpg", "backdrop_path": "/coa.jpg", "popularity": 300.5, "vote_average": 8.2, "vote_count": 2000,
      "adult": false, "status": "Returning Series", "created_by": [{ "id": 77, "name": "Graham Wagner" }],
      "credits": { "cast": [], "crew": [] }, "external_ids": { "imdb_id": "tt12637874" }
    }
    """;
}
