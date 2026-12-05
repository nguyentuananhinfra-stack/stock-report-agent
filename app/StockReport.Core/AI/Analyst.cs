using System.Text.Json;
using System.Text.Json.Nodes;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.Core.AI;

/// <summary>AI steps. The AI only reads data gathered by code and cites news by id; links are attached by code.</summary>
public sealed class Analyst(ModelRouter router)
{
	const string Rules = """
		Quy tắc bắt buộc:
		- Chỉ dùng dữ liệu trong phần INPUT. Không bịa số liệu, tin tức, sự kiện hay báo cáo tài chính.
		- Không viết số liệu nào không có trong INPUT. Nếu thiếu dữ liệu, ghi rõ "chưa đủ dữ liệu".
		- Mỗi nhận xét dựa trên tin tức phải ghi id của tin (ví dụ N3, M2) trong trường "ids", không viết id trong câu văn.
		- Phân biệt: fact = sự kiện/số liệu đã xảy ra; opinion = nhận định của người viết; forecast = dự báo.
		- Không khuyến nghị mua/bán. Viết tiếng Việt chuẩn, ngắn gọn, trung lập.
		- Chỉ trả về JSON hợp lệ đúng cấu trúc yêu cầu, không thêm chữ nào khác.
		""";

	const string NewsSchema = """
		{"stocks":[{"symbol":"MÃ","sentiment":"positive|negative|mixed|neutral|no_news","summary":"1-2 câu tóm tắt tác động của tin tới mã này",
		 "news":[{"id":"N1","impact":"positive|negative|neutral","kind":"fact|opinion|forecast","note":"vì sao, tối đa 25 từ"}]}]}
		""";

	const string AnalysisSchema = """
		{"market_overview":{"text":"3-4 câu về tình hình chung","ids":["M1"]},
		 "macro_events":[{"text":"sự kiện kinh tế đáng chú ý","ids":["M2"]}],
		 "positive":[{"symbol":"MÃ","text":"...","ids":["N1"]}],
		 "negative":[{"symbol":"MÃ","text":"...","ids":["N2"]}],
		 "unusual":[{"symbol":"MÃ","text":"chỉ dựa trên anomalies/technicals"}],
		 "opportunities":[{"text":"...","ids":[]}],
		 "risks":[{"text":"...","ids":[]}],
		 "short_term_outlook":"2-4 câu nhận định xu hướng ngắn hạn, nêu rõ là nhận định",
		 "upcoming":[{"text":"sự kiện sắp tới / thông tin cần theo dõi phiên tới","ids":[]}],
		 "key_takeaways":["điểm quan trọng nhất trong ngày"],
		 "watch_symbols":[{"symbol":"MÃ","text":"vì sao cần chú ý"}],
		 "watch_risks":["rủi ro cần quan sát"]}
		""";

	const string ResearchSchema = """
		{"summary":"3-5 câu tổng quan doanh nghiệp và tình hình gần đây",
		 "news":[{"id":"N1","impact":"positive|negative|neutral","kind":"fact|opinion|forecast","note":"..."}],
		 "financials":"nhận xét về kết quả kinh doanh/định giá, chỉ từ số liệu INPUT",
		 "positives":[{"text":"...","ids":[]}], "negatives":[{"text":"...","ids":[]}],
		 "watch":["điều cần theo dõi tiếp"], "outlook":"nhận định ngắn hạn, nêu rõ là nhận định"}
		""";

	static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

	// ---- payloads -----------------------------------------------------------------------------------------------------
	static double? R(double? v, int d = 2) => v is null ? null : Math.Round(v.Value, d);

	public static object NewsPayload(IEnumerable<NewsItem> items) => items.Select(n => new
	{
		id = n.Id, title = n.Title, source = n.Source,
		published = n.Published is { } p ? TimeZoneInfo.ConvertTime(p, VnTime.Zone).ToString("yyyy-MM-dd HH:mm") : "",
		summary = n.Summary.Length > 240 ? n.Summary[..240] : n.Summary,
	}).ToList();

