using Dapper;
using Microsoft.Extensions.Caching.Memory;
using musafir.Data;
using musafir.Models;
using musafir.Repositories.Interfaces;

namespace musafir.Repositories
{
    public class CityRepository : Repository<City>, ICityRepository
    {
        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly IMemoryCache _cache;

        public CityRepository(ISqlConnectionFactory connectionFactory, IMemoryCache cache)
            : base(connectionFactory, cache, "Cities",
                "Id, Name, Province, Latitude, Longitude",
                "Name", "Province", "Latitude", "Longitude")
        {
            _connectionFactory = connectionFactory;
            _cache = cache;
        }

        public async Task<IReadOnlyList<City>> SearchAsync(string term)
        {
            var cleaned = term.Trim().Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
            var key = "Cities:search:" + cleaned.ToLowerInvariant();
            if (_cache.TryGetValue(key, out IReadOnlyList<City>? cached) && cached != null)
                return cached;

            using var connection = _connectionFactory.CreateConnection();
            var cities = (await connection.QueryAsync<City>(
                "SELECT Id, Name, Province, Latitude, Longitude FROM Cities WHERE Name LIKE @Like OR Province LIKE @Like ORDER BY Name",
                new { Like = "%" + cleaned + "%" })).ToList();
            _cache.Set(key, cities, TimeSpan.FromMinutes(5));
            return cities;
        }

        public async Task<IReadOnlyList<City>> GetByIdsAsync(IEnumerable<int> ids)
        {
            var idList = ids.Distinct().ToList();
            if (idList.Count == 0) return Array.Empty<City>();
            using var connection = _connectionFactory.CreateConnection();
            var cities = await connection.QueryAsync<City>(
                "SELECT Id, Name, Province, Latitude, Longitude FROM Cities WHERE Id IN @Ids", new { Ids = idList });
            return cities.ToList();
        }
    }
}
