using ShiritoriFullApp.Views;

namespace ShiritoriFullApp
{
    public partial class AppShell : Shell
    {
        public AppShell(MainPage mainPage, History history, Difficulty difficulty)
        {
            InitializeComponent();
            WelcomeShellContent.ContentTemplate = new DataTemplate(() => mainPage);
            HistoryShellContent.ContentTemplate = new DataTemplate(() => history);
            DifficultyShellContent.ContentTemplate = new DataTemplate(() => difficulty);
        }
    }
}
