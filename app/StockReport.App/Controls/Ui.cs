using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.App.Controls;

/// <summary>Brand palette, kept in step with Resources/Styles/Colors.xaml and the website.</summary>
public static class C
{
	public static readonly Color Primary = Color.FromArgb("#5B8CFF");
	public static readonly Color Accent = Color.FromArgb("#8B5CF6");
	public static readonly Color Up = Color.FromArgb("#16C784");
	public static readonly Color Down = Color.FromArgb("#EA3943");
	public static readonly Color Warn = Color.FromArgb("#F5A524");
	public static readonly Color Flat = Color.FromArgb("#8A94A8");

	public static readonly Color BgDark = Color.FromArgb("#0A0F1C"), BgLight = Color.FromArgb("#F4F6FB");
	public static readonly Color SurfaceDark = Color.FromArgb("#121A2B"), SurfaceLight = Colors.White;
	public static readonly Color Surface2Dark = Color.FromArgb("#1A2438"), Surface2Light = Color.FromArgb("#EEF2F8");
	public static readonly Color BorderDark = Color.FromArgb("#24304A"), BorderLight = Color.FromArgb("#E1E7F0");
	public static readonly Color TextDark = Color.FromArgb("#E6EAF2"), TextLight = Color.FromArgb("#0F172A");
	public static readonly Color MutedDark = Color.FromArgb("#8A94A8"), MutedLight = Color.FromArgb("#64748B");

	public static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
	public static Color Text => IsDark ? TextDark : TextLight;
	public static Color Muted => IsDark ? MutedDark : MutedLight;
	public static Color Border => IsDark ? BorderDark : BorderLight;
	public static Color Surface => IsDark ? SurfaceDark : SurfaceLight;

	public static Color Change(double? v) => v is null || Math.Abs(v.Value) < 0.005 ? Flat : v > 0 ? Up : Down;

	public static Color Impact(Impact i) => i switch
	{
		Core.Models.Impact.Positive => Up,
		Core.Models.Impact.Negative => Down,
		Core.Models.Impact.Mixed => Warn,
		_ => Flat,
	};
}

public static class Ui
{
	public static T Res<T>(string key) => Application.Current!.Resources.TryGetValue(key, out var v) ? (T)v : default!;

	public static Style S(string key) => Res<Style>(key);

	public static Label L(string? text, string? style = null, double? size = null, Color? color = null, bool bold = false, int lines = 0)
	{
		var l = new Label { Text = text ?? "" };
		if (style is not null) l.Style = S(style);
		if (size is not null) l.FontSize = size.Value;
		if (color is not null) l.TextColor = color;
		if (bold) l.FontFamily = "OpenSansSemibold";
		if (lines > 0)
		{
			l.MaxLines = lines;
			l.LineBreakMode = LineBreakMode.TailTruncation;
		}
		return l;
	}

	public static Label Muted(string? text, double size = 13, int lines = 0) => L(text, "Muted", size, lines: lines);

	public static Label Icon(string glyph, double size = 20, Color? color = null)
	{
		var l = new Label { Text = glyph, Style = S("Icon"), FontSize = size };
		if (color is not null) l.TextColor = color;
		else l.SetAppThemeColor(Label.TextColorProperty, C.MutedLight, C.MutedDark);
		SemanticProperties.SetDescription(l, "");
		return l;
	}

	public static FontImageSource Glyph(string glyph, double size = 20, Color? color = null) => new()
	{
		FontFamily = "MaterialSymbols", Glyph = glyph, Size = size, Color = color ?? C.Primary,
	};

	public static Border Card(View content, string style = "Card", Thickness? padding = null)
	{
		var b = new Border { Style = S(style), Content = content };
		if (padding is not null) b.Padding = padding.Value;
		return b;
	}

