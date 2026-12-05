using StockReport.Core.AI;
using StockReport.Core.Data;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;
using StockReport.Core.Reports;
using StockReport.Core.Storage;

namespace StockReport.App.Services;

/// <summary>Everything runs on this device: data comes straight from the public sources and the AI models,
/// with no shared server in between, so no single host carries everyone's requests.</summary>
public sealed class AppServices
{
	public static AppServices Current { get; private set; } = null!;

	public LocalStore Store { get; }
	public ModelRouter Router { get; }
	public LogoService Logos { get; }
	public ReportRunner Runner { get; }
	public QuoteCache Quotes { get; } = new();
	public AppSettings Settings { get; private set; } = new();

	public event Action? WatchlistChanged;

	public AppServices(string dataDir)
	{
		Store = new LocalStore(dataDir);
		Router = new ModelRouter(dataDir);
		Logos = new LogoService(Path.Combine(dataDir, "logos"));
		Runner = new ReportRunner(this);
		Current = this;
	}

	public ReportEngine Engine() => new(Router, Settings.NewsPerStock, Settings.NewsMaxAgeDays);

	public async Task InitAsync()
	{
		Settings = await Store.SettingsAsync();
		if (!Settings.Onboarded)
		{
			// A starter watchlist so the first screen shows real data; the user can change it freely.
			if ((await Store.WatchlistAsync()).Count == 0)
			{
				await Store.SaveWatchlistAsync([
					new WatchItem { Symbol = "FPT", Market = Market.VN, Name = "Công ty Cổ phần FPT", Group = "Công nghệ" },
					new WatchItem { Symbol = "HPG", Market = Market.VN, Name = "Tập đoàn Hòa Phát", Group = "Thép" },
					new WatchItem { Symbol = "VCB", Market = Market.VN, Name = "Vietcombank", Group = "Ngân hàng" },
					new WatchItem { Symbol = "NVDA", Market = Market.US, Name = "NVIDIA Corporation", Group = "Nasdaq" },
					new WatchItem { Symbol = "AAPL", Market = Market.US, Name = "Apple Inc.", Group = "Nasdaq" },
				]);
			}
			Settings.Onboarded = true;
			await Store.SaveSettingsAsync(Settings);
		}
		ApplyTheme();
	}

	public async Task SaveSettingsAsync()
	{
		await Store.SaveSettingsAsync(Settings);
		ApplyTheme();
	}

	public void ApplyTheme()
	{
		if (Application.Current is { } app)
			app.UserAppTheme = Settings.Theme switch { "light" => AppTheme.Light, "dark" => AppTheme.Dark, _ => AppTheme.Unspecified };
	}

	public Task<List<WatchItem>> WatchlistAsync() => Store.WatchlistAsync();

	public async Task<bool> InWatchlistAsync(WatchItem item) =>
		(await Store.WatchlistAsync()).Any(w => w.Symbol == item.Symbol && w.Market == item.Market);

	public async Task AddAsync(WatchItem item)
	{
		var list = await Store.WatchlistAsync();
		if (list.Any(w => w.Symbol == item.Symbol && w.Market == item.Market))
			return;
		list.Add(item);
		await Store.SaveWatchlistAsync(list);
		WatchlistChanged?.Invoke();
	}

	public async Task RemoveAsync(WatchItem item)
	{
		var list = await Store.WatchlistAsync();
		list.RemoveAll(w => w.Symbol == item.Symbol && w.Market == item.Market);
		await Store.SaveWatchlistAsync(list);
		WatchlistChanged?.Invoke();
	}

	public async Task UpdateAsync(WatchItem item)
	{
		var list = await Store.WatchlistAsync();
		var i = list.FindIndex(w => w.Symbol == item.Symbol && w.Market == item.Market);
		if (i < 0)
			return;
		list[i] = item;
		await Store.SaveWatchlistAsync(list);
		WatchlistChanged?.Invoke();
	}
}

/// <summary>Short-lived in-memory cache so the dashboard and the watchlist don't fetch the same quote twice.</summary>
public sealed class QuoteCache
{
	readonly Dictionary<string, (Quote Quote, DateTime At)> _map = [];
	readonly SemaphoreSlim _gate = new(6, 6);

	public async Task<Quote> GetAsync(WatchItem item, bool force = false, CancellationToken ct = default)
	{
		var key = $"{item.Market}:{item.Symbol}";
		lock (_map)
		{
			var ttl = VnTime.VnSessionOpen() || VnTime.UsSessionOpen() ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(15);
			if (!force && _map.TryGetValue(key, out var hit) && DateTime.UtcNow - hit.At < ttl)
				return hit.Quote;
		}
		await _gate.WaitAsync(ct);
		try
		{
			var q = await MarketService.QuoteAsync(item, ct);
			if (q.Price is not null)
				lock (_map) _map[key] = (q, DateTime.UtcNow);
			return q;
		}
		finally { _gate.Release(); }
	}
}
