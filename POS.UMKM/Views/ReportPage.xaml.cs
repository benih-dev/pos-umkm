using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using PosUmkm.Core.Services;
using PosUmkm.Services;

namespace PosUmkm.Views;

public sealed partial class ReportPage : UserControl
{
    private readonly DatabaseService database;
    private readonly DesktopServices desktop;
    private DateOnly today;

    public ReportPage(DatabaseService database, DesktopServices desktop)
    {
        this.database = database;
        this.desktop = desktop;
        InitializeComponent();
        var now = DateTimeOffset.Now;
        today = DateOnly.FromDateTime(now.DateTime);
        ReportDate.MaxDate = now;
        ReportDate.Date = now;
        Render(today);
        ReportDate.DateChanged += ChangeDate;
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        Loaded += (_, _) =>
        {
            timer.Tick += CheckLocalDay;
            timer.Start();
        };
        Unloaded += (_, _) =>
        {
            timer.Stop();
            timer.Tick -= CheckLocalDay;
        };
    }

    private async void ChangeDate(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        var date = args.NewDate is { } selected ? DateOnly.FromDateTime(selected.DateTime) : today;
        try { Render(date); }
        catch (Exception ex) { await desktop.MessageAsync(XamlRoot, "Laporan tidak dapat dibuka", ex.Message); }
    }

    private async void CheckLocalDay(DispatcherQueueTimer sender, object args)
    {
        var now = DateTimeOffset.Now;
        var currentDay = DateOnly.FromDateTime(now.DateTime);
        if (currentDay == today)
            return;

        var selected = ReportDate.Date is { } date ? DateOnly.FromDateTime(date.DateTime) : (DateOnly?)null;
        var displayed = ReportDaySelection.AfterRollover(selected, today, currentDay);
        bool followsToday = displayed != selected;
        today = currentDay;
        try
        {
            ReportDate.DateChanged -= ChangeDate;
            try
            {
                ReportDate.MaxDate = now;
                if (followsToday)
                    ReportDate.Date = now;
            }
            finally { ReportDate.DateChanged += ChangeDate; }

            if (followsToday)
                Render(displayed);
            else
                SetTotalHeading(displayed);
        }
        catch (Exception ex) { await desktop.MessageAsync(XamlRoot, "Laporan tidak dapat dibuka", ex.Message); }
    }

    private void SetTotalHeading(DateOnly date) =>
        TotalLabel.Text = date == today ? "Total penjualan hari ini" : "Total penjualan";

    private void Render(DateOnly date)
    {
        var report = database.GetReport(date);
        SetTotalHeading(date);
        ReportTotal.Text = Receipt.Rupiah(report.Total);
        SaleCount.Text = $"{report.Sales.Count} transaksi";
        Ranking.Children.Clear();
        History.Children.Clear();
        if (report.BestSellers.Count == 0)
            Ranking.Children.Add(ViewUi.Card(ViewUi.Text("Belum ada produk terjual pada tanggal ini.", color: "MutedBrush")));
        foreach (var product in report.BestSellers)
            Ranking.Children.Add(ViewUi.Card(ViewUi.Split(ViewUi.Text(product.Name, strong: true),
                ViewUi.Text($"{product.Quantity} terjual", color: "BrandBrush"))));
        if (report.Sales.Count == 0)
            History.Children.Add(ViewUi.Card(ViewUi.Text("Belum ada transaksi pada tanggal ini.", color: "MutedBrush")));
        foreach (var sale in report.Sales)
        {
            var label = ViewUi.Stack(4, ViewUi.Text($"Transaksi #{sale.Id}", strong: true),
                ViewUi.Text(sale.SoldAt.ToString("HH:mm", CultureInfo.InvariantCulture), 12, "MutedBrush"));
            var amount = ViewUi.Text(Receipt.Rupiah(sale.Total), 15, "BrandBrush", true);
            amount.VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Center;
            History.Children.Add(ViewUi.Card(ViewUi.Split(label, ViewUi.Row(amount,
                ViewUi.Button("Lihat struk", async (_, _) => await ViewSaleAsync(sale.Id))))));
        }
    }

    private async Task ViewSaleAsync(long id)
    {
        try
        {
            var sale = database.GetSale(id);
            if (sale is not null)
                await desktop.ShowReceiptAsync(XamlRoot, sale, database.GetSettings());
        }
        catch (Exception ex) { await desktop.MessageAsync(XamlRoot, "Struk tidak dapat dibuka", ex.Message); }
    }
}
