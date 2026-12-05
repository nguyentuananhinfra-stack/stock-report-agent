using System.Globalization;
using System.Text.Json.Nodes;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.Core.Data;

/// <summary>Vietnamese market (HOSE, HNX, UPCoM): VNDirect finfo for daily data, SSI iBoard for the in-session board.</summary>
public static class VnMarket
{
	const string Vnd = "https://api-finfo.vndirect.com.vn/v4";
	const string Ssi = "https://iboard-query.ssi.com.vn";
	public static string Page(string symbol) => $"https://dstock.vndirect.com.vn/tong-quan/{symbol}";

	static readonly Dictionary<string, string> IndexNames = new()
	{
		["VNINDEX"] = "VN-Index", ["VN30"] = "VN30", ["HNX"] = "HNX-Index", ["UPCOM"] = "UPCoM-Index",
	};

	static string Q(string s) => Uri.EscapeDataString(s);
	static double? D(JsonNode? n) => n is null ? null : n.GetValueKind() == System.Text.Json.JsonValueKind.Number ? n.GetValue<double>() : double.TryParse(n.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : null;
	static DateOnly? Day(JsonNode? n) => DateOnly.TryParse(n?.ToString(), CultureInfo.InvariantCulture, out var d) ? d : null;

	public static async Task<(string Name, string Exchange)?> LookupAsync(string symbol, CancellationToken ct = default)
	{
		try
		{
			var data = (await Http.GetJsonAsync($"{Vnd}/stocks?q=code:{Q(symbol)}", ct))?["data"]?.AsArray();
			var s = data?.FirstOrDefault();
			if (s is null || (s["status"]?.ToString() ?? "listed") != "listed")
				return null;
			var type = s["type"]?.ToString() ?? "STOCK";
			if (type is not ("STOCK" or "ETF" or "IFC"))
				return null;
			return (s["companyName"]?.ToString()?.Trim() ?? "", s["floor"]?.ToString() ?? "");
		}
		catch (HttpRequestException) { return null; }
	}

	public static async Task<Quote> QuoteAsync(string symbol, CancellationToken ct = default)
	{
		var q = new Quote { Symbol = symbol, Market = Market.VN, Currency = "VND", Source = "VNDirect", SourceUrl = Page(symbol) };
		try
		{
			var info = await LookupAsync(symbol, ct);
			if (info is { } i)
			{
				q.Name = i.Name;
				q.Exchange = i.Exchange;
			}
			var rows = (await Http.GetJsonAsync($"{Vnd}/stock_prices?sort=date&q=code:{Q(symbol)}&size=60", ct))?["data"]?.AsArray() ?? [];
			q.History = rows.Select(r => new Bar(Day(r!["date"]) ?? default, D(r["adOpen"]) ?? 0, D(r["adHigh"]) ?? 0, D(r["adLow"]) ?? 0, D(r["adClose"]) ?? 0, D(r["nmVolume"]) ?? 0))
				.OrderBy(b => b.Date).ToList();
			if (rows.FirstOrDefault() is { } last)
			{
				// VNDirect prices are in thousand VND.
				q.Price = D(last["close"]) * 1000;
				q.Change = D(last["change"]) * 1000;
				q.PctChange = D(last["pctChange"]);
				q.Volume = D(last["nmVolume"]);
				q.Value = D(last["nmValue"]);
				q.SessionDate = Day(last["date"]);
				if (q.SessionDate is { } sd && TimeSpan.TryParse(last["time"]?.ToString(), CultureInfo.InvariantCulture, out var tod))
					q.AsOf = new DateTimeOffset(sd.ToDateTime(TimeOnly.FromTimeSpan(tod)), VnTime.Zone.BaseUtcOffset);
				q.Kind = PriceKind.Close;
			}
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or FormatException)
		{
			q.Error = "VNDirect: " + e.Message;
		}

		// During the session the SSI board is fresher than VNDirect's end-of-day row.
		try
		{
			var d = (await Http.GetJsonAsync($"{Ssi}/stock/{Q(symbol)}", ct))?["data"];
			if (d is not null)
			{
				var today = VnTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
				if (D(d["matchedPrice"]) is > 0 && d["tradingDate"]?.ToString() == today && VnTime.VnSessionOpen())
				{
					q.Price = D(d["matchedPrice"]);
					q.Change = D(d["priceChange"]);
					q.PctChange = D(d["priceChangePercent"]);
					q.Volume = D(d["nmTotalTradedQty"]);
					q.Value = D(d["nmTotalTradedValue"]);
					q.Kind = PriceKind.Realtime;
					q.SessionDate = VnTime.Today;
					q.AsOf = VnTime.Now;
					q.Source = "SSI iBoard";
					q.SourceUrl = "https://iboard.ssi.com.vn/";
					q.Error = null;
				}
				if (string.IsNullOrEmpty(q.Name))
					q.Name = d["companyNameVi"]?.ToString() ?? "";
				q.ForeignBuyValue = D(d["buyForeignValue"]);
				q.ForeignSellValue = D(d["sellForeignValue"]);
			}
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException)
		{
			// The board is optional: VNDirect's data is enough outside the session.
		}
		if (q.Price is null && q.Error is null)
			q.Error = "Không có dữ liệu giá";
		return q;
	}

	/// <summary>Daily closes for the chart, in VND (VNDirect stores prices in thousand VND).</summary>
	public static async Task<List<Bar>> HistoryAsync(string symbol, int sessions, CancellationToken ct = default)
	{
		var rows = (await Http.GetJsonAsync($"{Vnd}/stock_prices?sort=date&q=code:{Q(symbol)}&size={sessions}", ct))?["data"]?.AsArray() ?? [];
		return rows.Select(r => new Bar(Day(r!["date"]) ?? default, (D(r["adOpen"]) ?? 0) * 1000, (D(r["adHigh"]) ?? 0) * 1000, (D(r["adLow"]) ?? 0) * 1000, (D(r["adClose"]) ?? 0) * 1000, D(r["nmVolume"]) ?? 0))
			.Where(b => b.Close > 0).OrderBy(b => b.Date).ToList();
	}

	public static async Task<List<IndexQuote>> IndicesAsync(CancellationToken ct = default)
	{
		var tasks = IndexNames.Select(async kv =>
		{
			var iq = new IndexQuote { Code = kv.Key, Name = kv.Value, Source = "VNDirect", SourceUrl = "https://dstock.vndirect.com.vn/", Region = "VN" };
			try
			{
				var rows = (await Http.GetJsonAsync($"{Vnd}/vnmarket_prices?sort=date:desc&q=code:{kv.Key}&size=30", ct))?["data"]?.AsArray() ?? [];
				var r = rows.FirstOrDefault() ?? throw new InvalidOperationException("no data");
				iq.Close = D(r["close"]);
				iq.Change = D(r["change"]);
				iq.PctChange = D(r["pctChange"]);
				iq.SessionDate = Day(r["date"]);
				iq.Advances = (int?)D(r["advances"]);
				iq.Declines = (int?)D(r["declines"]);
				iq.TradedValue = D(r["accumulatedVal"]);
				iq.Spark = rows.Select(x => D(x!["close"]) ?? 0).Reverse().ToList();
			}
			catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException)
			{
				iq.Error = e.Message;
			}
			return iq;
		});
		return [.. await Task.WhenAll(tasks)];
	}

