using ShiftTracker.App.ViewModels;

namespace ShiftTracker.App.Views;

public partial class WidgetAppearancePage : ContentPage
{
    public WidgetAppearancePage(WidgetAppearanceViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
