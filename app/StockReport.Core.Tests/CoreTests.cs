using System.Text.Json;
using StockReport.Core.AI;
using StockReport.Core.Analysis;
using StockReport.Core.Data;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;
using StockReport.Core.Reports;
using StockReport.Core.Storage;
using Xunit.Abstractions;

namespace StockReport.Core.Tests;

public class OfflineTests
{
	[Fact]
	public void Parses_symbols_and_markets()
	{
		Assert.Equal(("FPT", (Market?)null), MarketService.Parse("fpt"));
		Assert.Equal(("AAPL", (Market?)Market.US), MarketService.Parse("AAPL:us"));
		Assert.Equal(("^GSPC", (Market?)Market.US), MarketService.Parse("^GSPC"));
		Assert.Throws<ArgumentException>(() => MarketService.Parse("not a symbol!"));
	}

	[Fact]
	public void Keyless_filter_follows_BeanBot_and_drops_non_chat_and_tiny_models()
	{
		Assert.True(ModelCatalog.Usable("(:free|/free)$", null, "nvidia/nemotron-3-ultra-550b-a55b:free"));
		Assert.False(ModelCatalog.Usable("(:free|/free)$", null, "anthropic/claude:paid"));
		Assert.False(ModelCatalog.Usable("(:free|/free)$", null, "liquid/lfm-3-1.7b:free"));
		Assert.False(ModelCatalog.Usable(null, null, "bge-m3"));
	}

	[Fact]
	public void Guards_drop_made_up_figures_dates_and_ids()
	{
		var g = new Guards("""{"price":46800,"pct":2.63,"session":"2026-12-04"}""", ["N1"], ["FPT"]);
		Assert.Equal("Phiên 4/12 tăng 2,63%. Giá 46.800 đồng.", g.Text("Phiên 4/12 tăng 2,63%. Lãi 999 tỷ. Ngày 20/10 có tin. Giá 46.800 đồng."));
		Assert.Equal("tích cực nhờ khối ngoại.", g.Text("Tin N1 tích cực (N1, N9) nhờ khối ngoại."));
		Assert.Equal(["N1"], g.KnownIds(["N1", "N9"]));
		Assert.False(g.KnownSymbol("XXX"));
	}

	[Theory]
	[InlineData("```json\n{\"a\": 1}\n```", "{\"a\":1}")]
	[InlineData("Here you go: {\"a\": [1, 2], \"b\": \"x\"} thanks", "{\"a\":[1,2],\"b\":\"x\"}")]
	[InlineData("{\"a\": [{\"x\": 1} {\"x\": 2}]}", "{\"a\":[{\"x\":1},{\"x\":2}]}")]
	[InlineData("{\"a\": \"one\" \"b\": \"two\"}", "{\"a\":\"one\",\"b\":\"two\"}")]
	[InlineData("{\"a\": [1, 2,], }", "{\"a\":[1,2]}")]
	[InlineData("{\"a\": {\"t\": \"done\"}, \"b\": [\"x\", \"cut off her", "{\"a\":{\"t\":\"done\"},\"b\":[\"x\"]}")]
	public void Repairs_free_model_json(string input, string expected) =>
		Assert.Equal(expected, JsonRepair.Parse(input).ToJsonString());

	[Fact]
	public void Technicals_flag_volume_spike_and_trend()
	{
		var bars = Enumerable.Range(0, 60).Select(i => new Bar(new DateOnly(2026, 9, 1).AddDays(i), 10, 10, 10, 10 + i * 0.1, 1000)).ToList();
		bars[^1] = bars[^1] with { Volume = 5000 };
		var t = TechnicalAnalysis.Compute(bars);
		Assert.True(t.VolRatio > 4);
		Assert.Contains(t.Anomalies, a => a.Contains("Khối lượng"));
		Assert.StartsWith("Tăng", t.Trend);
	}

	[Fact]
	public void Rss_parser_strips_google_suffix_and_reads_dates()
	{
		const string xml = """
			<rss><channel><title>Google News</title>
			<item><title>Khối ngoại gom FPT - Báo A</title><link>https://example.com/a</link><source>Báo A</source>
			<pubDate>Fri, 04 Dec 2026 05:19:01 GMT</pubDate><description>&lt;b&gt;FPT&lt;/b&gt; tăng</description></item>
			</channel></rss>
			""";
		var items = NewsService.ParseRss(xml);
		Assert.Single(items);
		Assert.Equal("Khối ngoại gom FPT", items[0].Title);
		Assert.Equal("Báo A", items[0].Source);
		Assert.Equal(new DateTimeOffset(2026, 12, 4, 5, 19, 1, TimeSpan.Zero), items[0].Published);
		Assert.Equal("FPT tăng", items[0].Summary);
	}

