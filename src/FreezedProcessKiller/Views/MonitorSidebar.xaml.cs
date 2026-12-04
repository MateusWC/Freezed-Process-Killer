using System.Windows.Controls;

namespace FreezedProcessKiller.Views;

public partial class MonitorSidebar : UserControl
{
    public MonitorSidebar()
    {
        InitializeComponent();
    }

    /// <summary>Focuses the target field when the app has no saved target.</summary>
    public void FocusTarget() => TargetTextBox.Focus();
}
