using StockReport.App.Controls;
using StockReport.Core.Data;
using StockReport.Core.Models;

namespace StockReport.App.Pages;

public sealed class ResearchPage : BasePage
{
	static readonly (string Symbol, Market Market, string Name)[] Popular =
	[
		("FPT", Market.VN, "FPT"), ("VCB", Market.VN, "Vietcombank"), ("HPG", Market.VN, "Hòa Phát"), ("VNM", Market.VN, "Vinamilk"),
		("MWG", Market.VN, "Thế Giới Di Động"), ("TCB", Market.VN, "Techcombank"), ("VIC", Market.VN, "Vingroup"), ("SSI", Market.VN, "Chứng khoán SSI"),
		("AAPL", Market.US, "Apple"), ("NVDA", Market.US, "NVIDIA"), ("MSFT", Market.US, "Microsoft"), ("TSLA", Market.US, "Tesla"),
		("AMZN", Market.US, "Amazon"), ("GOOGL", Market.US, "Alphabet"), ("META", Market.US, "Meta"), ("AMD", Market.US, "AMD"),
	];

	readonly Entry _entry = new() { Placeholder = "Tìm mã cổ phiếu: VNM, MWG, TSLA, MSFT…", ReturnType = ReturnType.Search };

	public ResearchPage() : base("Tra cứu", "Giá, tin tức, chỉ số tài chính và nghiên cứu AI cho bất kỳ mã nào")
	{
		var g = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
		g.Add(Ui.Icon(Icons.Search, 22), 0);
		g.Add(_entry, 1);
		g.Add(Ui.Action(Icons.ChevronRight, "Tra cứu", SearchAsync, true), 2);
		_entry.Completed += async (_, _) => await SearchAsync();
		Body.Add(Ui.Card(g, padding: new Thickness(16, 8, 8, 8)));

		Body.Add(Group("Cổ phiếu Việt Nam", Icons.Flag, Popular.Where(p => p.Market == Market.VN)));
		Body.Add(Group("Cổ phiếu Mỹ", Icons.Language, Popular.Where(p => p.Market == Market.US)));

		var how = new AutoGrid { MinItemWidth = 260 };
		how.SetItems([
			Tip(Icons.Devices, "Chạy trên thiết bị của bạn", "Ứng dụng tự lấy dữ liệu và gọi AI trực tiếp, không qua máy chủ chung nên không bị nghẽn khi nhiều người dùng."),
			Tip(Icons.Verified, "Số liệu có nguồn", "Mọi giá đều ghi rõ trong phiên, giá trễ hay đóng cửa; mọi tin đều có link bài gốc."),
			Tip(Icons.Psychology, "AI không bịa số", "Câu trả lời của AI được đối chiếu với dữ liệu đầu vào; câu chứa số liệu lạ sẽ bị loại."),
		]);
		Body.Add(how);
	}

	protected override Task LoadAsync() => Task.CompletedTask;

	View Group(string title, string glyph, IEnumerable<(string Symbol, Market Market, string Name)> items)
	{
		var s = new VerticalStackLayout { Spacing = 12 };
		s.Add(Ui.Header(glyph, title, "Bấm để xem chi tiết"));
		var grid = new AutoGrid { MinItemWidth = 160, ColumnSpacing = 10, RowSpacing = 10 };
		grid.SetItems(items.Select(p =>
		{
			var row = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
			row.Add(new TickerLogo(p.Symbol, p.Market, 36), 0);
			var t = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
			t.Add(new Label { Text = p.Symbol, FontFamily = "OpenSansSemibold", FontSize = 14 });
			t.Add(new Label { Text = p.Name, Style = Ui.S("Caption"), MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation });
			row.Add(t, 1);
			var b = new Border { Style = Ui.S("Inset"), Padding = new Thickness(10, 8), Content = row };
			Ui.Tap(b, () => Navigation.PushAsync(new StockDetailPage(new WatchItem { Symbol = p.Symbol, Market = p.Market, Name = p.Name })));
			Ui.Hover(b);
			return (View)b;
		}).ToList());
		s.Add(grid);
		return Ui.Card(s);
	}

	static View Tip(string glyph, string title, string text)
	{
		var s = new VerticalStackLayout { Spacing = 8 };
		s.Add(Ui.IconTile(glyph, C.Accent));
		s.Add(new Label { Text = title, Style = Ui.S("H3") });
		s.Add(new Label { Text = text, Style = Ui.S("Muted"), FontSize = 12.5 });
		return Ui.Card(s, "CardTight");
	}

	async Task SearchAsync()
	{
		var raw = _entry.Text?.Trim();
		if (string.IsNullOrEmpty(raw)) return;
		WatchItem item;
		try { item = await MarketService.ResolveAsync(raw); }
		catch (ArgumentException) { await Toast.ShowAsync($"“{raw}” không phải mã cổ phiếu hợp lệ."); return; }
		await Navigation.PushAsync(new StockDetailPage(item));
	}
}
