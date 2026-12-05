using Microsoft.Maui.Controls.Shapes;
using StockReport.App.Controls;
using StockReport.Core.AI;

namespace StockReport.App.Pages;

public sealed class SettingsPage : BasePage
{
	readonly VerticalStackLayout _models = new() { Spacing = 0 };
	readonly ContentView _theme = new();
	readonly ContentView _days = new();

	public SettingsPage() : base("Cài đặt", "Lịch báo cáo, giao diện, mô hình AI và nguồn dữ liệu") { }

	protected override async Task LoadAsync()
	{
		var st = Services.Settings;

		// Schedule.
		var auto = new Switch { IsToggled = st.AutoReport, VerticalOptions = LayoutOptions.Center };
		auto.Toggled += async (_, e) => { st.AutoReport = e.Value; await Services.SaveSettingsAsync(); };
		var time = new TimePicker { Time = st.ReportTime.ToTimeSpan(), Format = "HH:mm", VerticalOptions = LayoutOptions.Center };
		time.TimeSelected += async (_, e) => { if (e.NewTime is { } t) { st.ReportTime = TimeOnly.FromTimeSpan(t); await Services.SaveSettingsAsync(); } };
		var news = new Stepper { Minimum = 2, Maximum = 10, Increment = 1, Value = st.NewsPerStock, VerticalOptions = LayoutOptions.Center };
		var newsLabel = new Label { Text = st.NewsPerStock.ToString(), FontFamily = "OpenSansSemibold", VerticalTextAlignment = TextAlignment.Center, WidthRequest = 24, HorizontalTextAlignment = TextAlignment.End };
		news.ValueChanged += async (_, e) => { st.NewsPerStock = (int)e.NewValue; newsLabel.Text = st.NewsPerStock.ToString(); await Services.SaveSettingsAsync(); };
		var age = new Stepper { Minimum = 1, Maximum = 14, Increment = 1, Value = st.NewsMaxAgeDays, VerticalOptions = LayoutOptions.Center };
		var ageLabel = new Label { Text = $"{st.NewsMaxAgeDays} ngày", FontFamily = "OpenSansSemibold", VerticalTextAlignment = TextAlignment.Center };
		age.ValueChanged += async (_, e) => { st.NewsMaxAgeDays = (int)e.NewValue; ageLabel.Text = $"{st.NewsMaxAgeDays} ngày"; await Services.SaveSettingsAsync(); };
		RenderDays();

		var sched = new VerticalStackLayout { Spacing = 0 };
		sched.Add(Ui.Header(Icons.Schedule, "Báo cáo tự động", "Chạy khi ứng dụng đang mở; nếu lỡ giờ sẽ chạy bù khi mở lại"));
		sched.Add(Row(Icons.Notifications, "Tự động tạo báo cáo", null, auto));
		sched.Add(Ui.Divider());
		sched.Add(Row(Icons.Schedule, "Giờ tạo báo cáo", "Giờ Việt Nam (GMT+7)", time));
		sched.Add(Ui.Divider());
		sched.Add(Row(Icons.CalendarMonth, "Ngày trong tuần", null, _days, below: !AppShell.IsDesktop));
		sched.Add(Ui.Divider());
		sched.Add(Row(Icons.Newspaper, "Số tin mỗi mã", null, new HorizontalStackLayout { Spacing = 10, Children = { newsLabel, news } }));
		sched.Add(Ui.Divider());
		sched.Add(Row(Icons.History, "Độ mới của tin", "Bỏ qua tin cũ hơn", new HorizontalStackLayout { Spacing = 10, Children = { ageLabel, age } }));
		Body.Add(Ui.Card(sched));

		// Appearance.
		RenderTheme();
		var look = new VerticalStackLayout { Spacing = 0 };
		look.Add(Ui.Header(Icons.DarkMode, "Giao diện"));
		look.Add(Row(Icons.LightMode, "Chủ đề", null, _theme, below: !AppShell.IsDesktop));
		Body.Add(Ui.Card(look));

		// AI models.
		var ai = new VerticalStackLayout { Spacing = 10 };
		ai.Add(Ui.Header(Icons.Memory, "Mô hình AI", "Miễn phí, không cần API key. Tự chọn mô hình theo tác vụ và chuyển sang mô hình khác khi lỗi.",
			Ui.Action(Icons.Refresh, null, LoadModelsAsync, compact: true), C.Accent));
		var providers = ModelCatalog.ProviderNames();
		ai.Add(new Label { Text = "Nhà cung cấp: " + string.Join(", ", providers), Style = Ui.S("Caption") });
		ai.Add(_models);
		Body.Add(Ui.Card(ai));

		// Data sources.
		var src = new VerticalStackLayout { Spacing = 0 };
		src.Add(Ui.Header(Icons.Verified, "Nguồn dữ liệu", "Ứng dụng lấy dữ liệu trực tiếp từ các nguồn công khai trên thiết bị này"));
		foreach (var (g, name, what, url) in new[]
		{
			(Icons.CandlestickChart, "VNDirect", "Giá, chỉ số, tài chính, sự kiện cổ phiếu Việt Nam", "https://dstock.vndirect.com.vn/"),
			(Icons.Bolt, "SSI iBoard", "Giá trong phiên HOSE/HNX/UPCoM", "https://iboard.ssi.com.vn/"),
			(Icons.ShowChart, "Yahoo Finance", "Giá cổ phiếu Mỹ và chỉ số quốc tế (giá trễ)", "https://finance.yahoo.com/"),
			(Icons.Newspaper, "Google News", "Tin tức theo mã và tin vĩ mô", "https://news.google.com/"),
			(Icons.Article, "CafeF, VnExpress, Vietstock", "Tin tài chính Việt Nam qua RSS", "https://cafef.vn/"),
			(Icons.Label, "Simplize, Vietstock, FMP", "Logo gốc của doanh nghiệp niêm yết", "https://financialmodelingprep.com/"),
		})
		{
			var r = Row(g, name, what, Ui.Icon(Icons.OpenInNew, 16, C.Primary));
			Ui.Tap(r, () => Ui.OpenAsync(url));
			src.Add(r);
			src.Add(Ui.Divider());
		}
		src.Children.RemoveAt(src.Children.Count - 1);
		Body.Add(Ui.Card(src));

		// Storage.
		var data = new VerticalStackLayout { Spacing = 10 };
		data.Add(Ui.Header(Icons.Folder, "Dữ liệu trên thiết bị", "Danh mục, báo cáo và bộ nhớ đệm logo chỉ lưu trên máy này"));
		data.Add(new Label { Text = Services.Store.DataDir, Style = Ui.S("Caption"), FontFamily = "OpenSansSemibold" });
		data.Add(Ui.Action(Icons.Delete, "Xoá bộ nhớ đệm logo", async () =>
		{
			var dir = System.IO.Path.Combine(Services.Store.DataDir, "logos");
			if (Directory.Exists(dir)) Directory.Delete(dir, true);
			await Toast.ShowAsync("Đã xoá bộ nhớ đệm logo. Logo sẽ được tải lại khi cần.");
		}));
		Body.Add(Ui.Card(data));

		var about = new VerticalStackLayout { Spacing = 8 };
		about.Add(Ui.Header(Icons.Info, "Giới thiệu", $"Stock Report Agent {AppInfo.Current.VersionString}"));
		about.Add(new Label { Text = Ui.Disclaimer, Style = Ui.S("Muted"), FontSize = 12.5 });
		about.Add(Ui.SourceLink("github.com/nguyentuananhinfra-stack/stock-report-agent", "https://github.com/nguyentuananhinfra-stack/stock-report-agent", "Mã nguồn: "));
		Body.Add(Ui.Card(about));

		await LoadModelsAsync();
	}

