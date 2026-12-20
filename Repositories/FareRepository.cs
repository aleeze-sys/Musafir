using Dapper;
using Microsoft.Extensions.Caching.Memory;
using musafir.Data;
using musafir.Models;
using musafir.Repositories.Interfaces;

namespace musafir.Repositories
{
    public class FareRepository : Repository<FareQuote>, IFareRepository
    {
        private readonly ISqlConnectionFactory _connectionFactory;

        public FareRepository(ISqlConnectionFactory connectionFactory, IMemoryCache cache)
            : base(connectionFactory, cache, "FareQuotes",
                "Id, TripId, Mode, EstimatedFarePkr, DurationHours, Notes",
                "TripId", "Mode", "EstimatedFarePkr", "DurationHours", "Notes")
        {
            _connectionFactory = connectionFactory;
        }

        public async Task ReplaceForTripAsync(int tripId, IReadOnlyList<FareQuote> quotes)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();
            using var transaction = connection.BeginTransaction();

            await connection.ExecuteAsync(
                "DELETE FROM FareQuotes WHERE TripId = @TripId",
                new { TripId = tripId },
                transaction);

            foreach (var quote in quotes)
            {
                await connection.ExecuteAsync(
                    """
                    INSERT INTO FareQuotes (TripId, Mode, EstimatedFarePkr, DurationHours, Notes)
                    VALUES (@TripId, @Mode, @EstimatedFarePkr, @DurationHours, @Notes)
                    """,
                    new
                    {
                        TripId = tripId,
                        quote.Mode,
                        quote.EstimatedFarePkr,
                        quote.DurationHours,
                        quote.Notes
                    },
                    transaction);
            }

            transaction.Commit();
            InvalidateCache(tripId);
        }

        public async Task<IReadOnlyList<FareQuote>> GetByTripAsync(int tripId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var quotes = await connection.QueryAsync<FareQuote>(
                """
                SELECT Id, TripId, Mode, EstimatedFarePkr, DurationHours, Notes
                FROM FareQuotes
                WHERE TripId = @TripId
                ORDER BY Id
                """,
                new { TripId = tripId });
            return quotes.ToList();
        }
    }
}