using AutoPhotoEditor.Helpers;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AutoPhotoEditor
{
    public partial class MainWindow : Window
    {
        private void DisplayImage(byte[] data)
        {
            if (_currentImagePath != null && _currentImagePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                ImageContainerGrid.Background = (Brush)FindResource("CheckerboardBrush");
            }
            else
            {
                ImageContainerGrid.Background = Brushes.White;
            }

            var bitmap = new BitmapImage();
            using var stream = new MemoryStream(data);
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();

            DownloadedImage.Source = bitmap;
            Dispatcher.Invoke(() => ResizeImageToFit(), DispatcherPriority.Loaded);
        }

        private void ResizeImageToFit()
        {
            if (DownloadedImage.Source is not BitmapSource bitmap)
                return;

            double? scale = ImageFit.ComputeScaleToFit(bitmap, ImageScrollViewer);
            if (scale is null)
                return;

            ApplyScale(ImageScaleTransform, scale.Value, ref _initialImageScale);
        }

        private void DownloadedImage_Loaded(object sender, RoutedEventArgs e)
        {
            if (DownloadedImage.Source is not BitmapSource bitmap)
                return;

            ImageScrollViewer.Dispatcher.InvokeAsync(() =>
            {
                double? scale = ImageFit.ComputeScaleToFit(bitmap, ImageScrollViewer);
                if (scale is null)
                    return;

                ApplyScale(ImageScaleTransform, scale.Value, ref _initialImageScale);
            }, DispatcherPriority.Loaded);
        }

        private void ResetImageScaleAndScroll()
        {
            // Reset zoom scale
            ImageScaleTransform.ScaleX = 1.0;
            ImageScaleTransform.ScaleY = 1.0;
            _initialImageScale = 1.0;

            // Reset scroll offsets
            ImageScrollViewer.ScrollToHorizontalOffset(0);
            ImageScrollViewer.ScrollToVerticalOffset(0);

            // Call resize logic on placeholder as well
            Dispatcher.InvokeAsync(() => ResizeImageToFit(), DispatcherPriority.Loaded);
        }

        /// <summary>Applies a uniform scale to a transform and records it as the current minimum zoom.</summary>
        private static void ApplyScale(ScaleTransform transform, double scale, ref double initialScale)
        {
            transform.ScaleX = scale;
            transform.ScaleY = scale;
            initialScale = scale;
        }

        /// <summary>
        /// Shared mouse-wheel zoom: scales around the cursor and keeps that point stationary.
        /// </summary>
        private static void ApplyWheelZoom(ScrollViewer scrollViewer, ScaleTransform scaleTransform, double initialScale, MouseWheelEventArgs e)
        {
            const double zoomFactor = 1.05;
            double oldScale = scaleTransform.ScaleX;
            double newScale = e.Delta > 0 ? oldScale * zoomFactor : oldScale / zoomFactor;

            // Prevent zooming out past the fit scale
            if (newScale < initialScale)
                newScale = initialScale;

            var mousePos = e.GetPosition(scrollViewer);
            double relativeX = (mousePos.X + scrollViewer.HorizontalOffset) / scrollViewer.ExtentWidth;
            double relativeY = (mousePos.Y + scrollViewer.VerticalOffset) / scrollViewer.ExtentHeight;

            scaleTransform.ScaleX = newScale;
            scaleTransform.ScaleY = newScale;

            // Delay scroll adjustment until layout is updated
            scrollViewer.Dispatcher.InvokeAsync(() =>
            {
                double newOffsetX = scrollViewer.ExtentWidth * relativeX - mousePos.X;
                double newOffsetY = scrollViewer.ExtentHeight * relativeY - mousePos.Y;

                scrollViewer.ScrollToHorizontalOffset(newOffsetX);
                scrollViewer.ScrollToVerticalOffset(newOffsetY);
            }, DispatcherPriority.Loaded);
        }

        private void ImageScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DownloadedImage.Source == null)
                return;

            ApplyWheelZoom(ImageScrollViewer, ImageScaleTransform, _initialImageScale, e);
            e.Handled = true;
        }

        private void ImageGrid_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                _isDragging = true;
                _scrollMousePoint = e.GetPosition(ImageScrollViewer);
                _hOffset = ImageScrollViewer.HorizontalOffset;
                _vOffset = ImageScrollViewer.VerticalOffset;
                ((UIElement)sender).CaptureMouse();
            }
        }

        private void ImageGrid_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging)
            {
                Point currentPoint = e.GetPosition(ImageScrollViewer);
                double deltaX = currentPoint.X - _scrollMousePoint.X;
                double deltaY = currentPoint.Y - _scrollMousePoint.Y;

                // Let ScrollViewer clamp offsets internally
                ImageScrollViewer.ScrollToHorizontalOffset(_hOffset - deltaX);
                ImageScrollViewer.ScrollToVerticalOffset(_vOffset - deltaY);
            }
        }

        private void ImageGrid_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDragging)
            {
                _isDragging = false;
                ((UIElement)sender).ReleaseMouseCapture();
            }
        }

        private Border AddThumbnail(string imagePath, string text)
        {
            var thumbImage = new Image
            {
                Source = LoadImage(imagePath, 150, 150), // small decode for performance
                MaxWidth = 100,
                Stretch = Stretch.Uniform,
                Cursor = Cursors.Hand,
                Tag = imagePath
            };

            thumbImage.MouseLeftButtonUp += Thumbnail_Click;

            var textBlock = new TextBlock
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Width = 80,
                Margin = new Thickness(0, 0, 0, 5)
            };

            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stackPanel.Children.Add(textBlock);
            stackPanel.Children.Add(thumbImage);

            var border = new Border
            {
                Child = stackPanel,
                BorderThickness = new Thickness(2),
                BorderBrush = Brushes.Transparent,
                Margin = new Thickness(5),
                CornerRadius = new CornerRadius(4)
            };

            ThumbnailPanel.Children.Add(border);
            return border;
        }

        private void HighlightThumbnail(Border selectedBorder)
        {
            foreach (var child in ThumbnailPanel.Children)
            {
                if (child is Border border)
                    border.BorderBrush = Brushes.Transparent;
            }

            selectedBorder.BorderBrush = Brushes.DeepSkyBlue;
        }

        private void Thumbnail_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Image img)
            {
                var border = FindAncestor<Border>(img);

                // Special comparison case
                if (border?.Tag?.ToString() == "Comparison" || img.Tag?.ToString() == "Comparison")
                {
                    ShowComparisonView();
                    if (border != null)
                        HighlightThumbnail(border);
                    return;
                }

                // Normal image case
                if (img.Tag is string path && File.Exists(path))
                {
                    if (ComparisonGrid.Visibility == Visibility.Visible)
                    {
                        ComparisonGrid.Visibility = Visibility.Collapsed;
                        ImageScrollViewer.Visibility = Visibility.Visible;
                    }

                    _currentImagePath = path;
                    byte[] imageBytes = File.ReadAllBytes(path);
                    DisplayImage(imageBytes);
                    ResetImageScaleAndScroll();

                    if (border != null)
                        HighlightThumbnail(border);
                }
            }
        }

        private void ShowComparisonView()
        {
            if (string.IsNullOrEmpty(_lastOriginalFilePath) || string.IsNullOrEmpty(_lastCleanPngImagePath))
                return;

            ImageScrollViewer.Visibility = Visibility.Collapsed;
            ComparisonGrid.Visibility = Visibility.Visible;

            // Use large decode size to preserve quality, actual fit will be done later
            double decodeMax = 2400; // or whatever is reasonable for memory

            LeftImage.Source = LoadImage(_lastOriginalFilePath, decodeMax, decodeMax);
            RightImage.Source = LoadImage(_lastCleanPngImagePath, decodeMax, decodeMax);

            // Wait for layout to measure before fitting
            Dispatcher.InvokeAsync(() =>
            {
                ResizeComparisonImageToFit(LeftImage, LeftImageScaleTransform, LeftImageScroll, out _initialLeftScale);
                ResizeComparisonImageToFit(RightImage, RightImageScaleTransform, RightImageScroll, out _initialRightScale);
            }, DispatcherPriority.Loaded);
        }

        private void ResizeComparisonImageToFit(Image image, ScaleTransform scaleTransform, ScrollViewer scrollViewer, out double initialScale)
        {
            initialScale = 1.0;

            if (image.Source is not BitmapSource bitmap)
                return;

            double? scale = ImageFit.ComputeScaleToFit(bitmap, scrollViewer);
            if (scale is null)
                return;

            ApplyScale(scaleTransform, scale.Value, ref initialScale);

            // Reset scroll offsets
            scrollViewer.ScrollToHorizontalOffset(0);
            scrollViewer.ScrollToVerticalOffset(0);
        }

        private void ComparisonImageScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is not ScrollViewer scrollViewer)
                return;

            Image img;
            ScaleTransform scaleTransform;
            double initialScale;

            if (scrollViewer == LeftImageScroll)
            {
                img = LeftImage;
                scaleTransform = LeftImageScaleTransform;
                initialScale = _initialLeftScale;
            }
            else if (scrollViewer == RightImageScroll)
            {
                img = RightImage;
                scaleTransform = RightImageScaleTransform;
                initialScale = _initialRightScale;
            }
            else
                return;

            if (img.Source == null)
                return;

            ApplyWheelZoom(scrollViewer, scaleTransform, initialScale, e);
            e.Handled = true;
        }

        private void ComparisonImageGrid_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var scrollViewer = ((FrameworkElement)sender).Tag as ScrollViewer;
            if (scrollViewer == null) return;

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                if (scrollViewer == LeftImageScroll)
                {
                    _isDraggingLeft = true;
                    _scrollMousePointLeft = e.GetPosition(scrollViewer);
                    _hOffsetLeft = scrollViewer.HorizontalOffset;
                    _vOffsetLeft = scrollViewer.VerticalOffset;
                }
                else
                {
                    _isDraggingRight = true;
                    _scrollMousePointRight = e.GetPosition(scrollViewer);
                    _hOffsetRight = scrollViewer.HorizontalOffset;
                    _vOffsetRight = scrollViewer.VerticalOffset;
                }
                ((UIElement)sender).CaptureMouse();
            }
        }

        private void ComparisonImageGrid_MouseMove(object sender, MouseEventArgs e)
        {
            var scrollViewer = ((FrameworkElement)sender).Tag as ScrollViewer;
            if (scrollViewer == null) return;

            if (scrollViewer == LeftImageScroll && _isDraggingLeft)
            {
                Point currentPoint = e.GetPosition(scrollViewer);
                scrollViewer.ScrollToHorizontalOffset(_hOffsetLeft - (currentPoint.X - _scrollMousePointLeft.X));
                scrollViewer.ScrollToVerticalOffset(_vOffsetLeft - (currentPoint.Y - _scrollMousePointLeft.Y));
            }
            else if (scrollViewer == RightImageScroll && _isDraggingRight)
            {
                Point currentPoint = e.GetPosition(scrollViewer);
                scrollViewer.ScrollToHorizontalOffset(_hOffsetRight - (currentPoint.X - _scrollMousePointRight.X));
                scrollViewer.ScrollToVerticalOffset(_vOffsetRight - (currentPoint.Y - _scrollMousePointRight.Y));
            }
        }

        private void ComparisonImageGrid_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingLeft || _isDraggingRight)
            {
                _isDraggingLeft = false;
                _isDraggingRight = false;
                ((UIElement)sender).ReleaseMouseCapture();
            }
        }

        private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T t)
                    return t;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        private static BitmapImage LoadImage(string path, double maxWidth, double maxHeight)
        {
            // Load image metadata first without decoding full bitmap
            var info = new BitmapImage();
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                info.BeginInit();
                info.CacheOption = BitmapCacheOption.OnLoad;
                info.StreamSource = stream;
                info.EndInit();
            }

            double originalWidth = info.PixelWidth;
            double originalHeight = info.PixelHeight;

            // Compute decode size while preserving aspect ratio
            double scale = Math.Min(maxWidth / originalWidth, maxHeight / originalHeight);
            int decodeWidth = (int)(originalWidth * scale);
            int decodeHeight = (int)(originalHeight * scale);

            // Now load the actual downscaled image
            var bitmap = new BitmapImage();
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.DecodePixelWidth = decodeWidth;
                bitmap.DecodePixelHeight = decodeHeight;
                bitmap.EndInit();
                bitmap.Freeze();
            }

            return bitmap;
        }
    }
}
