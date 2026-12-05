using StockReport.App.Controls;
using StockReport.Core.Infrastructure;
using StockReport.Core.Storage;

namespace StockReport.App.Pages;

public sealed class ReportsPage : BasePage
{
	readonly ContentView _runner = new();
	readonly VerticalStackLayout _list = new() { Spacing = 0 };

	public ReportsPage() : base("Báo cáo", "Báo cáo AI tạo và lưu ngay trên thiết bị của bạn")
	{
		Body.Add(_runner);
		Body.Add(Ui.Card(new VerticalStackLayout { Spacing = 8, Children = { Ui.Header(Icons.History, "Lịch sử báo cáo", "Mở lại bất kỳ lúc nào, kể cả khi không có mạng"), _list } }));
		Services.Runner.Changed += Render;
		Services.Runner.Completed += async r =>
		{
			Render();
			if (Shell.Current.CurrentPage == this)
				await Navigation.PushAsync(new ReportViewPage(r));
		};
	}

	protected override bool ReloadOnAppear => true;

	protected override Task LoadAsync()
	{
		Render();
		return Task.CompletedTask;
	}

	void Render()
	{
		RenderRunner();
		RenderList();
	}

	void RenderRunner()
	{
		var r = Services.Runner;
		var s = new VerticalStackLayout { Spacing = 14 };
		var head = Ui.Header(Icons.AutoAwesome, "Tạo báo cáo hôm nay",
			"Thu thập giá, tin tức, sự kiện rồi để AI phân tích. Thường mất 1–3 phút.", color: C.Accent);
		s.Add(head);
		if (r.IsRunning)
		{
			s.Add(new ProgressBar { Progress = Math.Min(0.95, r.Steps.Count / 8.0), ProgressColor = C.Primary });
			var steps = new VerticalStackLayout { Spacing = 6 };
			for (int i = 0; i < r.Steps.Count; i++)
			{
				var done = i < r.Steps.Count - 1;
				var row = new HorizontalStackLayout { Spacing = 8 };
				row.Add(done ? Ui.Icon(Icons.CheckCircle, 17, C.Up) : new ActivityIndicator { IsRunning = true, WidthRequest = 16, HeightRequest = 16 });
				row.Add(new Label { Text = r.Steps[i], FontSize = 13, TextColor = done ? C.Muted : null, VerticalTextAlignment = TextAlignment.Center });
				steps.Add(row);
			}
			s.Add(steps);
			s.Add(Ui.Action(Icons.Close, "Dừng", () => { r.Cancel(); return Task.CompletedTask; }));
		}
		else
		{
			if (r.LastError is not null) s.Add(Ui.Notice(Icons.Warning, r.LastError, C.Warn));
			var features = new AutoGrid { MinItemWidth = 200, ColumnSpacing = 10, RowSpacing = 10 };
			features.SetItems([
				Feature(Icons.Public, "A. Tổng quan thị trường"),
				Feature(Icons.Star, "B. Danh mục theo dõi"),
				Feature(Icons.Psychology, "C. Phân tích AI"),
				Feature(Icons.CalendarMonth, "D. Sự kiện sắp tới"),
				Feature(Icons.FactCheck, "E. Tóm tắt & cần theo dõi"),
				Feature(Icons.Link, "Mọi tin đều có link nguồn"),
			]);
			s.Add(features);
			var row = new HorizontalStackLayout { Spacing = 10 };
			row.Add(Ui.Action(Icons.PlayArrow, "Tạo báo cáo ngay", async () => await r.RunAsync(), true));
			var next = r.NextScheduled();
			row.Add(new Label { Text = next is null ? "Tự động: tắt" : $"Tự động lần tới: {next:HH:mm dd/MM}", Style = Ui.S("Caption"), VerticalTextAlignment = TextAlignment.Center });
			s.Add(row);
		}
		var card = Ui.Card(s, padding: new Thickness(22, 20));
		card.Background = Ui.Res<Brush>(C.IsDark ? "HeroGradientDark" : "HeroGradientLight");
		card.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#D6E0FF"), Color.FromArgb("#2B3B66"));
		_runner.Content = card;
	}

	static View Feature(string glyph, string text)
	{
		var row = new HorizontalStackLayout { Spacing = 8 };
		row.Add(Ui.Icon(glyph, 17, C.Primary));
		row.Add(new Label { Text = text, FontSize = 12.5, VerticalTextAlignment = TextAlignment.Center });
		return row;
	}

	void RenderList()
	{
		_list.Children.Clear();
		var reports = Services.Store.ListReports();
		if (reports.Count == 0)
		{
			_list.Add(Ui.Empty(Icons.Description, "Chưa có báo cáo", "Báo cáo đầu tiên sẽ xuất hiện ở đây sau khi tạo."));
			return;
		}
		var first = true;
		foreach (var r in reports.Take(60))
		{
			if (!first) _list.Add(Ui.Divider());
			first = false;
			_list.Add(Row(r));
		}
	}

	View Row(ReportInfo r)
	{
		var g = new Grid { ColumnSpacing = 14, Padding = new Thickness(0, 12) };
		g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		var date = new Border { Style = Ui.S("Inset"), Padding = new Thickness(10, 6), WidthRequest = 58 };
		var d = new VerticalStackLayout();
		d.Add(new Label { Text = r.Date.Day.ToString("00"), FontFamily = "OpenSansSemibold", FontSize = 18, HorizontalTextAlignment = TextAlignment.Center });
		d.Add(new Label { Text = $"Th{r.Date.Month}", Style = Ui.S("Caption"), HorizontalTextAlignment = TextAlignment.Center });
		date.Content = d;
		g.Add(date, 0);
		var t = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
		t.Add(new Label { Text = "Báo cáo " + r.Date.ToString("dddd, dd/MM/yyyy", Fmt.Vi), FontFamily = "OpenSansSemibold", FontSize = 14 });
		var name = Path.GetFileNameWithoutExtension(r.File);
		var time = name.Length >= 17 ? $"{name[11..13]}:{name[13..15]}" : "";
		t.Add(new Label { Text = $"Tạo lúc {time}", Style = Ui.S("Caption") });
		g.Add(t, 1);
		var actions = new HorizontalStackLayout { Spacing = 6, VerticalOptions = LayoutOptions.Center };
		var del = Ui.Action(Icons.Delete, null, async () =>
		{
			if (await DisplayAlertAsync("Xoá báo cáo", $"Xoá báo cáo ngày {r.Date:dd/MM/yyyy}? Không thể hoàn tác.", "Xoá", "Huỷ"))
			{
				File.Delete(r.File);
				RenderList();
			}
		}, compact: true);
		SemanticProperties.SetDescription(del, "Xoá báo cáo");
		actions.Add(del);
		actions.Add(Ui.Icon(Icons.ChevronRight, 22));
		g.Add(actions, 2);
		Ui.Tap(t, () => OpenAsync(r));
		Ui.Tap(date, () => OpenAsync(r));
		Ui.Hover(g);
		return g;
	}

	async Task OpenAsync(ReportInfo r)
	{
		var report = await Services.Store.LoadReportAsync(r.File);
		if (report is null)
		{
			await Toast.ShowAsync("Không đọc được báo cáo này.");
			return;
		}
		await Navigation.PushAsync(new ReportViewPage(report));
	}
}
