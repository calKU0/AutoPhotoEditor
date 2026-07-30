namespace AutoPhotoEditor.Services
{
    /// <summary>
    /// Result of processing one image. All output paths point into the temp/staging folder —
    /// nothing is written to the output folders until <see cref="IImageProcessingService.SaveToOutputAsync"/>
    /// is called. The original has already been moved into the archive folder.
    /// </summary>
    /// <param name="SourcePath">The archived original image.</param>
    /// <param name="WatermarkedPath">Staged watermarked image, or null when no watermark was applied.</param>
    /// <param name="WithoutWatermarkPath">Staged processed image without watermark (always produced).</param>
    /// <param name="CleanPngPath">Staged cropped-only PNG, or null when the image was not cropped.</param>
    /// <param name="TempArtifacts">Every temp file produced, for cleanup via <see cref="IImageProcessingService.DiscardTemp"/>.</param>
    public record ProcessedImages(
        string SourcePath,
        string? WatermarkedPath,
        string WithoutWatermarkPath,
        string? CleanPngPath,
        IReadOnlyList<string> TempArtifacts);
}
