using musafir.Models;

namespace musafir.Repositories.Interfaces
{
    public interface ITripRepository
    {
        Task<int> CreateAsync(string userId, string title, int originCityId, int destinationCityId, DateTime? travelDate, int travellers, IReadOnlyList<int> stopCityIds);
        Task<IReadOnlyList<Trip>> ListForUserAsync(string userId);
        Task<bool> DeleteForUserAsync(int tripId, string userId);
        Task<Trip?> GetForUserAsync(int tripId, string userId);
    }
}