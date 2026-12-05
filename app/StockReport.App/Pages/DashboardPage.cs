using StockReport.App.Controls;
using StockReport.Core.Data;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.App.Pages;

public sealed class DashboardPage : BasePage
{
	readonly ContentView _hero = new();
	readonly AutoGrid _indices = new() { MinItemWidth = AppShell.IsDesktop ? 220 : 150, ColumnSpacing = AppShell.IsDesktop ? 14 : 10, RowSpacing = AppShell.IsDesktop ? 14 : 10 };
	readonly VerticalStackLayout _movers = new() { Spacing = 0 };
	readonly VerticalStackLayout _news = new() { Spacing = 0 };
	readonly ContentView _reportCard = new();
	DateTime _loadedAt;

	public DashboardPage() : base("Tổng quan", "Thị trường Việt Nam và quốc tế")
	{
		Actions.Add(Ui.Action(Icons.Refresh, AppShell.IsDesktop ? "Làm mới" : null, () => RefreshAsync(true)));

		Body.Add(_hero);

		var split = new Grid { ColumnSpacing = 18, RowSpacing = 18 };
		var left = new VerticalStackLayout { Spacing = 18 };
		left.Add(Section(Icons.Public, "Chỉ số", "Đóng cửa phiên gần nhất · nguồn VNDirect, Yahoo Finance", _indices));
		left.Add(Ui.Card(Stack(Ui.Header(Icons.Star, "Danh mục theo dõi", "Giá và biến động phiên gần nhất",
			Ui.Action(Icons.ChevronRight, "Xem tất cả", () => AppShell.GoAsync("watchlist"), compact: true)), _movers)));
		var right = new VerticalStackLayout { Spacing = 18 };
		right.Add(_reportCard);
		right.Add(Ui.Card(Stack(Ui.Header(Icons.Newspaper, "Tin vĩ mô", "Có nguồn và thời gian cho từng tin"), _news)));
		split.SizeChanged += (_, _) => Layout2(split, left, right);
		Layout2(split, left, right);
		Body.Add(split);
		Body.Add(Ui.Muted(Ui.Disclaimer, 11.5));

		Services.WatchlistChanged += () => MainThread.BeginInvokeOnMainThread(async () => await LoadMoversAsync(false));
		Services.Runner.Changed += RenderReportCard;
		Services.Runner.Completed += _ => RenderReportCard();
	}

	protected override bool ReloadOnAppear => true;

