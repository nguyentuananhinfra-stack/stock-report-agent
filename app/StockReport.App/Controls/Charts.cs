using System.Globalization;
using StockReport.Core.Infrastructure;
using StockReport.Core.Models;

namespace StockReport.App.Controls;

/// <summary>Small line with a soft fill, for cards and rows.</summary>
public sealed class Sparkline : GraphicsView
{
	sealed class D(IReadOnlyList<double> points, Color color) : IDrawable
	{
		public void Draw(ICanvas canvas, RectF r)
		{
			if (points.Count < 2) return;
			double min = points.Min(), max = points.Max();
			if (max - min < 1e-9) { max += 1; min -= 1; }
			var path = new PathF();
			for (int i = 0; i < points.Count; i++)
			{
				var x = r.Left + (float)(i * r.Width / (points.Count - 1));
				var y = r.Top + 2 + (float)((max - points[i]) / (max - min) * (r.Height - 4));
				if (i == 0) path.MoveTo(x, y); else path.LineTo(x, y);
			}
			var fill = new PathF(path);
			fill.LineTo(r.Right, r.Bottom);
			fill.LineTo(r.Left, r.Bottom);
			fill.Close();
			canvas.SetFillPaint(new LinearGradientPaint
			{
				StartColor = color.WithAlpha(0.28f), EndColor = color.WithAlpha(0f),
				StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
			}, r);
			canvas.FillPath(fill);
			canvas.StrokeColor = color;
			canvas.StrokeSize = 1.8f;
			canvas.StrokeLineJoin = LineJoin.Round;
			canvas.StrokeLineCap = LineCap.Round;
			canvas.DrawPath(path);
		}
	}

	public Sparkline(IReadOnlyList<double> points, Color? color = null, double width = 96, double height = 34)
	{
		var c = color ?? (points.Count >= 2 ? C.Change(points[^1] - points[0]) : C.Flat);
		Drawable = new D(points, c);
		WidthRequest = width;
		HeightRequest = height;
		InputTransparent = true;
		BackgroundColor = Colors.Transparent;
	}
}

/// <summary>Area chart of daily closes with grid lines, axis labels and a crosshair on hover or touch.</summary>
public sealed class PriceChart : GraphicsView
{
	sealed class D : IDrawable
	{
		public List<Bar> Bars = [];
		public Market Market;
		public int? Hover;

		string Price(double v) => Market == Market.VN ? Fmt.Num(v) : v.ToString("N2", CultureInfo.InvariantCulture);

		public void Draw(ICanvas canvas, RectF r)
		{
			var muted = C.Muted;
			if (Bars.Count < 2)
			{
				canvas.FontColor = muted;
				canvas.FontSize = 13;
				canvas.DrawString("Không có dữ liệu lịch sử giá", r, HorizontalAlignment.Center, VerticalAlignment.Center);
				return;
			}
			const float axisW = 64, axisH = 22, top = 10;
			var plot = new RectF(r.Left, r.Top + top, r.Width - axisW, r.Height - axisH - top);
			double min = Bars.Min(b => b.Close), max = Bars.Max(b => b.Close);
			var pad = (max - min) * 0.08;
			if (pad < 1e-9) pad = Math.Max(1, max * 0.01);
			min -= pad; max += pad;
			float X(int i) => plot.Left + i * plot.Width / (Bars.Count - 1);
			float Y(double v) => plot.Top + (float)((max - v) / (max - min) * plot.Height);

			// Grid and price axis.
			canvas.StrokeColor = C.Border;
			canvas.StrokeSize = 1;
			canvas.StrokeDashPattern = [3, 4];
			canvas.FontSize = 11;
			canvas.FontColor = muted;
			for (int k = 0; k <= 4; k++)
			{
				var v = min + (max - min) * k / 4;
				var y = Y(v);
				canvas.DrawLine(plot.Left, y, plot.Right, y);
				canvas.DrawString(Price(v), plot.Right + 8, y - 7, axisW - 8, 14, HorizontalAlignment.Left, VerticalAlignment.Center);
			}
			canvas.StrokeDashPattern = null;

			// Date axis: first, middle, last.
			foreach (var i in new[] { 0, Bars.Count / 2, Bars.Count - 1 })
			{
				var align = i == 0 ? HorizontalAlignment.Left : i == Bars.Count - 1 ? HorizontalAlignment.Right : HorizontalAlignment.Center;
				var x = X(i);
				var bx = align switch { HorizontalAlignment.Left => x, HorizontalAlignment.Right => x - 80, _ => x - 40 };
				canvas.DrawString(Bars[i].Date.ToString("dd/MM/yy", CultureInfo.InvariantCulture), bx, plot.Bottom + 6, 80, 14, align, VerticalAlignment.Top);
			}

			var color = C.Change(Bars[^1].Close - Bars[0].Close);
			var path = new PathF();
			for (int i = 0; i < Bars.Count; i++)
			{
				if (i == 0) path.MoveTo(X(i), Y(Bars[i].Close));
				else path.LineTo(X(i), Y(Bars[i].Close));
			}
			var fill = new PathF(path);
			fill.LineTo(plot.Right, plot.Bottom);
			fill.LineTo(plot.Left, plot.Bottom);
			fill.Close();
			canvas.SetFillPaint(new LinearGradientPaint
			{
				StartColor = color.WithAlpha(0.30f), EndColor = color.WithAlpha(0f),
				StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
			}, plot);
			canvas.FillPath(fill);
			canvas.StrokeColor = color;
			canvas.StrokeSize = 2.2f;
			canvas.StrokeLineJoin = LineJoin.Round;
			canvas.DrawPath(path);

			// Last price marker.
			var lx = X(Bars.Count - 1);
			var ly = Y(Bars[^1].Close);
			canvas.FillColor = color.WithAlpha(0.25f);
			canvas.FillCircle(lx, ly, 7);
			canvas.FillColor = color;
			canvas.FillCircle(lx, ly, 3.5f);

			if (Hover is int h && h >= 0 && h < Bars.Count)
			{
				var x = X(h);
				var y = Y(Bars[h].Close);
				canvas.StrokeColor = muted;
				canvas.StrokeSize = 1;
				canvas.StrokeDashPattern = [2, 3];
				canvas.DrawLine(x, plot.Top, x, plot.Bottom);
				canvas.StrokeDashPattern = null;
				canvas.FillColor = C.Surface;
				canvas.FillCircle(x, y, 5);
				canvas.StrokeColor = color;
				canvas.StrokeSize = 2;
				canvas.DrawCircle(x, y, 5);

				var pct = (Bars[h].Close / Bars[0].Close - 1) * 100;
				var line1 = Price(Bars[h].Close);
				var line2 = $"{Bars[h].Date:dd/MM/yyyy} · {Fmt.Pct(pct)}";
				const float bw = 150, bh = 42;
				var bx = Math.Clamp(x - bw / 2, plot.Left, plot.Right - bw);
				var by = plot.Top;
				canvas.FillColor = C.IsDark ? Color.FromArgb("#0F1626") : Colors.White;
				canvas.StrokeColor = C.Border;
				canvas.FillRoundedRectangle(bx, by, bw, bh, 8);
				canvas.DrawRoundedRectangle(bx, by, bw, bh, 8);
				canvas.FontColor = C.Text;
				canvas.FontSize = 13;
				canvas.Font = new Microsoft.Maui.Graphics.Font("OpenSansSemibold");
				canvas.DrawString(line1, bx + 10, by + 5, bw - 20, 16, HorizontalAlignment.Left, VerticalAlignment.Center);
				canvas.Font = Microsoft.Maui.Graphics.Font.Default;
				canvas.FontColor = muted;
				canvas.FontSize = 11;
				canvas.DrawString(line2, bx + 10, by + 22, bw - 20, 14, HorizontalAlignment.Left, VerticalAlignment.Center);
			}
		}
	}

