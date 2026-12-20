using musafir.Models;

namespace musafir.Repositories.Interfaces
{
    public interface ICityRepository : IRepository<City>
    {
        Task<IReadOnlyList<City>> SearchAsync(string term);
        Task<IReadOnlyList<City>> GetByIdsAsync(IEnumerable<int> ids);
    }
}
