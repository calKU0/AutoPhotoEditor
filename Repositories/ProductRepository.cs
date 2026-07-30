using AutoPhotoEditor.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace AutoPhotoEditor.Repositories
{
    public class ProductRepository : IProductRepository
    {
        private readonly string _connectionString;

        public ProductRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<IReadOnlyList<Product>> FindAllByEanOrCodeAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return Array.Empty<Product>();

            const string sql = @"
                SELECT DISTINCT
                    ISNULL(twr_gidnumer, 0) AS Id,
                    ISNULL(twr_kod, '')     AS Code,
                    ISNULL(twr_nazwa, '')   AS Name,
                    ISNULL(twr_ean, '')     AS EAN
                FROM cdn.TwrKarty WITH (NOLOCK)
                LEFT JOIN cdn.TwrKody WITH (NOLOCK)
                    ON TwK_TwrNumer = Twr_GIDNumer AND LEN(twk_kod) = 13
                WHERE twr_kod = @code OR twr_ean = @code OR TwK_Kod = @code
                ORDER BY Name;";

            using var connection = new SqlConnection(_connectionString);
            var products = await connection.QueryAsync<Product>(sql, new { code = code.Trim() });
            return products.ToList();
        }

        public async Task<Product?> FindByIdAsync(int id)
        {
            if (id <= 0)
                return null;

            const string sql = @"
                SELECT TOP 1
                    ISNULL(twr_gidnumer, 0) AS Id,
                    ISNULL(twr_kod, '')     AS Code,
                    ISNULL(twr_nazwa, '')   AS Name,
                    ISNULL(twr_ean, '')     AS EAN
                FROM cdn.TwrKarty
                WHERE twr_gidnumer = @id;";

            using var connection = new SqlConnection(_connectionString);
            return await connection.QuerySingleOrDefaultAsync<Product>(sql, new { id });
        }
    }
}