	static void Layout2(Grid g, View left, View right)
	{
		var wide = g.Width > 900;
		if (g.Children.Count > 0 && (g.ColumnDefinitions.Count == 2) == wide) return;
		g.Children.Clear();
		g.ColumnDefinitions.Clear();
		g.RowDefinitions.Clear();
		if (wide)
		{
			g.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1.7, GridUnitType.Star)));
			g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			g.Add(left, 0);
			g.Add(right, 1);
		}
		else
		{
			g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			g.Add(left, 0, 0);
			g.Add(right, 0, 1);
		}
	}

	static VerticalStackLayout Stack(params View[] views)
	{
		var s = new VerticalStackLayout { Spacing = 14 };
		foreach (var v in views) s.Add(v);
		return s;
	}

	static View Section(string glyph, string title, string sub, View content) =>
		Stack(Ui.Header(glyph, title, sub), content);

	protected override async Task LoadAsync()
	{
		RenderReportCard();
		if (DateTime.UtcNow - _loadedAt < TimeSpan.FromMinutes(5)) return;
		await RefreshAsync(false);
	}

	async Task RefreshAsync(bool force)
	{
		_loadedAt = DateTime.UtcNow;
		SetSubtitle(VnTime.Now.ToString("dddd, dd/MM/yyyy", Fmt.Vi).ToUpperFirst() + " · " + Session());
		if (_hero.Content is null) _hero.Content = Ui.Card(Ui.Loading("Đang lấy dữ liệu thị trường…"));
		if (_indices.Children.Count == 0) _indices.SetItems([Ui.Loading()]);
		await Task.WhenAll(LoadIndicesAsync(), LoadMoversAsync(force), LoadNewsAsync());
	}

	static string Session()
	{
		var vn = VnTime.VnSessionOpen() ? "HOSE đang giao dịch" : "HOSE ngoài giờ giao dịch";
		var us = VnTime.UsSessionOpen() ? "Nasdaq đang giao dịch" : "Nasdaq đóng cửa";
		return $"{vn} · {us}";
	}

	async Task LoadIndicesAsync()
	{
		var vnT = Task.Run(() => VnMarket.IndicesAsync());
		var glT = Task.Run(() => UsMarket.IndicesAsync());
		await Task.WhenAll(vnT, glT);
		var vn = vnT.Result;
		var gl = glT.Result;
		RenderHero(vn.FirstOrDefault(i => i.Code == "VNINDEX") ?? vn.FirstOrDefault(), gl.FirstOrDefault(i => i.Code == "^IXIC"));
		var cards = vn.Where(i => i.Code != "VNINDEX").Concat(gl).Select(IndexCard).ToList();
		_indices.SetItems(cards);
	}

	void RenderHero(IndexQuote? vn, IndexQuote? nasdaq)
	{
		if (vn is null)
		{
			_hero.Content = Ui.Card(Ui.Notice(Icons.CloudOff, "Không lấy được VN-Index lúc này. Kiểm tra kết nối mạng rồi bấm Làm mới.", C.Warn));
			return;
		}
		var g = new Grid { ColumnSpacing = 24, RowSpacing = 16 };
		var main = new VerticalStackLayout { Spacing = 6 };
		var top = new HorizontalStackLayout { Spacing = 10 };
		top.Add(new Label { Text = vn.Name, Style = Ui.S("Overline"), VerticalTextAlignment = TextAlignment.Center });
		top.Add(Ui.KindPill(vn.Kind));
		main.Add(top);
		var val = new HorizontalStackLayout { Spacing = 14 };
		val.Add(new Label { Text = Fmt.Num(vn.Close, 2), FontFamily = "OpenSansSemibold", FontSize = 40 });
		var chg = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
		chg.Add(Ui.ChangePill(vn.PctChange, 14));
		chg.Add(new Label { Text = (vn.Change > 0 ? "+" : "") + Fmt.Num(vn.Change, 2) + " điểm", TextColor = C.Change(vn.Change), FontSize = 12.5 });
		val.Add(chg);
		main.Add(val);
		main.Add(Ui.Muted($"Đóng cửa phiên {Fmt.Date(vn.SessionDate)}" + (Fmt.IsStale(vn.SessionDate) ? " · dữ liệu cũ" : ""), 12.5));

		var stats = new HorizontalStackLayout { Spacing = 22, Margin = new Thickness(0, 8, 0, 0) };
		if (vn.Advances is not null) stats.Add(Stat("Tăng", vn.Advances.ToString()!, C.Up));
		if (vn.Declines is not null) stats.Add(Stat("Giảm", vn.Declines.ToString()!, C.Down));
		if (vn.TradedValue is not null) stats.Add(Stat("Giá trị GD", Fmt.Big(vn.TradedValue), null));
		if (nasdaq?.Close is not null) stats.Add(Stat("Nasdaq", Fmt.Pct(nasdaq.PctChange), C.Change(nasdaq.PctChange)));
		main.Add(stats);
		main.Add(Ui.SourceLink(vn.Source, vn.SourceUrl));

		var spark = new Sparkline(vn.Spark, width: 380, height: 130) { HorizontalOptions = LayoutOptions.Fill };
		var wide = Width > 760;
		if (wide)
		{
			g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
			g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			g.Add(main, 0);
			spark.WidthRequest = -1;
			g.Add(spark, 1);
		}
		else
		{
			g.Add(main, 0, 0);
			spark.WidthRequest = -1;
			spark.HeightRequest = 90;
			g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			g.Add(spark, 0, 1);
		}
		var card = Ui.Card(g, padding: new Thickness(24, 22));
		card.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#D6E0FF"), Color.FromArgb("#2B3B66"));
		card.Background = Ui.Res<Brush>(C.IsDark ? "HeroGradientDark" : "HeroGradientLight");
		_hero.Content = card;
	}

	static View Stat(string label, string value, Color? color)
	{
		var s = new VerticalStackLayout { Spacing = 1 };
		s.Add(new Label { Text = label, Style = Ui.S("Caption") });
		var v = new Label { Text = value, FontFamily = "OpenSansSemibold", FontSize = 15 };
		if (color is not null) v.TextColor = color;
		s.Add(v);
		return s;
	}

	static View IndexCard(IndexQuote i)
	{
		var s = new VerticalStackLayout { Spacing = 6 };
		var top = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
		top.Add(new Label { Text = i.Name, FontSize = 12.5, Style = Ui.S("Muted"), MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation }, 0);
		top.Add(new Label { Text = i.Region == "VN" ? "VN" : "QT", Style = Ui.S("Caption"), FontFamily = "OpenSansSemibold" }, 1);
		s.Add(top);
		if (i.Close is null)
		{
			s.Add(Ui.Muted("Không có dữ liệu", 12));
			return Ui.Card(s, "CardTight");
		}
		var row = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
		var v = new VerticalStackLayout { Spacing = 2 };
		v.Add(new Label { Text = Fmt.Num(i.Close, 2), FontFamily = "OpenSansSemibold", FontSize = AppShell.IsDesktop ? 19 : 16 });
		v.Add(new Label { Text = Fmt.Pct(i.PctChange), FontSize = 12.5, FontFamily = "OpenSansSemibold", TextColor = C.Change(i.PctChange) });
		row.Add(v, 0);
		row.Add(new Sparkline(i.Spark, C.Change(i.PctChange), AppShell.IsDesktop ? 84 : 52, 34), 1);
		s.Add(row);
		s.Add(new Label { Text = $"{Fmt.Date(i.SessionDate)} · {i.Source}", Style = Ui.S("Caption") });
		var card = Ui.Card(s, "CardTight");
		Ui.Tap(card, () => Ui.OpenAsync(i.SourceUrl));
		Ui.Hover(card);
		return card;
	}

	async Task LoadMoversAsync(bool force)
	{
		var items = await Services.WatchlistAsync();
		if (items.Count == 0)
		{
			_movers.Children.Clear();
			_movers.Add(Ui.Empty(Icons.Star, "Danh mục trống", "Thêm mã cổ phiếu Việt Nam hoặc Mỹ để theo dõi.",
				Ui.Action(Icons.Add, "Thêm mã", () => AppShell.GoAsync("watchlist"), true)));
			return;
		}
		if (_movers.Children.Count == 0) _movers.Add(Ui.Loading());
		var quotes = await Task.WhenAll(items.Select(i => Services.Quotes.GetAsync(i, force)));
		_movers.Children.Clear();
		var rows = items.Zip(quotes).OrderByDescending(p => Math.Abs(p.Second.PctChange ?? 0)).Take(8).ToList();
		for (int k = 0; k < rows.Count; k++)
		{
			if (k > 0) _movers.Add(Ui.Divider());
			_movers.Add(StockRow.Build(rows[k].First, rows[k].Second, compact: !AppShell.IsDesktop));
		}
	}

	async Task LoadNewsAsync()
	{
		var items = await Services.WatchlistAsync();
		var markets = items.Select(i => i.Market).ToHashSet();
		if (markets.Count == 0) markets.Add(Market.VN);
		if (_news.Children.Count == 0) _news.Add(Ui.Loading());
		var news = await Task.Run(() => NewsService.MacroNewsAsync(markets, 8));
		_news.Children.Clear();
		if (news.Count == 0)
		{
			_news.Add(Ui.Muted("Chưa lấy được tin vĩ mô lúc này."));
			return;
		}
		for (int k = 0; k < news.Count; k++)
		{
			if (k > 0) _news.Add(Ui.Divider());
			_news.Add(NewsRow.Build(news[k]));
		}
	}

	void RenderReportCard()
	{
		var r = Services.Runner;
		var s = new VerticalStackLayout { Spacing = 12 };
		var last = Services.Store.ListReports().FirstOrDefault();
		s.Add(Ui.Header(Icons.AutoAwesome, "Báo cáo AI hằng ngày",
			last is null ? "Chưa có báo cáo nào" : $"Gần nhất: {last.Date:dd/MM/yyyy}", color: C.Accent));
		if (r.IsRunning)
		{
			s.Add(new ProgressBar { Progress = Math.Min(0.95, r.Steps.Count / 8.0), ProgressColor = C.Primary });
			s.Add(Ui.Muted(r.Status, 12.5));
		}
		else
		{
			var next = r.NextScheduled();
			s.Add(Ui.Muted(next is null ? "Tự động tạo báo cáo đang tắt." : $"Lần tự động tiếp theo: {next:HH:mm, dd/MM}", 12.5));
			if (r.LastError is not null) s.Add(Ui.Notice(Icons.Warning, r.LastError, C.Warn));
			var row = new HorizontalStackLayout { Spacing = 8 };
			row.Add(Ui.Action(Icons.PlayArrow, "Tạo báo cáo", async () =>
			{
				var report = await Services.Runner.RunAsync();
				if (report is not null) await Navigation.PushAsync(new ReportViewPage(report));
			}, true));
			if (last is not null)
				row.Add(Ui.Action(Icons.Description, "Mở", async () =>
				{
					var rep = await Services.Store.LoadReportAsync(last.File);
					if (rep is not null) await Navigation.PushAsync(new ReportViewPage(rep));
				}));
			s.Add(row);
		}
		var card = Ui.Card(s);
		_reportCard.Content = card;
	}
}

static class StringExt
{
	public static string ToUpperFirst(this string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
}
