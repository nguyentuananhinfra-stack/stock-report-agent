using System.Diagnostics;
using StockReport.Core.AI;
using StockReport.Core.Analysis;
using StockReport.Core.Data;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.Core.Reports;

/// <summary>Builds reports on this device: every request goes from the device straight to the sources and models.</summary>
public sealed class ReportEngine(ModelRouter router, int newsPerStock = 5, int newsMaxAgeDays = 3)
{
	readonly Analyst _analyst = new(router);
	public ModelRouter Router => router;

	public async Task<StockSnapshot> SnapshotAsync(WatchItem item, bool withFundamentals = false, int? newsLimit = null, int? newsDays = null, CancellationToken ct = default)
	{
		var quote = await MarketService.QuoteAsync(item, ct);
		var news = NewsService.StockNewsAsync(item.Symbol, item.Market, quote.Name is { Length: > 0 } n ? n : item.Name, newsLimit ?? newsPerStock, newsDays ?? newsMaxAgeDays, ct);
		var events = MarketService.EventsAsync(item, ct);
		var fund = withFundamentals ? MarketService.FundamentalsAsync(item, ct) : Task.FromResult<Fundamentals>(null!);
		await Task.WhenAll(news, events, fund);
		return new StockSnapshot
		{
			Item = item, Quote = quote,
			Tech = quote.History.Count > 0 ? TechnicalAnalysis.Compute(quote.History, quote.Price, quote.Volume) : new Technicals(),
			News = news.Result, Events = events.Result, Fundamentals = withFundamentals ? fund.Result : null,
		};
	}

	public async Task<DailyReport> BuildDailyAsync(IReadOnlyList<WatchItem> items, IProgress<string>? progress = null, CancellationToken ct = default)
	{
		var sw = Stopwatch.StartNew();
		var report = new DailyReport { Date = VnTime.Today, CreatedAt = VnTime.Now };
		var markets = items.Select(i => i.Market).ToHashSet();
		if (markets.Count == 0) markets.Add(Market.VN);

		progress?.Report("Đang lấy chỉ số thị trường và tin vĩ mô…");
		using var gate = new SemaphoreSlim(4);
		async Task<StockSnapshot> One(WatchItem i)
		{
			await gate.WaitAsync(ct);
			try
			{
				progress?.Report($"Đang thu thập {i.Symbol}…");
				return await SnapshotAsync(i, ct: ct);
			}
			finally { gate.Release(); }
		}
		var stocksTask = Task.WhenAll(items.Select(One));
		var vnTask = VnMarket.IndicesAsync(ct);
		var glTask = UsMarket.IndicesAsync(ct);
		var macroTask = NewsService.MacroNewsAsync(markets, ct: ct);
		await Task.WhenAll(stocksTask, vnTask, glTask, macroTask);
		report.Stocks = [.. stocksTask.Result];
		report.VnIndices = vnTask.Result;
		report.GlobalIndices = glTask.Result;
		report.MacroNews = macroTask.Result;

		// Short ids the AI cites; links are attached by code from these ids.
		for (int k = 0; k < report.MacroNews.Count; k++)
			report.MacroNews[k].Id = $"M{k + 1}";
		var n = 0;
		foreach (var s in report.Stocks)
			foreach (var item in s.News)
				item.Id = $"N{++n}";

		foreach (var s in report.Stocks.Where(s => s.Quote.Error is not null && s.Quote.Price is null))
			report.Warnings.Add($"Không thu thập được dữ liệu giá {s.Quote.Symbol}: {s.Quote.Error}");
		if (report.VnIndices.All(i => i.Error is not null))
			report.Warnings.Add("Không lấy được chỉ số thị trường Việt Nam.");

		progress?.Report("AI đang đánh giá tin tức từng mã…");
		var (newsAi, newsModels) = await _analyst.AnalyzeNewsAsync(report.Stocks, ct);
		foreach (var s in report.Stocks)
			s.NewsAnalysis = newsAi.GetValueOrDefault(s.Quote.Symbol);

		progress?.Report("AI đang viết phần phân tích tổng hợp…");
		var (analysis, model) = await _analyst.AnalyzeMarketAsync(report, ct);
		report.Analysis = analysis;
		if (analysis is null)
			report.Warnings.Add("Không có phân tích AI: tất cả model miễn phí đều không phản hồi. Số liệu và tin tức vẫn do ứng dụng thu thập trực tiếp từ nguồn.");
		report.ModelsUsed = [.. newsModels.Distinct(), .. model is null ? Array.Empty<string>() : [model]];
		report.Duration = sw.Elapsed;
		progress?.Report("Hoàn tất");
		return report;
	}

	public async Task<CompanyResearch> ResearchAsync(WatchItem item, IProgress<string>? progress = null, CancellationToken ct = default)
	{
		progress?.Report($"Đang thu thập dữ liệu {item.Symbol}…");
		// Research looks further back than the daily report.
		var snap = await SnapshotAsync(item, withFundamentals: true, newsLimit: 12, newsDays: 14, ct: ct);
		for (int k = 0; k < snap.News.Count; k++)
			snap.News[k].Id = $"N{k + 1}";
		var res = new CompanyResearch { Snapshot = snap };
		progress?.Report("AI đang nghiên cứu doanh nghiệp…");
		await _analyst.ResearchAsync(res, ct);
		return res;
	}
}
