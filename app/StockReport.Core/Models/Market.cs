namespace StockReport.Core.Models;

/// <summary>How fresh a price is. Shown next to every price.</summary>
public enum PriceKind
{
	/// <summary>In-session price from a live board.</summary>
	Realtime,
	/// <summary>In-session price that the source may publish with a delay.</summary>
	Delayed,
	/// <summary>Closing price of a finished session.</summary>
	Close,
}

public enum Market { VN, US }

public sealed record Bar(DateOnly Date, double Open, double High, double Low, double Close, double Volume);

public sealed class Quote
{
	public required string Symbol { get; init; }
	public required Market Market { get; init; }
	public string Name { get; set; } = "";
	public string Exchange { get; set; } = "";
	public string Currency { get; set; } = "";
	public double? Price { get; set; }
	public double? Change { get; set; }
	public double? PctChange { get; set; }
	public double? Volume { get; set; }
	public double? Value { get; set; }
	public PriceKind Kind { get; set; } = PriceKind.Close;
	public DateTimeOffset? AsOf { get; set; }
	public DateOnly? SessionDate { get; set; }
	public string Source { get; set; } = "";
	public string SourceUrl { get; set; } = "";
	public List<Bar> History { get; set; } = [];
	public double? ForeignBuyValue { get; set; }
	public double? ForeignSellValue { get; set; }
	public string? Error { get; set; }
}

public sealed class IndexQuote
{
	public required string Code { get; init; }
	public required string Name { get; init; }
	public double? Close { get; set; }
	public double? Change { get; set; }
	public double? PctChange { get; set; }
	public DateOnly? SessionDate { get; set; }
	public PriceKind Kind { get; set; } = PriceKind.Close;
	public string Source { get; set; } = "";
	public string SourceUrl { get; set; } = "";
	public int? Advances { get; set; }
	public int? Declines { get; set; }
	public double? TradedValue { get; set; }
	public string Region { get; set; } = "VN";
	public List<double> Spark { get; set; } = [];
	public string? Error { get; set; }
}

public sealed record Ratio(string Name, double Value, DateOnly AsOf);

public sealed class QuarterResult
{
	public DateOnly Period { get; set; }
	public double? Revenue { get; set; }
	public double? NetIncome { get; set; }
	public double? Eps { get; set; }
}

public sealed class Fundamentals
{
	public required string Symbol { get; init; }
	public List<Ratio> Ratios { get; } = [];
	public List<QuarterResult> Quarters { get; } = [];
	public string Source { get; set; } = "";
	public string SourceUrl { get; set; } = "";
	public string? Error { get; set; }
}

public sealed record StockEvent(string Symbol, DateOnly Date, string Title, string Source, string SourceUrl);

public sealed class NewsItem
{
	public required string Title { get; init; }
	public required string Url { get; init; }
	public string Source { get; set; } = "";
	public DateTimeOffset? Published { get; set; }
	public string Summary { get; set; } = "";
	public List<string> Symbols { get; set; } = [];
	/// <summary>Short id the AI cites, e.g. N12. Links are attached by code from this id.</summary>
	public string Id { get; set; } = "";
}

public sealed class WatchItem
{
	public required string Symbol { get; set; }
	public required Market Market { get; set; }
	public string Name { get; set; } = "";
	public string Group { get; set; } = "Chung";
	public string Note { get; set; } = "";
	public double? AlertPct { get; set; }
	public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;
}
