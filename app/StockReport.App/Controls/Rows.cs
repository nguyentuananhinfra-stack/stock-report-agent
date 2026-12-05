using StockReport.App.Pages;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.App.Controls;

/// <summary>Logo, ticker and name, sparkline, price and change. Tapping opens the stock page.</summary>
public static class StockRow
{
	public static View Build(WatchItem item, Quote q, bool compact = false, View? trailing = null)
	{
		var g = new Grid { ColumnSpacing = 12, Padding = new Thickness(0, 10) };
		g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		if (!compact) g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		if (trailing is not null) g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		g.Add(new TickerLogo(item.Symbol, item.Market, 40), 0);
		var name = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
		var top = new HorizontalStackLayout { Spacing = 6 };
		top.Add(new Label { Text = item.Symbol, FontFamily = "OpenSansSemibold", FontSize = 15 });
		top.Add(new Label { Text = item.Market == Market.VN ? (string.IsNullOrEmpty(q.Exchange) ? "VN" : q.Exchange) : (string.IsNullOrEmpty(q.Exchange) ? "US" : q.Exchange), Style = Ui.S("Caption"), VerticalTextAlignment = TextAlignment.Center });
		if (item.AlertPct is double a && q.PctChange is double p && Math.Abs(p) >= a)
			top.Add(Ui.Icon(Icons.Notifications, 14, C.Warn));
		name.Add(top);
		name.Add(new Label { Text = string.IsNullOrEmpty(q.Name) ? item.Name : q.Name, Style = Ui.S("Muted"), FontSize = 12, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation });
		g.Add(name, 1);
		var col = 2;
		if (!compact)
			g.Add(new Sparkline(q.History.TakeLast(30).Select(b => b.Close).ToList(), width: 90, height: 30) { VerticalOptions = LayoutOptions.Center }, col++);

		var price = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center, MinimumWidthRequest = 104 };
		if (q.Price is null)
		{
			price.Add(new Label { Text = "—", HorizontalTextAlignment = TextAlignment.End, FontFamily = "OpenSansSemibold" });
			price.Add(new Label { Text = "Không có giá", Style = Ui.S("Caption"), HorizontalTextAlignment = TextAlignment.End });
		}
		else
		{
			price.Add(new Label { Text = Fmt.Price(q), FontFamily = "OpenSansSemibold", FontSize = 14.5, HorizontalTextAlignment = TextAlignment.End });
			var pill = Ui.ChangePill(q.PctChange, 11.5);
			pill.HorizontalOptions = LayoutOptions.End;
			price.Add(pill);
		}
		g.Add(price, col++);
		if (trailing is not null) g.Add(trailing, col);

		Ui.Tap(g, () => Shell.Current.Navigation.PushAsync(new StockDetailPage(item, q)));
		Ui.Hover(g);
		SemanticProperties.SetDescription(g, $"{item.Symbol} {Fmt.Price(q)} {Fmt.Pct(q.PctChange)}");
		return g;
	}
}

/// <summary>News headline with source, time and an optional AI impact chip. Tapping opens the article.</summary>
public static class NewsRow
{
	public static View Build(NewsItem n, NewsAssessment? ai = null, bool showId = false)
	{
		var s = new VerticalStackLayout { Spacing = 4, Padding = new Thickness(0, 10) };
		var title = new Label { Text = n.Title, FontSize = 13.5, FontFamily = "OpenSansSemibold", MaxLines = 3, LineBreakMode = LineBreakMode.TailTruncation };
		s.Add(title);
		var meta = new HorizontalStackLayout { Spacing = 6 };
		if (showId && n.Id.Length > 0) meta.Add(new Label { Text = n.Id, Style = Ui.S("Caption"), FontFamily = "OpenSansSemibold", TextColor = C.Primary });
		meta.Add(new Label { Text = n.Source, Style = Ui.S("Caption"), FontFamily = "OpenSansSemibold" });
		meta.Add(new Label { Text = "·", Style = Ui.S("Caption") });
		meta.Add(new Label { Text = n.Published is null ? "không rõ thời gian" : Ui.Ago(n.Published), Style = Ui.S("Caption") });
		meta.Add(Ui.Icon(Icons.OpenInNew, 12, C.Primary));
		s.Add(meta);
		if (ai is not null && ai.Impact != Impact.Unknown)
		{
			var row = new HorizontalStackLayout { Spacing = 6 };
			row.Add(Ui.Pill(ImpactText(ai.Impact), C.Impact(ai.Impact), size: 11));
			if (ai.Kind != InfoKind.Unknown) row.Add(Ui.Pill(KindText(ai.Kind), C.Flat, size: 11));
			s.Add(row);
			if (ai.Note.Length > 0) s.Add(new Label { Text = ai.Note, Style = Ui.S("Muted"), FontSize = 12.5 });
		}
		Ui.Tap(s, () => Ui.OpenAsync(n.Url));
		Ui.Hover(s);
		SemanticProperties.SetDescription(s, $"{n.Title}, {n.Source}");
		return s;
	}

	public static string ImpactText(Impact i) => i switch
	{
		Impact.Positive => "Tích cực",
		Impact.Negative => "Tiêu cực",
		Impact.Mixed => "Trái chiều",
		Impact.Neutral => "Trung lập",
		_ => "Chưa rõ",
	};

	public static string KindText(InfoKind k) => k switch
	{
		InfoKind.Fact => "Sự kiện",
		InfoKind.Opinion => "Ý kiến",
		InfoKind.Forecast => "Dự báo",
		_ => "",
	};
}