	readonly D _d = new();

	public PriceChart()
	{
		Drawable = _d;
		HeightRequest = 260;
		BackgroundColor = Colors.Transparent;
		StartHoverInteraction += (_, e) => Track(e.Touches.FirstOrDefault());
		MoveHoverInteraction += (_, e) => Track(e.Touches.FirstOrDefault());
		EndHoverInteraction += (_, _) => { _d.Hover = null; Invalidate(); };
		StartInteraction += (_, e) => Track(e.Touches.FirstOrDefault());
		DragInteraction += (_, e) => Track(e.Touches.FirstOrDefault());
		EndInteraction += (_, _) => { _d.Hover = null; Invalidate(); };
	}

	public void SetData(List<Bar> bars, Market market)
	{
		_d.Bars = bars;
		_d.Market = market;
		_d.Hover = null;
		Invalidate();
	}

	void Track(PointF p)
	{
		if (_d.Bars.Count < 2 || Width <= 64) return;
		var plotW = Width - 64;
		var i = (int)Math.Round(p.X / plotW * (_d.Bars.Count - 1));
		_d.Hover = Math.Clamp(i, 0, _d.Bars.Count - 1);
		Invalidate();
	}
}

/// <summary>Lays children out in as many equal columns as fit the width.</summary>
public sealed class AutoGrid : Grid
{
	readonly List<View> _items = [];
	int _cols;

	public double MinItemWidth { get; set; } = 240;
	public int MaxColumns { get; set; } = 6;

	public AutoGrid()
	{
		ColumnSpacing = 14;
		RowSpacing = 14;
		SizeChanged += (_, _) => Arrange(false);
	}

	public void SetItems(IEnumerable<View> views)
	{
		_items.Clear();
		_items.AddRange(views);
		Arrange(true);
	}

	void Arrange(bool force)
	{
		var w = Width > 0 ? Width : 800;
		var cols = Math.Clamp((int)((w + ColumnSpacing) / (MinItemWidth + ColumnSpacing)), 1, MaxColumns);
		if (!force && cols == _cols) return;
		_cols = cols;
		Children.Clear();
		ColumnDefinitions.Clear();
		RowDefinitions.Clear();
		for (int c = 0; c < cols; c++) ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		var rows = (_items.Count + cols - 1) / cols;
		for (int r = 0; r < rows; r++) RowDefinitions.Add(new RowDefinition(GridLength.Auto));
		for (int i = 0; i < _items.Count; i++)
			this.Add(_items[i], i % cols, i / cols);
	}
}
