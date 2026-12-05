using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.Core.Data;

/// <summary>News from public RSS feeds. Each item keeps its source and link so the reader can check it.</summary>
public static partial class NewsService
{
	static readonly (string Name, string Url)[] VnFeeds =
	[
		("CafeF – Chứng khoán", "https://cafef.vn/thi-truong-chung-khoan.rss"),
		("CafeF – Vĩ mô", "https://cafef.vn/vi-mo-dau-tu.rss"),
		("VnExpress – Kinh doanh", "https://vnexpress.net/rss/kinh-doanh.rss"),
		("Vietstock – Chứng khoán", "https://vietstock.vn/830/chung-khoan/co-phieu.rss"),
	];
	static readonly string[] VnMacroQueries = ["chứng khoán VN-Index", "lãi suất tỷ giá ngân hàng nhà nước", "kinh tế vĩ mô Việt Nam"];
	static readonly string[] UsMacroQueries = ["stock market Fed", "Wall Street stocks"];

	static string Clean(string? s) => Ws().Replace(WebUtility.HtmlDecode(Tags().Replace(s ?? "", " ")), " ").Trim();

	internal static List<NewsItem> ParseRss(string xml, string? sourceName = null)
	{
		var list = new List<NewsItem>();
		XDocument doc;
		try { doc = XDocument.Parse(xml); }
		catch (System.Xml.XmlException) { return list; }
		var feedTitle = doc.Root?.Element("channel")?.Element("title")?.Value ?? "";
		foreach (var it in doc.Descendants("item"))
		{
			var title = Clean(it.Element("title")?.Value);
			var link = it.Element("link")?.Value?.Trim();
			if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(link))
				continue;
			var src = sourceName ?? it.Element("source")?.Value ?? feedTitle;
			// Google News appends " - Source" to titles.
			if (!string.IsNullOrEmpty(src) && title.EndsWith(" - " + src, StringComparison.Ordinal))
				title = title[..^(src.Length + 3)];
			DateTimeOffset? pub = DateTimeOffset.TryParse(it.Element("pubDate")?.Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var p) ? p : null;
			pub ??= TryRfc822(it.Element("pubDate")?.Value);
			list.Add(new NewsItem { Title = title, Url = link, Source = src, Published = pub, Summary = Truncate(Clean(it.Element("description")?.Value), 300) });
		}
		return list;
	}

	static DateTimeOffset? TryRfc822(string? s)
	{
		if (s is null) return null;
		// e.g. "Fri, 04 Dec 2026 05:19:01 +0700" or "GMT"
		var formats = new[] { "ddd, dd MMM yyyy HH:mm:ss zzz", "ddd, dd MMM yyyy HH:mm:ss 'GMT'", "ddd, d MMM yyyy HH:mm:ss zzz" };
		var t = s.Trim().Replace("+0700", "+07:00").Replace("+0000", "+00:00");
		return DateTimeOffset.TryParseExact(t, formats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d : null;
	}

	static string Truncate(string s, int n) => s.Length <= n ? s : s[..n];

	static async Task<List<NewsItem>> FeedAsync(string url, string? name, CancellationToken ct)
	{
		try { return ParseRss(await Http.GetStringAsync(url, ct), name); }
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return []; }
	}

	public static Task<List<NewsItem>> GoogleNewsAsync(string query, bool vietnamese, CancellationToken ct = default)
	{
		var region = vietnamese ? "hl=vi&gl=VN&ceid=VN:vi" : "hl=en-US&gl=US&ceid=US:en";
		return FeedAsync($"https://news.google.com/rss/search?q={Uri.EscapeDataString(query)}&{region}", null, ct);
	}

	static List<NewsItem> Recent(IEnumerable<NewsItem> items, int days)
	{
		var cutoff = DateTimeOffset.UtcNow.AddDays(-days);
		return items.Where(i => i.Published >= cutoff).OrderByDescending(i => i.Published).ToList();
	}

	public static List<NewsItem> Dedupe(IEnumerable<NewsItem> items)
	{
		var seen = new HashSet<string>();
		var list = new List<NewsItem>();
		foreach (var i in items)
		{
			var key = NonWord().Replace(i.Title.ToLowerInvariant(), "");
			key = key[..Math.Min(70, key.Length)];
			if (!seen.Add(key) | !seen.Add(i.Url))
				continue;
			list.Add(i);
		}
		return list;
	}

	public static async Task<List<NewsItem>> StockNewsAsync(string symbol, Market market, string company, int limit = 5, int maxAgeDays = 3, CancellationToken ct = default)
	{
		List<NewsItem> items;
		if (market == Market.VN)
		{
			var a = GoogleNewsAsync($"cổ phiếu {symbol}", true, ct);
			var b = GoogleNewsAsync($"\"{symbol}\" chứng khoán", true, ct);
			items = [.. await a, .. await b];
			// Google also returns loose matches: keep items that really mention the symbol.
			var pat = new Regex($@"\b{Regex.Escape(symbol)}\b", RegexOptions.IgnoreCase);
			items = items.Where(i => pat.IsMatch(i.Title) || pat.IsMatch(i.Summary)).ToList();
		}
		else
		{
			var a = UsMarket.NewsAsync(symbol, company, ct);
			var b = GoogleNewsAsync($"{symbol} stock {company}".Trim(), false, ct);
			items = [.. await a, .. await b];
		}
		foreach (var i in items)
			i.Symbols = [symbol];
		return Dedupe(Recent(items, maxAgeDays)).Take(limit).ToList();
	}

	public static async Task<List<NewsItem>> MacroNewsAsync(IReadOnlySet<Market> markets, int limit = 24, CancellationToken ct = default)
	{
		var tasks = new List<Task<List<NewsItem>>>();
		if (markets.Count == 0 || markets.Contains(Market.VN))
		{
			// Market-focused searches first, broad business feeds after.
			tasks.AddRange(VnMacroQueries.Select(q => GoogleNewsAsync(q, true, ct)));
			tasks.AddRange(VnFeeds.Select(f => FeedAsync(f.Url, f.Name, ct)));
		}
		if (markets.Contains(Market.US))
			tasks.AddRange(UsMacroQueries.Select(q => GoogleNewsAsync(q, false, ct)));
		var results = await Task.WhenAll(tasks);
		var cutoff = DateTimeOffset.UtcNow.AddDays(-2);
		var ordered = results.SelectMany(r => r.Take(8)).Where(i => i.Published >= cutoff);
		return Dedupe(ordered).Take(limit).ToList();
	}

	[GeneratedRegex("<[^>]+>")] private static partial Regex Tags();
	[GeneratedRegex(@"\s+")] private static partial Regex Ws();
	[GeneratedRegex(@"[^\w]")] private static partial Regex NonWord();
}
