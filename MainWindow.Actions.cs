using AutoPhotoEditor.Models;
using Microsoft.Win32;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Path = System.IO.Path;

namespace AutoPhotoEditor
{
    public partial class MainWindow : Window
    {
        private async void SaveButtonToXl_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_lastProcessedImagePath == null)
                {
                    MessageBox.Show("Brak zdjęcia do zapisania.", "Ostrzeżenie", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var dialog = new ProductCodeDialog(_productRepository, _xlService)
                {
                    Owner = this
                };

                bool? result = dialog.ShowDialog();
                Product product = dialog.Product;
                if (result != true || product.Id == 0)
                {
                    MessageBox.Show("Anulowano lub nie podano kodu produktu.", "Anulowano", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (File.Exists(_lastProcessedImagePath))
                {
                    List<(byte[] ImageData, bool Watermarked)> imagesToAdd = new();
                    string extension = Path.GetExtension(_lastProcessedImagePath);
                    byte[] imageBytes = File.ReadAllBytes(_lastProcessedImagePath);
                    string opeIdent = _xlService.OpeIdent;

                    imagesToAdd.Add((imageBytes, true));

                    if (File.Exists(_lastCroppedOnlyPath))
                    {
                        byte[] imageWithoutWatermarkBytes = File.ReadAllBytes(_lastCroppedOnlyPath);
                        imagesToAdd.Add((imageWithoutWatermarkBytes, false));
                    }

                    IReadOnlyList<int?> imageIds = await _productImageRepository.AttachAsync(product.Id, extension, imagesToAdd, opeIdent);

                    int attachedCount = imageIds.Count(id => id is not null);
                    if (attachedCount == 0)
                    {
                        MessageBox.Show("Nie udało się podpiąć zdjęcia do karty towarowej.", "Niepowodzenie", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if (attachedCount < imagesToAdd.Count)
                    {
                        MessageBox.Show("Część zdjęć nie została podpięta do karty towarowej.", "Ostrzeżenie", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }

                    var resultDialog = new ProductAddResult(_xlService, product)
                    {
                        Owner = this
                    };

                    bool? resultAdd = resultDialog.ShowDialog();
                    if (resultAdd == false)
                    {
                        bool success = await _productImageRepository.DetachAsync(imageIds);
                        if (success)
                        {
                            MessageBox.Show("Odpięto zdjecie od karty towarowej.", "Niepowodzenie", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                        else
                        {
                            MessageBox.Show("Nie udało się odpiąć zdjęcia od karty towarowej. Spróbuj zrobić to ręcznie", "Niepowodzenie", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }

                        return;
                    }
                }

                // Attachment confirmed: also commit the processed files to the output folders.
                if (_lastProcessed is not null)
                {
                    await _imageService.SaveToOutputAsync(_lastProcessed);
                    _imageService.DiscardTemp(_lastProcessed);
                }

                ClearProcessedState();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd. {ex}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_lastProcessed is null)
                {
                    MessageBox.Show("Brak zdjęcia do zapisania.", "Ostrzeżenie", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                await _imageService.SaveToOutputAsync(_lastProcessed);
                _imageService.DiscardTemp(_lastProcessed);

                MessageBox.Show("Zapisano zdjęcie do folderu.", "Informacja", MessageBoxButton.OK, MessageBoxImage.Information);

                ClearProcessedState();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd. {ex}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_lastProcessed is not null)
                    _imageService.DiscardTemp(_lastProcessed);

                MessageBox.Show("Usunięto zdjęcie.", "Informacja", MessageBoxButton.OK, MessageBoxImage.Information);

                ClearProcessedState();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd przy próbie usunięcia zdjęcia. {ex.Message}", "Błąd");
            }
        }

        private void OpenWithPs_Click(object sender, RoutedEventArgs e)
        {
            if (!File.Exists(_pathToPhotoshop))
            {
                MessageBox.Show("Nie znaleziono Photoshopa.", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (string.IsNullOrEmpty(_currentImagePath) || !File.Exists(_currentImagePath))
            {
                MessageBox.Show("Nie znaleziono zdjęcia do otwarcia.", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                Process.Start(_pathToPhotoshop, $"\"{_currentImagePath}\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Wystąpił błąd przy próbie otwarcia photoshopa: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(_lastOriginalFilePath) || !File.Exists(_lastOriginalFilePath))
                {
                    MessageBox.Show("Brak zdjęcia do ponownego przeprocesowania lub plik został usunięty.", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                string destinationPath = Path.Combine(_inputFolder, Path.GetFileName(_lastOriginalFilePath));
                File.Move(_lastOriginalFilePath, destinationPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd podczas ponownego przeprocesowania obrazu: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ImageContainerGrid_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                DragDropOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void ImageContainerGrid_DragLeave(object sender, DragEventArgs e)
        {
            DragDropOverlay.Visibility = Visibility.Collapsed;
        }

        private void ImageContainerGrid_Drop(object sender, DragEventArgs e)
        {
            DragDropOverlay.Visibility = Visibility.Collapsed;

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                foreach (var filePath in files)
                {
                    try
                    {
                        string fileName = Path.GetFileName(filePath);
                        string destPath = Path.Combine(_inputFolder, fileName);

                        File.Move(filePath, destPath);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Błąd podczas przenoszenia pliku: {ex.Message}");
                    }
                }
            }
        }

        private void SelectFolder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string key)
            {
                var dialog = new OpenFolderDialog
                {
                    InitialDirectory = ConfigurationManager.AppSettings[key] ?? "",
                    Title = $"Wybierz folder dla: {key}"
                };

                if (dialog.ShowDialog() == true)
                {
                    UpdateAppConfig(key, dialog.FolderName);
                    LoadFolderPaths();

                    if (key == "InputFolder")
                    {
                        StartFolderWatcher();
                    }
                }
            }
        }

        private void LoadFolderPaths()
        {
            try
            {
                InputFolderText.Text = ConfigurationManager.AppSettings["InputFolder"];
                ArchiveFolderText.Text = ConfigurationManager.AppSettings["ArchiveFolder"];
                ArchiveCleanPngFolderText.Text = ConfigurationManager.AppSettings["ArchiveCleanPngFolder"];
                OutputWithWatermarkText.Text = ConfigurationManager.AppSettings["OutputWithWatermark"];
                OutputWithoutWatermarkText.Text = ConfigurationManager.AppSettings["OutputWithoutWatermark"];

                _archiveFolder = ConfigurationManager.AppSettings["ArchiveFolder"] ?? "";
                _archiveCleanPngFolder = ConfigurationManager.AppSettings["ArchiveCleanPngFolder"] ?? "";
                _inputFolder = ConfigurationManager.AppSettings["InputFolder"] ?? "";
                _outputFolder = ConfigurationManager.AppSettings["OutputWithWatermark"] ?? "";
                _outputFolderWithoutLogo = ConfigurationManager.AppSettings["OutputWithoutWatermark"] ?? "";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to load folder paths from configuration: {ex}");
            }
        }

        private void CheckIfFoldersExists()
        {
            try
            {
                Directory.CreateDirectory(_archiveFolder);
                Directory.CreateDirectory(_inputFolder);
                Directory.CreateDirectory(_tempFolder);
                Directory.CreateDirectory(_outputFolder);
                Directory.CreateDirectory(_outputFolderWithoutLogo);
                Directory.CreateDirectory(_archiveCleanPngFolder);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Brak katalogu. {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateAppConfig(string key, string value)
        {
            var config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
            if (config.AppSettings.Settings[key] != null)
                config.AppSettings.Settings[key].Value = value;
            else
                config.AppSettings.Settings.Add(key, value);

            config.Save(ConfigurationSaveMode.Modified);
            ConfigurationManager.RefreshSection("appSettings");
        }
    }
}
