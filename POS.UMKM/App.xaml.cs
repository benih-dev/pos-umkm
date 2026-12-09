using Microsoft.UI.Xaml;
using PosUmkm.Core.Services;

namespace PosUmkm;

public partial class App : Application
{
    private MainWindow? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "POS.UMKM");
        Directory.CreateDirectory(folder);
        var database = new DatabaseService(Path.Combine(folder, "pos.sqlite"));
        window = new MainWindow(database);
        window.Activate();
    }
}
