using ShiritoriFullApp.ViewModels;

namespace ShiritoriFullApp.Views;

public partial class MainPage : ContentPage
{
	public MainPage(GameViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}

	private void OnMenuClicked(object sender, EventArgs e)
	{
		Shell.Current.FlyoutIsPresented = true;
	}
}
