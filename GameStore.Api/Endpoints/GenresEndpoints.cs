using GameStore.Api.Data;
using GameStore.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

// WHY: We fix the namespace to match the rest of the project (GameStore.Api.Endpoints).
// A namespace is like a "last name" for your class — it must be consistent so the compiler
// and other developers can find it without confusion.
namespace GameStore.Api.Endpoints
{
    public static class GenresEndpoints
    {
        const string GenresCacheKey = "genres";

        public static void MapGenresEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/genres");

            // GET /genres
            group.MapGet("/", async (GameStoreContext dbContext, IMemoryCache cache, ILoggerFactory loggerFactory) =>
            {
                var logger = loggerFactory.CreateLogger("GenresEndpoints");

                // below lambda will either get the data from cache or create the cache entry.
                var genres = await cache.GetOrCreateAsync(GenresCacheKey, async entry =>
                {
                    // this will only run on a cache miss, so we don't hit the database every time. The cache will store the result for 10 minutes.
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                    // this will log a message to the console when we have a cache miss, so we can see when the database is being queried.
                    logger.LogInformation("Cache miss for genres, querying database...");

                    return await dbContext.Genres
                    .Select(g => new GenreDTO(g.Id, g.Name))
                    .AsNoTracking() // AsNoTracking() tells EF Core we don't need to track changes to these entities, which improves performance for read-only queries.
                    .ToListAsync();
                });

                return Results.Ok(genres);

            });
        }

    }
}