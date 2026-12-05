using Microsoft.Extensions.Logging;
using StockReport.App.Services;

namespace StockReport.App;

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
				// Google Material Symbols (Rounded), subset to the glyphs the app uses.
				fonts.AddFont("MaterialSymbolsRounded.ttf", "MaterialSymbols");
			});

		// Watchlist, settings, reports, model health and logo cache all live in the app's own data folder.
		builder.Services.AddSingleton(new AppServices(FileSystem.AppDataDirectory));

#if DEBUG
		builder.Logging.AddDebug();
#endif
		return builder.Build();
	}
}
