using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace StockReport.Core.Infrastructure;

/// <summary>Reads JSON out of a model's answer: strips fences and prose, and repairs the usual slips of free models
/// (missing commas between values, trailing commas, an answer cut off before the closing brackets).</summary>
public static partial class JsonRepair
{
	public static JsonNode Parse(string text)
	{
		var t = Fence().Replace(text.Trim(), "").Trim();
		var start = IndexOfFirst(t, '{', '[');
		if (start < 0)
			throw new FormatException("no JSON in answer");
		t = t[start..];
		var end = Math.Max(t.LastIndexOf('}'), t.LastIndexOf(']'));
		if (end > 0 && TryParse(t[..(end + 1)], out var node))
			return node!;
		var repaired = Repair(t);
		if (TryParse(repaired, out node) && node is JsonObject or JsonArray)
			return node!;
		throw new FormatException("answer is not valid JSON");
	}

	static int IndexOfFirst(string s, params char[] cs)
	{
		var idx = cs.Select(c => s.IndexOf(c)).Where(i => i >= 0).ToList();
		return idx.Count == 0 ? -1 : idx.Min();
	}

	static bool TryParse(string s, out JsonNode? node)
	{
		try
		{
			node = JsonNode.Parse(s, documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
			return node is not null;
		}
		catch (JsonException)
		{
			node = null;
			return false;
		}
	}

	/// <summary>Walks the text once: inserts missing commas, drops trailing ones, closes what is still open.</summary>
	internal static string Repair(string s)
	{
		var sb = new StringBuilder();
		var stack = new Stack<char>();
		bool inStr = false, esc = false;
		// Position after the last complete value at the current depth, for cutting a truncated tail.
		var lastSafe = 0;
		char prevSignificant = '\0';
		for (int i = 0; i < s.Length; i++)
		{
			var c = s[i];
			if (inStr)
			{
				sb.Append(c);
				if (esc) esc = false;
				else if (c == '\\') esc = true;
				else if (c == '"')
				{
					inStr = false;
					prevSignificant = '"';
					lastSafe = sb.Length;
				}
				continue;
			}
			switch (c)
			{
				case '"':
					// A value that follows another value without a comma: add the comma.
					if (prevSignificant is '"' or '}' or ']' || char.IsDigit(prevSignificant) || prevSignificant is 'e' or 'l')
						if (stack.Count > 0 && !EndsWithColon(sb))
							sb.Append(',');
					inStr = true;
					sb.Append(c);
					break;
				case '{':
				case '[':
					if (prevSignificant is '"' or '}' or ']' && !EndsWithColon(sb))
						sb.Append(',');
					stack.Push(c == '{' ? '}' : ']');
					sb.Append(c);
					prevSignificant = c;
					break;
				case '}':
				case ']':
					TrimTrailingComma(sb);
					if (stack.Count > 0) stack.Pop();
					sb.Append(c);
					prevSignificant = c;
					lastSafe = sb.Length;
					if (stack.Count == 0)
						return sb.ToString();
					break;
				default:
					sb.Append(c);
					if (!char.IsWhiteSpace(c))
						prevSignificant = c;
					break;
			}
		}
		// Cut off: drop the unfinished tail and close every open bracket.
		var result = inStr ? sb.ToString(0, lastSafe) : sb.ToString();
		var tail = new StringBuilder(result.TrimEnd());
		while (tail.Length > 0 && tail[^1] is ',' or ':')
		{
			tail.Length--;
			// A dangling key ("key":) is removed with its colon.
			if (tail.Length > 0 && tail[^1] == '"')
			{
				var open = tail.ToString().LastIndexOf('"', tail.Length - 2);
				if (open >= 0) tail.Length = open;
			}
			var trimmed = tail.ToString().TrimEnd();
			tail.Clear().Append(trimmed);
		}
		TrimTrailingComma(tail);
		var closers = Recount(tail.ToString());
		foreach (var cl in closers)
		{
			TrimTrailingComma(tail);
			tail.Append(cl);
		}
		return tail.ToString();
	}

	static IEnumerable<char> Recount(string s)
	{
		var stack = new Stack<char>();
		bool inStr = false, esc = false;
		foreach (var c in s)
		{
			if (inStr)
			{
				if (esc) esc = false;
				else if (c == '\\') esc = true;
				else if (c == '"') inStr = false;
				continue;
			}
			if (c == '"') inStr = true;
			else if (c is '{' or '[') stack.Push(c == '{' ? '}' : ']');
			else if (c is '}' or ']' && stack.Count > 0) stack.Pop();
		}
		return stack.ToArray();
	}

	static bool EndsWithColon(StringBuilder sb)
	{
		for (int i = sb.Length - 1; i >= 0; i--)
		{
			if (char.IsWhiteSpace(sb[i])) continue;
			return sb[i] is ':' or ',' or '[' or '{';
		}
		return true;
	}

	static void TrimTrailingComma(StringBuilder sb)
	{
		int i = sb.Length - 1;
		while (i >= 0 && char.IsWhiteSpace(sb[i])) i--;
		if (i >= 0 && sb[i] == ',')
			sb.Length = i;
	}

	[GeneratedRegex(@"^```(?:json)?\s*|\s*```$", RegexOptions.Multiline)]
	private static partial Regex Fence();
}
