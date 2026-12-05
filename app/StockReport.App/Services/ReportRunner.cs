using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.App.Services;

/// <summary>Builds one report at a time and runs the daily schedule while the app is open.</summary>
public sealed class ReportRunner(AppServices services)
{
	CancellationTokenSource? _cts;
	IDispatcherTimer? _timer;

	public bool IsRunning { get; private set; }
	public string Status { get; private set; } = "";
	public List<string> Steps { get; } = [];
	public string? LastError { get; private set; }

	/// <summary>Raised on the UI thread whenever the status changes.</summary>
	public event Action? Changed;
	public event Action<DailyReport>? Completed;

	void Notify() => MainThread.BeginInvokeOnMainThread(() => Changed?.Invoke());

	public async Task<DailyReport?> RunAsync()
	{
		if (IsRunning)
			return null;
		IsRunning = true;
		LastError = null;
		Steps.Clear();
		Status = "Đang chuẩn bị…";
		Notify();
		_cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
		try
		{
			var items = await services.WatchlistAsync();
			if (items.Count == 0)
				throw new InvalidOperationException("Danh mục đang trống. Thêm mã cổ phiếu trước khi tạo báo cáo.");
			var progress = new Progress<string>(m =>
			{
				Status = m;
				Steps.Add(m);
				Changed?.Invoke();
			});
			var report = await Task.Run(() => services.Engine().BuildDailyAsync(items, progress, _cts.Token));
			await services.Store.SaveReportAsync(report);
			MainThread.BeginInvokeOnMainThread(() => Completed?.Invoke(report));
			return report;
		}
		catch (OperationCanceledException)
		{
			LastError = "Đã dừng tạo báo cáo.";
			return null;
		}
		catch (Exception e)
		{
			LastError = e.Message;
			return null;
		}
		finally
		{
			IsRunning = false;
			Status = "";
			Notify();
		}
	}

	public void Cancel() => _cts?.Cancel();

	/// <summary>Checks every minute: on a report day, after the report time, once per day.</summary>
	public void StartSchedule(IDispatcher dispatcher)
	{
		if (_timer is not null)
			return;
		_timer = dispatcher.CreateTimer();
		_timer.Interval = TimeSpan.FromMinutes(1);
		_timer.Tick += async (_, _) => await TickAsync();
		_timer.Start();
		_ = TickAsync();
	}

	async Task TickAsync()
	{
		var s = services.Settings;
		var now = VnTime.Now;
		if (!s.AutoReport || IsRunning || !s.ReportDays.Contains(now.DayOfWeek))
			return;
		if (TimeOnly.FromDateTime(now.DateTime) < s.ReportTime || services.Store.HasReportFor(VnTime.Today))
			return;
		await RunAsync();
	}

	public DateTimeOffset? NextScheduled()
	{
		var s = services.Settings;
		if (!s.AutoReport || s.ReportDays.Count == 0)
			return null;
		var now = VnTime.Now;
		for (int d = 0; d < 8; d++)
		{
			var day = DateOnly.FromDateTime(now.DateTime).AddDays(d);
			if (!s.ReportDays.Contains(day.DayOfWeek) || services.Store.HasReportFor(day))
				continue;
			var at = new DateTimeOffset(day.ToDateTime(s.ReportTime), now.Offset);
			return at < now ? now : at;
		}
		return null;
	}
}
