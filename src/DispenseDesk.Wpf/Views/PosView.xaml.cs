using System.Windows.Controls;

namespace DispenseDesk.Wpf.Views;

public partial class PosView : UserControl
{
    public PosView()
    {
        InitializeComponent();
        // Keep the cursor in the search box so the next barcode scan lands there.
        Loaded += (_, _) => SearchBox.Focus();
    }
}
