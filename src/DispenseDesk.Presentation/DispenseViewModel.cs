using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DispenseDesk.Core;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Presentation;

public sealed partial class DispenseViewModel(DispenseService dispensing) : PageViewModel
{
    public override string Title => "Dispense";

    public ObservableCollection<Patient> Patients { get; } = [];
    public ObservableCollection<PrescriptionSummary> Prescriptions { get; } = [];

    [ObservableProperty]
    public partial string PatientSearchText { get; set; } = "";

    [ObservableProperty]
    public partial Patient? SelectedPatient { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DispenseCommand))]
    public partial PrescriptionSummary? SelectedPrescription { get; set; }

    [ObservableProperty]
    public partial string PharmacistInitials { get; set; } = "";

    [ObservableProperty]
    public partial string LabelPreview { get; set; } = "";

    [ObservableProperty]
    public partial string ChargeText { get; set; } = "";

    [ObservableProperty]
    public partial string BatchesText { get; set; } = "";

    public override Task ActivateAsync() =>
        Patients.Count == 0 ? SearchPatientsCommand.ExecuteAsync(null) : Task.CompletedTask;

    [RelayCommand]
    private Task SearchPatientsAsync() => RunAsync(async () =>
    {
        var results = await dispensing.SearchPatientsAsync(PatientSearchText);
        Patients.Clear();
        foreach (var p in results)
            Patients.Add(p);
        if (results.Count == 0)
            SetStatus("No patients found.", isError: true);
    });

    partial void OnSelectedPatientChanged(Patient? value)
    {
        Prescriptions.Clear();
        SelectedPrescription = null;
        if (value is not null)
            _ = LoadPrescriptionsAsync(value.Id);
    }

    private int? _loadedPatientId;

    public Task LoadPrescriptionsAsync(int patientId) => RunAsync(async () =>
    {
        _loadedPatientId = patientId;
        var scripts = await dispensing.GetPrescriptionsAsync(patientId);
        Prescriptions.Clear();
        foreach (var s in scripts)
            Prescriptions.Add(s);
    });

    private bool CanDispense() => SelectedPrescription is { CanDispense: true };

    [RelayCommand(CanExecute = nameof(CanDispense))]
    private Task DispenseAsync() => RunAsync(async () =>
    {
        var rx = SelectedPrescription!;
        var result = await dispensing.DispenseAsync(rx.Id, PharmacistInitials);

        LabelPreview = result.LabelText;
        ChargeText = Formatting.Dollars(result.PatientCharge) + (result.PbsSubsidised ? " (PBS subsidised)" : "");
        BatchesText = string.Join(Environment.NewLine,
            result.Allocations.Select(a => $"{a.Quantity} from batch {a.BatchNumber} (exp {AuDate.Format(a.ExpiryDate)})"));

        // Refresh the list the user is looking at so the supply count and status are current.
        if (_loadedPatientId is { } patientId)
            await LoadPrescriptionsAsync(patientId);
        SetStatus($"Dispensed {rx.ProductName} - supply {result.SupplyNumber} of {rx.TotalSupplies}. Charge {Formatting.Dollars(result.PatientCharge)}.");
    });

    partial void OnSelectedPrescriptionChanged(PrescriptionSummary? value)
    {
        if (value?.BlockedReason is { } reason)
            SetStatus(reason, isError: true);
        else if (value is not null)
            SetStatus($"{value.ProductName}: {value.SuppliesText}. Valid until {AuDate.Format(value.ExpiryDate)}.");
    }
}
