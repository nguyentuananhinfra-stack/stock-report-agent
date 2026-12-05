using StockReport.App.Controls;
using StockReport.App.Services;

namespace StockReport.App.Pages;

/// <summary>Scrolling page with a large title, centred content and a max width on wide windows.</summary>
public abstract class BasePage : ContentPage
{
	protected const double MaxWidth = 1180;
	protected readonly VerticalStackLayout Body = new() { Spacing = 18 };
	protected readonly HorizontalStackLayout Actions = new() { Spacing = 8, VerticalOptions = LayoutOptions.Center };
	protected readonly Label Subtitle;
	protected AppServices Services => AppServices.Current;
	readonly ScrollView _scroll;
	bool _loaded;

	protected BasePage(string title, string? subtitle = null, bool root = true)
	{
		Title = title;
		Shell.SetNavBarIsVisible(this, !root);

		var head = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
		var titles = new VerticalStackLayout { Spacing = 2 };
		titles.Add(new Label { Text = title, Style = Ui.S("H1") });
		Subtitle = new Label { Text = subtitle ?? "", Style = Ui.S("Muted"), IsVisible = subtitle is not null };
		titles.Add(Subtitle);
		head.Add(titles, 0);
		head.Add(Actions, 1);

		var content = new VerticalStackLayout { Spacing = 22 };
		if (root) content.Add(head);
		content.Add(Body);
		_scroll = new ScrollView { Content = content };
		Content = _scroll;
		SizeChanged += (_, _) =>
		{
			var side = Math.Max(AppShell.IsDesktop ? 32 : 16, (Width - MaxWidth) / 2);
			var top = root ? (AppShell.IsDesktop ? 30 : 12) : 16;
			content.Padding = new Thickness(side, top, side, 32);
		};
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		if (_loaded && !ReloadOnAppear) return;
		_loaded = true;
		try { await LoadAsync(); }
		catch (Exception e) { await Toast.ShowAsync(e.Message); }
	}

	protected virtual bool ReloadOnAppear => false;

	protected abstract Task LoadAsync();

	protected void SetSubtitle(string text)
	{
		Subtitle.Text = text;
		Subtitle.IsVisible = text.Length > 0;
	}
}
