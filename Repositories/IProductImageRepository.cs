namespace AutoPhotoEditor.Repositories
{
    /// <summary>
    /// Persists product photos as attachments on a product card via CDN XL stored procedures.
    /// </summary>
    public interface IProductImageRepository
    {
        /// <summary>
        /// Attaches each image to the given product. Returns one entry per input image, in order:
        /// the created attachment id (DabId), or <c>null</c> when that image failed to attach.
        /// </summary>
        Task<IReadOnlyList<int?>> AttachAsync(
            int productId,
            string extension,
            IReadOnlyList<(byte[] ImageData, bool Watermarked)> images,
            string operatorIdent);

        /// <summary>
        /// Detaches the given attachments (DabIds). Null/invalid entries are skipped.
        /// Returns false as soon as any detach fails.
        /// </summary>
        Task<bool> DetachAsync(IReadOnlyList<int?> dabIds);
    }
}
