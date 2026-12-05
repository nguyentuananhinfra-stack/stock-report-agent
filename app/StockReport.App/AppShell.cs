using Microsoft.Maui.Controls.Shapes;
using StockReport.App.Controls;
using StockReport.App.Pages;

namespace StockReport.App;

/// <summary>Sidebar on Mac and Windows, tab bar on iPhone.</summary>
public sealed class AppShell : Shell
{
	static readonly (string Title, string Glyph, string Route, Func<Page> Make)[] Sections =
	[
		("Tổng quan", Icons.SpaceDashboard, "dashboard", () => new DashboardPage()),
		("Danh mục", Icons.Star, "watchlist", () => new WatchlistPage()),
		("Báo cáo", Icons.Summarize, "reports", () => new ReportsPage()),
		("Tra cứu", Icons.Search, "research", () => new ResearchPage()),
		("Cài đặt", Icons.Settings, "settings", () => new SettingsPage()),
	];

	public static bool IsDesktop => DeviceInfo.Idiom == DeviceIdiom.Desktop || DeviceInfo.Idiom == DeviceIdiom.Tablet;

	public AppShell()
	{
		Title = "Stock Report Agent";
		if (IsDesktop)
		{
			FlyoutBehavior = FlyoutBehavior.Locked;
			FlyoutWidth = 248;
			FlyoutHeader = BuildHeader();
			FlyoutFooter = BuildFooter();
			ItemTemplate = new DataTemplate(BuildItem);
			// One FlyoutItem per section, so the sidebar is the only navigation (no tab bar on desktop).
			foreach (var s in Sections)
			{
				var item = new FlyoutItem { Title = s.Title, Route = s.Route + "-section", Icon = Ui.Glyph(s.Glyph, 22, C.Muted) };
				item.Items.Add(Content(s));
				Items.Add(item);
			}
		}
		else
		{
			FlyoutBehavior = FlyoutBehavior.Disabled;
			var tabs = new TabBar();
			foreach (var s in Sections)
				tabs.Items.Add(Content(s));
			Items.Add(tabs);
		}
	}

	/// <summary>Switches to a top-level section by its route, from the sidebar or the tab bar alike.</summary>
	public static Task GoAsync(string route)
	{
		if (Current is not AppShell shell) return Task.CompletedTask;
		foreach (var item in shell.Items)
			foreach (var section in item.Items)
				foreach (var content in section.Items)
					if (content.Route == route)
					{
						shell.CurrentItem = item;
						item.CurrentItem = section;
						return Task.CompletedTask;
					}
		return Task.CompletedTask;
	}

	static ShellContent Content((string Title, string Glyph, string Route, Func<Page> Make) s) => new()
	{
		Title = s.Title, Route = s.Route,
		Icon = Ui.Glyph(s.Glyph, 22, C.Muted),
		ContentTemplate = new DataTemplate(s.Make),
	};

	static View BuildHeader()
	{
		var g = new Grid { Padding = new Thickness(20, 28, 20, 20), ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
		var mark = new Border
		{
			WidthRequest = 38, HeightRequest = 38, StrokeThickness = 0,
			StrokeShape = new RoundRectangle { CornerRadius = 11 }, Background = Ui.Res<Brush>("BrandGradient"),
			Content = Ui.Icon(Icons.CandlestickChart, 22, Colors.White),
		};
		g.Add(mark, 0);
		var t = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
		t.Add(new Label { Text = "Stock Report", FontFamily = "OpenSansSemibold", FontSize = 16 });
		t.Add(new Label { Text = "AI Agent · VN & Nasdaq", Style = Ui.S("Caption") });
		g.Add(t, 1);
		return g;
	}

	static View BuildFooter()
	{
		var s = new VerticalStackLayout { Padding = new Thickness(16, 12, 16, 20), Spacing = 8 };
		var card = new Border { Style = Ui.S("Inset"), Padding = new Thickness(12, 10) };
		var g = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
		g.Add(Ui.Icon(Icons.Devices, 18, C.Primary), 0);
		g.Add(new Label { Text = "Dữ liệu và AI chạy ngay trên thiết bị này, không qua máy chủ trung gian.", Style = Ui.S("Caption") }, 1);
		card.Content = g;
		s.Add(card);
		return s;
	}

	static object BuildItem()
	{
		var g = new Grid
		{
			Padding = new Thickness(14, 10), Margin = new Thickness(12, 2), ColumnSpacing = 12,
			ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) },
		};
		var icon = new Image { WidthRequest = 22, HeightRequest = 22 };
		icon.SetBinding(Image.SourceProperty, "FlyoutIcon");
		g.Add(icon, 0);
		var title = new Label { FontSize = 14, VerticalTextAlignment = TextAlignment.Center };
		title.SetBinding(Label.TextProperty, "Title");
		g.Add(title, 1);

		var normal = new VisualState { Name = "Normal" };
		normal.Setters.Add(new Setter { Property = BackgroundColorProperty, Value = Colors.Transparent });
		var selected = new VisualState { Name = "Selected" };
		selected.Setters.Add(new Setter { Property = BackgroundColorProperty, Value = C.Primary.WithAlpha(0.14f) });
		var group = new VisualStateGroup { Name = "CommonStates" };
		group.States.Add(normal);
		group.States.Add(selected);
		VisualStateManager.SetVisualStateGroups(g, [group]);
		return g;
	}
}
