using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using StockReport.Core.Infrastructure;

namespace StockReport.Core.AI;

public sealed record AiModel(string ProviderId, string ProviderName, string BaseUrl, string Id, int Context, bool Reasoning, double Score, bool Live)
{
	public string Key => $"{ProviderId}/{Id}";
}

/// <summary>Keyless models, from the providers of BeanBot's catalog (bundled copy) and their live /models lists.</summary>
public static partial class ModelCatalog
{
	sealed record Provider(string Id, string Name, string BaseUrl, string? Include, string? Exclude, Dictionary<string, JsonNode> Facts);

	static List<Provider> LoadProviders()
	{
		using var s = typeof(ModelCatalog).Assembly.GetManifestResourceStream("keyless-catalog.json")
			?? throw new InvalidOperationException("keyless-catalog.json is not embedded");
		var root = JsonNode.Parse(s)!;
		return root["providers"]!.AsArray().Select(p => new Provider(
			p!["id"]!.ToString(), p["name"]?.ToString() ?? p["id"]!.ToString(), p["baseUrl"]!.ToString().TrimEnd('/'),
			p["keylessModelFilter"]?["include"]?.ToString(), p["modelFilter"]?["exclude"]?.ToString(),
			(p["models"]?.AsArray() ?? []).Where(m => m?["id"] is not null).GroupBy(m => m!["id"]!.ToString()).ToDictionary(g => g.Key, g => g.First()!)
		)).ToList();
	}

	internal static bool Usable(string? include, string? exclude, string id, string? userExclude = null)
	{
		if (include is not null && !Regex.IsMatch(id, include))
			return false;
		if (exclude is not null && Regex.IsMatch(id, exclude, RegexOptions.IgnoreCase))
			return false;
		if (NonChat().IsMatch(id) || Tiny().IsMatch(id))
			return false;
		return userExclude is null || !Regex.IsMatch(id, userExclude, RegexOptions.IgnoreCase);
	}

	static List<AiModel>? _cache;
	static DateTimeOffset _cachedAt;
	static readonly SemaphoreSlim Lock = new(1, 1);

	public static async Task<List<AiModel>> DiscoverAsync(CancellationToken ct = default)
	{
		await Lock.WaitAsync(ct);
		try
		{
			if (_cache is not null && DateTimeOffset.UtcNow - _cachedAt < TimeSpan.FromHours(6))
				return _cache;
			var providers = LoadProviders();
			var lists = await Task.WhenAll(providers.Select(async p =>
			{
				try
				{
					var j = await Http.GetJsonAsync(p.BaseUrl + "/models", ct);
					return (p, ids: j?["data"]?.AsArray().Select(m => m?["id"]?.ToString()).OfType<string>().ToList() ?? []);
				}
				catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
				{
					return (p, ids: new List<string>());
				}
			}));
			var models = new List<AiModel>();
			foreach (var (p, liveIds) in lists)
			{
				var live = liveIds.Count > 0;
				foreach (var id in live ? liveIds : p.Facts.Keys.ToList())
				{
					if (!Usable(p.Include, p.Exclude, id))
						continue;
					p.Facts.TryGetValue(id, out var f);
					var mods = f?["modalities"]?.AsArray().Select(x => x?.ToString()?.ToLowerInvariant()).ToList() ?? [];
					models.Add(new AiModel(p.Id, p.Name, p.BaseUrl, id,
						(int?)f?["context"]?.GetValue<double>() ?? 0,
						mods.Contains("reasoning") || ReasonName().IsMatch(id),
						f?["score"]?.GetValue<double>() ?? 0, live));
				}
			}
			_cache = models;
			_cachedAt = DateTimeOffset.UtcNow;
			return models;
		}
		finally { Lock.Release(); }
	}

	public static IReadOnlyList<string> ProviderNames() => LoadProviders().Select(p => p.Name).ToList();

	[GeneratedRegex("(embed|bge|whisper|tts|stable-diffusion|sdxl|diffusion|guard|rerank|moderation|ocr|translate|toolcall|image|audio-only)", RegexOptions.IgnoreCase)]
	private static partial Regex NonChat();
	// Too small to analyse reliably (≤ 4B parameters).
	[GeneratedRegex(@"(?<![\d.])(0\.\d+|1(\.\d+)?|2(\.\d+)?|3(\.\d+)?|4)b(?![a-z])", RegexOptions.IgnoreCase)]
	private static partial Regex Tiny();
	[GeneratedRegex(@"reason|think|r1\b|oss", RegexOptions.IgnoreCase)]
	private static partial Regex ReasonName();
}
