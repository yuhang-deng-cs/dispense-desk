using CommunityToolkit.Mvvm.ComponentModel;
using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Presentation;

public sealed partial class CartLineViewModel(Product product, Action onChanged) : ObservableObject
{
    public Product Product { get; } = product;
    public string Name => Product.Name;
    public string UnitPriceText => Formatting.Dollars(Product.RetailPrice);
    public string Flags => Product.RequiresPharmacistApproval ? "S3" : Product.GstFree ? "" : "GST";

    [ObservableProperty]
    public partial int Quantity { get; set; } = 1;

    [ObservableProperty]
    public partial decimal DiscountPercent { get; set; }

    [ObservableProperty]
    public partial string LineTotalText { get; set; } = "";

    partial void OnQuantityChanged(int value) => onChanged();
    partial void OnDiscountPercentChanged(decimal value) => onChanged();
}
