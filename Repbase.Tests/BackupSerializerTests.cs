using Repbase.Core.Models;
using Repbase.Core.Services;

namespace Repbase.Tests;

public class BackupSerializerTests
{
    [Fact]
    public void RoundTrip_ValidEnvelope_PreservesAllEntitiesAndIds()
    {
        var now = new DateTimeOffset(2026, 12, 23, 21, 0, 0, TimeSpan.Zero);
        var original = new BackupEnvelope
        {
            SchemaVersion = BackupEnvelope.CurrentSchemaVersion,
            AppVersion = "1.0",
            ExportedAtUtc = now,
            Exercises =
            [
                new ExerciseEntity { Id = 7, Name = "Przysiad ze sztangą", MuscleGroup = MuscleGroup.Legs, SeedKey = "back-squat" }
            ],
            Plans =
            [
                new WorkoutPlanEntity { Id = 3, Name = "FBW A", CreatedAtUtc = now }
            ],
            PlanExercises =
            [
                new PlanExerciseEntity { Id = 11, PlanId = 3, ExerciseId = 7, SortOrder = 0, DefaultSets = 4, RestSeconds = 120 }
            ],
            Sessions =
            [
                new WorkoutSessionEntity { Id = 21, PlanId = 3, PlanNameSnapshot = "FBW A", StartedAtUtc = now, FinishedAtUtc = now.AddMinutes(50), IsCompleted = true }
            ],
            Sets =
            [
                new WorkoutSetEntity { Id = 41, SessionId = 21, ExerciseId = 7, ExerciseOrder = 0, SetOrder = 0, WeightKg = 100.5, Reps = 5, IsCompleted = true }
            ]
        };

        var json = BackupSerializer.SerializeJson(original);
        var restored = BackupSerializer.DeserializeAndValidateJson(json);

        Assert.Equal(BackupEnvelope.CurrentSchemaVersion, restored.SchemaVersion);
        Assert.Equal(7, Assert.Single(restored.Exercises).Id);
        Assert.Equal(3, Assert.Single(restored.Plans).Id);
        Assert.Equal(11, Assert.Single(restored.PlanExercises).Id);
        Assert.Equal(21, Assert.Single(restored.Sessions).Id);
        Assert.Equal(100.5, Assert.Single(restored.Sets).WeightKg);
    }

