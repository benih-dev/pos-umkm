using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using PosUmkm.Core.Models;
using PosUmkm.Core.Services;
using PosUmkm.Services;
using PosUmkm.ViewModels;
using Windows.System;

namespace PosUmkm.Views;

public sealed partial class TransactionPage : UserControl
{
    private readonly DatabaseService database;
    private readonly DesktopServices desktop;
    private readonly CashierViewModel cart;
    private readonly Func<TransactionPage, bool> ownsPage;
    private readonly CashierFlow flow = new();
    private readonly List<ProductTile> tiles;

    public TransactionPage(DatabaseService database, DesktopServices desktop, CashierViewModel cart,
        Func<TransactionPage, bool> ownsPage)
    {
        this.database = database;
        this.desktop = desktop;
        this.cart = cart;
        this.ownsPage = ownsPage;
        var products = database.GetProducts();
        tiles = products.Select(p => new ProductTile(p)).ToList();
        cart.RefreshProducts(products);
        InitializeComponent();
        StoreName.Text = database.GetSettings().Name;
        Loaded += LoadPhotos;
        Unloaded += (_, _) =>
        {
            flow.InvalidateScan();
            RefreshScanAndPayButtons();
        };
        RefreshProducts();
        RefreshCart();
    }

    private async void LoadPhotos(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadPhotos;
        var logo = database.GetSettings().Logo;
        if (logo is not null)
        {
            StoreLogo.Source = await TryImageAsync(logo);
            if (StoreLogo.Source is not null)
                StoreLogo.Visibility = Visibility.Visible;
        }
        foreach (var tile in tiles)
            if (tile.Product.Photo is byte[] bytes)
                tile.Photo = await TryImageAsync(bytes);
        RefreshProducts();
    }

    private static async Task<BitmapImage?> TryImageAsync(byte[] bytes)
    {
        try { return await DesktopServices.ImageAsync(bytes); }
        catch (Exception) { return null; }
    }

    private void ResizePage(object sender, SizeChangedEventArgs e)
    {
        bool compact = e.NewSize.Width < 650;
        PageLayout.Padding = new Thickness(compact ? 16 : 26, 22, compact ? 16 : 26, 24);
        CashierLayout.ColumnSpacing = compact ? 10 : 18;
        CartColumn.Width = new GridLength(Math.Clamp(e.NewSize.Width * 0.36, 230, 330));
    }

    private void ResizeSearch(object sender, SizeChangedEventArgs e)
    {
        bool compact = e.NewSize.Width < 310;
        Grid.SetColumn(ScanImageButton, compact ? 0 : 1);
        Grid.SetRow(ScanImageButton, compact ? 1 : 0);
    }

    private void Filter(object sender, TextChangedEventArgs e)
    {
        SearchStatus.Visibility = Visibility.Collapsed;
        RefreshProducts();
    }

    private void RefreshProducts()
    {
        var query = Search.Text.Trim();
        var matches = tiles.Where(tile => tile.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
            || tile.Category.Contains(query, StringComparison.CurrentCultureIgnoreCase)
            || tile.Product.Barcode?.Contains(query, StringComparison.OrdinalIgnoreCase) == true).ToArray();
        Products.ItemsSource = matches;
        ProductCount.Text = matches.Length == 0 ? "Tidak ada produk" : $"{matches.Length} produk";
    }

