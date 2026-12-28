using ShiftTracker.App.ViewModels;

namespace ShiftTracker.App.Views;

public partial class HomePage : ContentPage
{
    public HomePage(HomeViewModel viewModel)
    {
        BindingContext = viewModel;
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (BindingContext is HomeViewModel vm)
        {
            await vm.LoadHomeDataCommand.ExecuteAsync(null);
        }
    }
}
