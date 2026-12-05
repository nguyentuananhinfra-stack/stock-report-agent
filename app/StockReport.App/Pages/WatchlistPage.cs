using Microsoft.Maui.Controls.Shapes;
using StockReport.App.Controls;
using StockReport.Core.Data;
using StockReport.Core.Models;

namespace StockReport.App.Pages;

public sealed class WatchlistPage : BasePage
{
	readonly Entry _entry = new() { Placeholder = "Nhập mã, ví dụ FPT, VCB, AAPL hoặc NVDA:US", ReturnType = ReturnType.Done };
	readonly Entry _group = new() { Placeholder = "Nhóm (tuỳ chọn)", WidthRequest = 170 };
	readonly HorizontalStackLayout _chips = new() { Spacing = 8 };
	readonly VerticalStackLayout _list = new() { Spacing = 14 };
	string _filter = "";

	public WatchlistPage() : base("Danh mục", "Mã cổ phiếu Việt Nam và Mỹ bạn đang theo dõi")
	{
		Actions.Add(Ui.Action(Icons.Refresh, AppShell.IsDesktop ? "Làm mới" : null, () => RenderAsync(true)));

		var add = new Grid { ColumnSpacing = 10 };
		add.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		add.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		if (AppShell.IsDesktop) add.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		add.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		add.Add(Ui.Icon(Icons.Search, 20), 0);
		add.Add(_entry, 1);
		var c = 2;
		if (AppShell.IsDesktop) add.Add(Field(_group), c++);
		add.Add(Ui.Action(Icons.Add, "Thêm", AddAsync, true), c);
		_entry.Completed += async (_, _) => await AddAsync();
		var addCard = Ui.Card(add, padding: new Thickness(16, 8, 8, 8));
		Body.Add(addCard);
		Body.Add(Ui.Muted("Mã 3 ký tự được tìm trên HOSE/HNX/UPCoM trước, mã khác tìm trên sàn Mỹ. Thêm :VN hoặc :US để chỉ định sàn.", 12));
		Body.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = _chips, HorizontalScrollBarVisibility = ScrollBarVisibility.Never });
		Body.Add(_list);

		Services.WatchlistChanged += () => MainThread.BeginInvokeOnMainThread(async () => await RenderAsync(false));
	}

	static Border Field(View v)
	{
		var b = new Border { Style = Ui.S("Inset"), Padding = new Thickness(10, 0), Content = v };
		return b;
	}

	protected override Task LoadAsync() => RenderAsync(false);

	async Task AddAsync()
	{
		var raw = _entry.Text?.Trim();
		if (string.IsNullOrEmpty(raw)) return;
		WatchItem item;
		try { item = await MarketService.ResolveAsync(raw); }
		catch (ArgumentException) { await Toast.ShowAsync($"“{raw}” không phải mã cổ phiếu hợp lệ."); return; }
		catch (InvalidOperationException e) { await Toast.ShowAsync(e.Message); return; }
		if (!string.IsNullOrWhiteSpace(_group.Text)) item.Group = _group.Text.Trim();
		else if (item.Market == Market.US) item.Group = "Nasdaq";
		await Services.AddAsync(item);
		_entry.Text = "";
	}

	async Task RenderAsync(bool force)
	{
		var items = await Services.WatchlistAsync();
		RenderChips(items);
		_list.Children.Clear();
		if (items.Count == 0)
		{
			_list.Add(Ui.Card(Ui.Empty(Icons.Star, "Chưa có mã nào", "Nhập mã ở ô phía trên. Ví dụ: FPT, HPG, VCB, AAPL, NVDA.")));
			return;
		}
		var shown = items.Where(i => _filter.Length == 0 || i.Group == _filter).ToList();
		var groups = shown.GroupBy(i => i.Group).OrderBy(g => g.Key).ToList();
		var bodies = new Dictionary<string, VerticalStackLayout>();
		foreach (var g in groups)
		{
			var body = new VerticalStackLayout { Spacing = 0 };
			body.Add(Ui.Loading());
			bodies[g.Key] = body;
			var head = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
			var title = new HorizontalStackLayout { Spacing = 8 };
			title.Add(Ui.Icon(Icons.Folder, 18, C.Primary));
			title.Add(new Label { Text = g.Key, Style = Ui.S("H3"), VerticalTextAlignment = TextAlignment.Center });
			head.Add(title, 0);
			head.Add(new Label { Text = $"{g.Count()} mã", Style = Ui.S("Caption"), VerticalTextAlignment = TextAlignment.Center }, 1);
			var s = new VerticalStackLayout { Spacing = 6 };
			s.Add(head);
			s.Add(body);
			_list.Add(Ui.Card(s, padding: new Thickness(18, 14)));
		}
		var quotes = await Task.WhenAll(shown.Select(i => Services.Quotes.GetAsync(i, force)));
		var byKey = shown.Zip(quotes).ToDictionary(p => p.First, p => p.Second);
		foreach (var g in groups)
		{
			var body = bodies[g.Key];
			body.Children.Clear();
			var first = true;
			foreach (var i in g)
			{
				if (!first) body.Add(Ui.Divider());
				first = false;
				var del = Ui.Action(Icons.Delete, null, async () =>
				{
					var page = Shell.Current.CurrentPage;
					if (await page.DisplayAlertAsync("Xoá khỏi danh mục", $"Bỏ theo dõi {i.Symbol}?", "Xoá", "Huỷ"))
						await Services.RemoveAsync(i);
				}, compact: true);
				SemanticProperties.SetDescription(del, $"Xoá {i.Symbol}");
				body.Add(StockRow.Build(i, byKey[i], compact: !AppShell.IsDesktop, trailing: del));
			}
		}
	}

	void RenderChips(List<WatchItem> items)
	{
		_chips.Children.Clear();
		var groups = items.Select(i => i.Group).Distinct().OrderBy(g => g).ToList();
		if (_filter.Length > 0 && !groups.Contains(_filter)) _filter = "";
		_chips.Add(Chip("Tất cả", items.Count, ""));
		foreach (var g in groups)
			_chips.Add(Chip(g, items.Count(i => i.Group == g), g));
	}

	View Chip(string text, int count, string key)
	{
		var on = _filter == key;
		var row = new HorizontalStackLayout { Spacing = 6 };
		row.Add(new Label { Text = text, FontFamily = "OpenSansSemibold", FontSize = 13, TextColor = on ? Colors.White : null, VerticalTextAlignment = TextAlignment.Center });
		row.Add(new Label { Text = count.ToString(), FontSize = 12, TextColor = on ? Colors.White.WithAlpha(0.8f) : C.Muted, VerticalTextAlignment = TextAlignment.Center });
		var b = new Border { StrokeShape = new RoundRectangle { CornerRadius = 999 }, Padding = new Thickness(14, 7), Content = row };
		if (on)
		{
			b.Background = Ui.Res<Brush>("BrandGradient");
			b.StrokeThickness = 0;
		}
		else
		{
			b.SetAppThemeColor(Border.BackgroundColorProperty, C.SurfaceLight, C.SurfaceDark);
			b.SetAppThemeColor(Border.StrokeProperty, C.BorderLight, C.BorderDark);
		}
		Ui.Tap(b, async () => { _filter = key; await RenderAsync(false); });
		return b;
	}
}
