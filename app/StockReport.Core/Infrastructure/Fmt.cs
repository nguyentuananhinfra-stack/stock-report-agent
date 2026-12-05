using System.Globalization;
using StockReport.Core.Models;

namespace StockReport.Core.Infrastructure;

/// <summary>Vietnamese number and date formatting (1.234,5).</summary>
public static class Fmt
{
	public static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

	public static string Num(double? v, int dec = 0) => v is null ? "—" : v.Value.ToString("N" + dec, Vi);

	public static string Pct(double? v, int dec = 2) => v is null ? "—" : (v.Value > 0 ? "+" : "") + v.Value.ToString("N" + dec, Vi) + "%";

	public static string Big(double? v, Market market = Market.VN)
	{
		if (v is null)
			return "—";
		var a = Math.Abs(v.Value);
		if (market == Market.VN)
		{
			if (a >= 1e12) return Num(v / 1e12, 2) + " nghìn tỷ";
			if (a >= 1e9) return Num(v / 1e9, 2) + " tỷ";
			if (a >= 1e6) return Num(v / 1e6, 2) + " tr";
			if (a >= 1e3) return Num(v / 1e3, 1) + " nghìn";
			return Num(v);
		}
		if (a >= 1e12) return (v.Value / 1e12).ToString("0.00", CultureInfo.InvariantCulture) + "T";
		if (a >= 1e9) return (v.Value / 1e9).ToString("0.00", CultureInfo.InvariantCulture) + "B";
		if (a >= 1e6) return (v.Value / 1e6).ToString("0.00", CultureInfo.InvariantCulture) + "M";
		if (a >= 1e3) return (v.Value / 1e3).ToString("0.0", CultureInfo.InvariantCulture) + "K";
		return v.Value.ToString("0", CultureInfo.InvariantCulture);
	}

	public static string Price(Quote q) => q.Price is null ? "—"
		: q.Market == Market.VN ? Num(q.Price) + " ₫"
		: q.Price.Value.ToString("N2", CultureInfo.InvariantCulture) + " " + (string.IsNullOrEmpty(q.Currency) ? "USD" : q.Currency);

	public static string Date(DateOnly? d) => d?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "—";

	public static bool IsStale(DateOnly? session, int days = 5) => session is null || VnTime.Today.DayNumber - session.Value.DayNumber > days;

	public static string KindLabel(PriceKind k) => k switch
	{
		PriceKind.Realtime => "Trong phiên",
		PriceKind.Delayed => "Giá trễ",
		_ => "Đóng cửa",
	};

	/// <summary>"Đóng cửa phiên 04/12/2026" / "Trong phiên, 10:32 05/12". Adds a warning when the data is old.</summary>
	public static string Freshness(PriceKind kind, DateOnly? session, DateTimeOffset? asOf)
	{
		var s = kind == PriceKind.Close
			? $"Đóng cửa phiên {Date(session)}"
			: $"{KindLabel(kind)}, cập nhật {(asOf is { } a ? TimeZoneInfo.ConvertTime(a, VnTime.Zone).ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) : "—")}";
		return Fmt.IsStale(session) ? s + " · dữ liệu cũ" : s;
	}
}
