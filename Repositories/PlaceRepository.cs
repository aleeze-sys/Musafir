using Dapper;
using Microsoft.Extensions.Caching.Memory;
using musafir.Data;
using musafir.Models;
using musafir.Repositories.Interfaces;

namespace musafir.Repositories
{
    public class PlaceRepository : Repository<Place>, IPlaceRepository
    {
        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly IMemoryCache _cache;

        public PlaceRepository(ISqlConnectionFactory connectionFactory, IMemoryCache cache)
            : base(connectionFactory, cache, "Places",
                "Id, CityId, Name, Category, Kind, Description",
                "CityId", "Name", "Category", "Kind", "Description")
        {
            _connectionFactory = connectionFactory;
            _cache = cache;
        }

        public override async Task<int> AddAsync(Place entity)
        {
            var id = await base.AddAsync(entity);
            _cache.Remove($"Places:city:{entity.CityId}");
            return id;
        }

        public override async Task<bool> UpdateAsync(Place entity)
        {
            var updated = await base.UpdateAsync(entity);
            _cache.Remove($"Places:city:{entity.CityId}");
            return updated;
        }

        public override async Task<bool> DeleteAsync(int id)
        {
            var existing = await base.GetByIdAsync(id);
            var deleted = await base.DeleteAsync(id);
            if (existing != null)
                _cache.Remove($"Places:city:{existing.CityId}");
            return deleted;
        }

        public async Task<IReadOnlyList<Place>> GetByCityAsync(int cityId)
        {
            var key = $"Places:city:{cityId}";
            if (_cache.TryGetValue(key, out IReadOnlyList<Place>? cached) && cached != null)
                return cached;

            using var connection = _connectionFactory.CreateConnection();
            var places = (await connection.QueryAsync<Place>(
                """
                SELECT p.Id, p.CityId, c.Name AS CityName, c.Province,
                       p.Name, p.Category, p.Kind, p.Description
                FROM Places p
                INNER JOIN Cities c ON c.Id = p.CityId
                WHERE p.CityId = @CityId
                ORDER BY p.Kind, p.Name
                """, new { CityId = cityId })).ToList();
            _cache.Set(key, places, TimeSpan.FromMinutes(10));
            return places;
        }
    }
}
