using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.Core.Data;

/// <summary>The listed company's own logo, fetched from public logo CDNs and cached on the device.
/// No substitute icon is ever drawn: when no source has the logo, the caller shows the ticker text.</summary>
public sealed class LogoService(string cacheDir)
{
	readonly SemaphoreSlim _gate = new(4, 4);
	readonly Dictionary<string, Task<string?>> _inflight = [];

	public static IEnumerable<string> Sources(string symbol, Market market) => market == Market.VN
		? [$"https://cdn.simplize.vn/simplizevn/logo/{symbol}.jpeg", $"https://finance.vietstock.vn/image/{symbol}"]
		: [$"https://financialmodelingprep.com/image-stock/{Uri.EscapeDataString(symbol)}.png"];

	/// <summary>Path of the cached logo file, or null when no source has one (retried after a day).</summary>
	public Task<string?> GetAsync(string symbol, Market market, CancellationToken ct = default)
	{
		var key = $"{market}_{symbol}";
		lock (_inflight)
		{
			if (!_inflight.TryGetValue(key, out var t) || t.IsFaulted)
				_inflight[key] = t = FetchAsync(key, symbol, market, ct);
			return t;
		}
	}

	async Task<string?> FetchAsync(string key, string symbol, Market market, CancellationToken ct)
	{
		Directory.CreateDirectory(cacheDir);
		var file = Path.Combine(cacheDir, key + ".img");
		var missing = Path.Combine(cacheDir, key + ".none");
		if (File.Exists(file) && new FileInfo(file).Length > 0 && File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-30))
			return file;
		if (File.Exists(missing) && File.GetLastWriteTimeUtc(missing) > DateTime.UtcNow.AddDays(-1))
			return null;
		await _gate.WaitAsync(ct);
		try
		{
			foreach (var url in Sources(symbol, market))
			{
				try
				{
					using var res = await Http.Client.GetAsync(url, ct);
					var type = res.Content.Headers.ContentType?.MediaType ?? "";
					if (!res.IsSuccessStatusCode || !type.StartsWith("image/", StringComparison.Ordinal))
						continue;
					var bytes = await res.Content.ReadAsByteArrayAsync(ct);
					if (bytes.Length < 200)
						continue;
					await File.WriteAllBytesAsync(file, bytes, ct);
					File.Delete(missing);
					return file;
				}
				catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { }
			}
			await File.WriteAllTextAsync(missing, "", ct);
			return null;
		}
		finally { _gate.Release(); }
	}
}
