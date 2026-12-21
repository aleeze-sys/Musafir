using Dapper;
using musafir.Data;
using musafir.Models;
using musafir.Repositories.Interfaces;

namespace musafir.Repositories
{
    public class TripRepository : ITripRepository
    {
        private readonly ISqlConnectionFactory _connectionFactory;

        public TripRepository(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<int> CreateAsync(string userId, string title, int originCityId, int destinationCityId, DateTime? travelDate, int travellers, IReadOnlyList<int> stopCityIds)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();
            using var transaction = connection.BeginTransaction();

            var tripId = await connection.ExecuteScalarAsync<int>(
                """
                INSERT INTO Trips (UserId, Title, OriginCityId, DestinationCityId, TravelDate, Travellers)
                OUTPUT INSERTED.Id
                VALUES (@UserId, @Title, @OriginCityId, @DestinationCityId, @TravelDate, @Travellers)
                """,
                new
                {
                    UserId = userId,
                    Title = title,
                    OriginCityId = originCityId,
                    DestinationCityId = destinationCityId,
                    TravelDate = travelDate?.Date,
                    Travellers = travellers
                },
                transaction);

            for (var index = 0; index < stopCityIds.Count; index++)
            {
                await connection.ExecuteAsync(
                    """
                    INSERT INTO TripStops (TripId, CityId, StopOrder)
                    VALUES (@TripId, @CityId, @StopOrder)
                    """,
                    new { TripId = tripId, CityId = stopCityIds[index], StopOrder = index + 1 },
                    transaction);
            }

            transaction.Commit();
            return tripId;
        }

        public async Task<bool> DeleteForUserAsync(int tripId, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();
            using var transaction = connection.BeginTransaction();
            const string owned = "SELECT Id FROM Trips WHERE Id = @tripId AND UserId = @userId";
            var args = new { tripId, userId };
            await connection.ExecuteAsync($"DELETE FROM FareQuotes WHERE TripId IN ({owned}); DELETE FROM TripStops WHERE TripId IN ({owned});", args, transaction);
            var rows = await connection.ExecuteAsync("DELETE FROM Trips WHERE Id = @tripId AND UserId = @userId", args, transaction);
            transaction.Commit();
            return rows > 0;
        }

        public async Task<IReadOnlyList<Trip>> ListForUserAsync(string userId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var trips = (await connection.QueryAsync<Trip>(TripSql + " WHERE t.UserId = @UserId ORDER BY t.CreatedAt DESC", new { UserId = userId })).ToList();
            await AttachStopsAsync(connection, trips);
            return trips;
        }

        public async Task<Trip?> GetForUserAsync(int tripId, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var trip = await connection.QuerySingleOrDefaultAsync<Trip>(
                TripSql + " WHERE t.Id = @TripId AND t.UserId = @UserId",
                new { TripId = tripId, UserId = userId });

            if (trip == null)
            {
                return null;
            }

            await AttachStopsAsync(connection, new List<Trip> { trip });
            return trip;
        }

        private const string TripSql = """
            SELECT
                t.Id,
                t.UserId,
                t.Title,
                t.OriginCityId,
                oc.Name AS OriginName,
                oc.Province AS OriginProvince,
                oc.Latitude AS OriginLatitude,
                oc.Longitude AS OriginLongitude,
                t.DestinationCityId,
                dc.Name AS DestinationName,
                dc.Province AS DestinationProvince,
                dc.Latitude AS DestinationLatitude,
                dc.Longitude AS DestinationLongitude,
                t.TravelDate,
                t.Travellers,
                t.CreatedAt
            FROM Trips t
            INNER JOIN Cities oc ON oc.Id = t.OriginCityId
            INNER JOIN Cities dc ON dc.Id = t.DestinationCityId
            """;

        private static async Task AttachStopsAsync(System.Data.IDbConnection connection, List<Trip> trips)
        {
            if (trips.Count == 0)
            {
                return;
            }

            var stops = await connection.QueryAsync<TripStop>(
                """
                SELECT
                    s.Id,
                    s.TripId,
                    s.CityId,
                    s.StopOrder,
                    c.Name AS CityName,
                    c.Province,
                    c.Latitude,
                    c.Longitude
                FROM TripStops s
                INNER JOIN Cities c ON c.Id = s.CityId
                WHERE s.TripId IN @TripIds
                ORDER BY s.StopOrder
                """,
                new { TripIds = trips.Select(trip => trip.Id).ToArray() });

            var lookup = stops.GroupBy(stop => stop.TripId).ToDictionary(group => group.Key, group => group.ToList());
            foreach (var trip in trips)
            {
                if (lookup.TryGetValue(trip.Id, out var tripStops))
                {
                    trip.Stops = tripStops;
                }
            }
        }
    }
}