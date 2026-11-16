using DispenseDesk.Core;
using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Presentation;
using DispenseDesk.Tests.Support;

namespace DispenseDesk.Tests.ViewModels;

/// <summary>Screen behaviour tested without a UI: the view models have no WPF dependency.</summary>
public class PosViewModelTests
{
    private static PosViewModel Create(TestDatabase db) =>
        new(new CatalogService(db.Factory), new SaleService(db.Factory, db.Clock));

    [Fact]
    public async Task Scanning_a_barcode_adds_the_item_and_clears_the_search_box()
    {
        using var db = new TestDatabase();
        var vm = Create(db);

        vm.SearchText = db.Product("Paracetamol").Barcode;
        await vm.SearchCommand.ExecuteAsync(null);

        Assert.Equal("Paracetamol 500mg tablets (20)", Assert.Single(vm.Cart).Name);
        Assert.Equal("", vm.SearchText);
        Assert.Equal("$4.25", vm.TotalText);
        Assert.Equal("$4.25", vm.AmountDueText);
    }

    [Fact]
    public async Task Scanning_the_same_item_twice_increases_quantity()
    {
        using var db = new TestDatabase();
        var vm = Create(db);
        var barcode = db.Product("Paracetamol").Barcode;

        for (var i = 0; i < 2; i++)
        {
            vm.SearchText = barcode;
            await vm.SearchCommand.ExecuteAsync(null);
        }

        Assert.Equal(2, Assert.Single(vm.Cart).Quantity);
        Assert.Equal("$8.50", vm.TotalText);
    }

    [Fact]
    public async Task Totals_update_live_for_quantity_discount_and_payment_method()
    {
        using var db = new TestDatabase();
        var vm = Create(db);
        vm.AddProduct(db.Product("Paracetamol"));
        vm.AddProduct(db.Product("Ibuprofen"));

        Assert.Equal("$11.25", vm.AmountDueText); // 11.24 rounded for cash

        vm.IsCard = true;
        Assert.Equal("$11.24", vm.AmountDueText);

        vm.Cart[0].DiscountPercent = 10m; // 4.25 less 0.43
        Assert.Equal("$3.82", vm.Cart[0].LineTotalText);
        Assert.Equal("$10.81", vm.AmountDueText);

        vm.IsCash = true;
        vm.TenderedText = "20";
        Assert.Equal("$10.80", vm.AmountDueText);
        Assert.Equal("$9.20", vm.ChangeText);
    }

    [Fact]
    public void Prescription_only_items_are_not_added_to_the_cart()
    {
        using var db = new TestDatabase();
        var vm = Create(db);

        vm.AddProduct(db.Product("Amoxicillin"));

        Assert.Empty(vm.Cart);
        Assert.True(vm.StatusIsError);
        Assert.Contains("Dispense screen", vm.StatusMessage);
    }

    [Fact]
    public async Task S3_item_shows_the_pharmacist_prompt_and_blocks_checkout_until_initials_are_entered()
    {
        using var db = new TestDatabase();
        var vm = Create(db);
        vm.AddProduct(db.Product("Salbutamol"));
        vm.TenderedText = "20";

        Assert.True(vm.RequiresPharmacist);
        await vm.CheckoutCommand.ExecuteAsync(null);
        Assert.True(vm.StatusIsError);
        Assert.Single(vm.Cart);

        vm.PharmacistInitials = "JD";
        await vm.CheckoutCommand.ExecuteAsync(null);
        Assert.False(vm.StatusIsError);
        Assert.Empty(vm.Cart);
        Assert.Contains("S3 supply approved by JD", vm.LastReceipt);
    }

    [Fact]
    public async Task Cash_checkout_shows_receipt_and_change()
    {
        using var db = new TestDatabase();
        var vm = Create(db);
        vm.AddProduct(db.Product("Paracetamol"));
        vm.AddProduct(db.Product("Ibuprofen"));
        vm.TenderedText = "$20.00";

        await vm.CheckoutCommand.ExecuteAsync(null);

        Assert.Contains("Change: $8.75", vm.StatusMessage);
        Assert.Contains("TAX INVOICE", vm.LastReceipt);
        Assert.Contains("Cash rounding", vm.LastReceipt);
        Assert.Equal("$0.00", vm.TotalText);
    }

