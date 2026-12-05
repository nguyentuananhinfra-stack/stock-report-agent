using StockReport.App.Controls;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.App.Pages;

public sealed class ReportViewPage : BasePage
{
	readonly DailyReport _r;
	readonly Dictionary<string, NewsItem> _news;

	public ReportViewPage(DailyReport r) : base($"Báo cáo {r.Date:dd/MM/yyyy}", root: false)
	{
		_r = r;
		_news = r.AllNews.Where(n => n.Id.Length > 0).GroupBy(n => n.Id).ToDictionary(g => g.Key, g => g.First());
	}

	protected override Task LoadAsync()
	{
		Body.Add(Hero());
		foreach (var w in _r.Warnings)
			Body.Add(Ui.Notice(Icons.Warning, w, C.Warn));
		Body.Add(SectionA());
		Body.Add(SectionB());
		Body.Add(SectionC());
		Body.Add(SectionD());
		Body.Add(SectionE());
		Body.Add(Footer());
		return Task.CompletedTask;
	}

	View Hero()
	{
		var s = new VerticalStackLayout { Spacing = 10 };
		s.Add(new Label { Text = "Báo cáo thị trường hằng ngày", Style = Ui.S("Overline") });
		s.Add(new Label { Text = _r.Date.ToString("dddd, dd/MM/yyyy", Fmt.Vi).ToUpperFirst(), Style = Ui.S("H1") });
		var meta = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
		void M(string g, string t)
		{
			var p = Ui.Pill(t, C.Primary, g, 11.5);
			p.Margin = new Thickness(0, 0, 8, 6);
			meta.Add(p);
		}
		M(Icons.Schedule, $"Tạo lúc {TimeZoneInfo.ConvertTime(_r.CreatedAt, VnTime.Zone):HH:mm dd/MM}");
		M(Icons.Star, $"{_r.Stocks.Count} mã");
		M(Icons.Newspaper, $"{_news.Count} tin có nguồn");
		M(Icons.Timer, $"{_r.Duration.TotalSeconds:0} giây");
		M(Icons.Memory, _r.ModelsUsed.Count == 0 ? "Không có AI" : $"{_r.ModelsUsed.Distinct().Count()} mô hình AI");
		s.Add(meta);
		if (_r.Analysis?.Overview is { } o)
			s.Add(Citation.Build(o, _news));
		var card = Ui.Card(s, padding: new Thickness(24, 22));
		card.Background = Ui.Res<Brush>(C.IsDark ? "HeroGradientDark" : "HeroGradientLight");
		card.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#D6E0FF"), Color.FromArgb("#2B3B66"));
		return card;
	}

	static View Section(string letter, string glyph, string title, string? sub, params View[] content)
	{
		var s = new VerticalStackLayout { Spacing = 14 };
		var g = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
		var badge = new Border
		{
			StrokeThickness = 0, WidthRequest = 34, HeightRequest = 34,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
			Background = Ui.Res<Brush>("BrandGradient"),
			Content = new Label { Text = letter, TextColor = Colors.White, FontFamily = "OpenSansSemibold", FontSize = 15, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center },
		};
		g.Add(badge, 0);
		var t = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
		var tr = new HorizontalStackLayout { Spacing = 6 };
		tr.Add(Ui.Icon(glyph, 18, C.Primary));
		tr.Add(new Label { Text = title, Style = Ui.S("H2"), VerticalTextAlignment = TextAlignment.Center });
		t.Add(tr);
		if (sub is not null) t.Add(new Label { Text = sub, Style = Ui.S("Caption") });
		g.Add(t, 1);
		s.Add(g);
		foreach (var c in content) s.Add(c);
		return Ui.Card(s, padding: new Thickness(22, 20));
	}

