using Microsoft.Maui.Graphics;
using SetFlow.Core.Models;

namespace SetFlow.Controls;

public sealed class ActivityHeatmapDrawable : IDrawable
{
    private static readonly Color[] LevelColors =
    [
        Color.FromArgb("#171719"), // 0 - brak
        Color.FromArgb("#163329"), // 1
        Color.FromArgb("#1E5641"), // 2
        Color.FromArgb("#26805C"), // 3
        Color.FromArgb("#34D399")  // 4 - max
    ];

    private static readonly Color FutureCellColor = Color.FromArgb("#131315");
    private static readonly Color LabelColor = Color.FromArgb("#76767F");
    private static readonly Color SelectedStroke = Color.FromArgb("#F2F2F3");

    private const float CellGap = 3f;
    private volatile (RectF Rect, DateOnly Date)[] _hitCells = [];

    public IReadOnlyList<ActivityDayDto> Days { get; set; } = [];
    public DateOnly? SelectedDate { get; set; }

    public DateOnly? HitTest(PointF point)
    {
        var cells = _hitCells;
        const float halfGap = CellGap / 2f;

        foreach (var (rect, date) in cells)
        {
            var expanded = new RectF(
                rect.X - halfGap,
                rect.Y - halfGap,
                rect.Width + CellGap,
                rect.Height + CellGap);
            if (expanded.Contains(point))
                return date;
        }

        return null;
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0 || Days.Count == 0)
        {
            _hitCells = [];
            return;
        }

        canvas.SaveState();
        canvas.Antialias = true;

        const int rows = 7;
        const float gap = CellGap;
        const float corner = 3f;
        const float labelWidth = 18f;
        const float outerPad = 2f;

        var columns = (int)Math.Ceiling(Days.Count / (double)rows);
        if (columns <= 0)
        {
            _hitCells = [];
            canvas.RestoreState();
            return;
        }

        var innerWidth = Math.Max(1f, dirtyRect.Width - (outerPad * 2f));
        var innerHeight = Math.Max(1f, dirtyRect.Height - (outerPad * 2f));
        var availableWidth = Math.Max(1f, innerWidth - labelWidth - (gap * (columns - 1)));
        var availableHeight = Math.Max(1f, innerHeight - (gap * (rows - 1)));
        var cellSize = Math.Min(availableWidth / columns, availableHeight / rows);

        var gridHeight = (rows * cellSize) + ((rows - 1) * gap);
        var startY = dirtyRect.Top + outerPad + Math.Max(0f, (innerHeight - gridHeight) / 2f);
        var gridWidth = (columns * cellSize) + ((columns - 1) * gap);
        var startX = dirtyRect.Left + outerPad + labelWidth + Math.Max(0f, (innerWidth - labelWidth - gridWidth) / 2f);

        // Etykiety wybranych dni tygodnia (Pn, Śr, Pt, Nd)
        canvas.FontColor = LabelColor;
        canvas.FontSize = 9f;
        (int Row, string Label)[] weekdayLabels = [(0, "P"), (2, "Ś"), (4, "P"), (6, "N")];
        foreach (var (row, label) in weekdayLabels)
        {
            var y = startY + row * (cellSize + gap);
            canvas.DrawString(
                label,
                dirtyRect.Left + outerPad,
                y,
                labelWidth - 4f,
                cellSize,
                HorizontalAlignment.Right,
                VerticalAlignment.Center);
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        var nextHitCells = new (RectF Rect, DateOnly Date)[Days.Count];

        for (var i = 0; i < Days.Count; i++)
        {
            var col = i / rows;
            var row = i % rows;
            var day = Days[i];

            var x = startX + col * (cellSize + gap);
            var y = startY + row * (cellSize + gap);
            var rect = new RectF(x, y, cellSize, cellSize);

            var level = Math.Clamp(day.IntensityLevel, 0, LevelColors.Length - 1);
            canvas.FillColor = day.Date > today && level == 0
                ? FutureCellColor
                : LevelColors[level];
            canvas.FillRoundedRectangle(rect, corner);

            if (SelectedDate.HasValue && SelectedDate.Value == day.Date)
            {
                canvas.StrokeColor = SelectedStroke;
                canvas.StrokeSize = 1.4f;
                canvas.DrawRoundedRectangle(rect, corner);
            }

            nextHitCells[i] = (rect, day.Date);
        }

        _hitCells = nextHitCells;
        canvas.RestoreState();
    }

    public static Color GetLevelColor(int level) =>
        LevelColors[Math.Clamp(level, 0, LevelColors.Length - 1)];
}
