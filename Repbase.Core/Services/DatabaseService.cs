using Repbase.Core.Models;
using SQLite;

namespace Repbase.Core.Services;

public sealed class DatabaseService : IDatabaseService
{
    public const int CurrentSchemaVersion = BackupEnvelope.CurrentSchemaVersion;
    private const int MetadataRowId = 1;

    private readonly string _databasePath;
    private readonly SQLiteAsyncConnection _db;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    public DatabaseService(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new ArgumentException("Ścieżka bazy danych nie może być pusta.", nameof(databasePath));

        _databasePath = databasePath;
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        _db = new SQLiteAsyncConnection(
            databasePath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create);
    }

    public async Task InitializeAsync()
    {
        if (_initialized)
            return;

        await _initLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_initialized)
                return;

            var existingVersion = TryReadExistingSchemaVersion();
            if (existingVersion.HasValue)
            {
                if (existingVersion.Value > CurrentSchemaVersion)
                {
                    throw new InvalidOperationException(
                        $"Baza danych ma nowszą wersję schematu ({existingVersion.Value}) niż obsługiwana przez aplikację ({CurrentSchemaVersion}).");
                }

                if (existingVersion.Value < CurrentSchemaVersion)
                    CreatePreMigrationBackup(existingVersion.Value);
            }
            else if (HasLegacyDataTablesWithoutMetadata())
            {
                CreatePreMigrationBackup(1);
            }

            await _db.CreateTableAsync<AppMetadataEntity>().ConfigureAwait(false);
            await _db.CreateTableAsync<ExerciseEntity>().ConfigureAwait(false);
            await _db.CreateTableAsync<WorkoutPlanEntity>().ConfigureAwait(false);
            await _db.CreateTableAsync<PlanExerciseEntity>().ConfigureAwait(false);
            await _db.CreateTableAsync<WorkoutSessionEntity>().ConfigureAwait(false);
            await _db.CreateTableAsync<WorkoutSetEntity>().ConfigureAwait(false);
            await _db.CreateTableAsync<BodyMeasurementEntity>().ConfigureAwait(false);

            var metadata = await _db.FindAsync<AppMetadataEntity>(MetadataRowId).ConfigureAwait(false);
            if (metadata is null)
            {
                metadata = new AppMetadataEntity
                {
                    Id = MetadataRowId,
                    SchemaVersion = CurrentSchemaVersion,
                    SeedCompleted = true
                };
                await _db.InsertAsync(metadata).ConfigureAwait(false);
            }
            else if (metadata.SchemaVersion < CurrentSchemaVersion)
            {
                await _db.RunInTransactionAsync(conn =>
                {
                    EnsureColumnExists(conn, "WorkoutSets", "EffortValue", "REAL");
                    EnsureColumnExists(conn, "WorkoutSets", "EffortMode", "INTEGER");
                    EnsureColumnExists(conn, "WorkoutSets", "Note", "TEXT");

                    metadata.SchemaVersion = CurrentSchemaVersion;
                    conn.Update(metadata);
                }).ConfigureAwait(false);
            }

            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task<List<ExerciseEntity>> GetExercisesAsync(bool includeArchived = false)
    {
        await InitializeAsync().ConfigureAwait(false);

        var query = _db.Table<ExerciseEntity>();
        if (!includeArchived)
            query = query.Where(e => !e.IsArchived);

        return await query.OrderBy(e => e.Name).ToListAsync().ConfigureAwait(false);
    }

