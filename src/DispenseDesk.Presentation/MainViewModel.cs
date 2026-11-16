using CommunityToolkit.Mvvm.ComponentModel;

namespace DispenseDesk.Presentation;

public sealed partial class MainViewModel : ObservableObject
{
    public MainViewModel(PosViewModel pos, DispenseViewModel dispense, InventoryViewModel inventory, ActivityViewModel activity)
    {
        Pages = [pos, dispense, inventory, activity];
        SelectedPage = pos;
    }

    public IReadOnlyList<PageViewModel> Pages { get; }

    [ObservableProperty]
    public partial PageViewModel SelectedPage { get; set; }

    partial void OnSelectedPageChanged(PageViewModel value) => _ = value.ActivateAsync();
}
