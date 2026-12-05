using System.Globalization;
using Microsoft.Maui.Controls.Shapes;
using StockReport.App.Controls;
using StockReport.Core.Data;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.App.Pages;

public sealed class StockDetailPage : BasePage
{
	readonly WatchItem _item;
	Quote? _quote;
	readonly ContentView _head = new();
	readonly PriceChart _chart = new();
	readonly HorizontalStackLayout _ranges = new() { Spacing = 6 };
	readonly AutoGrid _stats = new() { MinItemWidth = 150, ColumnSpacing = 10, RowSpacing = 10 };
	readonly ContentView _tech = new();
	readonly ContentView _fund = new();
	readonly ContentView _events = new();
	readonly VerticalStackLayout _news = new() { Spacing = 0 };
	readonly ContentView _ai = new();
	readonly ContentView _watch = new();
	int _months = 3;

	public StockDetailPage(WatchItem item, Quote? quote = null) : base(item.Symbol, root: false)
	{
		_item = item;
		_quote = quote;
		Title = item.Symbol;

		Body.Add(_head);
		var chartCard = new VerticalStackLayout { Spacing = 12 };
		_ranges.VerticalOptions = LayoutOptions.Center;
		if (AppShell.IsDesktop)
		{
			var top = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
			top.Add(Ui.Header(Icons.ShowChart, "Diễn biến giá", "Giá đóng cửa điều chỉnh theo ngày"), 0);
			top.Add(_ranges, 1);
			chartCard.Add(top);
		}
		else
		{
			chartCard.Add(Ui.Header(Icons.ShowChart, "Diễn biến giá", "Giá đóng cửa điều chỉnh theo ngày"));
			chartCard.Add(_ranges);
		}
		chartCard.Add(_chart);
		Body.Add(Ui.Card(chartCard));
		Body.Add(_stats);

		var split = new AutoGrid { MinItemWidth = 420, MaxColumns = 2 };
		split.SetItems([_tech, _fund]);
		Body.Add(split);
		Body.Add(_ai);
		var split2 = new AutoGrid { MinItemWidth = 420, MaxColumns = 2 };
		split2.SetItems([Ui.Card(Stack(Ui.Header(Icons.Newspaper, "Tin tức", "7 ngày gần nhất · bấm để mở bài gốc"), _news)), new VerticalStackLayout { Spacing = 14, Children = { _events, _watch } }]);
		Body.Add(split2);
		Body.Add(Ui.Muted(Ui.Disclaimer, 11.5));
		RenderRanges();
	}

	static VerticalStackLayout Stack(params View[] v)
	{
		var s = new VerticalStackLayout { Spacing = 12 };
		foreach (var x in v) s.Add(x);
		return s;
	}

	protected override async Task LoadAsync()
	{
		if (_quote is not null) RenderHead(_quote);
		else _head.Content = Ui.Card(Ui.Loading("Đang lấy giá…"));
		_tech.Content = Ui.Card(Ui.Loading());
		_fund.Content = Ui.Card(Ui.Loading("Đang lấy chỉ số tài chính…"));
		_news.Add(Ui.Loading("Đang tìm tin…"));
		RenderAi(null, false);
		await RenderWatchAsync();

		var chartT = LoadChartAsync();
		var snap = await Task.Run(() => Services.Engine().SnapshotAsync(_item, withFundamentals: true, newsLimit: 8, newsDays: 7));
		_quote = snap.Quote;
		RenderHead(snap.Quote);
		RenderStats(snap.Quote);
		RenderTech(snap.Tech);
		RenderFund(snap.Fundamentals);
		RenderEvents(snap.Events);
		_news.Children.Clear();
		if (snap.News.Count == 0) _news.Add(Ui.Muted("Không tìm thấy tin trong 7 ngày gần đây."));
		for (int k = 0; k < snap.News.Count; k++)
		{
			if (k > 0) _news.Add(Ui.Divider());
			_news.Add(NewsRow.Build(snap.News[k]));
		}
		await chartT;
	}

