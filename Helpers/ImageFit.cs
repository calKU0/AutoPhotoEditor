using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace AutoPhotoEditor.Helpers
{
    public static class ImageFit
    {
        /// <summary>
        /// Computes the uniform scale needed to fit <paramref name="bitmap"/> inside the
        /// viewport of <paramref name="container"/>, in device-independent units. Never
        /// upscales (result is capped at 1.0). Returns <c>null</c> when the container size
        /// is not yet known, so callers can skip adjusting the transform.
        /// </summary>
        public static double? ComputeScaleToFit(BitmapSource bitmap, ScrollViewer container)
        {
            double containerWidth = container.ViewportWidth;
            double containerHeight = container.ViewportHeight;

            // Fallback in case the viewport is not measured yet.
            if (containerWidth <= 0 || containerHeight <= 0)
            {
                containerWidth = container.ActualWidth;
                containerHeight = container.ActualHeight;
            }

            if (containerWidth <= 0 || containerHeight <= 0)
                return null;

            double imageWidth = bitmap.PixelWidth / (bitmap.DpiX / 96.0);
            double imageHeight = bitmap.PixelHeight / (bitmap.DpiY / 96.0);

            if (imageWidth <= 0 || imageHeight <= 0)
                return null;

            double scale = Math.Min(containerWidth / imageWidth, containerHeight / imageHeight);
            return scale < 1.0 ? scale : 1.0;
        }
    }
}
