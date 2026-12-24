using Repbase.Core.Models;

namespace Repbase.Helpers;

public sealed record MuscleGroupOption(MuscleGroup Value, string Label, Color AccentColor);

public static class MuscleGroupUiHelper
{
    public static IReadOnlyList<MuscleGroupOption> AllOptions { get; } = Enum
        .GetValues<MuscleGroup>()
        .Select(g => new MuscleGroupOption(g, MuscleGroupLabels.GetPolishName(g), GetAccentColor(g)))
        .ToList();

    public static Color GetAccentColor(MuscleGroup group) => group switch
    {
        MuscleGroup.Chest => Color.FromArgb("#F59E0B"),     // AccentAmber
        MuscleGroup.Back => Color.FromArgb("#A78BFA"),      // AccentViolet
        MuscleGroup.Legs or MuscleGroup.Glutes or MuscleGroup.Calves => Color.FromArgb("#60A5FA"), // AccentBlue
        MuscleGroup.Shoulders or MuscleGroup.Core => Color.FromArgb("#FB7185"), // AccentCoral
        _ => Color.FromArgb("#34D399")                      // AccentEmerald
    };

    public static MuscleGroupOption GetOption(MuscleGroup group) =>
        AllOptions.FirstOrDefault(o => o.Value == group) ?? AllOptions[0];
}