	public static object StockPayload(StockSnapshot s) => new
	{
		symbol = s.Quote.Symbol, market = s.Quote.Market.ToString(), name = s.Quote.Name, group = s.Item.Group,
		price = R(s.Quote.Price), pct_change = R(s.Quote.PctChange), volume = R(s.Quote.Volume, 0),
		price_kind = s.Quote.Kind.ToString(), session_date = s.Quote.SessionDate?.ToString("yyyy-MM-dd"),
		stale = Fmt.IsStale(s.Quote.SessionDate), data_error = s.Quote.Error,
		technicals = new
		{
			pct_5d = R(s.Tech.Pct5d), pct_20d = R(s.Tech.Pct20d), ma20 = R(s.Tech.Ma20), ma50 = R(s.Tech.Ma50),
			rsi14 = R(s.Tech.Rsi14, 1), vol_vs_avg20 = R(s.Tech.VolRatio), trend = s.Tech.Trend, anomalies = s.Tech.Anomalies,
		},
		events = s.Events.Select(e => new { date = e.Date.ToString("yyyy-MM-dd"), title = e.Title }),
		news = NewsPayload(s.News),
		news_assessment = s.NewsAnalysis is null ? null : new { sentiment = s.NewsAnalysis.Sentiment.ToString(), summary = s.NewsAnalysis.Summary },
	};

	static Func<string, JsonObject> Require(params string[] keys) => text =>
	{
		var n = JsonRepair.Parse(text) as JsonObject ?? throw new FormatException("answer is not a JSON object");
		foreach (var k in keys)
			if (n[k] is null)
				throw new KeyNotFoundException($"missing \"{k}\"");
		return n;
	};

	// ---- parsing with guards ------------------------------------------------------------------------------------------
	static Impact ParseImpact(string? s) => s?.ToLowerInvariant() switch
	{
		"positive" => Impact.Positive, "negative" => Impact.Negative, "neutral" => Impact.Neutral, "mixed" => Impact.Mixed, _ => Impact.Unknown,
	};

	static InfoKind ParseKind(string? s) => s?.ToLowerInvariant() switch
	{
		"fact" => InfoKind.Fact, "opinion" => InfoKind.Opinion, "forecast" => InfoKind.Forecast, _ => InfoKind.Unknown,
	};

	static List<string> Ids(JsonNode? n) => n?["ids"]?.AsArray().Select(x => x?.ToString()).OfType<string>().ToList() ?? [];

	static List<Cited> CitedList(JsonNode? arr, Guards g, bool needsSymbol = false) =>
		(arr as JsonArray ?? []).Select(x =>
		{
			if (x is JsonValue v)
				return new Cited { Text = g.Text(v.ToString()) };
			var sym = x?["symbol"]?.ToString();
			if (needsSymbol && !g.KnownSymbol(sym))
				return null;
			var text = x?["text"]?.ToString() ?? x?["reason"]?.ToString() ?? x?["why"]?.ToString();
			return new Cited { Symbol = g.KnownSymbol(sym) ? sym!.ToUpperInvariant() : null, Text = g.Text(text), Ids = g.KnownIds(Ids(x)) };
		}).OfType<Cited>().Where(c => c.Text.Length > 0).ToList();

	static List<NewsAssessment> Assessments(JsonNode? arr, Guards g) =>
		(arr as JsonArray ?? []).Select(x => new NewsAssessment
		{
			Id = x?["id"]?.ToString() ?? "", Impact = ParseImpact(x?["impact"]?.ToString()), Kind = ParseKind(x?["kind"]?.ToString()),
			Note = g.Text(x?["note"]?.ToString()),
		}).Where(a => g.Ids.Contains(a.Id)).ToList();

