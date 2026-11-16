using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DispenseDesk.Core;

namespace DispenseDesk.Presentation;

public sealed record ActivityRow(DateTime LocalTime, string Category, string Message);

public sealed partial class ActivityViewModel(ActivityService activity, TimeProvider clock) : PageViewModel
{
    public override string Title => "Activity";

    public ObservableCollection<ActivityRow> Entries { get; } = [];

    [ObservableProperty]
    public partial string TodaySummary { get; set; } = "";

    public override Task ActivateAsync() => RefreshCommand.ExecuteAsync(null);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(async () =>
    {
        var entries = await activity.GetRecentAsync();
        Entries.Clear();
        foreach (var e in entries)
        {
            var utc = DateTime.SpecifyKind(e.AtUtc, DateTimeKind.Utc);
            Entries.Add(new ActivityRow(TimeZoneInfo.ConvertTimeFromUtc(utc, clock.LocalTimeZone), e.Category, e.Message));
        }

        var today = await activity.GetTodayAsync();
        TodaySummary = $"Today: {today.SalesCount} sale(s) totalling {Formatting.Dollars(today.SalesTotal)} " +
                       $"(GST {Formatting.Dollars(today.GstTotal)}); {today.DispenseCount} script(s) dispensed, " +
                       $"{Formatting.Dollars(today.DispenseCharges)} in patient charges.";
    });
}
