using System.Windows;
using DispenseDesk.Presentation;

namespace DispenseDesk.Wpf;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.SelectedPage.ActivateAsync();
    }
}
