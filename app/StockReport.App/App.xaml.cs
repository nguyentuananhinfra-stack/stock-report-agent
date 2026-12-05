using StockReport.App.Services;

namespace StockReport.App;

public partial class App : Application
{
	readonly AppServices _services;

	public App(AppServices services)
	{
		_services = services;
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var shell = new AppShell();
		var window = new Window(shell)
		{
			Title = "Stock Report Agent",
			Width = 1320, Height = 860, MinimumWidth = 960, MinimumHeight = 640,
		};
		window.Created += async (_, _) =>
		{
			await _services.InitAsync();
			_services.Runner.StartSchedule(shell.Dispatcher);
		};
		return window;
	}
}