    public async Task<ExerciseEntity?> GetExerciseByIdAsync(int id)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.FindAsync<ExerciseEntity>(id).ConfigureAwait(false);
    }

    public async Task<ExerciseEntity> GetOrCreateExerciseAsync(string name, MuscleGroup muscleGroup)
    {
        var normalized = name?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(normalized))
            throw new ArgumentException("Podaj nazwę ćwiczenia.", nameof(name));

        await InitializeAsync().ConfigureAwait(false);

        ExerciseEntity? result = null;
        await _db.RunInTransactionAsync(conn =>
        {
            var existing = conn.Table<ExerciseEntity>()
                .ToList()
                .FirstOrDefault(e => string.Equals(e.Name.Trim(), normalized, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                if (existing.IsArchived)
                {
                    existing.IsArchived = false;
                    conn.Update(existing);
                }

                result = existing;
                return;
            }

            var created = new ExerciseEntity
            {
                Name = normalized,
                MuscleGroup = muscleGroup,
                IsArchived = false
            };
            conn.Insert(created);
            result = created;
        }).ConfigureAwait(false);

        return result!;
    }

    public async Task<int> DeleteUnusedExercisesAsync()
    {
        await InitializeAsync().ConfigureAwait(false);

        var deletedCount = 0;
        await _db.RunInTransactionAsync(conn =>
        {
            var usedInPlans = conn.Table<PlanExerciseEntity>().Select(p => p.ExerciseId);
            var usedInSets = conn.Table<WorkoutSetEntity>().Select(s => s.ExerciseId);
            var usedIds = usedInPlans.Concat(usedInSets).ToHashSet();

            var unused = conn.Table<ExerciseEntity>()
                .ToList()
                .Where(e => !usedIds.Contains(e.Id))
                .ToList();

            foreach (var exercise in unused)
            {
                conn.Delete<ExerciseEntity>(exercise.Id);
                deletedCount++;
            }
        }).ConfigureAwait(false);

        return deletedCount;
    }

    public async Task<int> SaveExerciseAsync(ExerciseEntity exercise)
    {
        await InitializeAsync().ConfigureAwait(false);

        if (exercise.Id == 0)
        {
            await _db.InsertAsync(exercise).ConfigureAwait(false);
            return exercise.Id;
        }

        await _db.UpdateAsync(exercise).ConfigureAwait(false);
        return exercise.Id;
    }

    public async Task<bool> DeleteExerciseAsync(int id)
    {
        await InitializeAsync().ConfigureAwait(false);

        var archived = false;
        await _db.RunInTransactionAsync(conn =>
        {
            var exercise = conn.Find<ExerciseEntity>(id);
            if (exercise is null)
                return;

            var usedInPlan = conn.Table<PlanExerciseEntity>().Count(p => p.ExerciseId == id) > 0;
            var usedInHistory = conn.Table<WorkoutSetEntity>().Count(s => s.ExerciseId == id) > 0;

            if (usedInPlan || usedInHistory)
            {
                exercise.IsArchived = true;
                conn.Update(exercise);
                archived = true;
            }
            else
            {
                conn.Delete<ExerciseEntity>(id);
            }
        }).ConfigureAwait(false);

        return archived;
    }

    public async Task<List<WorkoutPlanEntity>> GetPlansAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.Table<WorkoutPlanEntity>().OrderBy(p => p.Name).ToListAsync().ConfigureAwait(false);
    }

    public async Task<WorkoutPlanEntity?> GetPlanByIdAsync(int id)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.FindAsync<WorkoutPlanEntity>(id).ConfigureAwait(false);
    }

    public async Task<List<PlanExerciseEntity>> GetPlanExercisesAsync(int planId)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.Table<PlanExerciseEntity>()
            .Where(p => p.PlanId == planId)
            .OrderBy(p => p.SortOrder)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    public async Task<int> SavePlanAsync(WorkoutPlanEntity plan, IReadOnlyList<PlanExerciseEntity> items)
    {
        await InitializeAsync().ConfigureAwait(false);

        await _db.RunInTransactionAsync(conn =>
        {
            if (plan.Id == 0)
            {
                if (plan.CreatedAtUtc == default)
                    plan.CreatedAtUtc = DateTimeOffset.UtcNow;

                conn.Insert(plan);
            }
            else
            {
                conn.Update(plan);
            }

            conn.Execute("DELETE FROM PlanExercises WHERE PlanId = ?", plan.Id);

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                item.Id = 0;
                item.PlanId = plan.Id;
                item.SortOrder = i;
                conn.Insert(item);
            }
        }).ConfigureAwait(false);

        return plan.Id;
    }

    public async Task DeletePlanAsync(int planId)
    {
        await InitializeAsync().ConfigureAwait(false);

        await _db.RunInTransactionAsync(conn =>
        {
            conn.Execute("UPDATE WorkoutSessions SET PlanId = NULL WHERE PlanId = ?", planId);
            conn.Execute("DELETE FROM PlanExercises WHERE PlanId = ?", planId);
            conn.Delete<WorkoutPlanEntity>(planId);
        }).ConfigureAwait(false);
    }

    public async Task<WorkoutSessionEntity?> GetActiveSessionAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.Table<WorkoutSessionEntity>()
            .Where(s => !s.IsCompleted)
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);
    }

    public async Task<List<WorkoutSessionEntity>> GetCompletedSessionsAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        var sessions = await _db.Table<WorkoutSessionEntity>()
            .Where(s => s.IsCompleted)
            .ToListAsync()
            .ConfigureAwait(false);

        return sessions
            .OrderByDescending(s => s.FinishedAtUtc ?? s.StartedAtUtc)
            .ToList();
    }

    public async Task<WorkoutSessionEntity?> GetSessionByIdAsync(int id)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.FindAsync<WorkoutSessionEntity>(id).ConfigureAwait(false);
    }

    public async Task<List<WorkoutSetEntity>> GetSessionSetsAsync(int sessionId)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.Table<WorkoutSetEntity>()
            .Where(s => s.SessionId == sessionId)
            .OrderBy(s => s.ExerciseOrder)
            .ThenBy(s => s.SetOrder)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    public async Task<List<WorkoutSetEntity>> GetSetsForSessionsAsync(IReadOnlyCollection<int> sessionIds)
    {
        await InitializeAsync().ConfigureAwait(false);
        if (sessionIds.Count == 0)
            return [];

        var distinctIds = sessionIds.Distinct().ToList();
        var results = new List<WorkoutSetEntity>();
        const int chunkSize = 500;

        for (var offset = 0; offset < distinctIds.Count; offset += chunkSize)
        {
            var chunk = distinctIds.Skip(offset).Take(chunkSize).ToList();
            var placeholders = string.Join(", ", chunk.Select(_ => "?"));
            var args = chunk.Cast<object>().ToArray();
            var batch = await _db.QueryAsync<WorkoutSetEntity>(
                $"SELECT * FROM WorkoutSets WHERE SessionId IN ({placeholders})",
                args).ConfigureAwait(false);
            results.AddRange(batch);
        }

        return results
            .OrderBy(s => s.SessionId)
            .ThenBy(s => s.ExerciseOrder)
            .ThenBy(s => s.SetOrder)
            .ToList();
    }

    public async Task<List<WorkoutSetEntity>> GetCompletedSetsForExerciseAsync(int exerciseId)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.Table<WorkoutSetEntity>()
            .Where(s => s.ExerciseId == exerciseId && s.IsCompleted)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    public async Task<WorkoutSessionEntity> StartSessionAsync(
        WorkoutPlanEntity? plan,
        DateTimeOffset startedAtUtc,
        bool abandonExisting = false)
    {
        await InitializeAsync().ConfigureAwait(false);

        WorkoutSessionEntity? created = null;

        await _db.RunInTransactionAsync(conn =>
        {
            var activeSessions = conn.Table<WorkoutSessionEntity>()
                .Where(s => !s.IsCompleted)
                .ToList();

            if (activeSessions.Count > 0)
            {
                if (!abandonExisting)
                    throw new InvalidOperationException("Istnieje już aktywny trening. Wznów go lub porzuć przed rozpoczęciem nowego.");

                foreach (var old in activeSessions)
                {
                    conn.Execute("DELETE FROM WorkoutSets WHERE SessionId = ?", old.Id);
                    conn.Delete<WorkoutSessionEntity>(old.Id);
                }
            }

            created = new WorkoutSessionEntity
            {
                PlanId = plan?.Id,
                PlanNameSnapshot = plan?.Name ?? "Szybki trening",
                StartedAtUtc = startedAtUtc.ToUniversalTime(),
                IsCompleted = false
            };
            conn.Insert(created);

            if (plan is not null)
            {
                var planExercises = conn.Table<PlanExerciseEntity>()
                    .Where(p => p.PlanId == plan.Id)
                    .OrderBy(p => p.SortOrder)
                    .ToList();

                for (var exerciseOrder = 0; exerciseOrder < planExercises.Count; exerciseOrder++)
                {
                    var planEx = planExercises[exerciseOrder];
                    var setCount = Math.Max(1, planEx.DefaultSets);

                    for (var setOrder = 0; setOrder < setCount; setOrder++)
                    {
                        conn.Insert(new WorkoutSetEntity
                        {
                            SessionId = created.Id,
                            ExerciseId = planEx.ExerciseId,
                            ExerciseOrder = exerciseOrder,
                            SetOrder = setOrder,
                            WeightKg = 0,
                            Reps = 0,
                            IsWarmup = false,
                            IsCompleted = false
                        });
                    }
                }
            }
        }).ConfigureAwait(false);

        return created!;
    }

    public async Task<int> SaveSetAsync(WorkoutSetEntity set)
    {
        await InitializeAsync().ConfigureAwait(false);

        if (set.Id == 0)
        {
            await _db.InsertAsync(set).ConfigureAwait(false);
            return set.Id;
        }

        await _db.UpdateAsync(set).ConfigureAwait(false);
        return set.Id;
    }

    public async Task DeleteSetAsync(int setId)
    {
        await InitializeAsync().ConfigureAwait(false);
        await _db.DeleteAsync<WorkoutSetEntity>(setId).ConfigureAwait(false);
    }

    public async Task CompleteSessionAsync(int sessionId, DateTimeOffset finishedAtUtc, string? notes = null)
    {
        await InitializeAsync().ConfigureAwait(false);

        await _db.RunInTransactionAsync(conn =>
        {
            var session = conn.Find<WorkoutSessionEntity>(sessionId);
            if (session is null)
                return;

            session.IsCompleted = true;
            session.FinishedAtUtc = finishedAtUtc.ToUniversalTime();
            if (notes is not null)
                session.Notes = notes;

            conn.Update(session);
        }).ConfigureAwait(false);
    }

    public async Task DeleteSessionAsync(int sessionId)
    {
        await InitializeAsync().ConfigureAwait(false);

        await _db.RunInTransactionAsync(conn =>
        {
            conn.Execute("DELETE FROM WorkoutSets WHERE SessionId = ?", sessionId);
            conn.Delete<WorkoutSessionEntity>(sessionId);
        }).ConfigureAwait(false);
    }

    public async Task<List<BodyMeasurementEntity>> GetBodyMeasurementsAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        var items = await _db.Table<BodyMeasurementEntity>().ToListAsync().ConfigureAwait(false);
        return items.OrderByDescending(m => m.MeasuredAtUtc).ToList();
    }

    public async Task<BodyMeasurementEntity?> GetBodyMeasurementByIdAsync(int id)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _db.FindAsync<BodyMeasurementEntity>(id).ConfigureAwait(false);
    }

    public async Task<int> SaveBodyMeasurementAsync(BodyMeasurementEntity measurement)
    {
        await InitializeAsync().ConfigureAwait(false);

        var hasAnyValue =
            measurement.WeightKg.HasValue ||
            measurement.WaistCm.HasValue ||
            measurement.ChestCm.HasValue ||
            measurement.BicepCm.HasValue ||
            measurement.ThighCm.HasValue ||
            measurement.HipsCm.HasValue ||
            !string.IsNullOrWhiteSpace(measurement.Note);

        if (!hasAnyValue)
            throw new ArgumentException("Uzupełnij co najmniej jeden pomiar lub notatkę.", nameof(measurement));

        if (measurement.MeasuredAtUtc == default)
            measurement.MeasuredAtUtc = DateTimeOffset.UtcNow;
        else
            measurement.MeasuredAtUtc = measurement.MeasuredAtUtc.ToUniversalTime();

        if (measurement.Id == 0)
        {
            await _db.InsertAsync(measurement).ConfigureAwait(false);
            return measurement.Id;
        }

        await _db.UpdateAsync(measurement).ConfigureAwait(false);
        return measurement.Id;
    }

    public async Task DeleteBodyMeasurementAsync(int id)
    {
        await InitializeAsync().ConfigureAwait(false);
        await _db.DeleteAsync<BodyMeasurementEntity>(id).ConfigureAwait(false);
    }

    public async Task<BackupEnvelope> ExportBackupAsync(string appVersion, DateTimeOffset exportedAtUtc)
    {
        await InitializeAsync().ConfigureAwait(false);

        return new BackupEnvelope
        {
            SchemaVersion = BackupEnvelope.CurrentSchemaVersion,
            AppVersion = appVersion,
            ExportedAtUtc = exportedAtUtc.ToUniversalTime(),
            Exercises = await _db.Table<ExerciseEntity>().OrderBy(e => e.Id).ToListAsync().ConfigureAwait(false),
            Plans = await _db.Table<WorkoutPlanEntity>().OrderBy(p => p.Id).ToListAsync().ConfigureAwait(false),
            PlanExercises = await _db.Table<PlanExerciseEntity>().OrderBy(p => p.Id).ToListAsync().ConfigureAwait(false),
            Sessions = await _db.Table<WorkoutSessionEntity>().OrderBy(s => s.Id).ToListAsync().ConfigureAwait(false),
            Sets = await _db.Table<WorkoutSetEntity>().OrderBy(s => s.Id).ToListAsync().ConfigureAwait(false),
            BodyMeasurements = await _db.Table<BodyMeasurementEntity>().OrderBy(m => m.Id).ToListAsync().ConfigureAwait(false)
        };
    }

    public async Task ReplaceAllDataAsync(BackupEnvelope backup)
    {
        await InitializeAsync().ConfigureAwait(false);

        await _db.RunInTransactionAsync(conn =>
        {
            conn.Execute("DELETE FROM BodyMeasurements");
            conn.Execute("DELETE FROM WorkoutSets");
            conn.Execute("DELETE FROM WorkoutSessions");
            conn.Execute("DELETE FROM PlanExercises");
            conn.Execute("DELETE FROM WorkoutPlans");
            conn.Execute("DELETE FROM Exercises");

            // Jawny INSERT zachowuje oryginalne klucze główne (Insert w sqlite-net-pcl nadpisuje AutoIncrement Id)
            foreach (var e in backup.Exercises)
            {
                conn.Execute(
                    "INSERT INTO Exercises (Id, Name, MuscleGroup, Notes, SeedKey, IsArchived) VALUES (?, ?, ?, ?, ?, ?)",
                    e.Id, e.Name, (int)e.MuscleGroup, e.Notes, e.SeedKey, e.IsArchived ? 1 : 0);
            }

            foreach (var p in backup.Plans)
            {
                conn.Execute(
                    "INSERT INTO WorkoutPlans (Id, Name, Notes, CreatedAtUtc) VALUES (?, ?, ?, ?)",
                    p.Id, p.Name, p.Notes, p.CreatedAtUtc.ToUniversalTime());
            }

            foreach (var pe in backup.PlanExercises)
            {
                conn.Execute(
                    "INSERT INTO PlanExercises (Id, PlanId, ExerciseId, SortOrder, DefaultSets, RestSeconds) VALUES (?, ?, ?, ?, ?, ?)",
                    pe.Id, pe.PlanId, pe.ExerciseId, pe.SortOrder, pe.DefaultSets, pe.RestSeconds);
            }

            foreach (var s in backup.Sessions)
            {
                conn.Execute(
                    "INSERT INTO WorkoutSessions (Id, PlanId, PlanNameSnapshot, StartedAtUtc, FinishedAtUtc, IsCompleted, Notes) VALUES (?, ?, ?, ?, ?, ?, ?)",
                    s.Id, s.PlanId, s.PlanNameSnapshot, s.StartedAtUtc.ToUniversalTime(), s.FinishedAtUtc?.ToUniversalTime(), s.IsCompleted ? 1 : 0, s.Notes);
            }

            foreach (var set in backup.Sets)
            {
                conn.Execute(
                    "INSERT INTO WorkoutSets (Id, SessionId, ExerciseId, ExerciseOrder, SetOrder, WeightKg, Reps, IsWarmup, IsCompleted, EffortValue, EffortMode, Note) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
                    set.Id, set.SessionId, set.ExerciseId, set.ExerciseOrder, set.SetOrder, set.WeightKg, set.Reps,
                    set.IsWarmup ? 1 : 0, set.IsCompleted ? 1 : 0, set.EffortValue, set.EffortMode.HasValue ? (int)set.EffortMode.Value : null, set.Note);
            }

            foreach (var m in backup.BodyMeasurements)
            {
                conn.Execute(
                    "INSERT INTO BodyMeasurements (Id, MeasuredAtUtc, WeightKg, WaistCm, ChestCm, BicepCm, ThighCm, HipsCm, Note) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)",
                    m.Id, m.MeasuredAtUtc.ToUniversalTime(), m.WeightKg, m.WaistCm, m.ChestCm, m.BicepCm, m.ThighCm, m.HipsCm, m.Note);
            }

            conn.Execute(
                "INSERT OR REPLACE INTO AppMetadata (Id, SchemaVersion, SeedCompleted) VALUES (?, ?, 1)",
                MetadataRowId, CurrentSchemaVersion);
        }).ConfigureAwait(false);
    }

    [Preserve(AllMembers = true)]
    private sealed class TableColumnInfo
    {
        public string name { get; set; } = string.Empty;
    }

    private static void EnsureColumnExists(SQLiteConnection conn, string tableName, string columnName, string sqlType)
    {
        var columns = conn.Query<TableColumnInfo>($"PRAGMA table_info(\"{tableName}\")");
        if (columns.Any(c => string.Equals(c.name, columnName, StringComparison.OrdinalIgnoreCase)))
            return;

        conn.Execute($"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {sqlType}");
    }

    private int? TryReadExistingSchemaVersion()
    {
        if (!File.Exists(_databasePath))
            return null;

        using var probe = new SQLiteConnection(_databasePath, SQLiteOpenFlags.ReadOnly);
        var hasMetadataTable = probe.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'AppMetadata'") > 0;

        if (!hasMetadataTable)
            return null;

        var row = probe.Find<AppMetadataEntity>(MetadataRowId);
        return row?.SchemaVersion;
    }

    private bool HasLegacyDataTablesWithoutMetadata()
    {
        if (!File.Exists(_databasePath))
            return false;

        using var probe = new SQLiteConnection(_databasePath, SQLiteOpenFlags.ReadOnly);
        var count = probe.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Exercises', 'WorkoutSessions', 'WorkoutSets')");
        return count > 0;
    }

    private void CreatePreMigrationBackup(int fromVersion)
    {
        if (!File.Exists(_databasePath))
            return;

        var backupPath = $"{_databasePath}.v{fromVersion}.bak";
        if (!File.Exists(backupPath))
            File.Copy(_databasePath, backupPath, overwrite: false);

        foreach (var suffix in new[] { "-wal", "-journal" })
        {
            var src = _databasePath + suffix;
            var dst = backupPath + suffix;
            if (File.Exists(src) && !File.Exists(dst))
                File.Copy(src, dst, overwrite: false);
        }
    }
}