	/// <param name="below">Put the control under the title (used on phones for wide controls).</param>
	static Grid Row(string glyph, string title, string? sub, View trailing, bool below = false)
	{
		var g = new Grid { ColumnSpacing = 12, RowSpacing = 10, Padding = new Thickness(0, 12), ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
		g.Add(Ui.Icon(glyph, 20), 0);
		var t = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
		t.Add(new Label { Text = title, FontSize = 14 });
		if (sub is not null) t.Add(new Label { Text = sub, Style = Ui.S("Caption") });
		g.Add(t, 1);
		if (below)
		{
			g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			trailing.HorizontalOptions = LayoutOptions.Start;
			g.Add(trailing, 1, 1);
			Grid.SetColumnSpan(trailing, 2);
		}
		else g.Add(trailing, 2);
		return g;
	}

	void RenderDays()
	{
		var st = Services.Settings;
		var row = new HorizontalStackLayout { Spacing = 4 };
		var names = new[] { (DayOfWeek.Monday, "T2"), (DayOfWeek.Tuesday, "T3"), (DayOfWeek.Wednesday, "T4"), (DayOfWeek.Thursday, "T5"), (DayOfWeek.Friday, "T6"), (DayOfWeek.Saturday, "T7"), (DayOfWeek.Sunday, "CN") };
		foreach (var (d, label) in names)
		{
			var on = st.ReportDays.Contains(d);
			var b = new Border
			{
				StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 8 }, WidthRequest = 34, HeightRequest = 30,
				Content = new Label { Text = label, FontSize = 12, FontFamily = "OpenSansSemibold", TextColor = on ? Colors.White : C.Muted, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center },
			};
			if (on) b.BackgroundColor = C.Primary;
			else b.SetAppThemeColor(Border.BackgroundColorProperty, C.Surface2Light, C.Surface2Dark);
			Ui.Tap(b, async () =>
			{
				if (!st.ReportDays.Remove(d)) st.ReportDays.Add(d);
				await Services.SaveSettingsAsync();
				RenderDays();
			});
			row.Add(b);
		}
		_days.Content = row;
	}

