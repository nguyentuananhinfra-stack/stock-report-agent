namespace StockReport.Core.Models;

/// <summary>Price and volume figures computed from history. They come from code, never from the AI.</summary>
public sealed class Technicals
{
	public double? Pct5d { get; set; }
	public double? Pct20d { get; set; }
	public double? Ma20 { get; set; }
	public double? Ma50 { get; set; }
	public double? Rsi14 { get; set; }
	public double? VolRatio { get; set; }
	public string Trend { get; set; } = "không đủ dữ liệu";
	public List<string> Anomalies { get; set; } = [];
}

public enum Impact { Unknown, Positive, Negative, Neutral, Mixed }
public enum InfoKind { Unknown, Fact, Opinion, Forecast }

public sealed class NewsAssessment
{
	public string Id { get; set; } = "";
	public Impact Impact { get; set; }
	public InfoKind Kind { get; set; }
	public string Note { get; set; } = "";
}

public sealed class StockNewsAnalysis
{
	public string Symbol { get; set; } = "";
	public Impact Sentiment { get; set; }
	public string Summary { get; set; } = "";
	public List<NewsAssessment> News { get; set; } = [];
}

/// <summary>A piece of AI text and the news ids it is based on.</summary>
public sealed class Cited
{
	public string Text { get; set; } = "";
	public string? Symbol { get; set; }
	public List<string> Ids { get; set; } = [];
}

public sealed class MarketAnalysis
{
	public Cited? Overview { get; set; }
	public List<Cited> MacroEvents { get; set; } = [];
	public List<Cited> Positive { get; set; } = [];
	public List<Cited> Negative { get; set; } = [];
	public List<Cited> Unusual { get; set; } = [];
	public List<Cited> Opportunities { get; set; } = [];
	public List<Cited> Risks { get; set; } = [];
	public string Outlook { get; set; } = "";
	public List<Cited> Upcoming { get; set; } = [];
	public List<string> KeyTakeaways { get; set; } = [];
	public List<Cited> WatchSymbols { get; set; } = [];
	public List<string> WatchRisks { get; set; } = [];
}

public sealed class StockSnapshot
{
	public required WatchItem Item { get; init; }
	public required Quote Quote { get; init; }
	public Technicals Tech { get; set; } = new();
	public List<NewsItem> News { get; set; } = [];
	public List<StockEvent> Events { get; set; } = [];
	public Fundamentals? Fundamentals { get; set; }
	public StockNewsAnalysis? NewsAnalysis { get; set; }
}

public sealed class DailyReport
{
	public DateOnly Date { get; set; }
	public DateTimeOffset CreatedAt { get; set; }
	public List<IndexQuote> VnIndices { get; set; } = [];
	public List<IndexQuote> GlobalIndices { get; set; } = [];
	public List<NewsItem> MacroNews { get; set; } = [];
	public List<StockSnapshot> Stocks { get; set; } = [];
	public MarketAnalysis? Analysis { get; set; }
	public List<string> ModelsUsed { get; set; } = [];
	public List<string> Warnings { get; set; } = [];
	public TimeSpan Duration { get; set; }

	public IEnumerable<NewsItem> AllNews => MacroNews.Concat(Stocks.SelectMany(s => s.News));
	public NewsItem? FindNews(string id) => AllNews.FirstOrDefault(n => n.Id == id);
}

public sealed class CompanyResearch
{
	public required StockSnapshot Snapshot { get; init; }
	public string Summary { get; set; } = "";
	public string Financials { get; set; } = "";
	public List<Cited> Positives { get; set; } = [];
	public List<Cited> Negatives { get; set; } = [];
	public List<string> Watch { get; set; } = [];
	public string Outlook { get; set; } = "";
	public string? Model { get; set; }
	public string? Error { get; set; }
}
