using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using StockReport.Core.Infrastructure;

namespace StockReport.Core.AI;

public enum AiTask { Research, News, Analysis }

public sealed class ModelHealth
{
	public int Ok { get; set; }
	public int Fail { get; set; }
	public int Streak { get; set; }
	public DateTimeOffset CooldownUntil { get; set; }
	public string LastError { get; set; } = "";
	public double LastLatency { get; set; }
}

public sealed class AllModelsFailedException(IReadOnlyList<string> errors)
	: Exception("Every keyless model failed:\n" + string.Join('\n', errors))
{
	public IReadOnlyList<string> Errors { get; } = errors;
}

/// <summary>Chooses a keyless model for each task and moves to the next one when a model fails.
/// No model is fixed: candidates come from <see cref="ModelCatalog"/> and are ranked by what their names and catalog
/// facts say (size, reasoning, speed), then by how they behaved recently on this device.</summary>
public sealed partial class ModelRouter
{
	readonly string _healthFile;
	readonly object _lock = new();
	Dictionary<string, ModelHealth> _models = [];
	Dictionary<string, DateTimeOffset> _providers = [];
	static readonly HttpClient AiHttp = new() { Timeout = TimeSpan.FromSeconds(120) };

	public ModelRouter(string dataDir)
	{
		Directory.CreateDirectory(dataDir);
		_healthFile = Path.Combine(dataDir, "model-health.json");
		try
		{
			var j = JsonNode.Parse(File.ReadAllText(_healthFile));
			_models = j?["models"].Deserialize<Dictionary<string, ModelHealth>>() ?? [];
			_providers = j?["providers"].Deserialize<Dictionary<string, DateTimeOffset>>() ?? [];
		}
		catch (Exception e) when (e is IOException or JsonException) { }
	}

	void Save()
	{
		lock (_lock)
			File.WriteAllText(_healthFile, JsonSerializer.Serialize(new { models = _models, providers = _providers }));
	}

