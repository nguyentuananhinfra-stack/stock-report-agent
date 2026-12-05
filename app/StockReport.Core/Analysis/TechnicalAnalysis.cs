using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.Core.Analysis;

/// <summary>Price and volume indicators computed from the history. These come from code, never from the AI.</summary>
public static class TechnicalAnalysis
{
	public static double? Rsi(IReadOnlyList<double> closes, int n = 14)
	{
		if (closes.Count <= n)
			return null;
		double gain = 0, loss = 0;
		for (int i = closes.Count - n; i < closes.Count; i++)
		{
			var d = closes[i] - closes[i - 1];
			if (d > 0) gain += d; else loss -= d;
		}
		if (loss == 0)
			return 100;
		return 100 - 100 / (1 + gain / n / (loss / n));
	}

	static double Mean(IEnumerable<double> xs) => xs.Average();

	static double StdDev(IReadOnlyList<double> xs)
	{
		var m = xs.Average();
		return Math.Sqrt(xs.Sum(x => (x - m) * (x - m)) / xs.Count);
	}

	public static Technicals Compute(IReadOnlyList<Bar> history, double? lastPrice = null, double? lastVolume = null)
	{
		var t = new Technicals();
		if (history.Count < 6)
			return t;
		var closes = history.Select(b => b.Close).ToList();
		var vols = history.Select(b => b.Volume).ToList();
		var price = lastPrice ?? closes[^1];
		// History may be in thousand VND while the quote is in VND.
		if (closes[^1] > 0 && price / closes[^1] > 500)
			closes = closes.Select(c => c * 1000).ToList();

		t.Pct5d = (price / closes[^6] - 1) * 100;
		if (closes.Count >= 21)
		{
			t.Pct20d = (price / closes[^21] - 1) * 100;
			t.Ma20 = Mean(closes.TakeLast(20));
		}
		if (closes.Count >= 50)
			t.Ma50 = Mean(closes.TakeLast(50));
		t.Rsi14 = Rsi(closes);

		if (vols.Count >= 21)
		{
			var avg = Mean(vols.Skip(vols.Count - 21).Take(20));
			var lv = lastVolume ?? vols[^1];
			if (avg > 0)
				t.VolRatio = lv / avg;
		}
		var rets = new List<double>();
		for (int i = 1; i < closes.Count; i++)
			if (closes[i - 1] != 0)
				rets.Add((closes[i] / closes[i - 1] - 1) * 100);
		if (rets.Count >= 21)
		{
			var window = rets.Skip(rets.Count - 21).Take(20).ToList();
			var sd = StdDev(window);
			var last = rets[^1];
			if (sd > 0 && Math.Abs(last) > 2.5 * sd && Math.Abs(last) > 2)
				t.Anomalies.Add($"Biến động giá {Fmt.Pct(last, 1)} (≈{Fmt.Num(Math.Abs(last) / sd, 1)} lần độ lệch chuẩn 20 phiên)");
		}
		if (t.VolRatio >= 2)
			t.Anomalies.Add($"Khối lượng gấp {Fmt.Num(t.VolRatio, 1)} lần trung bình 20 phiên");
		if (t.VolRatio is <= 0.35)
			t.Anomalies.Add($"Khối lượng chỉ bằng {Fmt.Num(t.VolRatio * 100, 0)}% trung bình 20 phiên");
		if (t.Rsi14 is >= 75 or <= 25)
			t.Anomalies.Add($"RSI14 = {Fmt.Num(t.Rsi14, 0)} ({(t.Rsi14 >= 75 ? "quá mua" : "quá bán")})");

		if (t.Ma20 is { } m20 && t.Ma50 is { } m50)
			t.Trend = price > m20 && m20 > m50 ? "Tăng (giá > MA20 > MA50)"
				: price < m20 && m20 < m50 ? "Giảm (giá < MA20 < MA50)"
				: "Đi ngang / chưa rõ xu hướng";
		else if (t.Ma20 is { } m)
			t.Trend = price > m ? "Trên MA20" : "Dưới MA20";
		return t;
	}
}
