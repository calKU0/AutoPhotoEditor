namespace AutoPhotoEditor.Services
{
    public interface IImageProcessingService
    {
        /// <summary>
        /// Processes the image into the temp/staging folder and archives the original.
        /// Nothing is written to the output folders — call <see cref="SaveToOutputAsync"/> to commit.
        /// </summary>
        /// <param name="filePath">Input image file path.</param>
        /// <param name="options">The transformations to apply.</param>
        /// <param name="statusCallback">Receives progress messages.</param>
        /// <param name="token">Cancellation token.</param>
        Task<ProcessedImages> ProcessImageAsync(
            string filePath,
            ImageProcessingOptions options,
            Action<string> statusCallback,
            CancellationToken token);

        /// <summary>Copies the staged results into the output folders and archives the clean PNG.</summary>
        Task SaveToOutputAsync(ProcessedImages processed);

        /// <summary>Deletes every temp/staging file produced for the given result.</summary>
        void DiscardTemp(ProcessedImages processed);
    }
}
