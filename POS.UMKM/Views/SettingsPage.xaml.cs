using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PosUmkm.Core.Models;
using PosUmkm.Core.Services;
using PosUmkm.Services;
using PosUmkm.ViewModels;

namespace PosUmkm.Views;

public sealed partial class SettingsPage : UserControl
{
    private readonly DatabaseService database;
    private readonly DesktopServices desktop;
    private readonly CashierViewModel cart;
    private byte[]? logo;
    private long logoRenderGeneration;

    public SettingsPage(DatabaseService database, DesktopServices desktop, CashierViewModel cart)
    {
        this.database = database;
        this.desktop = desktop;
        this.cart = cart;
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await RunAsync("Pengaturan tidak dapat dimuat", LoadAsync);
    }

    private async Task LoadAsync()
    {
        var settings = database.GetSettings();
        ShopName.Text = settings.Name;
        logo = settings.Logo;
        SetPrinters(settings.PrinterId, []);
        await RenderLogoAsync();
    }

    private async Task RenderLogoAsync()
    {
        long generation = ++logoRenderGeneration;
        var source = logo is null ? null : await DesktopServices.ImageAsync(logo);
        if (generation != logoRenderGeneration)
            return;

        Logo.Source = source;
        Logo.Visibility = source is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void ChooseLogo(object sender, RoutedEventArgs e) =>
        await RunAsync("Logo tidak dapat dibuka", async () =>
        {
            long generation = logoRenderGeneration;
            var selected = await desktop.PickImageAsync();
            if (selected is null || generation != logoRenderGeneration)
                return;
            logo = selected;
            await RenderLogoAsync();
        });

    private async void RemoveLogo(object sender, RoutedEventArgs e)
    {
        logo = null;
        await RenderLogoAsync();
    }

    private async void SaveIdentity(object sender, RoutedEventArgs e) =>
        await RunAsync("Identitas tidak dapat disimpan", async () =>
        {
            database.SaveSettings(database.GetSettings() with { Name = ShopName.Text, Logo = logo });
            await desktop.MessageAsync(XamlRoot, "Identitas tersimpan", "Nama dan logo toko sudah diperbarui.");
        });

    private async void Discover(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.IsEnabled = false;
        await RunAsync("Printer tidak dapat dicari", async () =>
        {
            var devices = await DesktopServices.FindPrintersAsync();
            var selectedId = (PrinterChoice.SelectedItem as PrinterOption)?.Id;
            SetPrinters(selectedId, devices.Select(device => new PrinterOption(device.Name, device.Id)).ToArray());
            PrinterStatus.Text = devices.Count == 0 ? "Tidak ada printer POS yang terdeteksi." : $"{devices.Count} printer POS terdeteksi.";
        });
        button.IsEnabled = true;
    }

    private void SetPrinters(string? selectedId, IReadOnlyList<PrinterOption> found)
    {
        var options = new List<PrinterOption> { new("Tanpa printer (simpan struk)", null) };
        options.AddRange(found);
        var selected = options.FirstOrDefault(option => option.Id == selectedId);
        if (selected is null)
        {
            selected = new PrinterOption("Printer pilihan (belum terdeteksi)", selectedId);
            options.Add(selected);
        }
        PrinterChoice.ItemsSource = options;
        PrinterChoice.SelectedItem = selected;
        PrinterStatus.Text = selectedId is null ? "Belum ada printer yang dipilih." : "Printer sudah dipilih. Gunakan Cetak uji untuk memeriksa koneksi.";
    }

    private async void SavePrinter(object sender, RoutedEventArgs e) =>
        await RunAsync("Printer tidak dapat disimpan", async () =>
        {
            var printer = (PrinterOption)PrinterChoice.SelectedItem;
            database.SaveSettings(database.GetSettings() with { PrinterId = printer.Id });
            PrinterStatus.Text = $"Pilihan tersimpan: {printer.Name}.";
            await Task.CompletedTask;
        });

    private async void TestPrinter(object sender, RoutedEventArgs e) =>
        await RunAsync("Cetak uji gagal", async () =>
        {
            if (PrinterChoice.SelectedItem is not PrinterOption { Id: { } id })
                throw new ArgumentException("Cari dan pilih printer terlebih dahulu.");
            await DesktopServices.PrintAsync(id, $"POS UMKM\nCetak uji · {database.GetSettings().Name}\n");
            PrinterStatus.Text = "Cetak uji berhasil dikirim.";
        });

    private async void Backup(object sender, RoutedEventArgs e) =>
        await RunAsync("Cadangan tidak dapat dibuat", async () =>
        {
            string? path = await desktop.SavePathAsync($"pos-umkm-{DateTime.Today:yyyy-MM-dd}", "Cadangan SQLite", ".sqlite");
            if (path is null)
                return;
            database.Backup(path);
            await desktop.MessageAsync(XamlRoot, "Cadangan tersimpan", path);
        });

    private async void Restore(object sender, RoutedEventArgs e) =>
        await RunAsync("Data tidak dapat dipulihkan", async () =>
        {
            string? path = await desktop.OpenPathAsync(".sqlite", ".db");
            if (path is null || !await desktop.ConfirmAsync(XamlRoot, "Ganti data di perangkat ini?",
                    "Pemulihan mengganti semua produk, pengaturan, dan transaksi dengan isi cadangan.", "Pulihkan"))
                return;
            database.Restore(path);
            cart.Clear();
            await LoadAsync();
            await desktop.MessageAsync(XamlRoot, "Data dipulihkan", "Produk, pengaturan, dan transaksi sudah dipulihkan.");
        });

    private async Task RunAsync(string title, Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { if (XamlRoot is { } root) await desktop.MessageAsync(root, title, ex.Message); }
    }

    public sealed record PrinterOption(string Name, string? Id);
}
