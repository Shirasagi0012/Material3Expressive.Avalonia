using Avalonia.Controls;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Foundation;

public partial class ScrollPhysicsPage : UserControl
{
    public ScrollPhysicsPage()
    {
        InitializeComponent();
        Minutes.State = new ScrollFieldState(itemCount: 60, index: 15);
    }
}
