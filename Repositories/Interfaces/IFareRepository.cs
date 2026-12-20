using musafir.Models;

namespace musafir.Repositories.Interfaces
{
    public interface IFareRepository : IRepository<FareQuote>
    {
        Task ReplaceForTripAsync(int tripId, IReadOnlyList<FareQuote> quotes);
        Task<IReadOnlyList<FareQuote>> GetByTripAsync(int tripId);
    }
}
