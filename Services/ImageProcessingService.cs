using System.Diagnostics;
using System.IO;

namespace AutoPhotoEditor.Services
{
    public class ImageProcessingService : IImageProcessingService
    {
        private const string ResizeMaxDimension = "900";
        private const string WatermarkOpacity = "0.5";

        private readonly string _tempFolder;
        private readonly string _outputFolder;
        private readonly string _outputFolderWithoutWatermark;
        private readonly string _archiveFolder;
        private readonly string _watermarkPath;
        private readonly string _archiveCleanPngFolder;
        private readonly string _pythonCropScriptPath;
        private readonly string _pythonResizeScriptPath;
        private readonly string _pythonWatermarkScriptPath;

        public ImageProcessingService(
            string tempFolder,
            string outputFolder,
            string outputFolderWithoutWatermark,
            string archiveFolder,
            string archiveCleanPngFolder,
            string watermarkPath,
            string pythonCropScriptPath,
            string pythonResizeScriptPath,
            string pythonWatermarkScriptPath)
        {
            _tempFolder = tempFolder;
            _outputFolder = outputFolder;
            _outputFolderWithoutWatermark = outputFolderWithoutWatermark;
            _archiveFolder = archiveFolder;
            _watermarkPath = watermarkPath;
            _archiveCleanPngFolder = archiveCleanPngFolder;
            _pythonCropScriptPath = pythonCropScriptPath;
            _pythonResizeScriptPath = pythonResizeScriptPath;
            _pythonWatermarkScriptPath = pythonWatermarkScriptPath;
        }

        public async Task<ProcessedImages> ProcessImageAsync(
            string filePath,
            ImageProcessingOptions options,
            Action<string> statusCallback,
            CancellationToken token)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("File not found.", filePath);

            string fileBase = Path.GetFileNameWithoutExtension(filePath);
            string currentImagePath = filePath;
            var tempArtifacts = new List<string>();

            statusCallback("Ładuje zdjęcie...");
            token.ThrowIfCancellationRequested();

            if (options.RemoveBackground)
            {
                statusCallback("Usuwam tło...");
                string bgRemovedPath = Path.Combine(_tempFolder, fileBase + "_bg_removed.png");
                await RunRemoveBgAsync(filePath, bgRemovedPath, options.Model, token).ConfigureAwait(false);
                tempArtifacts.Add(bgRemovedPath);
                currentImagePath = bgRemovedPath;
            }

            // temp working file
            string workingPath = Path.Combine(_tempFolder, fileBase + "_working.png");
            File.Copy(currentImagePath, workingPath, true);
            tempArtifacts.Add(workingPath);

            string? cleanPngPath = null;
            if (options.Crop)
            {
                statusCallback("Kadruje...");
                string croppedPath = Path.Combine(_tempFolder, fileBase + "_cropped.png");
                await RunPythonAsync(token, _pythonCropScriptPath, workingPath, croppedPath).ConfigureAwait(false);
                tempArtifacts.Add(croppedPath);
                workingPath = croppedPath;
                cleanPngPath = croppedPath; // cropped-only image, staged for the clean-png archive
            }

            if (options.Scale)
            {
                statusCallback("Skaluje...");
                string resizedPath = Path.Combine(_tempFolder, fileBase + "_resized." + options.Extension);
                await RunPythonAsync(token, _pythonResizeScriptPath, workingPath, resizedPath, ResizeMaxDimension).ConfigureAwait(false);
                tempArtifacts.Add(resizedPath);
                workingPath = resizedPath;
            }

            string withoutWatermarkPath = Path.Combine(_tempFolder, fileBase + "_processed." + options.Extension);
            File.Copy(workingPath, withoutWatermarkPath, true);
            tempArtifacts.Add(withoutWatermarkPath);

            string? withWatermarkPath = null;
            if (options.AddWatermark)
            {
                statusCallback("Nakładam znak wodny...");
                withWatermarkPath = Path.Combine(_tempFolder, fileBase + "_watermarked." + options.Extension);
                await RunPythonAsync(token, _pythonWatermarkScriptPath, workingPath, withWatermarkPath, _watermarkPath, WatermarkOpacity).ConfigureAwait(false);
                tempArtifacts.Add(withWatermarkPath);
            }

            // Archive the original so the input folder stays clean and Refresh can re-run it.
            string archivedOriginalPath = Path.Combine(_archiveFolder, Path.GetFileName(filePath));
            if (File.Exists(archivedOriginalPath)) File.Delete(archivedOriginalPath);
            File.Move(filePath, archivedOriginalPath);

            statusCallback("Done.");
            return new ProcessedImages(archivedOriginalPath, withWatermarkPath, withoutWatermarkPath, cleanPngPath, tempArtifacts);
        }

        public async Task SaveToOutputAsync(ProcessedImages processed)
        {
            await Task.Run(() =>
            {
                if (processed.WatermarkedPath is not null && File.Exists(processed.WatermarkedPath))
                    CopyTo(_outputFolder, processed.WatermarkedPath);

                if (File.Exists(processed.WithoutWatermarkPath))
                    CopyTo(_outputFolderWithoutWatermark, processed.WithoutWatermarkPath);

                if (processed.CleanPngPath is not null && File.Exists(processed.CleanPngPath))
                    CopyTo(_archiveCleanPngFolder, processed.CleanPngPath);
            }).ConfigureAwait(false);
        }

        public void DiscardTemp(ProcessedImages processed)
        {
            foreach (string path in processed.TempArtifacts)
            {
                try
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch (IOException ex)
                {
                    Debug.WriteLine($"Failed to delete temp file '{path}': {ex.Message}");
                }
            }
        }

        private static void CopyTo(string targetFolder, string sourceFile)
        {
            string target = Path.Combine(targetFolder, Path.GetFileName(sourceFile));
            File.Copy(sourceFile, target, true);
        }

        private Task RunPythonAsync(CancellationToken token, string scriptPath, params string[] args)
        {
            static string Quote(string s) => $"\"{s}\"";
            string arguments = string.Join(" ", new[] { Quote(scriptPath) }.Concat(args.Select(Quote)));
            return RunProcessAsync("python", arguments, "Python", token);
        }

        private Task RunRemoveBgAsync(string inputPath, string outputPath, string model, CancellationToken token)
        {
            string arguments = $"i -a -m \"{model}\" \"{inputPath}\" \"{outputPath}\"";
            return RunProcessAsync("rembg", arguments, "rembg CLI", token);
        }

        private static async Task RunProcessAsync(string fileName, string arguments, string errorLabel, CancellationToken token)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException($"Failed to start '{fileName}' process.");

            // Read both streams concurrently to avoid a pipe-buffer deadlock.
            Task<string> errorTask = process.StandardError.ReadToEndAsync();
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();

            try
            {
                await process.WaitForExitAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch { /* process already gone */ }
                throw;
            }

            string error = await errorTask.ConfigureAwait(false);
            string outputLog = await outputTask.ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                Debug.WriteLine(error);
                Debug.WriteLine(outputLog);
                throw new Exception($"{errorLabel} error: {error}");
            }
        }
    }
}