	static double ParamsB(string id)
	{
		var nums = ParamRx().Matches(id.ToLowerInvariant()).Select(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
		return nums.Count == 0 ? 0 : nums.Max();
	}

	public static double TaskScore(AiModel m, AiTask task)
	{
		var size = ParamsB(m.Id);
		var sizeS = size > 0 ? Math.Sqrt(Math.Min(size, 600)) / 5 : (BigRx().IsMatch(m.Id) ? 2.0 : 1.2);
		var big = BigRx().IsMatch(m.Id) ? 1.5 : 0;
		var fast = FastRx().IsMatch(m.Id) ? 1.0 : 0;
		var ctx = m.Context > 0 ? Math.Min(m.Context, 1_000_000) / 250_000.0 : 0.5;
		var s = m.Score / 25 + (m.Live ? 0.3 : 0);
		s += task switch
		{
			AiTask.Analysis => sizeS * 2 + big + (m.Reasoning ? 2 : 0) - fast * 0.5,
			AiTask.Research => sizeS * 1.5 + ctx + big * 0.5 + (m.Reasoning ? 1 : 0),
			_ => sizeS + fast * 2.5 + ctx * 0.3 - (m.Reasoning ? 0.5 : 0), // news: many small calls, speed matters
		};
		if (AutoRx().IsMatch(m.Id))
			s -= 5; // provider-side routers: last resort only
		return s;
	}

	public bool IsCooling(AiModel m)
	{
		lock (_lock)
		{
			var now = DateTimeOffset.UtcNow;
			return (_models.TryGetValue(m.Key, out var h) && h.CooldownUntil > now)
				|| (_providers.TryGetValue(m.ProviderId, out var p) && p > now);
		}
	}

	public async Task<List<AiModel>> CandidatesAsync(AiTask task, CancellationToken ct = default)
	{
		var models = await ModelCatalog.DiscoverAsync(ct);
		List<(bool cooling, double score, AiModel m)> ranked;
		lock (_lock)
			ranked = models.Select(m =>
			{
				var h = _models.GetValueOrDefault(m.Key) ?? new ModelHealth();
				var reliability = (h.Ok + 1.0) / (h.Ok + h.Fail + 2.0);
				return (IsCooling(m), TaskScore(m, task) + 3 * reliability - h.Streak, m);
			}).ToList();
		// Interleave providers so one provider's shared limit does not use up every attempt.
		return ranked.OrderBy(r => r.cooling).ThenByDescending(r => r.score)
			.GroupBy(r => r.m.ProviderId)
			.SelectMany(g => g.Select((r, i) => (r.cooling, i, r.m)))
			.OrderBy(r => r.cooling).ThenBy(r => r.i)
			.Select(r => r.m).ToList();
	}

	void Record(AiModel m, bool ok, double latency = 0, string error = "", bool providerWide = false, TimeSpan? cooldown = null)
	{
		lock (_lock)
		{
			var h = _models.TryGetValue(m.Key, out var x) ? x : _models[m.Key] = new ModelHealth();
			if (ok)
			{
				h.Ok++;
				h.Streak = 0;
				h.CooldownUntil = default;
				h.LastLatency = Math.Round(latency, 1);
			}
			else
			{
				h.Fail++;
				h.Streak++;
				h.LastError = error.Length > 200 ? error[..200] : error;
				var cd = cooldown ?? TimeSpan.FromSeconds(Math.Min(300 * Math.Pow(2, h.Streak - 1), 6 * 3600));
				h.CooldownUntil = DateTimeOffset.UtcNow + cd;
				if (providerWide)
					_providers[m.ProviderId] = DateTimeOffset.UtcNow + cd;
			}
		}
		Save();
	}

	sealed class ProviderException(int status, string body) : Exception($"HTTP {status}: {(body.Length > 200 ? body[..200] : body)}")
	{
		public int Status { get; } = status;
		public string Body { get; } = body;

		public (bool ProviderWide, TimeSpan? Cooldown) Classify()
		{
			var b = Body.ToLowerInvariant();
			if (b.Contains("freeusagelimit") || b.Contains("quota") || b.Contains("insufficient")) return (true, TimeSpan.FromHours(6));
			if (Status == 429 || b.Contains("rate limit")) return (true, TimeSpan.FromMinutes(10));
			if (Status is 401 or 403) return (false, TimeSpan.FromHours(24)); // model now needs a key
			if (Status == 404 || b.Contains("not found") || b.Contains("no endpoints")) return (false, TimeSpan.FromHours(24));
			return (false, null);
		}
	}

	static async Task<string> CallAsync(AiModel m, object[] messages, int maxTokens, double temperature, CancellationToken ct)
	{
		using var req = new HttpRequestMessage(HttpMethod.Post, m.BaseUrl + "/chat/completions")
		{
			Content = JsonContent.Create(new { model = m.Id, messages, max_tokens = maxTokens, temperature }),
		};
		req.Headers.UserAgent.ParseAdd(Http.UserAgent);
		using var res = await AiHttp.SendAsync(req, ct);
		var body = await res.Content.ReadAsStringAsync(ct);
		if (!res.IsSuccessStatusCode || body.AsSpan(0, Math.Min(200, body.Length)).Contains("\"error\"", StringComparison.Ordinal))
			throw new ProviderException((int)res.StatusCode, body);
		var choice = JsonNode.Parse(body)?["choices"]?[0];
		var content = choice?["message"]?["content"]?.ToString() ?? "";
		content = ThinkRx().Replace(content, "").Trim();
		if (content.Length == 0)
			throw new ProviderException((int)res.StatusCode, $"empty answer (finish_reason={choice?["finish_reason"]})");
		return content;
	}

	/// <summary>Asks the best available model for the task, moving on after any error or invalid answer.</summary>
	public async Task<(T Result, AiModel Model)> CompleteAsync<T>(AiTask task, string system, string user, Func<string, T> validate,
		int maxTokens = 2000, double temperature = 0.2, int maxAttempts = 12, CancellationToken ct = default)
	{
		var messages = new object[] { new { role = "system", content = system }, new { role = "user", content = user } };
		var errors = new List<string>();
		var ranked = await CandidatesAsync(task, ct);
		var fresh = ranked.Where(m => !IsCooling(m)).ToList();
		// Models that are cooling down are tried only when every other one failed (a quota may have reset).
		var order = fresh.Concat(ranked.Except(fresh).Take(3));
		var attempts = 0;
		foreach (var m in order)
		{
			if (attempts >= maxAttempts)
				break;
			if (fresh.Contains(m) && IsCooling(m)) // its provider hit a shared limit during this call
				continue;
			attempts++;
			var sw = Stopwatch.StartNew();
			try
			{
				string text;
				try { text = await CallAsync(m, messages, maxTokens, temperature, ct); }
				catch (ProviderException e) when (e.Message.Contains("finish_reason=length"))
				{
					// A reasoning model spent its budget thinking: give it room once.
					text = await CallAsync(m, messages, maxTokens * 3, temperature, ct);
				}
				var result = validate(text);
				Record(m, true, sw.Elapsed.TotalSeconds);
				return (result, m);
			}
			catch (ProviderException e)
			{
				var (wide, cd) = e.Classify();
				Record(m, false, error: e.Message, providerWide: wide, cooldown: cd);
				errors.Add($"{m.Key}: {e.Message}");
			}
			catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
			{
				Record(m, false, error: "network: " + e.Message);
				errors.Add($"{m.Key}: network {e.Message}");
			}
			catch (Exception e) when (e is FormatException or JsonException or InvalidOperationException or KeyNotFoundException)
			{
				Record(m, false, error: "invalid answer: " + e.Message, cooldown: TimeSpan.FromMinutes(2));
				errors.Add($"{m.Key}: invalid answer {e.Message}");
			}
		}
		throw new AllModelsFailedException(errors);
	}

	public async Task<List<(AiModel Model, ModelHealth Health, bool Cooling)>> StatusAsync(CancellationToken ct = default)
	{
		var models = await ModelCatalog.DiscoverAsync(ct);
		lock (_lock)
			return models.Select(m => (m, _models.GetValueOrDefault(m.Key) ?? new ModelHealth(), IsCooling(m))).ToList();
	}

	[GeneratedRegex(@"(?<![a\d.])(\d+(?:\.\d+)?)b(?![a-z])")] private static partial Regex ParamRx();
	[GeneratedRegex(@"ultra|large|super|pro\b|max\b|opus|397b|235b|405b|550b|480b|120b", RegexOptions.IgnoreCase)] private static partial Regex BigRx();
	[GeneratedRegex("flash|lightning|mini|nano|small|lite|fast|turbo|haiku", RegexOptions.IgnoreCase)] private static partial Regex FastRx();
	[GeneratedRegex(@"(^|/)(auto|free)(/free|:free)?$|openrouter/free|kilo-auto", RegexOptions.IgnoreCase)] private static partial Regex AutoRx();
	[GeneratedRegex("<think>.*?</think>", RegexOptions.Singleline)] private static partial Regex ThinkRx();
}
