using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PosUmkm.Core.Models;
using PosUmkm.Core.Services;
using PosUmkm.Services;

namespace PosUmkm.Views;

public sealed partial class ProductPage : UserControl
{
    private readonly DatabaseService database;
    private readonly DesktopServices desktop;
    private IReadOnlyList<Product> products = [];

    public ProductPage(DatabaseService database, DesktopServices desktop)
    {
        this.database = database;
        this.desktop = desktop;
        InitializeComponent();
        Reload();
    }

    private void Reload()
    {
        products = database.GetProducts();
        Render();
    }

    private void Filter(object sender, TextChangedEventArgs e) => Render();

    private void Render()
    {
        string query = Search.Text.Trim();
        Rows.Children.Clear();
        foreach (var product in products.Where(product =>
            product.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            product.Category.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            product.Barcode?.Contains(query, StringComparison.OrdinalIgnoreCase) == true))
        {
            string details = product.Barcode is null ? product.Category : $"{product.Category} · {product.Barcode}";
            var labels = ViewUi.Stack(4, ViewUi.Text(product.Name, 17, strong: true), ViewUi.Text(details, 13, "MutedBrush"));
            var price = ViewUi.Text(Receipt.Rupiah(product.Price), 16, "BrandBrush", true);
            price.VerticalAlignment = VerticalAlignment.Center;
            Rows.Children.Add(ViewUi.Card(ViewUi.Split(labels, ViewUi.Row(price,
                ViewUi.Button("Ubah", async (_, _) => await EditAsync(product)),
                ViewUi.Button("Hapus", async (_, _) => await DeleteAsync(product))))));
        }
        if (Rows.Children.Count == 0)
            Rows.Children.Add(ViewUi.Card(ViewUi.Text("Tidak ada produk yang cocok.", color: "MutedBrush")));
    }

    private async void Add(object sender, RoutedEventArgs e) => await EditAsync(null);

    private async Task DeleteAsync(Product product)
    {
        if (!await desktop.ConfirmAsync(XamlRoot, "Hapus produk?", $"{product.Name} akan dihapus dari katalog. Riwayat penjualan tidak berubah.", "Hapus"))
            return;
        try { database.DeleteProduct(product.Id); Reload(); }
        catch (Exception ex) { await desktop.MessageAsync(XamlRoot, "Produk tidak dapat dihapus", ex.Message); }
    }

    private async Task EditAsync(Product? product)
    {
        var name = new TextBox { Header = "Nama produk", Text = product?.Name ?? "", MaxLength = 120 };
        var price = ViewUi.Money("Harga (Rp)", product?.Price);
        var category = new TextBox { Header = "Kategori", Text = product?.Category ?? "", MaxLength = 80 };
        var barcode = new TextBox { Header = "Barcode (opsional)", Text = product?.Barcode ?? "", MaxLength = 120 };
        var photoLabel = ViewUi.Text(product?.Photo is null ? "Belum ada foto" : "Foto tersimpan", 12, "MutedBrush");
        var error = ViewUi.Text("", 13, "MutedBrush");
        var photo = product?.Photo;
        bool photoLoading = false;

        var pick = new Button { Content = "Pilih foto", MinHeight = 36 };
        var remove = ViewUi.Button("Hapus foto", (_, _) => { photo = null; photoLabel.Text = "Belum ada foto"; });
        var form = ViewUi.Stack(8, name, price, category, barcode, ViewUi.Row(pick, remove), photoLabel, error);
        var dialog = DesktopServices.Dialog(XamlRoot, product is null ? "Tambah produk" : "Ubah produk",
            new ScrollViewer { Content = form, MaxHeight = 470 }, "Simpan", "Batal");
        pick.Click += async (_, _) =>
        {
            if (photoLoading)
                return;

            photoLoading = true;
            pick.IsEnabled = remove.IsEnabled = dialog.IsPrimaryButtonEnabled = false;
            try
            {
                var bytes = await desktop.PickImageAsync();
                if (bytes is not null)
                {
                    photo = bytes;
                    photoLabel.Text = "Foto dipilih";
                }
                error.Text = "";
            }
            catch (Exception ex) { error.Text = ex.Message; }
            finally
            {
                photoLoading = false;
                pick.IsEnabled = remove.IsEnabled = dialog.IsPrimaryButtonEnabled = true;
            }
        };
        dialog.Closing += (_, args) =>
        {
            if (photoLoading)
                args.Cancel = true;
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (photoLoading)
            {
                args.Cancel = true;
                return;
            }
            try
            {
                database.SaveProduct(new Product(product?.Id ?? 0, name.Text, ViewUi.ReadMoney(price, "Harga"),
                    category.Text, barcode.Text, photo));
            }
            catch (Exception ex) { args.Cancel = true; error.Text = ex.Message; }
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            Reload();
    }
}
