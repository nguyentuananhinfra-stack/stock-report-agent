using System.Net;
using System.Text.Json.Nodes;

namespace StockReport.Core.Infrastructure;

/// <summary>One HttpClient for the whole app. Requests name the app honestly; no browser impersonation.</summary>
public static class Http
{
	public const string UserAgent = "StockReportAgent/1.0 (+https://github.com/nguyentuananhinfra-stack/stock-report-agent)";

	public static readonly CookieContainer Cookies = new();

	public static readonly HttpClient Client = Create();

	static HttpClient Create()
	{
		var handler = new SocketsHttpHandler
		{
			CookieContainer = Cookies,
			AutomaticDecompression = DecompressionMethods.All,
			PooledConnectionLifetime = TimeSpan.FromMinutes(5),
		};
		var c = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
		c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
		return c;
	}

	public static async Task<JsonNode?> GetJsonAsync(string url, CancellationToken ct = default)
	{
		using var req = new HttpRequestMessage(HttpMethod.Get, url);
		req.Headers.Accept.ParseAdd("application/json");
		using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
		res.EnsureSuccessStatusCode();
		var text = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
		return JsonNode.Parse(text);
	}

	public static async Task<string> GetStringAsync(string url, CancellationToken ct = default)
	{
		using var res = await Client.GetAsync(url, ct).ConfigureAwait(false);
		res.EnsureSuccessStatusCode();
		return await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
	}
}

public static class VnTime
{
	public static readonly TimeZoneInfo Zone = Find("Asia/Ho_Chi_Minh", "SE Asia Standard Time");
	public static readonly TimeZoneInfo NewYork = Find("America/New_York", "Eastern Standard Time");

	static TimeZoneInfo Find(string iana, string windows)
	{
		try { return TimeZoneInfo.FindSystemTimeZoneById(iana); }
		catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById(windows); }
	}

	public static DateTimeOffset Now => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Zone);
	public static DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

	public static bool VnSessionOpen(DateTimeOffset? at = null)
	{
		var t = TimeZoneInfo.ConvertTime(at ?? DateTimeOffset.UtcNow, Zone);
		if (t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
			return false;
		var tod = t.TimeOfDay;
		return (tod >= new TimeSpan(9, 0, 0) && tod <= new TimeSpan(11, 30, 0))
			|| (tod >= new TimeSpan(13, 0, 0) && tod <= new TimeSpan(14, 46, 0));
	}

	public static bool UsSessionOpen(DateTimeOffset? at = null)
	{
		var t = TimeZoneInfo.ConvertTime(at ?? DateTimeOffset.UtcNow, NewYork);
		if (t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
			return false;
		return t.TimeOfDay >= new TimeSpan(9, 30, 0) && t.TimeOfDay <= new TimeSpan(16, 0, 0);
	}
}
