using System.Text.Json;
using System.Text.Json.Serialization;
using StockReport.Core.Models;

namespace StockReport.Core.Storage;

public sealed class AppSettings
{
	public TimeOnly ReportTime { get; set; } = new(16, 0);
	public bool AutoReport { get; set; } = true;
	public List<DayOfWeek> ReportDays { get; set; } = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
	public int NewsPerStock { get; set; } = 5;
	public int NewsMaxAgeDays { get; set; } = 3;
	public string Theme { get; set; } = "system";
	public bool Onboarded { get; set; }
}

public sealed record ReportInfo(DateOnly Date, DateTimeOffset CreatedAt, int Stocks, bool HasAi, string File);

/// <summary>Everything is kept on the device, as JSON files in the app's data folder.</summary>
public sealed class LocalStore
{
	readonly string _dir;
	readonly string _reports;
	readonly SemaphoreSlim _lock = new(1, 1);

	public static readonly JsonSerializerOptions Json = new()
	{
		WriteIndented = false,
		Converters = { new JsonStringEnumConverter() },
		Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
	};

	public LocalStore(string dir)
	{
		_dir = dir;
		_reports = Path.Combine(dir, "reports");
		Directory.CreateDirectory(_reports);
	}

	public string DataDir => _dir;

	async Task<T> ReadAsync<T>(string file, Func<T> fallback)
	{
		var path = Path.Combine(_dir, file);
		if (!File.Exists(path))
			return fallback();
		try
		{
			await using var s = File.OpenRead(path);
			return await JsonSerializer.DeserializeAsync<T>(s, Json) ?? fallback();
		}
		catch (Exception e) when (e is JsonException or IOException) { return fallback(); }
	}

	async Task WriteAsync<T>(string file, T value)
	{
		var path = Path.Combine(_dir, file);
		var tmp = path + ".tmp";
		await using (var s = File.Create(tmp))
			await JsonSerializer.SerializeAsync(s, value, Json);
		File.Move(tmp, path, overwrite: true);
	}

	public async Task<List<WatchItem>> WatchlistAsync()
	{
		await _lock.WaitAsync();
		try { return await ReadAsync("watchlist.json", () => new List<WatchItem>()); }
		finally { _lock.Release(); }
	}

	public async Task SaveWatchlistAsync(List<WatchItem> items)
	{
		await _lock.WaitAsync();
		try { await WriteAsync("watchlist.json", items); }
		finally { _lock.Release(); }
	}

	public Task<AppSettings> SettingsAsync() => ReadAsync("settings.json", () => new AppSettings());
	public Task SaveSettingsAsync(AppSettings s) => WriteAsync("settings.json", s);

	public async Task SaveReportAsync(DailyReport r)
	{
		var file = Path.Combine(_reports, $"{r.Date:yyyy-MM-dd}_{r.CreatedAt:HHmmss}.json");
		await using var s = File.Create(file);
		await JsonSerializer.SerializeAsync(s, r, Json);
	}

	public List<ReportInfo> ListReports()
	{
		var list = new List<ReportInfo>();
		foreach (var f in Directory.EnumerateFiles(_reports, "*.json"))
		{
			var name = Path.GetFileNameWithoutExtension(f);
			if (!DateOnly.TryParseExact(name[..10], "yyyy-MM-dd", out var d))
				continue;
			list.Add(new ReportInfo(d, File.GetCreationTime(f), 0, false, f));
		}
		return list.OrderByDescending(r => r.File).ToList();
	}

	public async Task<DailyReport?> LoadReportAsync(string file)
	{
		try
		{
			await using var s = File.OpenRead(file);
			return await JsonSerializer.DeserializeAsync<DailyReport>(s, Json);
		}
		catch (Exception e) when (e is JsonException or IOException) { return null; }
	}

	public bool HasReportFor(DateOnly date) => Directory.EnumerateFiles(_reports, $"{date:yyyy-MM-dd}_*.json").Any();
}
