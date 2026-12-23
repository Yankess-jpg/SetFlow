using SetFlow.Core.Models;

namespace SetFlow.Core.Services;

public interface IDatabaseService
{
    Task InitializeAsync();

    // Ćwiczenia
    Task<List<ExerciseEntity>> GetExercisesAsync(bool includeArchived = false);
    Task<ExerciseEntity?> GetExerciseByIdAsync(int id);
    Task<ExerciseEntity> GetOrCreateExerciseAsync(string name, MuscleGroup muscleGroup);
    Task<int> SaveExerciseAsync(ExerciseEntity exercise);
    /// <summary>
    /// Archiwizuje ćwiczenie (IsArchived = true), jeśli występuje w planach lub historii serii.
    /// W przeciwnym razie usuwa je fizycznie. Zwraca true, jeśli zarchiwizowano.
    /// </summary>
    Task<bool> DeleteExerciseAsync(int id);
    /// <summary>
    /// Usuwa fizycznie wszystkie ćwiczenia nieużywane w żadnym planie ani serii treningowej.
    /// Zwraca liczbę usuniętych rekordów.
    /// </summary>
    Task<int> DeleteUnusedExercisesAsync();

    // Plany
    Task<List<WorkoutPlanEntity>> GetPlansAsync();
    Task<WorkoutPlanEntity?> GetPlanByIdAsync(int id);
    Task<List<PlanExerciseEntity>> GetPlanExercisesAsync(int planId);
    Task<int> SavePlanAsync(WorkoutPlanEntity plan, IReadOnlyList<PlanExerciseEntity> items);
    Task DeletePlanAsync(int planId);

    // Sesje i serie
    Task<WorkoutSessionEntity?> GetActiveSessionAsync();
    Task<List<WorkoutSessionEntity>> GetCompletedSessionsAsync();
    Task<WorkoutSessionEntity?> GetSessionByIdAsync(int id);
    Task<List<WorkoutSetEntity>> GetSessionSetsAsync(int sessionId);
    Task<List<WorkoutSetEntity>> GetSetsForSessionsAsync(IReadOnlyCollection<int> sessionIds);
    Task<List<WorkoutSetEntity>> GetCompletedSetsForExerciseAsync(int exerciseId);
    Task<WorkoutSessionEntity> StartSessionAsync(WorkoutPlanEntity? plan, DateTimeOffset startedAtUtc, bool abandonExisting = false);
    Task<int> SaveSetAsync(WorkoutSetEntity set);
    Task DeleteSetAsync(int setId);
    Task CompleteSessionAsync(int sessionId, DateTimeOffset finishedAtUtc, string? notes = null);
    Task DeleteSessionAsync(int sessionId);

    // Pomiary ciała (V2)
    Task<List<BodyMeasurementEntity>> GetBodyMeasurementsAsync();
    Task<BodyMeasurementEntity?> GetBodyMeasurementByIdAsync(int id);
    Task<int> SaveBodyMeasurementAsync(BodyMeasurementEntity measurement);
    Task DeleteBodyMeasurementAsync(int id);

    // Kopia zapasowa
    Task<BackupEnvelope> ExportBackupAsync(string appVersion, DateTimeOffset exportedAtUtc);
    Task ReplaceAllDataAsync(BackupEnvelope backup);
}
