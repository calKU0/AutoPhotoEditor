using AutoPhotoEditor.Models;

namespace AutoPhotoEditor.Repositories
{
    /// <summary>
    /// Read access to product cards (cdn.TwrKarty).
    /// </summary>
    public interface IProductRepository
    {
        /// <summary>
        /// Finds every distinct product matching the given code, EAN, or 13-digit additional code.
        /// Returns an empty list when nothing matches.
        /// </summary>
        Task<IReadOnlyList<Product>> FindAllByEanOrCodeAsync(string code);

        /// <summary>Finds a product by its internal id (twr_gidnumer). Returns null if not found.</summary>
        Task<Product?> FindByIdAsync(int id);
    }
}