	void RenderRanges()
	{
		_ranges.Children.Clear();
		foreach (var (label, m) in new[] { ("1T", 1), ("3T", 3), ("6T", 6), ("1N", 12) })
		{
			var on = m == _months;
			var l = new Label { Text = label, FontFamily = "OpenSansSemibold", FontSize = 12.5, TextColor = on ? Colors.White : C.Muted, HorizontalTextAlignment = TextAlignment.Center };
			var b = new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 8 }, Padding = new Thickness(11, 5), Content = l };
			if (on) b.BackgroundColor = C.Primary;
			else b.SetAppThemeColor(Border.BackgroundColorProperty, C.Surface2Light, C.Surface2Dark);
			SemanticProperties.SetDescription(b, $"{m} tháng");
			Ui.Tap(b, async () => { _months = m; RenderRanges(); await LoadChartAsync(); });
			_ranges.Add(b);
		}
	}

	async Task LoadChartAsync()
	{
		var bars = await Task.Run(() => MarketService.HistoryAsync(_item, _months));
		_chart.SetData(bars, _item.Market);
	}

	void RenderHead(Quote q)
	{
		var g = new Grid { ColumnSpacing = 16, RowSpacing = 14 };
		g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		g.Add(new TickerLogo(_item.Symbol, _item.Market, 64), 0);
		var info = new VerticalStackLayout { Spacing = 4, VerticalOptions = LayoutOptions.Center };
		var t = new HorizontalStackLayout { Spacing = 10 };
		t.Add(new Label { Text = _item.Symbol, Style = Ui.S("H1") });
		t.Add(Ui.Pill(string.IsNullOrEmpty(q.Exchange) ? (_item.Market == Market.VN ? "Việt Nam" : "Mỹ") : q.Exchange, C.Primary, size: 11.5));
		info.Add(t);
		info.Add(new Label { Text = string.IsNullOrEmpty(q.Name) ? _item.Name : q.Name, Style = Ui.S("Muted"), FontSize = 14 });
		g.Add(info, 1);

		var price = new VerticalStackLayout { Spacing = 6 };
		if (q.Price is null)
		{
			price.Add(Ui.Notice(Icons.CloudOff, q.Error ?? "Không có dữ liệu giá", C.Warn));
		}
		else
		{
			var row = new HorizontalStackLayout { Spacing = 12 };
			row.Add(new Label { Text = Fmt.Price(q), FontFamily = "OpenSansSemibold", FontSize = 32 });
			var chg = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
			chg.Add(Ui.ChangePill(q.PctChange, 13.5));
			var unit = q.Market == Market.VN ? Fmt.Num(q.Change) : q.Change?.ToString("+0.00;-0.00", CultureInfo.InvariantCulture) ?? "—";
			chg.Add(new Label { Text = (q.Market == Market.VN && q.Change > 0 ? "+" : "") + unit, TextColor = C.Change(q.Change), FontSize = 12.5 });
			row.Add(chg);
			price.Add(row);
			var fresh = new HorizontalStackLayout { Spacing = 8 };
			fresh.Add(Ui.KindPill(q.Kind));
			fresh.Add(new Label { Text = Fmt.Freshness(q.Kind, q.SessionDate, q.AsOf), Style = Ui.S("Caption"), VerticalTextAlignment = TextAlignment.Center });
			price.Add(fresh);
			price.Add(Ui.SourceLink(q.Source, q.SourceUrl));
		}
		var wide = Width > 760;
		if (wide)
		{
			g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
			g.Add(price, 2);
		}
		else
		{
			g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			g.Add(price, 0, 1);
			Grid.SetColumnSpan(price, 2);
		}

		var actions = new HorizontalStackLayout { Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
		actions.Add(Ui.Action(Icons.Psychology, "Nghiên cứu bằng AI", ResearchAsync, true));
		_ = AddWatchButtonAsync(actions);
		var s = new VerticalStackLayout { Spacing = 14, Children = { g, actions } };
		var card = Ui.Card(s, padding: new Thickness(22, 20));
		card.Background = Ui.Res<Brush>(C.IsDark ? "HeroGradientDark" : "HeroGradientLight");
		card.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#D6E0FF"), Color.FromArgb("#2B3B66"));
		_head.Content = card;
	}

	async Task AddWatchButtonAsync(HorizontalStackLayout actions)
	{
		var inList = await Services.InWatchlistAsync(_item);
		actions.Add(inList
			? Ui.Action(Icons.CheckCircle, "Đang theo dõi", async () =>
			{
				if (await DisplayAlertAsync("Bỏ theo dõi", $"Xoá {_item.Symbol} khỏi danh mục?", "Xoá", "Huỷ"))
				{
					await Services.RemoveAsync(_item);
					if (_quote is not null) RenderHead(_quote);
					await RenderWatchAsync();
				}
			})
			: Ui.Action(Icons.Add, "Thêm vào danh mục", async () =>
			{
				await Services.AddAsync(_item);
				if (_quote is not null) RenderHead(_quote);
				await RenderWatchAsync();
			}));
	}

	void RenderStats(Quote q)
	{
		var last = q.History.LastOrDefault();
		var scale = q.Market == Market.VN && last is not null && q.Price is not null && last.Close < q.Price / 100 ? 1000 : 1;
		string P(double? v) => v is null ? "—" : q.Market == Market.VN ? Fmt.Num(v * scale) : (v.Value).ToString("N2", CultureInfo.InvariantCulture);
		var hi52 = q.History.Count > 0 ? q.History.Max(b => b.High) : (double?)null;
		var lo52 = q.History.Count > 0 ? q.History.Min(b => b.Low) : (double?)null;
		var items = new List<View>
		{
			Stat(Icons.CandlestickChart, "Mở cửa", P(last?.Open)),
			Stat(Icons.TrendingUp, "Cao / Thấp", $"{P(last?.High)} / {P(last?.Low)}"),
			Stat(Icons.BarChart, "Khối lượng", Fmt.Big(q.Volume, Market.US).Replace("M", " tr").Replace("K", " nghìn").Replace("B", " tỷ")),
			Stat(Icons.Savings, "Giá trị GD", q.Value is null ? "—" : Fmt.Big(q.Value, q.Market)),
			Stat(Icons.ShowChart, $"Cao/Thấp {q.History.Count} phiên", $"{P(hi52)} / {P(lo52)}"),
		};
		if (q.ForeignBuyValue is not null || q.ForeignSellValue is not null)
		{
			var net = (q.ForeignBuyValue ?? 0) - (q.ForeignSellValue ?? 0);
			items.Add(Stat(Icons.Language, "Khối ngoại ròng", (net > 0 ? "+" : "") + Fmt.Big(net), C.Change(net)));
		}
		_stats.SetItems(items);
	}

	static View Stat(string glyph, string label, string value, Color? color = null)
	{
		var s = new VerticalStackLayout { Spacing = 4 };
		var top = new HorizontalStackLayout { Spacing = 6 };
		top.Add(Ui.Icon(glyph, 16));
		top.Add(new Label { Text = label, Style = Ui.S("Caption"), VerticalTextAlignment = TextAlignment.Center });
		s.Add(top);
		var v = new Label { Text = value, FontFamily = "OpenSansSemibold", FontSize = 15 };
		if (color is not null) v.TextColor = color;
		s.Add(v);
		return Ui.Card(s, "CardTight");
	}

	void RenderTech(Technicals t)
	{
		var s = new VerticalStackLayout { Spacing = 12 };
		s.Add(Ui.Header(Icons.Insights, "Chỉ báo kỹ thuật", "Tính bằng code từ lịch sử giá, không do AI tạo"));
		var trendColor = t.Trend.StartsWith("Tăng") ? C.Up : t.Trend.StartsWith("Giảm") ? C.Down : C.Flat;
		s.Add(Ui.Pill(t.Trend, trendColor, t.Trend.StartsWith("Tăng") ? Icons.TrendingUp : t.Trend.StartsWith("Giảm") ? Icons.TrendingDown : Icons.TrendingFlat, 12.5));
		var grid = new AutoGrid { MinItemWidth = 120, ColumnSpacing = 10, RowSpacing = 10 };
		var scale = _item.Market == Market.VN && t.Ma20 < 1000 ? 1000 : 1;
		string P(double? v) => v is null ? "—" : _item.Market == Market.VN ? Fmt.Num(v * scale) : v.Value.ToString("N2", CultureInfo.InvariantCulture);
		grid.SetItems([
			Mini("5 phiên", Fmt.Pct(t.Pct5d), C.Change(t.Pct5d)),
			Mini("20 phiên", Fmt.Pct(t.Pct20d), C.Change(t.Pct20d)),
			Mini("MA20", P(t.Ma20)),
			Mini("MA50", P(t.Ma50)),
			Mini("RSI 14", Fmt.Num(t.Rsi14, 0), t.Rsi14 > 70 ? C.Down : t.Rsi14 < 30 ? C.Up : null),
			Mini("KL / TB20", t.VolRatio is null ? "—" : Fmt.Num(t.VolRatio, 2) + "×"),
		]);
		s.Add(grid);
		foreach (var a in t.Anomalies)
			s.Add(Ui.Notice(Icons.Bolt, a, C.Warn));
		_tech.Content = Ui.Card(s);
	}

	static View Mini(string label, string value, Color? color = null)
	{
		var s = new VerticalStackLayout { Spacing = 2 };
		s.Add(new Label { Text = label, Style = Ui.S("Caption") });
		var v = new Label { Text = value, FontFamily = "OpenSansSemibold", FontSize = 14.5 };
		if (color is not null) v.TextColor = color;
		s.Add(v);
		return new Border { Style = Ui.S("Inset"), Content = s };
	}

	void RenderFund(Fundamentals? f)
	{
		var s = new VerticalStackLayout { Spacing = 12 };
		s.Add(Ui.Header(Icons.AccountBalance, "Chỉ số tài chính", f is null ? null : $"Nguồn: {f.Source}"));
		if (f is null || (f.Ratios.Count == 0 && f.Quarters.Count == 0))
		{
			s.Add(Ui.Notice(Icons.Info, f?.Error ?? "Nguồn công khai chưa có chỉ số tài chính cho mã này.", C.Flat));
			_fund.Content = Ui.Card(s);
			return;
		}
		if (f.Ratios.Count > 0)
		{
			var grid = new AutoGrid { MinItemWidth = 120, ColumnSpacing = 10, RowSpacing = 10 };
			grid.SetItems(f.Ratios.Take(9).Select(r => Mini(r.Name, FormatRatio(r))).ToList());
			s.Add(grid);
		}
		if (f.Quarters.Count > 0)
		{
			s.Add(new Label { Text = "Kết quả kinh doanh theo quý", Style = Ui.S("Overline"), Margin = new Thickness(0, 6, 0, 0) });
			var table = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
			foreach (var _ in Enumerable.Range(0, 4)) table.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			var vn = _item.Market == Market.VN;
			string Money(double? v) => v is null ? "—" : vn ? Fmt.Num(v / 1e9) : Fmt.Big(v, Market.US);
			string[] heads = vn ? ["Quý", "Doanh thu (tỷ)", "LN ròng (tỷ)", "EPS (đ)"] : ["Quý", "Doanh thu", "LN ròng", "EPS"];
			for (int c = 0; c < 4; c++) table.Add(new Label { Text = heads[c], Style = Ui.S("Caption"), FontFamily = "OpenSansSemibold", HorizontalTextAlignment = c == 0 ? TextAlignment.Start : TextAlignment.End }, c, 0);
			var row = 1;
			foreach (var q in f.Quarters.Take(5))
			{
				table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
				table.Add(new Label { Text = $"Q{(q.Period.Month + 2) / 3}/{q.Period.Year}", FontSize = 13 }, 0, row);
				table.Add(Cell(Money(q.Revenue)), 1, row);
				table.Add(Cell(Money(q.NetIncome), C.Change(q.NetIncome)), 2, row);
				table.Add(Cell(q.Eps is null ? "—" : Fmt.Num(q.Eps, _item.Market == Market.VN ? 0 : 2)), 3, row);
				row++;
			}
			table.RowDefinitions.Insert(0, new RowDefinition(GridLength.Auto));
			s.Add(table);
		}
		s.Add(Ui.SourceLink(f.Source, f.SourceUrl));
		_fund.Content = Ui.Card(s);
	}

	static Label Cell(string text, Color? color = null)
	{
		var l = new Label { Text = text, FontSize = 13, HorizontalTextAlignment = TextAlignment.End };
		if (color is not null) l.TextColor = color;
		return l;
	}

	string FormatRatio(Ratio r)
	{
		var n = r.Name.ToLowerInvariant();
		if (n.Contains("vốn hoá") || n.Contains("vốn hóa") || n.Contains("market cap")) return Fmt.Big(r.Value, _item.Market);
		if (n.Contains("roe") || n.Contains("roa") || n.Contains("%") || n.Contains("biên") || n.Contains("margin") || n.Contains("tỷ suất cổ tức") || n.Contains("yield"))
			return Fmt.Num(Math.Abs(r.Value) < 1.5 ? r.Value * 100 : r.Value, 2) + "%";
		return Fmt.Num(r.Value, 2);
	}

	void RenderEvents(List<StockEvent> events)
	{
		var s = new VerticalStackLayout { Spacing = 10 };
		s.Add(Ui.Header(Icons.Event, "Sự kiện sắp tới", "45 ngày tới"));
		if (events.Count == 0) s.Add(Ui.Muted("Không có sự kiện đã công bố.", 12.5));
		foreach (var e in events.OrderBy(e => e.Date).Take(6))
		{
			var g = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
			var date = new Border { Style = Ui.S("Inset"), Padding = new Thickness(10, 6), WidthRequest = 60 };
			var d = new VerticalStackLayout { Spacing = 0 };
			d.Add(new Label { Text = e.Date.Day.ToString(), FontFamily = "OpenSansSemibold", FontSize = 17, HorizontalTextAlignment = TextAlignment.Center });
			d.Add(new Label { Text = $"Th{e.Date.Month}", Style = Ui.S("Caption"), HorizontalTextAlignment = TextAlignment.Center });
			date.Content = d;
			g.Add(date, 0);
			var t = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
			t.Add(new Label { Text = e.Title, FontSize = 13 });
			t.Add(Ui.SourceLink(e.Source, e.SourceUrl));
			g.Add(t, 1);
			s.Add(g);
		}
		_events.Content = Ui.Card(s);
	}

	async Task RenderWatchAsync()
	{
		var list = await Services.WatchlistAsync();
		var w = list.FirstOrDefault(i => i.Symbol == _item.Symbol && i.Market == _item.Market);
		if (w is null)
		{
			_watch.Content = null;
			return;
		}
		var s = new VerticalStackLayout { Spacing = 10 };
		s.Add(Ui.Header(Icons.EditNote, "Theo dõi riêng", "Nhóm, ngưỡng cảnh báo và ghi chú"));
		var group = new Entry { Text = w.Group, Placeholder = "Nhóm" };
		var alert = new Entry { Text = w.AlertPct?.ToString(CultureInfo.InvariantCulture) ?? "", Placeholder = "Cảnh báo khi biến động ≥ % (vd 3)", Keyboard = Keyboard.Numeric };
		var note = new Editor { Text = w.Note, Placeholder = "Ghi chú của bạn về mã này", AutoSize = EditorAutoSizeOption.TextChanges, MinimumHeightRequest = 70 };
		s.Add(Labeled("Nhóm", group));
		s.Add(Labeled("Ngưỡng cảnh báo (%)", alert));
		s.Add(Labeled("Ghi chú", note));
		s.Add(Ui.Action(Icons.Done, "Lưu", async () =>
		{
			w.Group = string.IsNullOrWhiteSpace(group.Text) ? "Chung" : group.Text.Trim();
			w.Note = note.Text ?? "";
			w.AlertPct = double.TryParse((alert.Text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) && a > 0 ? a : null;
			await Services.UpdateAsync(w);
			await Toast.ShowAsync($"Đã lưu thiết lập cho {w.Symbol}.");
		}, true));
		_watch.Content = Ui.Card(s);
	}

	static View Labeled(string label, View input)
	{
		var s = new VerticalStackLayout { Spacing = 4 };
		s.Add(new Label { Text = label, Style = Ui.S("Caption"), FontFamily = "OpenSansSemibold" });
		s.Add(new Border { Style = Ui.S("Inset"), Padding = new Thickness(10, 2), Content = input });
		return s;
	}

	void RenderAi(Core.Models.CompanyResearch? r, bool running, string? status = null)
	{
		var s = new VerticalStackLayout { Spacing = 12 };
		s.Add(Ui.Header(Icons.Psychology, "Nghiên cứu AI", r?.Model is { } m ? $"Mô hình: {m}" : "AI chỉ dùng số liệu và tin có trong ứng dụng, kèm nguồn", trailing: running || r is not null ? null : Ui.Action(Icons.AutoAwesome, "Phân tích", ResearchAsync, true, compact: true), color: C.Accent));
		if (running)
		{
			s.Add(Ui.Loading(status ?? "AI đang đọc số liệu và tin tức…"));
		}
		else if (r is null)
		{
			s.Add(Ui.Muted("Bấm Phân tích để AI tổng hợp tình hình doanh nghiệp: điểm tích cực, rủi ro và những điều cần theo dõi. Mỗi nhận định có trích dẫn tin gốc.", 12.5));
		}
		else if (r.Error is not null && r.Summary.Length == 0)
		{
			s.Add(Ui.Notice(Icons.Warning, r.Error, C.Warn));
		}
		else
		{
			if (r.Summary.Length > 0) s.Add(new Label { Text = r.Summary, FontSize = 14, LineHeight = 1.35 });
			if (r.Financials.Length > 0) s.Add(Block(Icons.AccountBalance, "Tài chính", r.Financials, C.Primary));
			var news = r.Snapshot.News;
			if (r.Positives.Count > 0) s.Add(CitedList(Icons.TrendingUp, "Điểm tích cực", r.Positives, news, C.Up));
			if (r.Negatives.Count > 0) s.Add(CitedList(Icons.TrendingDown, "Rủi ro", r.Negatives, news, C.Down));
			if (r.Watch.Count > 0) s.Add(Block(Icons.Flag, "Cần theo dõi", string.Join("\n", r.Watch.Select(w => "• " + w)), C.Warn));
			if (r.Outlook.Length > 0) s.Add(Block(Icons.Lightbulb, "Nhận định", r.Outlook, C.Accent));
			s.Add(Ui.Muted("AI có thể diễn giải chưa chính xác. Các con số đều đối chiếu với dữ liệu đầu vào; câu chứa số liệu không có trong nguồn đã bị loại.", 11.5));
		}
		_ai.Content = Ui.Card(s);
	}

	static View Block(string glyph, string title, string text, Color color)
	{
		var s = new VerticalStackLayout { Spacing = 6 };
		var h = new HorizontalStackLayout { Spacing = 6 };
		h.Add(Ui.Icon(glyph, 17, color));
		h.Add(new Label { Text = title, FontFamily = "OpenSansSemibold", FontSize = 13.5, TextColor = color, VerticalTextAlignment = TextAlignment.Center });
		s.Add(h);
		s.Add(new Label { Text = text, FontSize = 13.5, LineHeight = 1.3 });
		return new Border { Style = Ui.S("Inset"), Padding = new Thickness(14, 12), Content = s };
	}

	public static View CitedList(string glyph, string title, List<Cited> items, IEnumerable<NewsItem> news, Color color)
	{
		var s = new VerticalStackLayout { Spacing = 8 };
		var h = new HorizontalStackLayout { Spacing = 6 };
		h.Add(Ui.Icon(glyph, 17, color));
		h.Add(new Label { Text = title, FontFamily = "OpenSansSemibold", FontSize = 13.5, TextColor = color, VerticalTextAlignment = TextAlignment.Center });
		s.Add(h);
		var lookup = news.Where(n => n.Id.Length > 0).GroupBy(n => n.Id).ToDictionary(g => g.Key, g => g.First());
		foreach (var c in items)
			s.Add(Citation.Build(c, lookup));
		return new Border { Style = Ui.S("Inset"), Padding = new Thickness(14, 12), Content = s };
	}

	async Task ResearchAsync()
	{
		RenderAi(null, true);
		var progress = new Progress<string>(m => RenderAi(null, true, m));
		var r = await Task.Run(() => Services.Engine().ResearchAsync(_item, progress));
		RenderAi(r, false);
	}
}

/// <summary>AI sentence followed by numbered source chips that open the cited article.</summary>
public static class Citation
{
	public static View Build(Cited c, IReadOnlyDictionary<string, NewsItem> news)
	{
		var s = new VerticalStackLayout { Spacing = 5 };
		var text = new Label { FontSize = 13.5, LineHeight = 1.3 };
		var fs = new FormattedString();
		if (!string.IsNullOrEmpty(c.Symbol)) fs.Spans.Add(new Span { Text = c.Symbol + "  ", FontFamily = "OpenSansSemibold", TextColor = C.Primary });
		fs.Spans.Add(new Span { Text = c.Text });
		text.FormattedText = fs;
		s.Add(text);
		var refs = c.Ids.Where(news.ContainsKey).ToList();
		if (refs.Count > 0)
		{
			var row = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, Direction = Microsoft.Maui.Layouts.FlexDirection.Row };
			foreach (var id in refs)
			{
				var n = news[id];
				var chip = new Border
				{
					StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 6 },
					Padding = new Thickness(7, 2), Margin = new Thickness(0, 0, 6, 4), BackgroundColor = C.Primary.WithAlpha(0.12f),
				};
				var r = new HorizontalStackLayout { Spacing = 3 };
				r.Add(Ui.Icon(Icons.Link, 12, C.Primary));
				r.Add(new Label { Text = n.Source.Length > 0 ? n.Source : id, FontSize = 11, TextColor = C.Primary, FontFamily = "OpenSansSemibold", MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, MaximumWidthRequest = 180 });
				chip.Content = r;
				ToolTipProperties.SetText(chip, n.Title);
				SemanticProperties.SetDescription(chip, $"Nguồn: {n.Title}, {n.Source}");
				Ui.Tap(chip, () => Ui.OpenAsync(n.Url));
				row.Add(chip);
			}
			s.Add(row);
		}
		return s;
	}
}
