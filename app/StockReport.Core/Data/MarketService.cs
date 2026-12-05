using System.Text.RegularExpressions;
using StockReport.Core.Models;

namespace StockReport.Core.Data;

/// <summary>One entry point for any symbol, Vietnamese or US.</summary>
public static partial class MarketService
{
	/// <summary>"fpt" → (FPT, null); "AAPL:US" → (AAPL, US); "^GSPC" → (^GSPC, US).</summary>
	public static (string Symbol, Market? Market) Parse(string raw)
	{
		var s = raw.Trim().ToUpperInvariant();
		var m = SymbolRx().Match(s);
		if (!m.Success)
			throw new ArgumentException($"Mã không hợp lệ: {raw}");
		var sym = m.Groups[1].Value;
		Market? market = m.Groups[2].Success ? Enum.Parse<Market>(m.Groups[2].Value) : null;
		if (market is null && sym.IndexOfAny(['.', '^', '=', '-']) >= 0)
			market = Market.US;
		return (sym, market);
	}

	/// <summary>Checks that the symbol exists. Vietnamese codes have 3 characters, so those are looked up on HOSE/HNX/UPCoM
	/// first and longer ones on Nasdaq/NYSE first; "XYZ:VN" / "XYZ:US" forces the market.</summary>
	public static async Task<WatchItem> ResolveAsync(string raw, CancellationToken ct = default)
	{
		var (sym, market) = Parse(raw);
		var order = market switch
		{
			Market.VN => new[] { Market.VN },
			Market.US => [Market.US],
			_ => sym.Length == 3 ? [Market.VN, Market.US] : [Market.US, Market.VN],
		};
		foreach (var m in order)
		{
			var found = m == Market.VN ? await VnMarket.LookupAsync(sym, ct) : await UsMarket.LookupAsync(sym, ct);
			if (found is { } f)
				return new WatchItem { Symbol = sym, Market = m, Name = f.Name };
		}
		var where = market switch { Market.VN => "HOSE/HNX/UPCoM", Market.US => "Nasdaq/NYSE", _ => "sàn Việt Nam hoặc Mỹ" };
		throw new KeyNotFoundException($"Không tìm thấy mã {sym} trên {where}");
	}

	public static Task<Quote> QuoteAsync(WatchItem i, CancellationToken ct = default) =>
		i.Market == Market.VN ? VnMarket.QuoteAsync(i.Symbol, ct) : UsMarket.QuoteAsync(i.Symbol, ct);

	/// <summary>Daily bars for about this many months, in the quote's own currency unit.</summary>
	public static async Task<List<Bar>> HistoryAsync(WatchItem i, int months, CancellationToken ct = default)
	{
		try
		{
			return i.Market == Market.VN
				? await VnMarket.HistoryAsync(i.Symbol, Math.Clamp(months * 22, 22, 520), ct)
				: await UsMarket.HistoryAsync(i.Symbol, months >= 12 ? $"{months / 12}y" : $"{months}mo", ct);
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { return []; }
	}

	public static Task<Fundamentals> FundamentalsAsync(WatchItem i, CancellationToken ct = default) =>
		i.Market == Market.VN ? VnMarket.FundamentalsAsync(i.Symbol, ct) : UsMarket.FundamentalsAsync(i.Symbol, ct);

	public static Task<List<StockEvent>> EventsAsync(WatchItem i, CancellationToken ct = default) =>
		i.Market == Market.VN ? VnMarket.EventsAsync(i.Symbol, ct: ct) : UsMarket.EventsAsync(i.Symbol, ct: ct);

	[GeneratedRegex(@"^([A-Z0-9.^=\-]{1,15})(?::(VN|US))?$")]
	private static partial Regex SymbolRx();
}
