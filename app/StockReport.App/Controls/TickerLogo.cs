using Microsoft.Maui.Controls.Shapes;
using StockReport.App.Services;
using StockReport.Core.Models;

namespace StockReport.App.Controls;

/// <summary>The listed company's own logo. When no source has it, the ticker itself is shown as text:
/// never a generic stock icon.</summary>
public sealed class TickerLogo : ContentView
{
	static readonly Dictionary<string, byte[]?> Memory = [];

	static readonly (string A, string B)[] Gradients =
	[
		("#5B8CFF", "#8B5CF6"), ("#16C784", "#0EA5E9"), ("#F59E0B", "#EF4444"),
		("#EC4899", "#8B5CF6"), ("#06B6D4", "#3B82F6"), ("#10B981", "#84CC16"),
	];

	readonly Border _frame;
	readonly string _symbol;
	readonly Market _market;

	public TickerLogo(string symbol, Market market, double size = 40)
	{
		_symbol = symbol;
		_market = market;
		WidthRequest = HeightRequest = size;
		VerticalOptions = LayoutOptions.Center;
		_frame = new Border
		{
			StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = size * 0.28 },
			WidthRequest = size, HeightRequest = size, Padding = 0,
		};
		_frame.SetAppThemeColor(Border.StrokeProperty, C.BorderLight, C.BorderDark);
		Content = _frame;
		SemanticProperties.SetDescription(this, $"Logo {symbol}");

		var key = $"{market}:{symbol}";
		lock (Memory)
		{
			if (Memory.TryGetValue(key, out var bytes))
			{
				Show(bytes, size);
				return;
			}
		}
		ShowTicker(size);
		_ = LoadAsync(key, size);
	}

	async Task LoadAsync(string key, double size)
	{
		byte[]? bytes = null;
		try
		{
			var path = await AppServices.Current.Logos.GetAsync(_symbol, _market);
			if (path is not null)
				bytes = await File.ReadAllBytesAsync(path);
		}
		catch (Exception e) when (e is IOException or HttpRequestException or TaskCanceledException) { }
		lock (Memory) Memory[key] = bytes;
		if (bytes is not null)
			MainThread.BeginInvokeOnMainThread(() => Show(bytes, size));
	}

	void Show(byte[]? bytes, double size)
	{
		if (bytes is null)
		{
			ShowTicker(size);
			return;
		}
		// Logos are drawn on white, as the companies publish them.
		_frame.Background = null;
		_frame.BackgroundColor = Colors.White;
		_frame.Padding = size * 0.1;
		_frame.Content = new Image { Source = ImageSource.FromStream(() => new MemoryStream(bytes)), Aspect = Aspect.AspectFit };
	}

	void ShowTicker(double size)
	{
		var (a, b) = Gradients[(uint)_symbol.GetHashCode(StringComparison.Ordinal) % Gradients.Length];
		_frame.Padding = 0;
		_frame.Background = new LinearGradientBrush(
			[new GradientStop(Color.FromArgb(a), 0), new GradientStop(Color.FromArgb(b), 1)], new Point(0, 0), new Point(1, 1));
		var text = _symbol.TrimStart('^');
		if (text.Length > 4) text = text[..4];
		_frame.Content = new Label
		{
			Text = text, TextColor = Colors.White, FontFamily = "OpenSansSemibold",
			FontSize = size * (text.Length <= 3 ? 0.3 : 0.25),
			HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center,
		};
	}
}