    private void ScanEnter(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || string.IsNullOrWhiteSpace(Search.Text))
            return;
        e.Handled = true;
        AddByBarcode(Search.Text.Trim());
    }

    private async void ScanImage(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || !ownsPage(this) || !flow.TryStartScan(out long token))
            return;

        RefreshScanAndPayButtons();
        string? barcode;
        try
        {
            barcode = await desktop.ScanImageAsync();
        }
        catch (Exception ex)
        {
            if (FinishImageScan(token))
                ShowSearchStatus(ex.Message);
            return;
        }

        if (FinishImageScan(token) && barcode is not null)
            AddByBarcode(barcode);
    }

    private bool FinishImageScan(long token)
    {
        if (!flow.TryFinishScan(token) || !IsLoaded || !ownsPage(this))
            return false;

        RefreshScanAndPayButtons();
        return true;
    }

    private void ShowSearchStatus(string text)
    {
        SearchStatus.Text = text;
        SearchStatus.Visibility = Visibility.Visible;
    }

    private void AddByBarcode(string barcode)
    {
        var tile = tiles.FirstOrDefault(tile => string.Equals(tile.Product.Barcode, barcode, StringComparison.Ordinal));
        if (tile is null)
            ShowSearchStatus($"Barcode {barcode} tidak terdaftar.");
        else if (AddToCart(tile.Product))
        {
            Search.Text = "";
            SearchStatus.Visibility = Visibility.Collapsed;
        }
        Search.Focus(FocusState.Programmatic);
    }

    private void AddProduct(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ProductTile tile })
            AddToCart(tile.Product);
    }

    private bool AddToCart(Product product)
    {
        try
        {
            cart.Add(product);
            RefreshCart();
            return true;
        }
        catch (Exception ex)
        {
            ShowSearchStatus(ex.Message);
            return false;
        }
    }

    private void RefreshCart()
    {
        CartCount.Text = $"{cart.Items.Sum(item => (long)item.Quantity)} barang";
        CartRows.Children.Clear();
        if (cart.Items.Count == 0)
        {
            var empty = ViewUi.Stack(6, ViewUi.Text("Keranjang masih kosong", 15, strong: true),
                ViewUi.Text("Pilih kartu produk atau scan barcode untuk menambah barang.", 13, "MutedBrush"));
            CartRows.Children.Add(new Border
            {
                Child = empty, Padding = new Thickness(13), CornerRadius = new CornerRadius(9),
                Background = ViewUi.Brush("CanvasBrush")
            });
        }
        for (int i = 0; i < cart.Items.Count; i++)
        {
            int index = i;
            var item = cart.Items[index];
            var detail = ViewUi.Text($"{item.Quantity} × {Receipt.Rupiah(item.Product.Price)}", 12, "MutedBrush");
            var title = ViewUi.Split(ViewUi.Text(item.Product.Name, 14, strong: true),
                ViewUi.Text(Receipt.Rupiah(item.Subtotal), 14, strong: true));
            var quantityButtons = ViewUi.Row(
                ViewUi.Button("−", (_, _) => ChangeQuantity(index, -1)),
                ViewUi.Button("+", (_, _) => ChangeQuantity(index, 1)));
            var actions = ViewUi.Split(quantityButtons,
                ViewUi.Button("Hapus", (_, _) => { cart.Remove(index); RefreshCart(); }));
            var discountLabel = item.DiscountPerUnit == 0 ? "Diskon" : $"−{Receipt.Rupiah(item.DiscountPerUnit)}/unit";
            var discountButton = ViewUi.Button(discountLabel, async (_, _) => await EditItemAsync(index));
            discountButton.Content = new TextBlock { Text = discountLabel, TextWrapping = TextWrapping.Wrap };
            discountButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            CartRows.Children.Add(new Border
            {
                Child = ViewUi.Stack(5, title, detail, actions, discountButton), Padding = new Thickness(0, 5, 0, 8),
                BorderBrush = ViewUi.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 0, 1)
            });
        }
        Subtotal.Text = Receipt.Rupiah(cart.Subtotal);
        Discount.Text = Receipt.Rupiah(cart.Discount);
        Total.Text = Receipt.Rupiah(cart.Total);
        DiscountButton.IsEnabled = cart.Items.Count != 0;
        RefreshScanAndPayButtons();
    }

    private void RefreshScanAndPayButtons()
    {
        ScanImageButton.IsEnabled = !flow.IsScanPending && !flow.IsPaymentOpen;
        PayButton.IsEnabled = ScanImageButton.IsEnabled && cart.Items.Count != 0;
    }

    private async void ChangeQuantity(int index, int change)
    {
        try
        {
            var item = cart.Items[index];
            if (item.Quantity == 1 && change < 0)
                cart.Remove(index);
            else
                cart.Update(index, checked(item.Quantity + change), item.DiscountPerUnit);
            RefreshCart();
        }
        catch (Exception ex) { await desktop.MessageAsync(XamlRoot, "Jumlah tidak dapat diubah", ex.Message); }
    }

    private Task EditItemAsync(int index)
    {
        var item = cart.Items[index];
        return DiscountDialogAsync(item.Product.Name, "Diskon per barang (Rp)", item.DiscountPerUnit,
            value => cart.Update(index, item.Quantity, value));
    }

    private async void EditDiscount(object sender, RoutedEventArgs e) =>
        await DiscountDialogAsync("Diskon transaksi", "Potongan total (Rp)", cart.Discount, cart.SetDiscount);

    private async Task DiscountDialogAsync(string title, string label, long current, Action<long> apply)
    {
        var amount = ViewUi.Money(label, current);
        var error = ViewUi.Text("", 13, "MutedBrush");
        var dialog = DesktopServices.Dialog(XamlRoot, title, ViewUi.Stack(8, amount, error), "Terapkan", "Batal");
        dialog.PrimaryButtonClick += (_, args) =>
        {
            try { apply(ViewUi.ReadMoney(amount, "Diskon", emptyAllowed: true)); }
            catch (Exception ex) { args.Cancel = true; error.Text = ex.Message; }
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            RefreshCart();
    }

    private async void Pay(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || !ownsPage(this) || flow.TryBeginPayment(cart.Items, cart.Discount) is not { } payment)
            return;

        RefreshScanAndPayButtons();
        try { await PayAsync(payment); }
        finally
        {
            flow.EndPayment();
            RefreshScanAndPayButtons();
        }
    }

    private async Task PayAsync(PaymentSnapshot payment)
    {
        var total = payment.Total;
        var cash = ViewUi.Money("Uang tunai diterima (Rp)");
        var change = ViewUi.Text("—", 21, "BrandBrush", true);
        var error = ViewUi.Text("", 13, "MutedBrush");
        var totalSummary = ViewUi.Card(ViewUi.Split(ViewUi.Text("Total pembayaran"), ViewUi.Text(Receipt.Rupiah(total), 21, strong: true)));
        var dialog = DesktopServices.Dialog(XamlRoot, "Pembayaran tunai",
            ViewUi.Stack(12, totalSummary, cash, ViewUi.Split(ViewUi.Text("Kembalian"), change), error), "Selesai", "Batal");

        void UpdatePayment()
        {
            bool valid = ViewUi.TryMoney(cash.Text, out var entered) && entered >= total;
            dialog.IsPrimaryButtonEnabled = valid;
            change.Text = valid ? Receipt.Rupiah(entered - total) : "—";
            error.Text = valid || cash.Text.Length == 0 ? "" : "Masukkan uang tunai yang cukup, tanpa titik atau koma.";
        }

        Sale? sale = null;
        cash.TextChanged += (_, _) => UpdatePayment();
        dialog.Opened += (_, _) => cash.Focus(FocusState.Programmatic);
        dialog.PrimaryButtonClick += (_, args) =>
        {
            try
            {
                sale = database.RecordSale(payment.Items, payment.Discount, ViewUi.ReadMoney(cash, "Uang tunai"),
                    DateTimeOffset.Now, requireUnchangedPrices: true);
            }
            catch (Exception ex) { args.Cancel = true; error.Text = ex.Message; }
        };
        UpdatePayment();

        if (await dialog.ShowAsync() == ContentDialogResult.Primary && sale is not null)
        {
            cart.Clear();
            RefreshCart();
            await desktop.ShowReceiptAsync(XamlRoot, sale, database.GetSettings());
        }
    }

    public sealed class ProductTile(Product product)
    {
        public Product Product { get; } = product;
        public string Name => Product.Name;
        public string Category => Product.Category;
        public string Price => Receipt.Rupiah(Product.Price);
        public BitmapImage? Photo { get; set; }
        public string Glyph => Category switch { "Minuman" => "\uEC32", "Makanan" => "\uED56", _ => "\uE719" };
        public Brush TileBrush => ViewUi.Brush(Category == "Minuman" ? "MintBrush" : "CanvasBrush");
    }
}
