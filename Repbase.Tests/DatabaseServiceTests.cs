using Repbase.Core.Models;
using Repbase.Core.Services;
using SQLite;

namespace Repbase.Tests;

public sealed class DatabaseServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public DatabaseServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"repbase-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "test.db3");
    }

    public void Dispose()
    {
        SQLiteAsyncConnection.ResetPool();
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
            // Ignoruj ewentualne blokady plików na Windowsie po testach
        }
    }

    [Fact]
    public async Task InitializeAsync_FreshDb_StartsWithEmptyExercises()
    {
        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        var exercises = await db.GetExercisesAsync(includeArchived: true);
        Assert.Empty(exercises);

        var reopened = new DatabaseService(_dbPath);
        await reopened.InitializeAsync();
        Assert.Empty(await reopened.GetExercisesAsync(includeArchived: true));
    }

    [Fact]
    public async Task GetOrCreateExerciseAsync_DeduplicatesAndUnarchives()
    {
        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        var first = await db.GetOrCreateExerciseAsync("  Przysiad ze sztangą ", MuscleGroup.Legs);
        var second = await db.GetOrCreateExerciseAsync("przysiad ze sztangą", MuscleGroup.Chest);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal("Przysiad ze sztangą", second.Name);
        Assert.Single(await db.GetExercisesAsync());

        // Zarchiwizowane ćwiczenie ma zostać przywrócone przy ponownym dodaniu
        first.IsArchived = true;
        await db.SaveExerciseAsync(first);
        Assert.Empty(await db.GetExercisesAsync());

        var restored = await db.GetOrCreateExerciseAsync("PRZYSIAD ZE SZTANGĄ", MuscleGroup.Legs);
        Assert.Equal(first.Id, restored.Id);
        Assert.False(restored.IsArchived);
        Assert.Single(await db.GetExercisesAsync());
    }

    [Fact]
    public async Task DeleteUnusedExercisesAsync_KeepsUsedExercises()
    {
        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        var used = await db.GetOrCreateExerciseAsync("Wyciskanie", MuscleGroup.Chest);
        _ = await db.GetOrCreateExerciseAsync("Nieużywane", MuscleGroup.Back);

        var session = await db.StartSessionAsync(null, DateTimeOffset.UtcNow);
        await db.SaveSetAsync(new WorkoutSetEntity { SessionId = session.Id, ExerciseId = used.Id, ExerciseOrder = 0, SetOrder = 0, WeightKg = 60, Reps = 8, IsCompleted = true });

        var deleted = await db.DeleteUnusedExercisesAsync();
        Assert.Equal(1, deleted);
        Assert.Equal(used.Id, Assert.Single(await db.GetExercisesAsync()).Id);
    }

    [Fact]
    public async Task GetOrCreateExerciseAsync_EmptyName_Throws()
    {
        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => db.GetOrCreateExerciseAsync("   ", MuscleGroup.Chest));
    }

    [Fact]
    public async Task BackupRoundTrip_CompletelyEmptyDatabase_SucceedsWithoutSeededExercises()
    {
        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        var now = new DateTimeOffset(2026, 12, 23, 22, 0, 0, TimeSpan.Zero);
        var exported = await db.ExportBackupAsync("2.0.0", now);

        Assert.Empty(exported.Exercises);
        Assert.Empty(exported.Plans);
        Assert.Empty(exported.Sessions);
        Assert.Empty(exported.Sets);
        Assert.Empty(exported.BodyMeasurements);

        var json = BackupSerializer.SerializeJson(exported);
        var parsed = BackupSerializer.DeserializeAndValidateJson(json);

        await db.ReplaceAllDataAsync(parsed);
        Assert.Empty(await db.GetExercisesAsync(includeArchived: true));
        Assert.Empty(await db.GetPlansAsync());
        Assert.Empty(await db.GetCompletedSessionsAsync());
        Assert.Empty(await db.GetBodyMeasurementsAsync());
    }

    [Fact]
    public async Task InitializeAsync_NewerSchemaVersion_ThrowsBeforeMutatingDb()
    {
        using (var raw = new SQLiteConnection(_dbPath))
        {
            raw.CreateTable<AppMetadataEntity>();
            raw.Insert(new AppMetadataEntity { Id = 1, SchemaVersion = 99, SeedCompleted = true });
        }

        var db = new DatabaseService(_dbPath);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.InitializeAsync());

        // Upewnij się, że nie powstała tabela Exercises (guard zadziałał PRZED DDL)
        using (var verify = new SQLiteConnection(_dbPath, SQLiteOpenFlags.ReadOnly))
        {
            var exercisesTableCount = verify.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Exercises'");
            Assert.Equal(0, exercisesTableCount);
        }
    }

    [Fact]
    public async Task GetSetsForSessionsAsync_ReturnsOnlyRequestedSessionsInOrder()
    {
        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        var ex = await db.GetOrCreateExerciseAsync("Wyciskanie", MuscleGroup.Chest);
        var s1 = await db.StartSessionAsync(null, DateTimeOffset.UtcNow, abandonExisting: true);
        await db.SaveSetAsync(new WorkoutSetEntity { SessionId = s1.Id, ExerciseId = ex.Id, ExerciseOrder = 0, SetOrder = 0, WeightKg = 60, Reps = 10, IsCompleted = true });
        await db.CompleteSessionAsync(s1.Id, DateTimeOffset.UtcNow);

        var s2 = await db.StartSessionAsync(null, DateTimeOffset.UtcNow.AddMinutes(5), abandonExisting: true);
        await db.SaveSetAsync(new WorkoutSetEntity { SessionId = s2.Id, ExerciseId = ex.Id, ExerciseOrder = 0, SetOrder = 0, WeightKg = 80, Reps = 8, IsCompleted = true });
        await db.CompleteSessionAsync(s2.Id, DateTimeOffset.UtcNow.AddMinutes(20));

        var batch = await db.GetSetsForSessionsAsync([s1.Id]);

        var single = Assert.Single(batch);
        Assert.Equal(s1.Id, single.SessionId);
        Assert.Equal(60, single.WeightKg);
    }

    [Fact]
    public async Task ReplaceAllDataAsync_PreservesExactIdsAndRoundTripsBackup()
    {
        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        var now = new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
        var backup = new BackupEnvelope
        {
            SchemaVersion = BackupEnvelope.CurrentSchemaVersion,
            AppVersion = "1.0",
            ExportedAtUtc = now,
            Exercises =
            [
                new ExerciseEntity { Id = 42, Name = "Testowe", MuscleGroup = MuscleGroup.Chest }
            ],
            Plans =
            [
                new WorkoutPlanEntity { Id = 7, Name = "Plan Test", CreatedAtUtc = now }
            ],
            PlanExercises =
            [
                new PlanExerciseEntity { Id = 13, PlanId = 7, ExerciseId = 42, SortOrder = 0, DefaultSets = 4, RestSeconds = 90 }
            ],
            Sessions =
            [
                new WorkoutSessionEntity { Id = 19, PlanId = 7, PlanNameSnapshot = "Plan Test", StartedAtUtc = now, FinishedAtUtc = now.AddMinutes(40), IsCompleted = true }
            ],
            Sets =
            [
                new WorkoutSetEntity { Id = 55, SessionId = 19, ExerciseId = 42, ExerciseOrder = 0, SetOrder = 0, WeightKg = 92.5, Reps = 6, IsCompleted = true }
            ]
        };

        await db.ReplaceAllDataAsync(backup);
        var exported = await db.ExportBackupAsync("1.0", now);

        Assert.Equal(42, Assert.Single(exported.Exercises).Id);
        Assert.Equal(7, Assert.Single(exported.Plans).Id);
        Assert.Equal(13, Assert.Single(exported.PlanExercises).Id);
        Assert.Equal(19, Assert.Single(exported.Sessions).Id);
        Assert.Equal(55, Assert.Single(exported.Sets).Id);
        Assert.Equal(92.5, exported.Sets[0].WeightKg);
    }

    [Fact]
    public async Task InitializeAsync_MigratesV1DatabaseToV2WithoutDataLossAndCreatesBackup()
    {
        var t = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        // Symuluj realną bazę MVP (schemaVersion = 1, brak kolumn V2 i brak tabeli BodyMeasurements)
        using (var raw = new SQLiteConnection(_dbPath))
        {
            raw.Execute("CREATE TABLE AppMetadata (Id INTEGER PRIMARY KEY, SchemaVersion INTEGER, SeedCompleted INTEGER)");
            raw.Execute("INSERT INTO AppMetadata (Id, SchemaVersion, SeedCompleted) VALUES (1, 1, 1)");
            raw.Execute("CREATE TABLE Exercises (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, MuscleGroup INTEGER, Notes TEXT, SeedKey TEXT, IsArchived INTEGER)");
            raw.Execute("INSERT INTO Exercises (Id, Name, MuscleGroup, Notes, SeedKey, IsArchived) VALUES (10, 'Przysiad', 2, 'Notatka MVP', 'back-squat', 0)");
            raw.Execute("CREATE TABLE WorkoutPlans (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Notes TEXT, CreatedAtUtc INTEGER)");
            raw.Execute("CREATE TABLE PlanExercises (Id INTEGER PRIMARY KEY AUTOINCREMENT, PlanId INTEGER, ExerciseId INTEGER, SortOrder INTEGER, DefaultSets INTEGER, RestSeconds INTEGER)");
            raw.Execute("CREATE TABLE WorkoutSessions (Id INTEGER PRIMARY KEY AUTOINCREMENT, PlanId INTEGER, PlanNameSnapshot TEXT NOT NULL, StartedAtUtc INTEGER, FinishedAtUtc INTEGER, IsCompleted INTEGER, Notes TEXT)");
            raw.Execute("INSERT INTO WorkoutSessions (Id, PlanId, PlanNameSnapshot, StartedAtUtc, FinishedAtUtc, IsCompleted, Notes) VALUES (20, NULL, 'Szybki trening', ?, ?, 1, 'Dobry dzień')", t, t);
            raw.Execute("CREATE TABLE WorkoutSets (Id INTEGER PRIMARY KEY AUTOINCREMENT, SessionId INTEGER, ExerciseId INTEGER, ExerciseOrder INTEGER, SetOrder INTEGER, WeightKg REAL, Reps INTEGER, IsWarmup INTEGER, IsCompleted INTEGER)");
            raw.Execute("INSERT INTO WorkoutSets (Id, SessionId, ExerciseId, ExerciseOrder, SetOrder, WeightKg, Reps, IsWarmup, IsCompleted) VALUES (30, 20, 10, 0, 0, 100, 5, 0, 1)");
        }

        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        // Kopia bezpieczeństwa v1 powstała PRZED migracją
        var bakPath = _dbPath + ".v1.bak";
        Assert.True(File.Exists(bakPath));
        using (var bakCheck = new SQLiteConnection(bakPath, SQLiteOpenFlags.ReadOnly))
        {
            var hasBodyTableInBak = bakCheck.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'BodyMeasurements'");
            Assert.Equal(0, hasBodyTableInBak);
        }

        // Istniejące dane i notatki z MVP przetrwały migrację
        var ex = await db.GetExerciseByIdAsync(10);
        Assert.NotNull(ex);
        Assert.Equal("Notatka MVP", ex.Notes);

        var session = await db.GetSessionByIdAsync(20);
        Assert.NotNull(session);
        Assert.Equal("Dobry dzień", session.Notes);

        var sets = await db.GetSessionSetsAsync(20);
        var migratedSet = Assert.Single(sets);
        Assert.Equal(100, migratedSet.WeightKg);
        Assert.Null(migratedSet.EffortValue);

        // Nowe pola V2 i tabela pomiarów działają bez problemu
        migratedSet.EffortValue = 8.5;
        migratedSet.EffortMode = EffortMode.Rpe;
        migratedSet.Note = "Ciężko ale czysto";
        await db.SaveSetAsync(migratedSet);

        var measurementId = await db.SaveBodyMeasurementAsync(new BodyMeasurementEntity
        {
            MeasuredAtUtc = t.AddDays(1),
            WeightKg = 81.2,
            Note = "Na czczo"
        });
        Assert.True(measurementId > 0);
        Assert.Single(await db.GetBodyMeasurementsAsync());
    }
}
