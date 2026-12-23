namespace SetFlow.Core.Models;

public enum MuscleGroup
{
    Chest = 0,
    Back = 1,
    Legs = 2,
    Shoulders = 3,
    Biceps = 4,
    Triceps = 5,
    Core = 6,
    Glutes = 7,
    Calves = 8,
    FullBody = 9
}

public static class MuscleGroupLabels
{
    public static string GetPolishName(MuscleGroup group) => group switch
    {
        MuscleGroup.Chest => "Klatka",
        MuscleGroup.Back => "Plecy",
        MuscleGroup.Legs => "Nogi",
        MuscleGroup.Shoulders => "Barki",
        MuscleGroup.Biceps => "Biceps",
        MuscleGroup.Triceps => "Triceps",
        MuscleGroup.Core => "Brzuch",
        MuscleGroup.Glutes => "Pośladki",
        MuscleGroup.Calves => "Łydki",
        MuscleGroup.FullBody => "Całe ciało",
        _ => group.ToString()
    };
}
