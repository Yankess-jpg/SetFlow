using System.Globalization;
using SetFlow.Core.Models;

namespace SetFlow.Core.Helpers;

public static class EffortHelper
{
    private static readonly CultureInfo PolishCulture = CultureInfo.GetCultureInfo("pl-PL");

    public static IReadOnlyList<double> RpeOptions { get; } =
        [6.0, 6.5, 7.0, 7.5, 8.0, 8.5, 9.0, 9.5, 10.0];

    public static IReadOnlyList<double> RirOptions { get; } =
        [0, 1, 2, 3, 4, 5];

    public static IReadOnlyList<double> GetOptions(EffortMode mode) => mode switch
    {
        EffortMode.Rpe => RpeOptions,
        EffortMode.Rir => RirOptions,
        _ => []
    };

    public static bool IsValid(EffortMode mode, double value)
    {
        if (!double.IsFinite(value))
            return false;

        return mode switch
        {
            EffortMode.Rpe => value >= 6.0 && value <= 10.0 && Math.Abs((value * 2.0) - Math.Round(value * 2.0)) < 1e-6,
            EffortMode.Rir => value >= 0.0 && value <= 5.0 && Math.Abs(value - Math.Round(value)) < 1e-6,
            _ => false
        };
    }

    public static bool TryParse(EffortMode mode, string? input, out double value)
    {
        value = 0;
        if (mode == EffortMode.Off || !WeightParser.TryParseKg(input, out var parsed))
            return false;

        if (!IsValid(mode, parsed))
            return false;

        value = parsed;
        return true;
    }

    public static string FormatBadge(EffortMode mode, double? value)
    {
        if (!value.HasValue || mode == EffortMode.Off)
            return string.Empty;

        var num = value.Value.ToString("0.#", PolishCulture);
        return mode switch
        {
            EffortMode.Rpe => $"Trudność: {num}",
            EffortMode.Rir => $"Zapas: {num}",
            _ => string.Empty
        };
    }

    public static bool IsHighIntensity(EffortMode mode, double? value)
    {
        if (!value.HasValue)
            return false;

        return mode switch
        {
            EffortMode.Rpe => value.Value >= 9.0,
            EffortMode.Rir => value.Value <= 1.0,
            _ => false
        };
    }

    public static string GetModeLabel(EffortMode mode) => mode switch
    {
        EffortMode.Rpe => "Trudność serii (skala 6–10)",
        EffortMode.Rir => "Zapas powtórzeń (ile jeszcze w zapasie)",
        _ => "Wyłączony"
    };
}
