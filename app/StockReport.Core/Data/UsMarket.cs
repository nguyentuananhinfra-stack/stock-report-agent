using System.Globalization;
using System.Text.Json.Nodes;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.Core.Data;

/// <summary>US and global symbols from Yahoo Finance's public endpoints.</summary>
public static class UsMarket
{
	public static string Page(string symbol) => $"https://finance.yahoo.com/quote/{Uri.EscapeDataString(symbol)}";

	public static readonly (string Code, string Name)[] GlobalIndices =
	[
		("^GSPC", "S&P 500"), ("^IXIC", "Nasdaq Composite"), ("^NDX", "Nasdaq 100"), ("^DJI", "Dow Jones"),
		("^N225", "Nikkei 225"), ("^HSI", "Hang Seng"), ("DX-Y.NYB", "USD Index"), ("GC=F", "Vàng (USD/oz)"), ("CL=F", "Dầu WTI"),
	];

	static double? D(JsonNode? n) => n is null || n.GetValueKind() != System.Text.Json.JsonValueKind.Number ? null : n.GetValue<double>();

	sealed record Chart(JsonNode Meta, List<Bar> Bars);

	static async Task<Chart?> ChartAsync(string symbol, string range, CancellationToken ct)
	{
		var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(symbol)}?range={range}&interval=1d";
		var r = (await Http.GetJsonAsync(url, ct))?["chart"]?["result"]?[0];
		if (r is null)
			return null;
		var ts = r["timestamp"]?.AsArray() ?? [];
		var q = r["indicators"]?["quote"]?[0];
		var tz = r["meta"]?["exchangeTimezoneName"]?.ToString();
		var zone = tz == "America/New_York" ? VnTime.NewYork : TimeZoneInfo.Utc;
		var bars = new List<Bar>();
		for (int i = 0; i < ts.Count; i++)
		{
			var close = D(q?["close"]?[i]);
			if (close is null)
				continue;
			var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(ts[i]!.GetValue<long>()), zone).DateTime);
			bars.Add(new Bar(day, D(q!["open"]?[i]) ?? close.Value, D(q["high"]?[i]) ?? close.Value, D(q["low"]?[i]) ?? close.Value, close.Value, D(q["volume"]?[i]) ?? 0));
		}
		return new Chart(r["meta"]!, bars);
	}

	public static async Task<(string Name, string Exchange)?> LookupAsync(string symbol, CancellationToken ct = default)
	{
		try
		{
			var c = await ChartAsync(symbol, "5d", ct);
			if (c is null || c.Bars.Count == 0)
				return null;
			return (c.Meta["longName"]?.ToString() ?? c.Meta["shortName"]?.ToString() ?? "", c.Meta["fullExchangeName"]?.ToString() ?? "");
		}
		catch (HttpRequestException) { return null; }
	}

	public static async Task<Quote> QuoteAsync(string symbol, CancellationToken ct = default)
	{
		var q = new Quote { Symbol = symbol, Market = Market.US, Source = "Yahoo Finance", SourceUrl = Page(symbol) };
		try
		{
			var c = await ChartAsync(symbol, "3mo", ct);
			if (c is null || c.Bars.Count == 0)
			{
				q.Error = "Yahoo Finance không có dữ liệu cho mã này";
				return q;
			}
			var m = c.Meta;
			q.History = c.Bars;
			q.Name = m["longName"]?.ToString() ?? m["shortName"]?.ToString() ?? "";
			q.Exchange = m["fullExchangeName"]?.ToString() ?? m["exchangeName"]?.ToString() ?? "";
			q.Currency = m["currency"]?.ToString() ?? "USD";
			var marketTime = D(m["regularMarketTime"]) is { } t ? DateTimeOffset.FromUnixTimeSeconds((long)t) : (DateTimeOffset?)null;
			var last = c.Bars[^1];
			var prev = c.Bars.Count > 1 ? c.Bars[^2] : null;
			if (VnTime.UsSessionOpen() && D(m["regularMarketPrice"]) is { } live && marketTime is { } mt && DateTimeOffset.UtcNow - mt < TimeSpan.FromHours(1))
			{
				var prevClose = last.Date == DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(mt, VnTime.NewYork).DateTime) ? prev?.Close : last.Close;
				q.Price = live;
				q.Change = prevClose is { } pc ? live - pc : null;
				q.PctChange = prevClose is { } pc2 && pc2 != 0 ? (live / pc2 - 1) * 100 : null;
				q.Volume = D(m["regularMarketVolume"]);
				q.AsOf = mt;
				q.SessionDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(mt, VnTime.NewYork).DateTime);
				q.Kind = PriceKind.Delayed; // Yahoo may delay quotes: never call them real time
			}
			else
			{
				q.Price = last.Close;
				q.Change = prev is null ? null : last.Close - prev.Close;
				q.PctChange = prev is null || prev.Close == 0 ? null : (last.Close / prev.Close - 1) * 100;
				q.Volume = last.Volume;
				q.SessionDate = last.Date;
				q.AsOf = marketTime;
				q.Kind = PriceKind.Close;
			}
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException)
		{
			q.Error = "Yahoo Finance: " + e.Message;
		}
		return q;
	}

	/// <summary>Daily closes for the chart. Range is a Yahoo range such as 1mo, 3mo, 6mo or 1y.</summary>
	public static async Task<List<Bar>> HistoryAsync(string symbol, string range, CancellationToken ct = default) =>
		(await ChartAsync(symbol, range, ct))?.Bars ?? [];

	public static async Task<List<IndexQuote>> IndicesAsync(CancellationToken ct = default)
	{
		var tasks = GlobalIndices.Select(async x =>
		{
			var iq = new IndexQuote { Code = x.Code, Name = x.Name, Source = "Yahoo Finance", SourceUrl = Page(x.Code), Region = "Global" };
			try
			{
				var c = await ChartAsync(x.Code, "1mo", ct) ?? throw new InvalidOperationException("no data");
				var last = c.Bars[^1];
				var prev = c.Bars[^2];
				iq.Close = last.Close;
				iq.Change = last.Close - prev.Close;
				iq.PctChange = (last.Close / prev.Close - 1) * 100;
				iq.SessionDate = last.Date;
				iq.Spark = c.Bars.Select(b => b.Close).ToList();
			}
			catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or ArgumentOutOfRangeException)
			{
				iq.Error = e.Message;
			}
			return iq;
		});
		return [.. await Task.WhenAll(tasks)];
	}

	// ---- quoteSummary needs Yahoo's consent cookie and a "crumb"; obtained the normal way, best effort --------------
	static string? _crumb;
	static DateTimeOffset _crumbAt;
	static readonly SemaphoreSlim CrumbLock = new(1, 1);

	static async Task<string?> CrumbAsync(CancellationToken ct)
	{
		await CrumbLock.WaitAsync(ct);
		try
		{
			if (_crumb is not null && DateTimeOffset.UtcNow - _crumbAt < TimeSpan.FromHours(6))
				return _crumb;
			try { using var _ = await Http.Client.GetAsync("https://fc.yahoo.com", ct); } catch (HttpRequestException) { }
			var crumb = await Http.GetStringAsync("https://query1.finance.yahoo.com/v1/test/getcrumb", ct);
			if (string.IsNullOrWhiteSpace(crumb) || crumb.Contains(' ') || crumb.Length > 40)
				return null;
			_crumb = crumb.Trim();
			_crumbAt = DateTimeOffset.UtcNow;
			return _crumb;
		}
		catch (HttpRequestException) { return null; }
		finally { CrumbLock.Release(); }
	}

	static async Task<JsonNode?> SummaryAsync(string symbol, string modules, CancellationToken ct)
	{
		var crumb = await CrumbAsync(ct);
		if (crumb is null)
			return null;
		var url = $"https://query2.finance.yahoo.com/v10/finance/quoteSummary/{Uri.EscapeDataString(symbol)}?modules={modules}&crumb={Uri.EscapeDataString(crumb)}";
		return (await Http.GetJsonAsync(url, ct))?["quoteSummary"]?["result"]?[0];
	}

	static double? Raw(JsonNode? n) => D(n?["raw"]);

	public static async Task<Fundamentals> FundamentalsAsync(string symbol, CancellationToken ct = default)
	{
		var f = new Fundamentals { Symbol = symbol, Source = "Yahoo Finance", SourceUrl = Page(symbol) + "/financials" };
		try
		{
			var r = await SummaryAsync(symbol, "summaryDetail,defaultKeyStatistics,financialData,incomeStatementHistoryQuarterly,price", ct);
			if (r is null)
			{
				f.Error = "Yahoo Finance không cho phép lấy chỉ số tài chính lúc này";
				return f;
			}
			var today = VnTime.Today;
			void Add(string name, double? v) { if (v is { } x) f.Ratios.Add(new Ratio(name, x, today)); }
			Add("Vốn hóa", Raw(r["price"]?["marketCap"]) ?? Raw(r["summaryDetail"]?["marketCap"]));
			Add("P/E", Raw(r["summaryDetail"]?["trailingPE"]));
			Add("P/E dự phóng", Raw(r["summaryDetail"]?["forwardPE"]));
			Add("P/B", Raw(r["defaultKeyStatistics"]?["priceToBook"]));
			Add("ROE", Raw(r["financialData"]?["returnOnEquity"]));
			Add("Tỷ suất cổ tức", Raw(r["summaryDetail"]?["dividendYield"]));
			Add("Beta", Raw(r["summaryDetail"]?["beta"]));
			foreach (var s in (r["incomeStatementHistoryQuarterly"]?["incomeStatementHistory"]?.AsArray() ?? []).Take(5))
			{
				if (!DateOnly.TryParse(s?["endDate"]?["fmt"]?.ToString(), CultureInfo.InvariantCulture, out var period))
					continue;
				f.Quarters.Add(new QuarterResult { Period = period, Revenue = Raw(s!["totalRevenue"]), NetIncome = Raw(s["netIncome"]) });
			}
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException)
		{
			f.Error = e.Message;
		}
		return f;
	}

	public static async Task<List<StockEvent>> EventsAsync(string symbol, int daysAhead = 45, CancellationToken ct = default)
	{
		var list = new List<StockEvent>();
		try
		{
			var r = await SummaryAsync(symbol, "calendarEvents", ct);
			var cal = r?["calendarEvents"];
			if (cal is null)
				return list;
			var today = VnTime.Today;
			void Add(JsonNode? n, string title)
			{
				if (D(n?["raw"]) is { } t)
				{
					var d = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds((long)t).UtcDateTime);
					if (d >= today && d <= today.AddDays(daysAhead))
						list.Add(new StockEvent(symbol, d, title, "Yahoo Finance", Page(symbol)));
				}
			}
			foreach (var e in cal["earnings"]?["earningsDate"]?.AsArray() ?? [])
				Add(e, "Công bố kết quả kinh doanh");
			Add(cal["exDividendDate"], "Ngày GDKHQ cổ tức");
			Add(cal["dividendDate"], "Ngày trả cổ tức");
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { }
		return list;
	}

	public static async Task<List<NewsItem>> NewsAsync(string symbol, string company, CancellationToken ct = default)
	{
		var list = new List<NewsItem>();
		try
		{
			var j = await Http.GetJsonAsync($"https://query2.finance.yahoo.com/v1/finance/search?q={Uri.EscapeDataString(symbol)}&newsCount=10&quotesCount=0", ct);
			var firstWord = company.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? symbol;
			foreach (var n in j?["news"]?.AsArray() ?? [])
			{
				var title = n?["title"]?.ToString();
				var link = n?["link"]?.ToString();
				if (title is null || link is null)
					continue;
				var related = n!["relatedTickers"]?.AsArray().Select(x => x?.ToString()).ToList() ?? [];
				// Yahoo's search also returns general market news: keep items that are about this company.
				if (!related.Contains(symbol) && !title.Contains(symbol, StringComparison.OrdinalIgnoreCase)
					&& !title.Contains(firstWord, StringComparison.OrdinalIgnoreCase))
					continue;
				list.Add(new NewsItem
				{
					Title = title, Url = link, Source = n["publisher"]?.ToString() ?? "Yahoo Finance",
					Published = D(n["providerPublishTime"]) is { } t ? DateTimeOffset.FromUnixTimeSeconds((long)t) : null,
					Symbols = [symbol],
				});
			}
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { }
		return list;
	}
}