	[Fact]
	public void Vietnamese_number_formatting()
	{
		Assert.Equal("46.800", Fmt.Num(46800));
		Assert.Equal("+2,63%", Fmt.Pct(2.6316));
		Assert.Equal("88,25 nghìn tỷ", Fmt.Big(88.252e12));
		Assert.Equal("3.35T", Fmt.Big(3.35e12, Market.US));
	}

	[Fact]
	public async Task Store_round_trips_watchlist_and_reports()
	{
		var dir = Path.Combine(Path.GetTempPath(), "srtest-" + Guid.NewGuid());
		var store = new LocalStore(dir);
		await store.SaveWatchlistAsync([new WatchItem { Symbol = "FPT", Market = Market.VN, Group = "Công nghệ" }]);
		Assert.Equal("Công nghệ", (await store.WatchlistAsync()).Single().Group);
		var r = new DailyReport { Date = new DateOnly(2026, 12, 4), CreatedAt = DateTimeOffset.Now };
		await store.SaveReportAsync(r);
		Assert.True(store.HasReportFor(new DateOnly(2026, 12, 4)));
		Assert.NotNull(await store.LoadReportAsync(store.ListReports()[0].File));
	}
}

/// <summary>Real network: run with RUN_LIVE=1 dotnet test --filter Category=Live</summary>
[Trait("Category", "Live")]
public class LiveTests(ITestOutputHelper output)
{
	static bool Live => Environment.GetEnvironmentVariable("RUN_LIVE") == "1";

	[Fact]
	public async Task Builds_a_full_report_on_this_device()
	{
		if (!Live) return;
		var dir = Path.Combine(Path.GetTempPath(), "srlive");
		var engine = new ReportEngine(new ModelRouter(dir));
		var items = new List<WatchItem>();
		foreach (var s in new[] { "FPT", "HPG", "NVDA" })
			items.Add(await MarketService.ResolveAsync(s));
		var progress = new Progress<string>(m => output.WriteLine("… " + m));
		var r = await engine.BuildDailyAsync(items, progress);
		output.WriteLine($"took {r.Duration.TotalSeconds:0}s, models: {string.Join(", ", r.ModelsUsed)}");
		foreach (var i in r.VnIndices.Concat(r.GlobalIndices))
			output.WriteLine($"{i.Name}: {Fmt.Num(i.Close, 2)} {Fmt.Pct(i.PctChange)} {i.Error}");
		foreach (var s in r.Stocks)
		{
			output.WriteLine($"{s.Quote.Symbol} {s.Quote.Name} {Fmt.Price(s.Quote)} {Fmt.Pct(s.Quote.PctChange)} {Fmt.Freshness(s.Quote.Kind, s.Quote.SessionDate, s.Quote.AsOf)} news={s.News.Count} ai={s.NewsAnalysis?.Summary}");
		}
		output.WriteLine("Overview: " + r.Analysis?.Overview?.Text);
		output.WriteLine("Outlook: " + r.Analysis?.Outlook);
		foreach (var w in r.Warnings) output.WriteLine("WARN " + w);
		File.WriteAllText(Path.Combine(dir, "last-report.json"), JsonSerializer.Serialize(r, LocalStore.Json));
		Assert.Equal(3, r.Stocks.Count);
		Assert.All(r.Stocks, s => Assert.NotNull(s.Quote.Price));
		var logos = new LogoService(Path.Combine(dir, "logos"));
		Assert.NotNull(await logos.GetAsync("FPT", Market.VN));
		Assert.NotNull(await logos.GetAsync("NVDA", Market.US));
	}

	[Fact]
	public async Task Researches_a_company()
	{
		if (!Live) return;
		var engine = new ReportEngine(new ModelRouter(Path.Combine(Path.GetTempPath(), "srlive")));
		var res = await engine.ResearchAsync(await MarketService.ResolveAsync("AAPL"));
		output.WriteLine($"{res.Snapshot.Quote.Name} {Fmt.Price(res.Snapshot.Quote)} ratios={res.Snapshot.Fundamentals?.Ratios.Count} err={res.Snapshot.Fundamentals?.Error}");
		output.WriteLine("Summary: " + res.Summary + " | model " + res.Model + " | " + res.Error);
		Assert.NotNull(res.Snapshot.Quote.Price);
	}
}