    [Fact]
    public async Task Cash_checkout_without_tendered_amount_explains_what_is_missing()
    {
        using var db = new TestDatabase();
        var vm = Create(db);
        vm.AddProduct(db.Product("Paracetamol"));

        await vm.CheckoutCommand.ExecuteAsync(null);

        Assert.True(vm.StatusIsError);
        Assert.Equal("Enter the cash amount tendered.", vm.StatusMessage);
    }
}

public class DispenseViewModelTests
{
    [Fact]
    public async Task Choosing_a_patient_and_dispensing_shows_the_label_and_refreshes_the_list()
    {
        using var db = new TestDatabase();
        var vm = new DispenseViewModel(new DispenseService(db.Factory, db.Clock, new PbsSettings()));

        vm.PatientSearchText = "bennett";
        await vm.SearchPatientsCommand.ExecuteAsync(null);
        var patient = Assert.Single(vm.Patients);
        await vm.LoadPrescriptionsAsync(patient.Id);

        vm.SelectedPrescription = vm.Prescriptions.Single(p => p.ProductName.StartsWith("Amoxicillin"));
        Assert.True(vm.DispenseCommand.CanExecute(null));
        vm.PharmacistInitials = "jd";
        await vm.DispenseCommand.ExecuteAsync(null);

        Assert.False(vm.StatusIsError, vm.StatusMessage);
        Assert.Contains("BENNETT, O.", vm.LabelPreview);
        Assert.Equal("$16.20", vm.ChargeText);
        Assert.Contains("15 from batch AM1004", vm.BatchesText);
        Assert.False(vm.Prescriptions.Single(p => p.ProductName.StartsWith("Amoxicillin")).CanDispense);
    }

    [Fact]
    public async Task Blocked_script_cannot_be_dispensed_and_the_reason_is_shown()
    {
        using var db = new TestDatabase();
        var vm = new DispenseViewModel(new DispenseService(db.Factory, db.Clock, new PbsSettings()));
        await vm.LoadPrescriptionsAsync(db.Prescription("Walker", "Amoxicillin").PatientId);

        vm.SelectedPrescription = vm.Prescriptions.Single(p => p.ProductName.StartsWith("Amoxicillin"));

        Assert.False(vm.DispenseCommand.CanExecute(null));
        Assert.True(vm.StatusIsError);
        Assert.Contains("No repeats", vm.StatusMessage);
    }
}

public class InventoryViewModelTests
{
    [Fact]
    public async Task Refresh_loads_stock_and_counts_problems()
    {
        using var db = new TestDatabase();
        var vm = new InventoryViewModel(new InventoryService(db.Factory, db.Clock));

        await vm.ActivateAsync();

        Assert.Equal(12, vm.Stock.Count);
        Assert.Equal(2, vm.LowStockCount);    // atorvastatin and hand cream
        Assert.Equal(1, vm.ExpiredBatchCount);
    }

    [Fact]
    public async Task Receive_form_validates_then_adds_stock()
    {
        using var db = new TestDatabase();
        var vm = new InventoryViewModel(new InventoryService(db.Factory, db.Clock));
        await vm.ActivateAsync();

        vm.ReceiveProduct = vm.Stock.Single(s => s.Name.StartsWith("Atorvastatin"));
        vm.ReceiveBatchNumber = "AT9000";
        vm.ReceiveQuantityText = "ten";
        await vm.ReceiveCommand.ExecuteAsync(null);
        Assert.True(vm.StatusIsError);

        vm.ReceiveQuantityText = "30";
        vm.ReceiveExpiry = new DateTime(2028, 1, 31);
        await vm.ReceiveCommand.ExecuteAsync(null);

        Assert.False(vm.StatusIsError, vm.StatusMessage);
        Assert.Equal(70, vm.Stock.Single(s => s.Name.StartsWith("Atorvastatin")).UsableQuantity);
        Assert.Equal(1, vm.LowStockCount);
    }
}
