using Dapper;
using Microsoft.Extensions.Caching.Memory;
using musafir.Data;
using musafir.Repositories.Interfaces;
using System.Reflection;

namespace musafir.Repositories
{
    // Generic Dapper repository for entities stored in a single table.
    // Table and column names are supplied only by our own repository classes.
    public class Repository<T> : IRepository<T> where T : class
    {
        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly IMemoryCache _cache;
        private readonly string _tableName;
        private readonly string _selectColumns;
        private readonly string[] _writableColumns;
        private readonly string _cachePrefix = typeof(T).FullName ?? typeof(T).Name;

        public Repository(
            ISqlConnectionFactory connectionFactory,
            IMemoryCache cache,
            string tableName,
            string selectColumns,
            params string[] writableColumns)
        {
            _connectionFactory = connectionFactory;
            _cache = cache;
            _tableName = tableName;
            _selectColumns = selectColumns;
            _writableColumns = writableColumns;
        }

        public virtual async Task<IReadOnlyList<T>> GetAllAsync()
        {
            var key = $"{_cachePrefix}:all";
            if (_cache.TryGetValue(key, out IReadOnlyList<T>? cached) && cached != null)
                return cached;

            using var connection = _connectionFactory.CreateConnection();
            var rows = (await connection.QueryAsync<T>($"SELECT {_selectColumns} FROM {_tableName} ORDER BY Id")).ToList();
            _cache.Set(key, rows, TimeSpan.FromMinutes(10));
            return rows;
        }

        public virtual async Task<T?> GetByIdAsync(int id)
        {
            var key = $"{_cachePrefix}:id:{id}";
            if (_cache.TryGetValue(key, out T? cached))
                return cached;

            using var connection = _connectionFactory.CreateConnection();
            var entity = await connection.QuerySingleOrDefaultAsync<T>(
                $"SELECT {_selectColumns} FROM {_tableName} WHERE Id = @Id", new { Id = id });
            if (entity != null)
                _cache.Set(key, entity, TimeSpan.FromMinutes(10));
            return entity;
        }

        public virtual async Task<int> AddAsync(T entity)
        {
            var parameters = BuildParameters(entity, _writableColumns);
            var columns = string.Join(", ", _writableColumns);
            var values = string.Join(", ", _writableColumns.Select(column => "@" + column));

            using var connection = _connectionFactory.CreateConnection();
            var id = await connection.ExecuteScalarAsync<int>(
                $"INSERT INTO {_tableName} ({columns}) OUTPUT INSERTED.Id VALUES ({values})", parameters);
            InvalidateCache(id);
            return id;
        }

        public virtual async Task<bool> UpdateAsync(T entity)
        {
            var idProperty = typeof(T).GetProperty("Id", BindingFlags.Public | BindingFlags.Instance)
                ?? throw new InvalidOperationException($"{typeof(T).Name} must have an Id property.");
            var id = Convert.ToInt32(idProperty.GetValue(entity));
            var parameters = BuildParameters(entity, _writableColumns);
            parameters.Add("Id", id);
            var assignments = string.Join(", ", _writableColumns.Select(column => $"{column} = @{column}"));

            using var connection = _connectionFactory.CreateConnection();
            var affected = await connection.ExecuteAsync(
                $"UPDATE {_tableName} SET {assignments} WHERE Id = @Id", parameters);
            InvalidateCache(id);
            return affected > 0;
        }

        public virtual async Task<bool> DeleteAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var affected = await connection.ExecuteAsync($"DELETE FROM {_tableName} WHERE Id = @Id", new { Id = id });
            InvalidateCache(id);
            return affected > 0;
        }

        protected void InvalidateCache(int id)
        {
            _cache.Remove($"{_cachePrefix}:all");
            _cache.Remove($"{_cachePrefix}:id:{id}");
        }

        private static DynamicParameters BuildParameters(T entity, IEnumerable<string> columns)
        {
            var parameters = new DynamicParameters();
            foreach (var column in columns)
            {
                var property = typeof(T).GetProperty(column, BindingFlags.Public | BindingFlags.Instance)
                    ?? throw new InvalidOperationException($"Property {column} was not found on {typeof(T).Name}.");
                parameters.Add(column, property.GetValue(entity));
            }
            return parameters;
        }
    }
}
