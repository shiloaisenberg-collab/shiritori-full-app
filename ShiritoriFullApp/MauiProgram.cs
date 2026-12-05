using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShiritoriApp;
using ShiritoriFullApp.Gemini;
using ShiritoriFullApp.ViewModels;
using ShiritoriFullApp.Views;

namespace ShiritoriFullApp
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            builder.Services.AddSingleton<IGeminiService, EnvironmentGeminiService>();
            builder.Services.AddSingleton(_ => new GameSessionStore(Path.Combine(FileSystem.AppDataDirectory, "session.json")));
            builder.Services.AddSingleton<GameViewModel>(services => new GameViewModel(
                services.GetRequiredService<GameSessionStore>(),
                services.GetRequiredService<IGeminiService>()));
            builder.Services.AddSingleton<MainPage>();
            builder.Services.AddSingleton<History>();
            builder.Services.AddSingleton<Difficulty>();
            builder.Services.AddSingleton<AppShell>();

#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