	void RenderTheme()
	{
		var st = Services.Settings;
		var row = new HorizontalStackLayout { Spacing = 4 };
		foreach (var (key, label, glyph) in new[] { ("system", "Hệ thống", Icons.Devices), ("light", "Sáng", Icons.LightMode), ("dark", "Tối", Icons.DarkMode) })
		{
			var on = st.Theme == key;
			var content = new HorizontalStackLayout { Spacing = 4 };
			content.Add(Ui.Icon(glyph, 15, on ? Colors.White : C.Muted));
			content.Add(new Label { Text = label, FontSize = 12.5, FontFamily = "OpenSansSemibold", TextColor = on ? Colors.White : C.Muted, VerticalTextAlignment = TextAlignment.Center });
			var b = new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 8 }, Padding = new Thickness(10, 6), Content = content };
			if (on) b.BackgroundColor = C.Primary;
			else b.SetAppThemeColor(Border.BackgroundColorProperty, C.Surface2Light, C.Surface2Dark);
			Ui.Tap(b, async () =>
			{
				st.Theme = key;
				await Services.SaveSettingsAsync();
				RenderTheme();
			});
			row.Add(b);
		}
		_theme.Content = row;
	}

	async Task LoadModelsAsync()
	{
		_models.Children.Clear();
		_models.Add(Ui.Loading("Đang kiểm tra danh sách mô hình…"));
		var status = await Task.Run(() => Services.Router.StatusAsync());
		_models.Children.Clear();
		if (status.Count == 0)
		{
			_models.Add(Ui.Notice(Icons.CloudOff, "Chưa lấy được danh sách mô hình. Kiểm tra kết nối mạng.", C.Warn));
			return;
		}
		var first = true;
		foreach (var (m, h, cooling) in status.Take(14))
		{
			if (!first) _models.Add(Ui.Divider());
			first = false;
			var g = new Grid { ColumnSpacing = 10, Padding = new Thickness(0, 9), ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
			var dot = new Ellipse { WidthRequest = 9, HeightRequest = 9, Fill = cooling ? C.Warn : h.Fail > 0 && h.Ok == 0 ? C.Down : h.Ok > 0 ? C.Up : C.Flat, VerticalOptions = LayoutOptions.Center };
			g.Add(dot, 0);
			var t = new VerticalStackLayout { Spacing = 0 };
			t.Add(new Label { Text = m.Id, FontSize = 13, FontFamily = "OpenSansSemibold", MaxLines = 1, LineBreakMode = LineBreakMode.MiddleTruncation });
			t.Add(new Label { Text = $"{m.ProviderName} · ngữ cảnh {(m.Context > 0 ? $"{m.Context / 1000}K" : "?")}" + (m.Reasoning ? " · suy luận" : ""), Style = Ui.S("Caption") });
			g.Add(t, 1);
			var state = cooling ? "Tạm nghỉ" : h.Ok + h.Fail == 0 ? "Chưa dùng" : $"{h.Ok} ok · {h.Fail} lỗi";
			g.Add(new Label { Text = state, Style = Ui.S("Caption"), VerticalTextAlignment = TextAlignment.Center }, 2);
			_models.Add(g);
		}
		if (status.Count > 14)
			_models.Add(new Label { Text = $"và {status.Count - 14} mô hình khác", Style = Ui.S("Caption"), Margin = new Thickness(0, 6, 0, 0) });
	}
}
