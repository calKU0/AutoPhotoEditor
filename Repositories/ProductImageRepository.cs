using Dapper;
using Microsoft.Data.SqlClient;
using System.Data;

namespace AutoPhotoEditor.Repositories
{
    public class ProductImageRepository : IProductImageRepository
    {
        private const string AttachProc = "dbo.DodajZdjecieDoTowaru";
        private const string DetachProc = "dbo.UsunZdjecieTowaru";

        private readonly string _connectionString;

        public ProductImageRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<IReadOnlyList<int?>> AttachAsync(
            int productId,
            string extension,
            IReadOnlyList<(byte[] ImageData, bool Watermarked)> images,
            string operatorIdent)
        {
            if (productId <= 0)
                throw new ArgumentOutOfRangeException(nameof(productId));
            if (string.IsNullOrWhiteSpace(extension))
                throw new ArgumentException("Extension required", nameof(extension));
            if (images is null || images.Count == 0)
                throw new ArgumentException("At least one image is required.", nameof(images));

            var insertedIds = new List<int?>(images.Count);

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            foreach (var (imageBytes, watermarked) in images)
            {
                var parameters = new DynamicParameters();
                parameters.Add("@twrId", productId, DbType.Int32);
                parameters.Add("@zalacznikRozszerzenie", extension, DbType.AnsiString, size: 29);
                parameters.Add("@logo", watermarked, DbType.Boolean);
                parameters.Add("@operator", operatorIdent, DbType.AnsiString, size: 15);
                parameters.Add("@zalacznikDane", imageBytes, DbType.Binary, size: -1);
                parameters.Add("@DabId", dbType: DbType.Int32, direction: ParameterDirection.Output);
                parameters.Add("@RETURN_VALUE", dbType: DbType.Int32, direction: ParameterDirection.ReturnValue);

                await connection.ExecuteAsync(
                    new CommandDefinition(AttachProc, parameters, commandType: CommandType.StoredProcedure))
                    .ConfigureAwait(false);

                int returnCode = parameters.Get<int?>("@RETURN_VALUE") ?? -999;
                insertedIds.Add(returnCode == 0 ? parameters.Get<int?>("@DabId") : null);
            }

            return insertedIds;
        }

        public async Task<bool> DetachAsync(IReadOnlyList<int?> dabIds)
        {
            if (dabIds is null || dabIds.Count == 0)
                throw new ArgumentException("At least one attachment id is required.", nameof(dabIds));

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            foreach (var dabId in dabIds)
            {
                // Skip entries that were never inserted (null) or are invalid.
                if (dabId is null || dabId <= 0)
                    continue;

                var parameters = new DynamicParameters();
                parameters.Add("@DabId", dabId.Value, DbType.Int32);
                parameters.Add("@RETURN_VALUE", dbType: DbType.Int32, direction: ParameterDirection.ReturnValue);

                await connection.ExecuteAsync(
                    new CommandDefinition(DetachProc, parameters, commandType: CommandType.StoredProcedure))
                    .ConfigureAwait(false);

                int returnCode = parameters.Get<int?>("@RETURN_VALUE") ?? -999;
                if (returnCode != 0)
                    return false; // If any delete fails, stop and return false
            }

            return true;
        }
    }
}
