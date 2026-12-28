using ShiftTracker.App.ViewModels;

namespace ShiftTracker.App.Views;

public partial class WorkplaceEditorPage : ContentPage
{
    public WorkplaceEditorPage(WorkplaceEditorViewModel viewModel)
    {
        BindingContext = viewModel;
        InitializeComponent();
    }
}
