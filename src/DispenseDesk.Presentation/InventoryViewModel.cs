using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DispenseDesk.Core;
using DispenseDesk.Domain;

namespace DispenseDesk.Presentation;

public sealed partial class InventoryViewModel(InventoryService inventory) : PageViewModel
{
    public override string Title => "Inventory";

    public ObservableCollection<StockRow> Stock { get; } = [];
    public ObservableCollection<BatchRow> ExpiringBatches { get; } = [];

    [ObservableProperty]
    public partial int ExpiryWindowDays { get; set; } = 90;

    [ObservableProperty]
    public partial int LowStockCount { get; set; }

    [ObservableProperty]
    public partial int ExpiredBatchCount { get; set; }

    // "Receive stock" form
    [ObservableProperty]
    public partial StockRow? ReceiveProduct { get; set; }

    [ObservableProperty]
    public partial string ReceiveBatchNumber { get; set; } = "";

    [ObservableProperty]
    public partial DateTime? ReceiveExpiry { get; set; }

    [ObservableProperty]
    public partial string ReceiveQuantityText { get; set; } = "";

    public override Task ActivateAsync() => RefreshCommand.ExecuteAsync(null);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadAsync);

    private async Task LoadAsync()
    {
        var stock = await inventory.GetStockAsync();
        var keepSelected = ReceiveProduct?.ProductId;
        Stock.Clear();
        foreach (var row in stock)
            Stock.Add(row);
        ReceiveProduct = Stock.FirstOrDefault(s => s.ProductId == keepSelected);

        var batches = await inventory.GetExpiringBatchesAsync(ExpiryWindowDays);
        ExpiringBatches.Clear();
        foreach (var b in batches)
            ExpiringBatches.Add(b);

        LowStockCount = stock.Count(s => s.NeedsReorder);
        ExpiredBatchCount = batches.Count(b => b.IsExpired);
    }

    [RelayCommand]
    private Task ReceiveAsync() => RunAsync(async () =>
    {
        var product = ReceiveProduct ?? throw new DomainException("Choose the product being received.");
        var qty = Formatting.ParseWholeNumber(ReceiveQuantityText)
            ?? throw new DomainException("Quantity received must be a whole number.");
        var expiry = ReceiveExpiry ?? throw new DomainException("Enter the expiry date printed on the carton.");

        await inventory.ReceiveStockAsync(product.ProductId, ReceiveBatchNumber, DateOnly.FromDateTime(expiry), qty);
        ReceiveBatchNumber = "";
        ReceiveQuantityText = "";
        ReceiveExpiry = null;
        await LoadAsync();
        SetStatus($"Received {qty} x {product.Name}.");
    });

    [RelayCommand]
    private Task WriteOffExpiredAsync() => RunAsync(async () =>
    {
        var units = await inventory.WriteOffExpiredAsync();
        await LoadAsync();
        SetStatus(units == 0 ? "No expired stock to write off." : $"Wrote off {units} expired unit(s).");
    });
}
