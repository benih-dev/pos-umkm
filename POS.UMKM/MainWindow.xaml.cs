using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PosUmkm.Core.Services;
using PosUmkm.Services;
using PosUmkm.ViewModels;
using PosUmkm.Views;
using Windows.Graphics;

namespace PosUmkm;

public sealed partial class MainWindow : Window
{
    private readonly DatabaseService database;
    private readonly CashierViewModel cart = new();
    private readonly DesktopServices desktop;

    public MainWindow(DatabaseService database)
    {
        this.database = database;
        InitializeComponent();
        Title = "POS UMKM";
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SizeToWorkArea(hwnd);
        desktop = new DesktopServices(hwnd);
        Root.Loaded += Start;
    }

    private void SizeToWorkArea(nint hwnd)
    {
        double scale = Math.Max(GetDpiForWindow(hwnd), 96u) / 96.0;
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int width = Math.Min((int)Math.Round(1260 * scale), work.Width);
        int height = Math.Min((int)Math.Round(790 * scale), work.Height);
        AppWindow.MoveAndResize(new RectInt32(work.X + (work.Width - width) / 2,
            work.Y + (work.Height - height) / 2, width, height));
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint hwnd);

    private async void Start(object sender, RoutedEventArgs e)
    {
        Root.Loaded -= Start;
        try
        {
            database.Initialize();
            Navigation.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            await desktop.MessageAsync(Root.XamlRoot, "POS UMKM tidak dapat dibuka", ex.Message);
        }
    }

    private async void Navigate(object sender, SelectionChangedEventArgs e)
    {
        try
        {
            PageHost.Content = Navigation.SelectedIndex switch
            {
                0 => new TransactionPage(database, desktop, cart, page => ReferenceEquals(PageHost.Content, page)),
                1 => new ProductPage(database, desktop),
                2 => new ReportPage(database, desktop),
                3 => new SettingsPage(database, desktop, cart),
                _ => null
            };
        }
        catch (Exception ex)
        {
            await desktop.MessageAsync(Root.XamlRoot, "Tidak dapat membuka halaman", ex.Message);
        }
    }
}
