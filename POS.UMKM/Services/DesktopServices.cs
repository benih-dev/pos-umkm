using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using PosUmkm.Core.Models;
using PosUmkm.Core.Services;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Devices.Enumeration;
using Windows.Devices.PointOfService;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using ZXing;
using ZXing.Common;

namespace PosUmkm.Services;

public sealed class DesktopServices(nint hwnd)
{
    private static readonly string[] Images = [".png", ".jpg", ".jpeg", ".bmp", ".webp"];

    public async Task<string?> OpenPathAsync(params string[] types) => (await OpenFileAsync(types))?.Path;

    public async Task<string?> SavePathAsync(string name, string description, string extension)
    {
        var picker = new FileSavePicker { SuggestedFileName = name };
        picker.FileTypeChoices.Add(description, [extension]);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        return (await picker.PickSaveFileAsync())?.Path;
    }

    public async Task<byte[]?> PickImageAsync()
    {
        var file = await OpenFileAsync(Images);
        if (file is null)
            return null;
        using var stream = await file.OpenReadAsync();
        if (stream.Size > 5 * 1024 * 1024)
            throw new ArgumentException("Ukuran foto maksimal 5 MB.");
        using var reader = new Windows.Storage.Streams.DataReader(stream.GetInputStreamAt(0));
        uint size = (uint)stream.Size;
        await reader.LoadAsync(size);
        var bytes = new byte[size];
        reader.ReadBytes(bytes);
        await ImageAsync(bytes);
        return bytes;
    }

    public async Task<string?> ScanImageAsync()
    {
        var file = await OpenFileAsync(Images);
        if (file is null)
            return null;
        using var stream = await file.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        double scale = Math.Min(1, 2400.0 / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
        uint width = Math.Max(1u, (uint)(decoder.PixelWidth * scale));
        uint height = Math.Max(1u, (uint)(decoder.PixelHeight * scale));
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
            new BitmapTransform { ScaledWidth = width, ScaledHeight = height },
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        var barcode = new BarcodeReaderGeneric { AutoRotate = true, Options = new DecodingOptions { TryHarder = true } };
        return barcode.Decode(pixels.DetachPixelData(), (int)width, (int)height, RGBLuminanceSource.BitmapFormat.BGRA32)?.Text
            ?? throw new ArgumentException("Barcode tidak ditemukan di gambar.");
    }

    public static async Task<BitmapImage> ImageAsync(byte[] bytes)
    {
        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        await stream.WriteAsync(bytes.AsBuffer());
        stream.Seek(0);
        var image = new BitmapImage { DecodePixelWidth = 320 };
        await image.SetSourceAsync(stream);
        return image;
    }

    public Task MessageAsync(XamlRoot root, string title, string text) =>
        Dialog(root, title, text, null, "Tutup").ShowAsync().AsTask();

    public async Task<bool> ConfirmAsync(XamlRoot root, string title, string text, string accept) =>
        await Dialog(root, title, text, accept, "Batal").ShowAsync() == ContentDialogResult.Primary;

    public async Task ShowReceiptAsync(XamlRoot root, Sale sale, ShopSettings settings)
    {
        string receipt = Receipt.Format(sale);
        var preview = new StackPanel { Spacing = 10 };
        var logo = settings.Logo;
        if (logo is not null)
        {
            try
            {
                var image = new Image { Source = await ImageAsync(logo), MaxWidth = 128, MaxHeight = 64 };
                AutomationProperties.SetName(image, "Logo toko");
                preview.Children.Add(image);
            }
            catch (Exception)
            {
                logo = null;
            }
        }
        preview.Children.Add(new TextBlock { Text = receipt, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), TextWrapping = TextWrapping.Wrap });
        var dialog = Dialog(root, $"Struk #{sale.Id}", new ScrollViewer { Content = preview, MaxHeight = 380 },
            "Simpan struk", "Tutup");
        if (settings.PrinterId is not null)
            dialog.SecondaryButtonText = "Cetak";
        var choice = await dialog.ShowAsync();
        try
        {
            if (choice == ContentDialogResult.Primary)
                await SaveReceiptAsync(sale.Id, receipt);
            else if (choice == ContentDialogResult.Secondary)
                await PrintAsync(settings.PrinterId!, receipt, logo);
        }
        catch (Exception ex)
        {
            if (choice == ContentDialogResult.Secondary &&
                await ConfirmAsync(root, "Tidak dapat mencetak", $"Transaksi tetap tersimpan. {ex.Message}", "Simpan struk"))
            {
                try { await SaveReceiptAsync(sale.Id, receipt); }
                catch (Exception error) { await MessageAsync(root, "Struk tidak dapat disimpan", error.Message); }
            }
            else if (choice == ContentDialogResult.Primary)
                await MessageAsync(root, "Struk tidak dapat disimpan", ex.Message);
        }
    }

    public static async Task<DeviceInformationCollection> FindPrintersAsync() =>
        await DeviceInformation.FindAllAsync(PosPrinter.GetDeviceSelector());

    public static async Task PrintAsync(string printerId, string text, byte[]? logo = null)
    {
        using var printer = await PosPrinter.FromIdAsync(printerId);
        if (printer is null)
            throw new InvalidOperationException("Printer tidak ditemukan.");
        using var claimed = await printer.ClaimPrinterAsync();
        if (claimed is null || !await claimed.EnableAsync() || claimed.Receipt is null)
            throw new InvalidOperationException("Printer struk tidak tersedia.");
        var station = claimed.Receipt;
        var job = station.CreateJob();
        using var stream = logo is not null && printer.Capabilities.Receipt.IsBitmapSupported && station.LineWidth > 0
            ? new Windows.Storage.Streams.InMemoryRandomAccessStream() : null;
        if (stream is not null)
        {
            await stream.WriteAsync(logo!.AsBuffer());
            stream.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var frame = await decoder.GetFrameAsync(0);
            job.PrintBitmap(frame, PosPrinterAlignment.Center, Math.Max(1u, station.LineWidth / 2));
        }
        job.Print(text.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        if (!await job.ExecuteAsync())
            throw new InvalidOperationException("Printer gagal menjalankan pekerjaan cetak.");
    }

    private async Task SaveReceiptAsync(long id, string text)
    {
        var path = await SavePathAsync($"struk-{id}", "Struk teks", ".txt");
        if (path is not null)
            await File.WriteAllTextAsync(path, text);
    }

    public static ContentDialog Dialog(XamlRoot root, string title, object content, string? primary, string close) =>
        new()
        {
            XamlRoot = root, Title = title, Content = content, PrimaryButtonText = primary ?? "",
            CloseButtonText = close, DefaultButton = primary is null ? ContentDialogButton.Close : ContentDialogButton.Primary
        };

    private async Task<StorageFile?> OpenFileAsync(IEnumerable<string> types)
    {
        var picker = new FileOpenPicker();
        foreach (var type in types)
            picker.FileTypeFilter.Add(type);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        return await picker.PickSingleFileAsync();
    }
}
