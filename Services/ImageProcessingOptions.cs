namespace AutoPhotoEditor.Services
{
    /// <summary>User-selected options for a single image-processing run.</summary>
    public record ImageProcessingOptions(
        bool RemoveBackground,
        bool Crop,
        bool Scale,
        bool AddWatermark,
        string Extension,
        string Model);
}