	// ---- steps --------------------------------------------------------------------------------------------------------
	public async Task<(Dictionary<string, StockNewsAnalysis> Result, List<string> Models)> AnalyzeNewsAsync(IReadOnlyList<StockSnapshot> stocks, CancellationToken ct = default)
	{
		var result = new Dictionary<string, StockNewsAnalysis>();
		var models = new List<string>();
		using var gate = new SemaphoreSlim(3);
		var groups = stocks.Where(s => s.News.Count > 0).Chunk(4);
		await Task.WhenAll(groups.Select(async group =>
		{
			var payload = JsonSerializer.Serialize(group.Select(s => new
			{
				symbol = s.Quote.Symbol, name = s.Quote.Name, price = R(s.Quote.Price), pct_change = R(s.Quote.PctChange), news = NewsPayload(s.News),
			}), Json);
			var g = new Guards(payload, group.SelectMany(s => s.News.Select(n => n.Id)), group.Select(s => s.Quote.Symbol));
			var user = $"Đánh giá tác động của từng tin tới cổ phiếu tương ứng.\nTrả về JSON dạng:\n{NewsSchema}\n\nINPUT:\n{payload}";
			await gate.WaitAsync(ct);
			try
			{
				var (j, m) = await router.CompleteAsync(AiTask.News, "Bạn là chuyên viên phân tích tin tức chứng khoán, đánh giá tác động của tin tới giá cổ phiếu.\n" + Rules,
					user, Require("stocks"), maxTokens: 3000, ct: ct);
				lock (models) models.Add(m.Key);
				foreach (var s in j["stocks"]?.AsArray() ?? [])
				{
					var sym = s?["symbol"]?.ToString()?.ToUpperInvariant();
					if (!g.KnownSymbol(sym))
						continue;
					lock (result)
						result[sym!] = new StockNewsAnalysis
						{
							Symbol = sym!, Sentiment = ParseImpact(s!["sentiment"]?.ToString()), Summary = g.Text(s["summary"]?.ToString()),
							News = Assessments(s["news"], g),
						};
				}
			}
			catch (AllModelsFailedException) { /* the report says no AI assessment was available */ }
			finally { gate.Release(); }
		}));
		return (result, models);
	}

	public async Task<(MarketAnalysis? Analysis, string? Model)> AnalyzeMarketAsync(DailyReport r, CancellationToken ct = default)
	{
		var ctx = new
		{
			report_date = r.Date.ToString("yyyy-MM-dd"),
			generated_at = r.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
			vn_indices = r.VnIndices.Where(i => i.Error is null).Select(i => new { name = i.Name, close = R(i.Close), change = R(i.Change), pct_change = R(i.PctChange), session_date = i.SessionDate?.ToString("yyyy-MM-dd"), advances = i.Advances, declines = i.Declines }),
			global_indices = r.GlobalIndices.Where(i => i.Error is null).Select(i => new { name = i.Name, close = R(i.Close), pct_change = R(i.PctChange), session_date = i.SessionDate?.ToString("yyyy-MM-dd") }),
			macro_news = NewsPayload(r.MacroNews),
			stocks = r.Stocks.Select(StockPayload),
		};
		var payload = JsonSerializer.Serialize(ctx, Json);
		var g = new Guards(payload, r.AllNews.Select(n => n.Id), r.Stocks.Select(s => s.Quote.Symbol));
		var user = $"Viết phần phân tích cho báo cáo chứng khoán hằng ngày.\nTrả về JSON dạng:\n{AnalysisSchema}\n\nINPUT:\n{payload}";
		try
		{
			var (j, m) = await router.CompleteAsync(AiTask.Analysis, "Bạn là chuyên viên phân tích thị trường chứng khoán, tổng hợp báo cáo cuối ngày.\n" + Rules,
				user, Require("market_overview", "short_term_outlook"), maxTokens: 6000, ct: ct);
			var ov = j["market_overview"];
			var a = new MarketAnalysis
			{
				Overview = ov is JsonValue ? new Cited { Text = g.Text(ov.ToString()) } : new Cited { Text = g.Text(ov?["text"]?.ToString()), Ids = g.KnownIds(Ids(ov)) },
				MacroEvents = CitedList(j["macro_events"], g),
				Positive = CitedList(j["positive"], g, needsSymbol: true),
				Negative = CitedList(j["negative"], g, needsSymbol: true),
				Unusual = CitedList(j["unusual"], g, needsSymbol: true),
				Opportunities = CitedList(j["opportunities"], g),
				Risks = CitedList(j["risks"], g),
				Outlook = g.Text(j["short_term_outlook"]?.ToString()),
				Upcoming = CitedList(j["upcoming"], g),
				KeyTakeaways = (j["key_takeaways"] as JsonArray ?? []).Select(x => g.Text(x?.ToString())).Where(x => x.Length > 0).ToList(),
				WatchSymbols = CitedList(j["watch_symbols"], g, needsSymbol: true),
				WatchRisks = (j["watch_risks"] as JsonArray ?? []).Select(x => g.Text(x?.ToString())).Where(x => x.Length > 0).ToList(),
			};
			return (a, m.Key);
		}
		catch (AllModelsFailedException) { return (null, null); }
	}