	View SectionA()
	{
		var idx = new AutoGrid { MinItemWidth = AppShell.IsDesktop ? 190 : 130, ColumnSpacing = 10, RowSpacing = 10 };
		idx.SetItems(_r.VnIndices.Concat(_r.GlobalIndices).Select(IndexTile).ToList());
		var parts = new List<View> { idx };
		if (_r.Analysis?.MacroEvents is { Count: > 0 } macro)
			parts.Add(StockDetailPage.CitedList(Icons.Public, "Sự kiện vĩ mô đáng chú ý", macro, _r.AllNews, C.Primary));
		if (_r.MacroNews.Count > 0)
		{
			var list = new VerticalStackLayout();
			list.Add(new Label { Text = "Tin vĩ mô", Style = Ui.S("Overline") });
			var first = true;
			foreach (var n in _r.MacroNews.Take(8))
			{
				if (!first) list.Add(Ui.Divider());
				first = false;
				list.Add(NewsRow.Build(n, showId: true));
			}
			parts.Add(list);
		}
		return Section("A", Icons.Public, "Tổng quan thị trường", "Giá đóng cửa phiên gần nhất của từng chỉ số", [.. parts]);
	}

	static View IndexTile(IndexQuote i)
	{
		var s = new VerticalStackLayout { Spacing = 2 };
		s.Add(new Label { Text = i.Name, Style = Ui.S("Caption"), MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation });
		if (i.Close is null)
		{
			s.Add(Ui.Muted("Không có dữ liệu", 12));
		}
		else
		{
			var row = new HorizontalStackLayout { Spacing = 8 };
			row.Add(new Label { Text = Fmt.Num(i.Close, 2), FontFamily = "OpenSansSemibold", FontSize = 15 });
			row.Add(new Label { Text = Fmt.Pct(i.PctChange), FontSize = 12.5, FontFamily = "OpenSansSemibold", TextColor = C.Change(i.PctChange), VerticalTextAlignment = TextAlignment.Center });
			s.Add(row);
			s.Add(new Label { Text = Fmt.Date(i.SessionDate), Style = Ui.S("Caption"), FontSize = 10.5 });
		}
		var b = new Border { Style = Ui.S("Inset"), Content = s };
		Ui.Tap(b, () => Ui.OpenAsync(i.SourceUrl));
		return b;
	}

	View SectionB()
	{
		var list = new VerticalStackLayout { Spacing = 14 };
		foreach (var s in _r.Stocks)
			list.Add(StockBlock(s));
		return Section("B", Icons.Star, "Danh mục theo dõi", "Giá, chỉ báo kỹ thuật và đánh giá tin của từng mã", list);
	}

