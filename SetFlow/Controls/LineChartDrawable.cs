using System.Globalization;
using Microsoft.Maui.Graphics;
using SetFlow.Core.Helpers;
using SetFlow.Core.Models;

namespace SetFlow.Controls;

public sealed class LineChartDrawable : IDrawable
{
    private static readonly CultureInfo PlCulture = CultureInfo.GetCultureInfo("pl-PL");
    private static readonly Color GridLineColor = Color.FromArgb("#222225");
    private static readonly Color AxisLabelColor = Color.FromArgb("#76767F");
    private static readonly Color SurfaceDotStroke = Color.FromArgb("#171719");

    public IReadOnlyList<ProgressPointDto> Points { get; set; } = [];
    public Color LineColor { get; set; } = Color.FromArgb("#34D399");
    public string UnitSuffix { get; set; } = "kg";
    public string DateFormat { get; set; } = "dd.MM";

    private string FormatAxisValue(double value)
    {
        var num = Math.Abs(value) >= 10000
            ? $"{(value / 1000.0).ToString("0.#", PlCulture)}k"
            : WeightParser.FormatKg(value);

        return string.IsNullOrWhiteSpace(UnitSuffix) ? num : $"{num} {UnitSuffix}";
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0)
            return;

        canvas.SaveState();
        canvas.Antialias = true;

        var padLeft = string.IsNullOrWhiteSpace(UnitSuffix) ? 50f : 62f;
        const float padRight = 14f;
        const float padTop = 14f;
        const float padBottom = 26f;

        var plotLeft = dirtyRect.Left + padLeft;
        var plotRight = dirtyRect.Right - padRight;
        var plotTop = dirtyRect.Top + padTop;
        var plotBottom = dirtyRect.Bottom - padBottom;
        var plotWidth = Math.Max(1f, plotRight - plotLeft);
        var plotHeight = Math.Max(1f, plotBottom - plotTop);

        // 4 dyskretne poziome linie siatki (bez obramowania tła)
        canvas.StrokeColor = GridLineColor;
        canvas.StrokeSize = 1f;
        const int gridSteps = 3;
        for (var i = 0; i <= gridSteps; i++)
        {
            var y = plotTop + (plotHeight * i / gridSteps);
            canvas.DrawLine(plotLeft, y, plotRight, y);
        }

        if (Points.Count == 0)
        {
            canvas.RestoreState();
            return;
        }

        canvas.FontSize = 10f;
        canvas.FontColor = AxisLabelColor;

        if (Points.Count == 1)
        {
            var single = Points[0];
            var cx = plotLeft + plotWidth / 2f;
            var cy = plotTop + plotHeight / 2f;

            // Etykieta osi Y
            canvas.DrawString(
                FormatAxisValue(single.Value),
                dirtyRect.Left,
                cy - 8f,
                padLeft - 6f,
                16f,
                HorizontalAlignment.Right,
                VerticalAlignment.Center);

            // Etykieta osi X
            canvas.DrawString(
                single.DateUtc.ToLocalTime().ToString(DateFormat, PlCulture),
                cx - 24f,
                plotBottom + 6f,
                48f,
                16f,
                HorizontalAlignment.Center,
                VerticalAlignment.Top);

            // Delikatna kropka dla pojedynczego pomiaru
            canvas.FillColor = LineColor;
            canvas.StrokeColor = SurfaceDotStroke;
            canvas.StrokeSize = 2f;
            canvas.FillCircle(cx, cy, 5f);
            canvas.DrawCircle(cx, cy, 5f);

            canvas.RestoreState();
            return;
        }

        var minVal = Points.Min(p => p.Value);
        var maxVal = Points.Max(p => p.Value);
        if (Math.Abs(maxVal - minVal) < 0.0001)
        {
            var pad = Math.Max(1.0, Math.Abs(maxVal) * 0.1);
            minVal = Math.Max(0, minVal - pad);
            maxVal += pad;
        }
        var range = maxVal - minVal;

        // Etykiety min / max osi Y
        canvas.DrawString(
            FormatAxisValue(maxVal),
            dirtyRect.Left,
            plotTop - 8f,
            padLeft - 6f,
            16f,
            HorizontalAlignment.Right,
            VerticalAlignment.Center);

        canvas.DrawString(
            FormatAxisValue(minVal),
            dirtyRect.Left,
            plotBottom - 8f,
            padLeft - 6f,
            16f,
            HorizontalAlignment.Right,
            VerticalAlignment.Center);

        // Skrajne etykiety dat osi X
        var firstDate = Points[0].DateUtc.ToLocalTime().ToString(DateFormat, PlCulture);
        var lastDate = Points[^1].DateUtc.ToLocalTime().ToString(DateFormat, PlCulture);

        canvas.DrawString(
            firstDate,
            plotLeft,
            plotBottom + 6f,
            52f,
            16f,
            HorizontalAlignment.Left,
            VerticalAlignment.Top);

        canvas.DrawString(
            lastDate,
            plotRight - 52f,
            plotBottom + 6f,
            52f,
            16f,
            HorizontalAlignment.Right,
            VerticalAlignment.Top);

        // Obliczenie współrzędnych punktów
        var coords = new PointF[Points.Count];
        for (var i = 0; i < Points.Count; i++)
        {
            var x = plotLeft + (plotWidth * i / (Points.Count - 1));
            var normalizedY = (float)((Points[i].Value - minVal) / range);
            var y = plotBottom - (normalizedY * plotHeight);
            coords[i] = new PointF(x, y);
        }

        // Gładka krzywa Beziera (poziome punkty kontrolne zapobiegają przesterowaniu)
        var linePath = new PathF();
        linePath.MoveTo(coords[0]);
        for (var i = 1; i < coords.Length; i++)
        {
            var prev = coords[i - 1];
            var curr = coords[i];
            var midX = (prev.X + curr.X) / 2f;
            linePath.CurveTo(new PointF(midX, prev.Y), new PointF(midX, curr.Y), curr);
        }

        // Subtelny gradient pod krzywą
        var fillPath = new PathF(linePath);
        fillPath.LineTo(coords[^1].X, plotBottom);
        fillPath.LineTo(coords[0].X, plotBottom);
        fillPath.Close();

        var gradient = new LinearGradientPaint
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            [
                new PaintGradientStop(0f, LineColor.WithAlpha(0.20f)),
                new PaintGradientStop(1f, LineColor.WithAlpha(0.0f))
            ]
        };

        canvas.SetFillPaint(gradient, new RectF(plotLeft, plotTop, plotWidth, plotHeight));
        canvas.FillPath(fillPath);

        // Rysowanie linii
        canvas.StrokeColor = LineColor;
        canvas.StrokeSize = 2f;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.DrawPath(linePath);

        // Dyskretne punkty danych
        canvas.FillColor = LineColor;
        canvas.StrokeColor = SurfaceDotStroke;
        canvas.StrokeSize = 1.5f;
        foreach (var pt in coords)
        {
            canvas.FillCircle(pt.X, pt.Y, 3.2f);
            canvas.DrawCircle(pt.X, pt.Y, 3.2f);
        }

        canvas.RestoreState();
    }
}