    [Fact]
    public void Deserialize_UnsupportedSchemaVersion_Throws()
    {
        const string json = """{ "schemaVersion": 99, "exercises": [] }""";
        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson(json));
    }

    [Fact]
    public void Deserialize_EmptyObject_Throws()
    {
        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson("{}"));
        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson("""{ "foo": 123 }"""));
    }

    [Fact]
    public void Deserialize_LegacyV1WithoutOrWithSchemaVersion_ImportsCleanly()
    {
        const string legacyNoVersion = """
        {
          "exercises": [ { "id": 1, "name": "Przysiad", "muscleGroup": 2 } ],
          "plans": [],
          "planExercises": [],
          "sessions": [],
          "sets": []
        }
        """;

        const string legacyV1 = """
        {
          "schemaVersion": 1,
          "exercises": [ { "id": 1, "name": "Wyciskanie", "muscleGroup": 0 } ]
        }
        """;

        var fromNoVersion = BackupSerializer.DeserializeAndValidateJson(legacyNoVersion);
        var fromV1 = BackupSerializer.DeserializeAndValidateJson(legacyV1);

        Assert.Equal(1, fromNoVersion.SchemaVersion);
        Assert.Empty(fromNoVersion.BodyMeasurements);
        Assert.Single(fromNoVersion.Exercises);

        Assert.Equal(1, fromV1.SchemaVersion);
        Assert.Empty(fromV1.BodyMeasurements);
        Assert.Single(fromV1.Exercises);
    }

    [Fact]
    public void Deserialize_DuplicateIds_Throws()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "exercises": [
            { "id": 1, "name": "A", "muscleGroup": 0 },
            { "id": 1, "name": "B", "muscleGroup": 1 }
          ]
        }
        """;
        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson(json));
    }

    [Fact]
    public void Deserialize_BrokenForeignKey_Throws()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "exercises": [ { "id": 1, "name": "A", "muscleGroup": 0 } ],
          "plans": [ { "id": 2, "name": "FBW" } ],
          "planExercises": [ { "id": 3, "planId": 2, "exerciseId": 999 } ]
        }
        """;
        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson(json));
    }

    [Fact]
    public void Deserialize_NegativeWeightOrReps_Throws()
    {
        const string negativeWeightJson = """
        {
          "schemaVersion": 1,
          "exercises": [ { "id": 1, "name": "A", "muscleGroup": 0 } ],
          "sessions": [ { "id": 1, "planNameSnapshot": "FBW", "isCompleted": true } ],
          "sets": [ { "id": 1, "sessionId": 1, "exerciseId": 1, "weightKg": -20, "reps": 5 } ]
        }
        """;
        const string negativeRepsJson = """
        {
          "schemaVersion": 1,
          "exercises": [ { "id": 1, "name": "A", "muscleGroup": 0 } ],
          "sessions": [ { "id": 1, "planNameSnapshot": "FBW", "isCompleted": true } ],
          "sets": [ { "id": 1, "sessionId": 1, "exerciseId": 1, "weightKg": 20, "reps": -1 } ]
        }
        """;

        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson(negativeWeightJson));
        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson(negativeRepsJson));
    }

    [Fact]
    public void CsvExporter_UsesSemicolonAndNeutralizesFormulaInjection()
    {
        var now = new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
        var sessions = new[]
        {
            new WorkoutSessionEntity { Id = 1, PlanNameSnapshot = "Push;A", StartedAtUtc = now, FinishedAtUtc = now, IsCompleted = true, Notes = "=cmd|calc" }
        };
        var sets = new[]
        {
            new WorkoutSetEntity
            {
                Id = 1,
                SessionId = 1,
                ExerciseId = 1,
                WeightKg = 82.5,
                Reps = 8,
                IsCompleted = true,
                EffortMode = EffortMode.Rpe,
                EffortValue = 8.5,
                Note = " =SUM(1,1)"
            }
        };
        var exercises = new[]
        {
            new ExerciseEntity { Id = 1, Name = "Wyciskanie", MuscleGroup = MuscleGroup.Chest }
        };

        var csv = CsvExporter.BuildHistoryCsv(sessions, sets, exercises);

        Assert.Contains(CsvExporter.Header, csv);
        Assert.Contains("\r\n", csv);
        Assert.Contains("2026-12-23 18:00:00", csv);
        Assert.Contains("\"Push;A\"", csv);
        Assert.Contains("82,5", csv);
        Assert.Contains("RPE;8,5", csv);
        Assert.Contains("'=cmd|calc", csv);
        Assert.Contains("' =SUM(1,1)", csv);
    }

    [Fact]
    public void Deserialize_NullSchemaVersionWithoutSections_Throws()
    {
        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson("""{ "schemaVersion": null }"""));
    }

    [Fact]
    public void Deserialize_InvalidMuscleGroupOrEffortMode_Throws()
    {
        const string badMuscle = """
        {
          "schemaVersion": 2,
          "exercises": [ { "id": 1, "name": "Test", "muscleGroup": 999 } ]
        }
        """;
        const string badEffort = """
        {
          "schemaVersion": 2,
          "exercises": [ { "id": 1, "name": "Test", "muscleGroup": 0 } ],
          "sessions": [ { "id": 1, "planNameSnapshot": "A", "isCompleted": true } ],
          "sets": [ { "id": 1, "sessionId": 1, "exerciseId": 1, "weightKg": 50, "reps": 5, "effortMode": 99 } ]
        }
        """;

        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson(badMuscle));
        Assert.Throws<InvalidDataException>(() => BackupSerializer.DeserializeAndValidateJson(badEffort));
    }

    [Fact]
    public void CsvExporter_Measurements_UsesSemicolonPolishDecimalAndNeutralizesFormulas()
    {
        var now = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);
        var measurements = new[]
        {
            new BodyMeasurementEntity
            {
                Id = 1,
                MeasuredAtUtc = now,
                WeightKg = 81.25,
                WaistCm = 84.5,
                Note = "=SUM(1,2);test"
            }
        };

        var csv = CsvExporter.BuildMeasurementsCsv(measurements);

        Assert.Contains(CsvExporter.MeasurementsHeader, csv);
        Assert.Contains("81,25", csv);
        Assert.Contains("84,5", csv);
        Assert.Contains("\"'=SUM(1,2);test\"", csv);
    }
}