	public static Border IconTile(string glyph, Color? color = null, double size = 34)
	{
		var c = color ?? C.Primary;
		return new Border
		{
			StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = size * 0.3 },
			WidthRequest = size, HeightRequest = size, BackgroundColor = c.WithAlpha(0.14f),
			Content = Icon(glyph, size * 0.56, c),
		};
	}

	public static Border Pill(string text, Color color, string? glyph = null, double size = 12)
	{
		var row = new HorizontalStackLayout { Spacing = 4 };
		if (glyph is not null) row.Add(Icon(glyph, size + 3, color));
		row.Add(new Label { Text = text, TextColor = color, FontSize = size, FontFamily = "OpenSansSemibold", VerticalTextAlignment = TextAlignment.Center });
		return new Border
		{
			StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 999 },
			Padding = new Thickness(9, 3), BackgroundColor = color.WithAlpha(0.14f), Content = row,
			HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center,
		};
	}

	public static Border ChangePill(double? pct, double size = 12.5)
	{
		var c = C.Change(pct);
		var glyph = pct is null || Math.Abs(pct.Value) < 0.005 ? Icons.TrendingFlat : pct > 0 ? Icons.TrendingUp : Icons.TrendingDown;
		return Pill(Fmt.Pct(pct), c, glyph, size);
	}

	public static Border KindPill(PriceKind k) => k switch
	{
		PriceKind.Realtime => Pill("Trong phiên", C.Up, Icons.Bolt, 11),
		PriceKind.Delayed => Pill("Giá trễ", C.Warn, Icons.Timer, 11),
		_ => Pill("Đóng cửa", C.Flat, Icons.Schedule, 11),
	};

	public static View Header(string glyph, string title, string? subtitle = null, View? trailing = null, Color? color = null)
	{
		var g = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
		g.Add(IconTile(glyph, color), 0);
		var text = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
		text.Add(L(title, "H3"));
		if (subtitle is not null) text.Add(L(subtitle, "Caption"));
		g.Add(text, 1);
		if (trailing is not null) g.Add(trailing, 2);
		return g;
	}

	public static BoxView Divider() => new() { Style = S("Divider") };

	/// <summary>A pill-shaped button with a Material Symbols glyph.</summary>
	public static Border Action(string glyph, string? text, Func<Task> onTap, bool primary = false, bool compact = false)
	{
		var row = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center };
		var fg = primary ? Colors.White : (Color?)null;
		var icon = Icon(glyph, compact ? 17 : 19, fg ?? C.Primary);
		row.Add(icon);
		Label? label = null;
		if (text is not null)
		{
			label = new Label { Text = text, FontFamily = "OpenSansSemibold", FontSize = compact ? 12.5 : 13.5, VerticalTextAlignment = TextAlignment.Center };
			if (fg is not null) label.TextColor = fg;
			row.Add(label);
		}
		var b = new Border
		{
			StrokeShape = new RoundRectangle { CornerRadius = 999 },
			Padding = text is null ? new Thickness(compact ? 7 : 9) : new Thickness(compact ? 11 : 15, compact ? 6 : 9),
			Content = row, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center,
		};
		if (primary)
		{
			b.Background = Res<Brush>("BrandGradient");
			b.StrokeThickness = 0;
		}
		else
		{
			b.SetAppThemeColor(Border.BackgroundColorProperty, C.Surface2Light, C.Surface2Dark);
			b.SetAppThemeColor(Border.StrokeProperty, C.BorderLight, C.BorderDark);
			b.StrokeThickness = 1;
		}
		SemanticProperties.SetDescription(b, text ?? glyph);
		Tap(b, async () =>
		{
			if (!b.IsEnabled) return;
			b.Opacity = 0.6;
			try { await onTap(); }
			finally { b.Opacity = b.IsEnabled ? 1 : 0.5; }
		});
		Hover(b);
		return b;
	}

	public static void Tap(View v, Func<Task> onTap)
	{
		var busy = false;
		var t = new TapGestureRecognizer();
		t.Tapped += async (_, _) =>
		{
			if (busy) return;
			busy = true;
			try { await onTap(); }
			catch (Exception e) { await Toast.ShowAsync(e.Message); }
			finally { busy = false; }
		};
		v.GestureRecognizers.Add(t);
	}

	public static void Tap(View v, Action onTap) => Tap(v, () => { onTap(); return Task.CompletedTask; });

	/// <summary>Subtle highlight under the pointer on desktop.</summary>
	public static void Hover(View v)
	{
		var p = new PointerGestureRecognizer();
		p.PointerEntered += (_, _) => v.Opacity = 0.85;
		p.PointerExited += (_, _) => v.Opacity = 1;
		v.GestureRecognizers.Add(p);
	}

	public static async Task OpenAsync(string? url)
	{
		if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
			return;
		await Launcher.Default.OpenAsync(uri);
	}

	/// <summary>"Nguồn: VNDirect" link label.</summary>
	public static View SourceLink(string source, string? url, string? prefix = "Nguồn: ")
	{
		var row = new HorizontalStackLayout { Spacing = 3 };
		row.Add(L(prefix + source, "Link"));
		if (!string.IsNullOrEmpty(url)) row.Add(Icon(Icons.OpenInNew, 13, C.Primary));
		Tap(row, () => OpenAsync(url));
		return row;
	}

	public static string Ago(DateTimeOffset? t)
	{
		if (t is null) return "";
		var d = DateTimeOffset.Now - t.Value;
		if (d.TotalMinutes < 1) return "vừa xong";
		if (d.TotalMinutes < 60) return $"{(int)d.TotalMinutes} phút trước";
		if (d.TotalHours < 24) return $"{(int)d.TotalHours} giờ trước";
		if (d.TotalDays < 7) return $"{(int)d.TotalDays} ngày trước";
		return TimeZoneInfo.ConvertTime(t.Value, VnTime.Zone).ToString("dd/MM/yyyy");
	}

	public static View Empty(string glyph, string title, string text, View? action = null)
	{
		var s = new VerticalStackLayout { Spacing = 8, Padding = new Thickness(16, 28), HorizontalOptions = LayoutOptions.Center };
		var tile = IconTile(glyph, C.Primary, 52);
		tile.HorizontalOptions = LayoutOptions.Center;
		s.Add(tile);
		s.Add(new Label { Text = title, Style = S("H3"), HorizontalTextAlignment = TextAlignment.Center });
		s.Add(new Label { Text = text, Style = S("Muted"), HorizontalTextAlignment = TextAlignment.Center, MaximumWidthRequest = 420 });
		if (action is not null)
		{
			action.HorizontalOptions = LayoutOptions.Center;
			action.Margin = new Thickness(0, 8, 0, 0);
			s.Add(action);
		}
		return s;
	}

	public static View Loading(string text = "Đang tải…")
	{
		var row = new HorizontalStackLayout { Spacing = 10, Padding = new Thickness(4, 14), HorizontalOptions = LayoutOptions.Center };
		row.Add(new ActivityIndicator { IsRunning = true, WidthRequest = 18, HeightRequest = 18 });
		row.Add(Muted(text));
		return row;
	}

	public static View Notice(string glyph, string text, Color color)
	{
		var g = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
		g.Add(Icon(glyph, 18, color), 0);
		g.Add(new Label { Text = text, FontSize = 12.5, VerticalTextAlignment = TextAlignment.Center }, 1);
		return new Border
		{
			StrokeThickness = 1, Stroke = color.WithAlpha(0.35f), BackgroundColor = color.WithAlpha(0.08f),
			StrokeShape = new RoundRectangle { CornerRadius = 12 }, Padding = new Thickness(12, 10), Content = g,
		};
	}

	public static Grid Columns(params GridLength[] cols)
	{
		var g = new Grid { ColumnSpacing = 12 };
		foreach (var c in cols) g.ColumnDefinitions.Add(new ColumnDefinition(c));
		return g;
	}

	public static readonly GridLength Star = GridLength.Star, Auto = GridLength.Auto;

	public const string Disclaimer = "Báo cáo chỉ mang tính tham khảo, không phải khuyến nghị đầu tư. Số liệu lấy từ nguồn công khai và có thể trễ hoặc sai sót. AI có thể diễn giải chưa chính xác; hãy kiểm tra lại nguồn gốc trước khi quyết định.";
}

/// <summary>A small non-blocking message at the bottom of the window.</summary>
public static class Toast
{
	public static async Task ShowAsync(string text)
	{
		var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
		if (page is null) return;
		await page.DisplayAlertAsync("Stock Report Agent", text, "OK");
	}
}