	View StockBlock(StockSnapshot s)
	{
		var q = s.Quote;
		var v = new VerticalStackLayout { Spacing = 10 };
		var head = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
		head.Add(new TickerLogo(s.Item.Symbol, s.Item.Market, 44), 0);
		var name = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
		name.Add(new Label { Text = s.Item.Symbol, FontFamily = "OpenSansSemibold", FontSize = 16 });
		name.Add(new Label { Text = string.IsNullOrEmpty(q.Name) ? s.Item.Name : q.Name, Style = Ui.S("Muted"), FontSize = 12, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation });
		head.Add(name, 1);
		var price = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
		price.Add(new Label { Text = Fmt.Price(q), FontFamily = "OpenSansSemibold", FontSize = 15, HorizontalTextAlignment = TextAlignment.End });
		var pill = Ui.ChangePill(q.PctChange, 11.5);
		pill.HorizontalOptions = LayoutOptions.End;
		price.Add(pill);
		head.Add(price, 2);
		v.Add(head);
		v.Add(new Label { Text = $"{Fmt.Freshness(q.Kind, q.SessionDate, q.AsOf)} · {q.Source}", Style = Ui.S("Caption") });
		if (q.Error is not null && q.Price is null) v.Add(Ui.Notice(Icons.CloudOff, q.Error, C.Warn));

		var t = s.Tech;
		var tech = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
		void T(string text, Color c)
		{
			var p = Ui.Pill(text, c, size: 11);
			p.Margin = new Thickness(0, 0, 6, 6);
			tech.Add(p);
		}
		T(t.Trend, t.Trend.StartsWith("Tăng") ? C.Up : t.Trend.StartsWith("Giảm") ? C.Down : C.Flat);
		if (t.Pct5d is not null) T($"5 phiên {Fmt.Pct(t.Pct5d)}", C.Change(t.Pct5d));
		if (t.Pct20d is not null) T($"20 phiên {Fmt.Pct(t.Pct20d)}", C.Change(t.Pct20d));
		if (t.Rsi14 is not null) T($"RSI {Fmt.Num(t.Rsi14, 0)}", C.Flat);
		if (t.VolRatio is not null) T($"KL/TB20 {Fmt.Num(t.VolRatio, 2)}×", t.VolRatio > 1.8 ? C.Warn : C.Flat);
		v.Add(tech);
		foreach (var a in t.Anomalies) v.Add(Ui.Notice(Icons.Bolt, a, C.Warn));

		if (s.NewsAnalysis is { } ai && ai.Summary.Length > 0)
		{
			var box = new VerticalStackLayout { Spacing = 6 };
			var h = new HorizontalStackLayout { Spacing = 6 };
			h.Add(Ui.Icon(Icons.AutoAwesome, 16, C.Accent));
			h.Add(new Label { Text = "AI đánh giá tin", FontFamily = "OpenSansSemibold", FontSize = 13, TextColor = C.Accent, VerticalTextAlignment = TextAlignment.Center });
			h.Add(Ui.Pill(NewsRow.ImpactText(ai.Sentiment), C.Impact(ai.Sentiment), size: 11));
			box.Add(h);
			box.Add(new Label { Text = ai.Summary, FontSize = 13.5, LineHeight = 1.3 });
			v.Add(new Border { Style = Ui.S("Inset"), Padding = new Thickness(14, 12), Content = box });
		}
		if (s.News.Count > 0)
		{
			var list = new VerticalStackLayout();
			var first = true;
			foreach (var n in s.News)
			{
				if (!first) list.Add(Ui.Divider());
				first = false;
				list.Add(NewsRow.Build(n, s.NewsAnalysis?.News.FirstOrDefault(a => a.Id == n.Id), showId: true));
			}
			v.Add(list);
		}
		else v.Add(Ui.Muted("Không có tin mới trong khoảng thời gian đã chọn.", 12.5));

		var card = new Border { Style = Ui.S("CardTight"), Padding = new Thickness(16, 14), Content = v };
		Ui.Tap(head, () => Navigation.PushAsync(new StockDetailPage(s.Item, q)));
		return card;
	}

	View SectionC()
	{
		var a = _r.Analysis;
		if (a is null)
			return Section("C", Icons.Psychology, "Phân tích AI", null,
				Ui.Notice(Icons.CloudOff, "Không có mô hình AI nào phản hồi khi tạo báo cáo này. Phần số liệu và tin tức vẫn đầy đủ.", C.Warn));
		var parts = new List<View>();
		if (a.Positive.Count > 0) parts.Add(StockDetailPage.CitedList(Icons.TrendingUp, "Tin tích cực", a.Positive, _r.AllNews, C.Up));
		if (a.Negative.Count > 0) parts.Add(StockDetailPage.CitedList(Icons.TrendingDown, "Tin tiêu cực", a.Negative, _r.AllNews, C.Down));
		if (a.Unusual.Count > 0) parts.Add(StockDetailPage.CitedList(Icons.Bolt, "Biến động bất thường", a.Unusual, _r.AllNews, C.Warn));
		if (a.Opportunities.Count > 0) parts.Add(StockDetailPage.CitedList(Icons.Lightbulb, "Cơ hội", a.Opportunities, _r.AllNews, C.Primary));
		if (a.Risks.Count > 0) parts.Add(StockDetailPage.CitedList(Icons.GppMaybe, "Rủi ro", a.Risks, _r.AllNews, C.Down));
		if (a.Outlook.Length > 0)
		{
			var s = new VerticalStackLayout { Spacing = 6 };
			var h = new HorizontalStackLayout { Spacing = 6 };
			h.Add(Ui.Icon(Icons.QueryStats, 17, C.Accent));
			h.Add(new Label { Text = "Nhận định xu hướng", FontFamily = "OpenSansSemibold", FontSize = 13.5, TextColor = C.Accent, VerticalTextAlignment = TextAlignment.Center });
			s.Add(h);
			s.Add(new Label { Text = a.Outlook, FontSize = 13.5, LineHeight = 1.35 });
			parts.Add(new Border { Style = Ui.S("Inset"), Padding = new Thickness(14, 12), Content = s });
		}
		if (parts.Count == 0) parts.Add(Ui.Muted("AI không đưa ra nhận định nào đủ căn cứ."));
		var grid = new AutoGrid { MinItemWidth = 380, MaxColumns = 2 };
		grid.SetItems(parts);
		return Section("C", Icons.Psychology, "Phân tích AI", "Nhận định dựa trên tin có trích dẫn; mọi số liệu được đối chiếu với dữ liệu gốc", grid);
	}

