using SetFlow.Core.Models;

namespace SetFlow.Core.Services;

public static class ExerciseSeedData
{
    public static IReadOnlyList<ExerciseEntity> CreateDefaultExercises() =>
    [
        new() { SeedKey = "bench-press-barbell", Name = "Wyciskanie sztangi na ławce płaskiej", MuscleGroup = MuscleGroup.Chest },
        new() { SeedKey = "incline-db-press", Name = "Wyciskanie hantli na skosie dodatnim", MuscleGroup = MuscleGroup.Chest },
        new() { SeedKey = "cable-fly", Name = "Rozpiętki na bramie", MuscleGroup = MuscleGroup.Chest },
        new() { SeedKey = "dips-chest", Name = "Pompki na poręczach (dipy)", MuscleGroup = MuscleGroup.Chest },
        new() { SeedKey = "pull-up", Name = "Podciąganie na drążku", MuscleGroup = MuscleGroup.Back },
        new() { SeedKey = "lat-pulldown", Name = "Ściąganie drążka wyciągu górnego", MuscleGroup = MuscleGroup.Back },
        new() { SeedKey = "barbell-row", Name = "Wiosłowanie sztangą w opadzie", MuscleGroup = MuscleGroup.Back },
        new() { SeedKey = "db-row", Name = "Wiosłowanie hantlem jednorącz", MuscleGroup = MuscleGroup.Back },
        new() { SeedKey = "deadlift", Name = "Martwy ciąg klasyczny", MuscleGroup = MuscleGroup.Back },
        new() { SeedKey = "back-squat", Name = "Przysiad ze sztangą", MuscleGroup = MuscleGroup.Legs },
        new() { SeedKey = "rdl", Name = "Rumuński martwy ciąg", MuscleGroup = MuscleGroup.Glutes },
        new() { SeedKey = "leg-press", Name = "Wypychanie nóg na suwnicy", MuscleGroup = MuscleGroup.Legs },
        new() { SeedKey = "bulgarian-split-squat", Name = "Przysiad bułgarski", MuscleGroup = MuscleGroup.Legs },
        new() { SeedKey = "leg-extension", Name = "Prostowanie nóg na maszynie", MuscleGroup = MuscleGroup.Legs },
        new() { SeedKey = "leg-curl", Name = "Uginanie nóg na maszynie", MuscleGroup = MuscleGroup.Legs },
        new() { SeedKey = "calf-raise", Name = "Wspięcia na palce stojąc", MuscleGroup = MuscleGroup.Calves },
        new() { SeedKey = "ohp-barbell", Name = "Wyciskanie sztangi nad głowę", MuscleGroup = MuscleGroup.Shoulders },
        new() { SeedKey = "lateral-raise", Name = "Wznosy hantli bokiem", MuscleGroup = MuscleGroup.Shoulders },
        new() { SeedKey = "barbell-curl", Name = "Uginanie ramion ze sztangą", MuscleGroup = MuscleGroup.Biceps },
        new() { SeedKey = "triceps-pushdown", Name = "Prostowanie ramion na wyciągu", MuscleGroup = MuscleGroup.Triceps },
        new() { SeedKey = "plank", Name = "Deska (plank)", MuscleGroup = MuscleGroup.Core, Notes = "Powtórzenia możesz liczyć jako sekundy." }
    ];
}
