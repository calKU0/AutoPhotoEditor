using AutoPhotoEditor.Models;
using System.Windows;
using System.Windows.Input;

namespace AutoPhotoEditor
{
    /// <summary>
    /// Interaction logic for ProductSelectionDialog.xaml.
    /// Lets the user pick one product when a code/EAN matches several cards.
    /// </summary>
    public partial class ProductSelectionDialog : Window
    {
        public Product? SelectedProduct { get; private set; }

        public ProductSelectionDialog(IReadOnlyList<Product> products)
        {
            InitializeComponent();

            ProductsList.ItemsSource = products;
            if (products.Count > 0)
                ProductsList.SelectedIndex = 0;

            Loaded += (_, _) => ProductsList.Focus();
        }

        private void Confirm()
        {
            if (ProductsList.SelectedItem is Product product)
            {
                SelectedProduct = product;
                DialogResult = true;
            }
            else
            {
                MessageBox.Show("Nie wybrano produktu.", "Informacja", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void Select_Click(object sender, RoutedEventArgs e) => Confirm();

        private void ProductsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Confirm();

        private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                Confirm();
            else if (e.Key == Key.Escape)
                DialogResult = false;
        }
    }
}
