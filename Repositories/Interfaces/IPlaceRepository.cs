using musafir.Models;

namespace musafir.Repositories.Interfaces
{
    public interface IPlaceRepository : IRepository<Place>
    {
        Task<IReadOnlyList<Place>> GetByCityAsync(int cityId);
    }
}
