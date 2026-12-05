using ShiritoriFullApp.ViewModels;

namespace ShiritoriFullApp.Views;

public partial class Difficulty : ContentPage
{
	public Difficulty(GameViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}

	private void OnMenuClicked(object sender, EventArgs e)
	{
		Shell.Current.FlyoutIsPresented = true;
	}
}
