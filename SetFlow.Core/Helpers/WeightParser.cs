using System.Globalization;

namespace SetFlow.Core.Helpers;

public static class WeightParser
{
    private static readonly CultureInfo PolishCulture = CultureInfo.GetCultureInfo("pl-PL");

    public static bool TryParseKg(string? input, out double weightKg)
    {
        weightKg = 0;

        if (string.IsNullOrWhiteSpace(input))
            return false;

        var normalized = input.Trim().Replace(',', '.');

        if (!double.TryParse(
                normalized,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var parsed))
            return false;

        if (double.IsNaN(parsed) || double.IsInfinity(parsed) || parsed < 0)
            return false;

        weightKg = parsed;
        return true;
    }

    public static string FormatKg(double weightKg) =>
        weightKg.ToString("0.##", PolishCulture);

    public static string FormatKgInvariant(double weightKg) =>
        weightKg.ToString("0.##", CultureInfo.InvariantCulture);
}