	static readonly (string Code, string Name)[] RatioCodes =
	[
		("MARKETCAP", "Vốn hóa"), ("PRICE_TO_EARNINGS", "P/E"), ("PRICE_TO_BOOK", "P/B"), ("ROAE_TR_AVG5Q", "ROE"),
		("EPS_TR", "EPS (4 quý)"), ("DIVIDEND_YIELD", "Tỷ suất cổ tức"), ("BETA", "Beta"),
	];

	public static async Task<Fundamentals> FundamentalsAsync(string symbol, CancellationToken ct = default)
	{
		var f = new Fundamentals { Symbol = symbol, Source = "VNDirect", SourceUrl = Page(symbol) };
		var since = VnTime.Today.AddDays(-400).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		try
		{
			var codes = string.Join(',', RatioCodes.Select(r => r.Code));
			var rows = (await Http.GetJsonAsync($"{Vnd}/ratios/latest?order=reportDate&filter=ratioCode:{codes}&where=code:{Q(symbol)}~reportDate:gt:{since}&fields=ratioCode,value,reportDate", ct))?["data"]?.AsArray() ?? [];
			foreach (var r in rows)
			{
				var name = RatioCodes.FirstOrDefault(x => x.Code == r!["ratioCode"]?.ToString()).Name;
				if (name is not null && D(r!["value"]) is { } v && Day(r["reportDate"]) is { } d)
					f.Ratios.Add(new Ratio(name, v, d));
			}
			// Income statement (modelType 2): 21001 net revenue, 23000 parent net income, 23001 basic EPS.
			var st = (await Http.GetJsonAsync($"{Vnd}/financial_statements?q=code:{Q(symbol)}~reportType:QUARTER~modelType:2~itemCode:21001,23000,23001&sort=fiscalDate:desc&size=40", ct))?["data"]?.AsArray() ?? [];
			foreach (var g in st.GroupBy(r => r!["fiscalDate"]?.ToString()).OrderByDescending(g => g.Key).Take(5))
			{
				var qr = new QuarterResult { Period = Day(g.First()!["fiscalDate"]) ?? default };
				foreach (var r in g)
				{
					var v = D(r!["numericValue"]);
					switch ((int)(D(r["itemCode"]) ?? 0))
					{
						case 21001: qr.Revenue = v; break;
						case 23000: qr.NetIncome = v; break;
						case 23001: qr.Eps = v is 0 ? null : v; break;
					}
				}
				f.Quarters.Add(qr);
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
		var today = VnTime.Today;
		var list = new List<StockEvent>();
		try
		{
			var rows = (await Http.GetJsonAsync($"{Vnd}/events?q=code:{Q(symbol)}~locale:VN~effectiveDate:gte:{today:yyyy-MM-dd}&sort=effectiveDate:asc&size=20", ct))?["data"]?.AsArray() ?? [];
			foreach (var r in rows)
			{
				var d = Day(r!["effectiveDate"]) ?? Day(r["registerStartDate"]);
				if (d is null || d > today.AddDays(daysAhead))
					continue;
				var title = r["typeDesc"]?.ToString() ?? r["type"]?.ToString() ?? "Sự kiện";
				if (!string.IsNullOrWhiteSpace(r["note"]?.ToString()))
					title += " — " + r["note"];
				list.Add(new StockEvent(symbol, d.Value, title, "VNDirect", Page(symbol)));
			}
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { }
		return list;
	}
}
