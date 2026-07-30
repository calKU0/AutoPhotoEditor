using AutoPhotoEditor.Services;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using Path = System.IO.Path;

namespace AutoPhotoEditor
{
    public partial class MainWindow : Window
    {
        private void StartFolderWatcher()
        {
            _folderWatcher?.Dispose();
            _folderWatcher = new FolderWatcher(_inputFolder, async filePath =>
            {
                await ProcessImage(filePath);
            });
        }

        private async Task ProcessImage(string filePath)
        {
            // Serialize processing so files dropped in quick succession don't race
            // over the shared "current image" state and the cancellation source.
            await _processingLock.WaitAsync();

            _cts?.Dispose();
            _cts = new CancellationTokenSource();

            try
            {
                if (!ConfirmDiscardPrevious())
                    return;

                ImageProcessingOptions options = null!;
                Dispatcher.Invoke(() =>
                {
                    ShowLoading(true);
                    ChangeButtonsActive(false);
                    options = ReadProcessingOptions();
                });

                ProcessedImages processed = await _imageService.ProcessImageAsync(filePath, options, UpdateLoadingStatus, _cts.Token);

                _lastProcessed = processed;
                _lastProcessedImagePath = processed.WatermarkedPath ?? processed.WithoutWatermarkPath;
                _lastCroppedOnlyPath = processed.WithoutWatermarkPath;
                _lastCleanPngImagePath = processed.CleanPngPath;
                _lastOriginalFilePath = processed.SourcePath;
                _currentImagePath = _lastProcessedImagePath;

                byte[] imageBytes = await File.ReadAllBytesAsync(_lastProcessedImagePath);

                Dispatcher.Invoke(() => PresentProcessedImage(imageBytes));
            }
            catch (OperationCanceledException)
            {
                Dispatcher.Invoke(() =>
                {
                    MessageBox.Show("Zatrzymano.", "Informacja", MessageBoxButton.OK, MessageBoxImage.Information);
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    MessageBox.Show($"Błąd przy przetwarzaniu pliku. {ex}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
                });
            }
            finally
            {
                Dispatcher.Invoke(() => ShowLoading(false));
                _processingLock.Release();
            }
        }

        /// <summary>
        /// If a previous image is still awaiting a decision, ask whether to drop it.
        /// Returns false when the user cancels (processing should stop).
        /// </summary>
        private bool ConfirmDiscardPrevious()
        {
            if (_lastProcessed is null)
                return true;

            MessageBoxResult result = MessageBoxResult.None;
            Dispatcher.Invoke(() =>
            {
                result = MessageBox.Show("Nie zapisano zdjęcia. Czy przejść do obróbki następnego bez zapisu?", "Potwierdź",
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            });

            if (result != MessageBoxResult.Yes)
                return false;

            _imageService.DiscardTemp(_lastProcessed);

            _lastProcessed = null;
            _lastProcessedImagePath = null;
            _lastCroppedOnlyPath = null;
            _lastCleanPngImagePath = null;
            _currentImagePath = null;

            return true;
        }

        /// <summary>Reads the processing options from the UI. Must be called on the UI thread.</summary>
        private ImageProcessingOptions ReadProcessingOptions()
        {
            bool removeBg = RemoveBackgroundCheckbox.IsChecked ?? false;
            bool crop = CropCheckbox.IsChecked ?? false;
            bool scale = ScaleCheckBox.IsChecked ?? false;
            bool addWatermark = WatermarkCheckbox.IsChecked ?? false;

            var selectedExtension = FileExtensionCombobox.SelectedItem as ComboBoxItem;
            string extension = (selectedExtension?.Content?.ToString() ?? "jpg").ToLowerInvariant();

            var selectedModel = AiModelCombobox.SelectedItem as ComboBoxItem;
            string model = (selectedModel?.Tag?.ToString() ?? "u2net").ToLowerInvariant();

            return new ImageProcessingOptions(removeBg, crop, scale, addWatermark, extension, model);
        }

        /// <summary>Displays the processed image and builds its thumbnails. Must be called on the UI thread.</summary>
        private void PresentProcessedImage(byte[] imageBytes)
        {
            ThumbnailPanel.Children.Clear();
            _lastProcessedImages.Clear();

            DisplayImage(imageBytes);
            ChangeButtonsActive(true);

            if (string.IsNullOrEmpty(_lastProcessedImagePath) || !File.Exists(_lastProcessedImagePath))
                return;

            var pathsWithLabels = new (string? Path, string Label)[]
            {
                (_lastOriginalFilePath, "Oryginał"),
                (_lastCleanPngImagePath, "Czysty png"),
                (_lastCroppedOnlyPath, "Obrobione bez loga"),
                (_lastProcessedImagePath, "Obrobione z logo")
            };

            Border? lastBorder = null;
            foreach (var (path, label) in pathsWithLabels)
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    _lastProcessedImages.Add(path);
                    lastBorder = AddThumbnail(path, label);
                }
            }

            // Add comparison thumbnail if original and clean PNG exist
            if (!string.IsNullOrEmpty(_lastOriginalFilePath) && File.Exists(_lastOriginalFilePath) &&
                !string.IsNullOrEmpty(_lastCleanPngImagePath) && File.Exists(_lastCleanPngImagePath))
            {
                var comparisonBorder = AddThumbnail(_lastOriginalFilePath, "Porównanie");
                comparisonBorder.Tag = "Comparison";
            }

            // Highlight the last one (processed image)
            if (lastBorder != null)
                HighlightThumbnail(lastBorder);
        }

        private async void UpdateLoadingStatus(string message)
        {
            await Dispatcher.InvokeAsync(async () =>
            {
                if (string.IsNullOrWhiteSpace(message) || message == _lastMessage)
                    return;

                _lastMessage = message;

                if (_isFading)
                    return; // Prevent reentry

                _isFading = true;

                // Fade out old message if it's visible
                if (LoadingStatusText.Opacity > 0)
                {
                    var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(200));
                    LoadingStatusText.BeginAnimation(OpacityProperty, fadeOut);
                    await Task.Delay(200); // Wait for fade out
                }

                // Update text and fade in
                LoadingStatusText.Text = message;
                var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300));
                LoadingStatusText.BeginAnimation(OpacityProperty, fadeIn);

                _isFading = false;
            });
        }

        private void ShowLoading(bool show)
        {
            LoadingOverlay.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show)
            {
                _lastMessage = "";
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
                LoadingStatusText.BeginAnimation(OpacityProperty, fadeOut);
            }
        }
    }
}
