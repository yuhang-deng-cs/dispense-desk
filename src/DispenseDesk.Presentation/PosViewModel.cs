using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DispenseDesk.Core;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Entities;
using DispenseDesk.Domain.Pricing;

namespace DispenseDesk.Presentation;

public sealed partial class PosViewModel : PageViewModel
{
    private readonly CatalogService _catalog;
    private readonly SaleService _sales;

    public PosViewModel(CatalogService catalog, SaleService sales)
    {
        _catalog = catalog;
        _sales = sales;
        Recalculate();
    }

    public override string Title => "Point of Sale";

    public ObservableCollection<Product> SearchResults { get; } = [];
    public ObservableCollection<CartLineViewModel> Cart { get; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddSelectedCommand))]
    public partial Product? SelectedResult { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCard))]
    public partial bool IsCash { get; set; } = true;

    public bool IsCard
    {
        get => !IsCash;
        set => IsCash = !value;
    }

    [ObservableProperty]
    public partial string TenderedText { get; set; } = "";

    [ObservableProperty]
    public partial string PharmacistInitials { get; set; } = "";

    [ObservableProperty]
    public partial string TotalText { get; set; } = "";

    [ObservableProperty]
    public partial string GstText { get; set; } = "";

    [ObservableProperty]
    public partial string RoundingText { get; set; } = "";

    [ObservableProperty]
    public partial string AmountDueText { get; set; } = "";

    [ObservableProperty]
    public partial string ChangeText { get; set; } = "";

    [ObservableProperty]
    public partial bool RequiresPharmacist { get; set; }

    [ObservableProperty]
    public partial string LastReceipt { get; set; } = "";

    public decimal AmountDue { get; private set; }

    partial void OnIsCashChanged(bool value) => Recalculate();
    partial void OnTenderedTextChanged(string value) => Recalculate();

    [RelayCommand]
    private Task SearchAsync() => RunAsync(async () =>
    {
        var results = await _catalog.SearchAsync(SearchText);
        SearchResults.Clear();
        foreach (var p in results)
            SearchResults.Add(p);

        // A barcode scan that matches exactly one product goes straight into the cart.
        var isScan = SearchText.Trim().Length > 0 && SearchText.Trim().All(char.IsDigit);
        if (isScan && results.Count == 1)
        {
            AddProduct(results[0]);
            SearchText = "";
        }
        else if (results.Count == 0)
        {
            SetStatus($"No product matches \"{SearchText.Trim()}\".", isError: true);
        }
    });

    private bool CanAddSelected() => SelectedResult is not null;

    [RelayCommand(CanExecute = nameof(CanAddSelected))]
    private void AddSelected()
    {
        if (SelectedResult is not null)
            AddProduct(SelectedResult);
    }

    public void AddProduct(Product product)
    {
        if (product.IsPrescriptionOnly)
        {
            SetStatus($"{product.Name} is prescription only - dispense it from the Dispense screen.", isError: true);
            return;
        }

        var existing = Cart.FirstOrDefault(l => l.Product.Id == product.Id);
        if (existing is not null)
        {
            existing.Quantity++;
        }
        else
        {
            Cart.Add(new CartLineViewModel(product, Recalculate));
            Recalculate();
        }

        SetStatus($"Added {product.Name}.");
    }

    [RelayCommand]
    private void RemoveLine(CartLineViewModel? line)
    {
        if (line is null)
            return;
        Cart.Remove(line);
        Recalculate();
    }

    [RelayCommand]
    private void ClearCart()
    {
        Cart.Clear();
        TenderedText = "";
        PharmacistInitials = "";
        Recalculate();
    }

    [RelayCommand]
    private Task CheckoutAsync() => RunAsync(async () =>
    {
        if (Cart.Count == 0)
            throw new DomainException("The cart is empty.");

        decimal tendered = 0;
        if (IsCash)
        {
            tendered = Formatting.ParseDollars(TenderedText)
                ?? throw new DomainException("Enter the cash amount tendered.");
        }

        var request = new CheckoutRequest(
            Cart.Select(l => new CheckoutLine(l.Product.Id, l.Quantity, l.DiscountPercent)).ToList(),
            IsCash ? PaymentMethod.Cash : PaymentMethod.Card,
            tendered,
            PharmacistInitials);

        var sale = await _sales.CheckoutAsync(request);
        LastReceipt = ReceiptFormatter.Format(sale);
        Cart.Clear();
        TenderedText = "";
        PharmacistInitials = "";
        Recalculate();
        SetStatus($"Sale #{sale.Id} complete. Change: {Formatting.Dollars(sale.Change)}");
    });

    /// <summary>Live totals while the cart is edited. Uses the same SaleCalculator as checkout.</summary>
    private void Recalculate()
    {
        RequiresPharmacist = Cart.Any(l => l.Product.RequiresPharmacistApproval);
        try
        {
            var items = Cart.Select(l => new CartItem(l.Product, l.Quantity, l.DiscountPercent)).ToList();
            var totals = SaleCalculator.Calculate(items, IsCash ? PaymentMethod.Cash : PaymentMethod.Card);

            for (var i = 0; i < Cart.Count; i++)
                Cart[i].LineTotalText = Formatting.Dollars(totals.Lines[i].Total);

            AmountDue = totals.AmountDue;
            TotalText = Formatting.Dollars(totals.Total);
            GstText = Formatting.Dollars(totals.GstTotal);
            RoundingText = Formatting.Dollars(totals.RoundingAdjustment);
            AmountDueText = Formatting.Dollars(totals.AmountDue);

            var tendered = Formatting.ParseDollars(TenderedText);
            ChangeText = IsCash && tendered is { } t && t >= totals.AmountDue && Cart.Count > 0
                ? Formatting.Dollars(t - totals.AmountDue)
                : "";
        }
        catch (DomainException ex)
        {
            // e.g. a 150% discount typed into the grid: keep the old totals and say why.
            SetStatus(ex.Message, isError: true);
        }
    }
}
