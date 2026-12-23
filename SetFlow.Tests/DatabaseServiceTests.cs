using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SQLite;

namespace SetFlow.Tests;

public sealed class DatabaseServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public DatabaseServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"setflow-tests-{Guid.NewGuid():N}");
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
    public async Task InitializeAsync_FreshDb_SeedsDefaultExercisesOnce()
    {
        var db = new DatabaseService(_dbPath);
        await db.InitializeAsync();

        var exercises = await db.GetExercisesAsync();
        Assert.True(exercises.Count >= 20);

        // Usuń jedno ćwiczenie i zainicjuj ponownie — seed nie powinien się powtórzyć
        var first = exercises[0];
        await db.DeleteExerciseAsync(first.Id);

        var reopened = new DatabaseService(_dbPath);
        await reopened.InitializeAsync();
        var afterRestart = await reopened.GetExercisesAsync();

        Assert.Equal(exercises.Count - 1, afterRestart.Count);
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

        var ex = (await db.GetExercisesAsync())[0];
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
}
