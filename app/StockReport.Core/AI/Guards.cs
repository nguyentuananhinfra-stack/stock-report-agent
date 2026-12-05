using System.Globalization;
using System.Text.RegularExpressions;

namespace StockReport.Core.AI;

/// <summary>Removes what the AI could have made up: figures and dates absent from the input, unknown ids and symbols.</summary>
public sealed partial class Guards
{
	readonly HashSet<string> _numbers;
	readonly HashSet<string> _dates;
	public IReadOnlySet<string> Ids { get; }
	public IReadOnlySet<string> Symbols { get; }

	public Guards(string inputJson, IEnumerable<string> ids, IEnumerable<string> symbols)
	{
		_numbers = Numbers(inputJson);
		_dates = Dates(inputJson);
		Ids = ids.ToHashSet();
		Symbols = symbols.Select(s => s.ToUpperInvariant()).ToHashSet();
	}

	internal static HashSet<string> Numbers(string text)
	{
		var set = new HashSet<string>();
		foreach (Match m in NumRx().Matches(text))
		{
			var s = m.Value.Replace("%", "").Replace(" ", "").TrimStart('+');
			// Accept both 1,234.5 and 1.234,5 spellings.
			foreach (var cand in new[] { s.Replace(",", ""), s.Replace(".", "").Replace(",", "."), s.Replace(",", ".") })
			{
				if (!double.TryParse(cand, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
					continue;
				v = Math.Abs(v);
				set.Add(v.ToString("0", CultureInfo.InvariantCulture));
				set.Add(v.ToString("0.0", CultureInfo.InvariantCulture));
				set.Add(v.ToString("0.00", CultureInfo.InvariantCulture));
			}
		}
		return set;
	}

	/// <summary>Day/month pairs ("4/12") in the input, from both 2026-12-04 and 04/12 spellings.</summary>
	internal static HashSet<string> Dates(string text)
	{
		var set = new HashSet<string>();
		foreach (Match m in DateRx().Matches(text))
			set.Add($"{int.Parse(m.Groups[1].Value)}/{int.Parse(m.Groups[2].Value)}");
		foreach (Match m in IsoRx().Matches(text))
			set.Add($"{int.Parse(m.Groups[3].Value)}/{int.Parse(m.Groups[2].Value)}");
		return set;
	}

	/// <summary>Drops sentences holding a figure (decimal, %, 3+ digits) or a date that the input does not contain,
	/// and removes news ids written inside the prose.</summary>
	public string Text(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
			return "";
		text = IdInProseRx().Replace(text, "").Trim();
		var kept = new List<string>();
		foreach (var sent in SentenceRx().Split(text))
		{
			var bad = DateRx().Matches(sent).Any(m => !_dates.Contains($"{int.Parse(m.Groups[1].Value)}/{int.Parse(m.Groups[2].Value)}"));
			if (!bad)
			{
				var noDates = DateRx().Replace(sent, " ");
				foreach (Match m in NumRx().Matches(noDates))
				{
					var plain = m.Value.Replace("%", "").Trim();
					var digits = plain.Count(char.IsDigit);
					if (!m.Value.Contains('%') && !DecimalRx().IsMatch(plain) && digits < 3)
						continue; // small integers such as "2 phiên", "MA20"
					if (!Numbers(m.Value).Overlaps(_numbers))
					{
						bad = true;
						break;
					}
				}
			}
			if (!bad)
				kept.Add(sent);
		}
		return string.Join(' ', kept).Trim();
	}

	public List<string> KnownIds(IEnumerable<string>? ids) => ids?.Where(Ids.Contains).Distinct().ToList() ?? [];

	public bool KnownSymbol(string? s) => s is not null && Symbols.Contains(s.ToUpperInvariant());

	[GeneratedRegex(@"(?<![\w.])[-+]?\d+(?:[.,]\d+)*(?:\s?%)?")] private static partial Regex NumRx();
	[GeneratedRegex(@"\b(\d{1,2})/(\d{1,2})(?:/(\d{4}))?\b")] private static partial Regex DateRx();
	[GeneratedRegex(@"\b(\d{4})-(\d{2})-(\d{2})")] private static partial Regex IsoRx();
	[GeneratedRegex(@"\d[.,]\d")] private static partial Regex DecimalRx();
	[GeneratedRegex(@"(?<=[.!?;])\s+")] private static partial Regex SentenceRx();
	[GeneratedRegex(@"\s*[\(\[]?\b(?:tin\s+)?[NM]\d{1,3}(?:\s*,\s*[NM]\d{1,3})*\b[\)\]]?", RegexOptions.IgnoreCase)] private static partial Regex IdInProseRx();
}
