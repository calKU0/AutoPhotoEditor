using AutoPhotoEditor.Models;
using AutoPhotoEditor.Repositories;
using AutoPhotoEditor.Services;
using System.Configuration;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path = System.IO.Path;
using Point = System.Windows.Point;

namespace AutoPhotoEditor
{
    public partial class MainWindow : Window
    {
        #region Secrets / configuration

        // Connection string
        private readonly string _connectionString = ConfigurationManager.ConnectionStrings["GaskaConnectionString"].ConnectionString;

        // XL settings
        private readonly int _xlApiVersion = Convert.ToInt32(ConfigurationManager.AppSettings["XLApiVersion"]);
        private readonly string _xlProgramName = ConfigurationManager.AppSettings["XLProgramName"] ?? "";
        private readonly string _xlDatabase = ConfigurationManager.AppSettings["XLDatabase"] ?? "";

        // Folders
        private readonly string _tempFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Temp");
        private readonly string _pathToPhotoshop = ConfigurationManager.AppSettings["PathToPhotoshop"] ?? "";

        #endregion Secrets / configuration

        private readonly Uri placeholder = new Uri("pack://application:,,,/AutoPhotoEditor;component/Resources/placeholder.png");
        private readonly string _pythonCropScriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts", "crop.py");
        private readonly string _pythonResizeScriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts", "resize.py");
        private readonly string _pythonWatermarkScriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts", "apply_watermark.py");
        private readonly string _watermarkPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "watermark.png");
        private readonly List<string> _lastProcessedImages = new();

        private IProductRepository _productRepository;
        private IProductImageRepository _productImageRepository;
        private IXlService _xlService;
        private IImageProcessingService _imageService;
        private IFolderWatcher? _folderWatcher;

        private string? _lastOriginalFilePath, _lastCleanPngImagePath, _lastProcessedImagePath, _lastCroppedOnlyPath, _currentImagePath;
        private ProcessedImages? _lastProcessed;

        private string _archiveFolder = string.Empty;
        private string _archiveCleanPngFolder = string.Empty;
        private string _inputFolder = string.Empty;
        private string _outputFolder = string.Empty;
        private string _outputFolderWithoutLogo = string.Empty;

        private CancellationTokenSource? _cts;
        private readonly SemaphoreSlim _processingLock = new(1, 1);

        private Point _scrollMousePoint, _scrollMousePointLeft, _scrollMousePointRight;
        private double _hOffset, _vOffset, _hOffsetLeft, _vOffsetLeft, _hOffsetRight, _vOffsetRight;
        private bool _isDragging, _isDraggingLeft, _isDraggingRight;
        private double _initialImageScale = 1.0, _initialLeftScale = 1.0, _initialRightScale = 1.0;
        private bool _isFading = false;
        private string _lastMessage = "";

        public MainWindow()
        {
            InitializeComponent();
            LoadFolderPaths();
            CheckIfFoldersExists();

            ImageScaleTransform.ScaleX = 1;
            ImageScaleTransform.ScaleY = 1;

            DownloadedImage.Source = new BitmapImage(placeholder);

            var xlLogin = new XlLogin
            {
                ApiVersion = _xlApiVersion,
                ProgramName = _xlProgramName,
                Database = _xlDatabase,
                WithoutInterface = 1
            };

            _imageService = new ImageProcessingService(_tempFolder, _outputFolder, _outputFolderWithoutLogo, _archiveFolder, _archiveCleanPngFolder, _watermarkPath, _pythonCropScriptPath, _pythonResizeScriptPath, _pythonWatermarkScriptPath);
            _xlService = new XlService(xlLogin);
            _productRepository = new ProductRepository(_connectionString);
            _productImageRepository = new ProductImageRepository(_connectionString);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                _xlService.Login();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Nie udało się zalogować do Xl'a. {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }

            StartFolderWatcher();
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            _cts?.Cancel();
            _cts?.Dispose();

            _folderWatcher?.Dispose();
            _processingLock.Dispose();

            try
            {
                if (_xlService.IsLogged)
                {
                    _xlService.Logout();
                }
            }
            catch (Exception logoutEx)
            {
                MessageBox.Show($"Nie udało się wylogować z XLa. {logoutEx.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ChangeButtonsActive(bool enable)
        {
            SaveButton.IsEnabled = enable;
            SaveToXlButton.IsEnabled = enable;
            DeleteButton.IsEnabled = enable;
            OpenWithPsButton.IsEnabled = enable;
            RefreshButton.IsEnabled = enable;
        }

        /// <summary>
        /// Resets all "current image" state: clears the preview, thumbnails, cached paths
        /// and zoom, and disables the action buttons.
        /// </summary>
        private void ClearProcessedState()
        {
            DownloadedImage.Source = new BitmapImage(placeholder);
            ChangeButtonsActive(false);

            _lastProcessed = null;
            _lastProcessedImagePath = null;
            _lastCroppedOnlyPath = null;
            _lastCleanPngImagePath = null;
            _currentImagePath = null;

            ThumbnailPanel.Children.Clear();
            _lastProcessedImages.Clear();

            ResetImageScaleAndScroll();
        }
    }
}