	View SectionD()
	{
		var parts = new List<View>();
		if (_r.Analysis?.Upcoming is { Count: > 0 } up)
			parts.Add(StockDetailPage.CitedList(Icons.CalendarMonth, "AI tổng hợp", up, _r.AllNews, C.Primary));
		var events = _r.Stocks.SelectMany(s => s.Events).OrderBy(e => e.Date).Take(12).ToList();
		if (events.Count > 0)
		{
			var list = new VerticalStackLayout { Spacing = 8 };
			foreach (var e in events)
			{
				var g = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star) } };
				g.Add(new Label { Text = e.Date.ToString("dd/MM"), FontFamily = "OpenSansSemibold", FontSize = 13, WidthRequest = 48 }, 0);
				g.Add(Ui.Pill(e.Symbol, C.Primary, size: 11), 1);
				var t = new VerticalStackLayout { Spacing = 1 };
				t.Add(new Label { Text = e.Title, FontSize = 13 });
				t.Add(Ui.SourceLink(e.Source, e.SourceUrl));
				g.Add(t, 2);
				list.Add(g);
			}
			parts.Add(list);
		}
		if (parts.Count == 0) parts.Add(Ui.Muted("Chưa có sự kiện nào được công bố cho các mã trong danh mục.", 12.5));
		return Section("D", Icons.Event, "Sự kiện sắp tới", "Cổ tức, họp cổ đông, công bố kết quả kinh doanh…", [.. parts]);
	}

	View SectionE()
	{
		var a = _r.Analysis;
		var parts = new List<View>();
		if (a?.KeyTakeaways is { Count: > 0 } k)
		{
			var s = new VerticalStackLayout { Spacing = 8 };
			foreach (var x in k)
			{
				var g = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
				g.Add(Ui.Icon(Icons.CheckCircle, 17, C.Up), 0);
				g.Add(new Label { Text = x, FontSize = 13.5 }, 1);
				s.Add(g);
			}
			parts.Add(s);
		}
		if (a?.WatchSymbols is { Count: > 0 } ws)
			parts.Add(StockDetailPage.CitedList(Icons.Flag, "Mã cần chú ý", ws, _r.AllNews, C.Primary));
		if (a?.WatchRisks is { Count: > 0 } wr)
			parts.Add(Ui.Notice(Icons.GppMaybe, "Rủi ro cần theo dõi: " + string.Join("; ", wr), C.Down));
		if (parts.Count == 0) parts.Add(Ui.Muted("Không có tóm tắt AI cho báo cáo này.", 12.5));
		return Section("E", Icons.FactCheck, "Tóm tắt", "Những điều quan trọng nhất trong ngày", [.. parts]);
	}

	View Footer()
	{
		var s = new VerticalStackLayout { Spacing = 8 };
		if (_r.ModelsUsed.Count > 0)
			s.Add(new Label { Text = "Mô hình AI: " + string.Join(", ", _r.ModelsUsed.Distinct()), Style = Ui.S("Caption") });
		s.Add(new Label { Text = "Nguồn dữ liệu: VNDirect, SSI iBoard, Yahoo Finance, Google News và các báo tài chính. Giá ghi rõ loại: trong phiên, giá trễ hoặc đóng cửa.", Style = Ui.S("Caption") });
		s.Add(Ui.Notice(Icons.Info, Ui.Disclaimer, C.Flat));
		return s;
	}
}