	public async Task ResearchAsync(CompanyResearch res, CancellationToken ct = default)
	{
		var s = res.Snapshot;
		var f = s.Fundamentals;
		var unit = s.Quote.Market == Market.VN ? " đồng" : " " + (string.IsNullOrEmpty(s.Quote.Currency) ? "USD" : s.Quote.Currency);
		// Figures go to the AI already written the way the reader sees them, so it quotes them as they are.
		var ratios = f?.Ratios.ToDictionary(r => r.Name, r => (r.Name switch
		{
			"Vốn hóa" => Fmt.Big(r.Value, s.Quote.Market) + unit,
			"ROE" or "Tỷ suất cổ tức" => Fmt.Num(r.Value * 100, 1) + "%",
			_ => Fmt.Num(r.Value, 2),
		}) + $" (ngày {r.AsOf:yyyy-MM-dd})");
		var quarters = f?.Quarters.Select(q => new
		{
			quarter_end = q.Period.ToString("yyyy-MM-dd"),
			revenue = q.Revenue is null ? "không có" : Fmt.Big(q.Revenue, s.Quote.Market) + unit,
			net_income = q.NetIncome is null ? "không có" : Fmt.Big(q.NetIncome, s.Quote.Market) + unit,
			eps = q.Eps is null ? "không có" : Fmt.Num(q.Eps, s.Quote.Market == Market.VN ? 0 : 2),
		});
		var payload = JsonSerializer.Serialize(new { stock = StockPayload(s), fundamentals = new { ratios, quarters } }, Json);
		var g = new Guards(payload, s.News.Select(n => n.Id), [s.Quote.Symbol]);
		var user = $"Nghiên cứu doanh nghiệp {s.Quote.Symbol} và phân tích các tin liên quan.\nTrả về JSON dạng:\n{ResearchSchema}\n\nINPUT:\n{payload}";
		try
		{
			var (j, m) = await router.CompleteAsync(AiTask.Research, "Bạn là chuyên viên nghiên cứu doanh nghiệp niêm yết.\n" + Rules,
				user, Require("summary"), maxTokens: 3500, ct: ct);
			res.Summary = g.Text(j["summary"]?.ToString());
			res.Financials = g.Text(j["financials"]?.ToString());
			res.Positives = CitedList(j["positives"], g);
			res.Negatives = CitedList(j["negatives"], g);
			res.Watch = (j["watch"] as JsonArray ?? []).Select(x => g.Text(x?.ToString())).Where(x => x.Length > 0).ToList();
			res.Outlook = g.Text(j["outlook"]?.ToString());
			s.NewsAnalysis = new StockNewsAnalysis { Symbol = s.Quote.Symbol, News = Assessments(j["news"], g) };
			res.Model = m.Key;
		}
		catch (AllModelsFailedException)
		{
			res.Error = "Tất cả model AI miễn phí đều không phản hồi. Dữ liệu và tin tức bên dưới vẫn được thu thập trực tiếp từ nguồn.";
		}
	}
}
