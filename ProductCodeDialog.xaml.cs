using AutoPhotoEditor.Models;
using AutoPhotoEditor.Repositories;
using AutoPhotoEditor.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AutoPhotoEditor
{
    /// <summary>
    /// Interaction logic for ProductCodeDialog.xaml
    /// </summary>
    public partial class ProductCodeDialog : Window
    {
        public Product Product { get; private set; } = new();
        private readonly IProductRepository _productRepository;
        private readonly IXlService _xlService;

        public ProductCodeDialog(IProductRepository productRepository, IXlService xlService)
        {
            InitializeComponent();
            _productRepository = productRepository;
            _xlService = xlService;
        }

        private async Task TryConfirmProductAsync()
        {
            try
            {
                // A product picked earlier (e.g. via the XL list) is already resolved.
                if (Product.Id <= 0)
                {
                    IReadOnlyList<Product> matches = await _productRepository.FindAllByEanOrCodeAsync(ProductCodeTextBox.Text);

                    if (matches.Count == 0)
                    {
                        MessageBox.Show("Nie znaleziono produktu w bazie danych.", "Błąd", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    Product? chosen = matches.Count == 1 ? matches[0] : ChooseProduct(matches);
                    if (chosen is null)
                        return; // user cancelled the selection

                    Product = chosen;
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd podczas wyszukiwania produktu. {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private Product? ChooseProduct(IReadOnlyList<Product> products)
        {
            var dialog = new ProductSelectionDialog(products) { Owner = this };
            return dialog.ShowDialog() == true ? dialog.SelectedProduct : null;
        }

        private async void Ok_Click(object sender, RoutedEventArgs e)
        {
            await TryConfirmProductAsync();
        }

        private async void ProductCodeTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                await TryConfirmProductAsync();
        }

        private async void OpenList_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_xlService.IsLogged)
                    _xlService.Login();

                int selectedId = _xlService.OpenProductList();

                if (selectedId > 0)
                {
                    Product = await _productRepository.FindByIdAsync(selectedId) ?? new Product();
                    ProductCodeTextBox.Text = Product.Code;
                }
                else
                {
                    MessageBox.Show("Nie wybrano żadnego produktu.", "Informacja", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd podczas pobierania produktu z listy. {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void ProductCodeTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (Product.Id != 0)
                Product = new();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ProductCodeTextBox.Focus();
        }
    }
}
