using System.Text;
using System.Text.Json;
using SetFlow.Core.Helpers;
using SetFlow.Core.Models;

namespace SetFlow.Core.Services;

public sealed class BackupEnvelope
{
    public const int CurrentSchemaVersion = 1;

    public int? SchemaVersion { get; set; }
    public string AppVersion { get; set; } = "1.0";
    public DateTimeOffset ExportedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public List<ExerciseEntity> Exercises { get; set; } = [];
    public List<WorkoutPlanEntity> Plans { get; set; } = [];
    public List<PlanExerciseEntity> PlanExercises { get; set; } = [];
    public List<WorkoutSessionEntity> Sessions { get; set; } = [];
    public List<WorkoutSetEntity> Sets { get; set; } = [];
}

public static class BackupSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static string SerializeJson(BackupEnvelope envelope) =>
        JsonSerializer.Serialize(envelope, JsonOptions);

    public static BackupEnvelope DeserializeAndValidateJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidDataException("Plik kopii zapasowej jest pusty.");

        BackupEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<BackupEnvelope>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Nieprawidłowy format JSON: {ex.Message}", ex);
        }

        if (envelope is null)
            throw new InvalidDataException("Nie udało się odczytać kopii zapasowej.");

        if (!envelope.SchemaVersion.HasValue)
            throw new InvalidDataException("Brak pola schemaVersion w pliku kopii zapasowej.");

        if (envelope.SchemaVersion.Value != BackupEnvelope.CurrentSchemaVersion)
            throw new InvalidDataException(
                $"Nieobsługiwana wersja schematu kopii ({envelope.SchemaVersion.Value}). Oczekiwana: {BackupEnvelope.CurrentSchemaVersion}.");

        envelope.Exercises ??= [];
        envelope.Plans ??= [];
        envelope.PlanExercises ??= [];
        envelope.Sessions ??= [];
        envelope.Sets ??= [];

        ValidateUniqueIds(envelope.Exercises.Select(e => e.Id), "ćwiczeń");
        ValidateUniqueIds(envelope.Plans.Select(p => p.Id), "planów");
        ValidateUniqueIds(envelope.PlanExercises.Select(pe => pe.Id), "powiązań plan–ćwiczenie");
        ValidateUniqueIds(envelope.Sessions.Select(s => s.Id), "sesji");
        ValidateUniqueIds(envelope.Sets.Select(s => s.Id), "serii");

        var exerciseIds = envelope.Exercises.Select(e => e.Id).ToHashSet();
        var planIds = envelope.Plans.Select(p => p.Id).ToHashSet();
        var sessionIds = envelope.Sessions.Select(s => s.Id).ToHashSet();

        foreach (var pe in envelope.PlanExercises)
        {
            if (!planIds.Contains(pe.PlanId))
                throw new InvalidDataException($"Powiązanie planu odwołuje się do nieistniejącego planu (ID: {pe.PlanId}).");
            if (!exerciseIds.Contains(pe.ExerciseId))
                throw new InvalidDataException($"Powiązanie planu odwołuje się do nieistniejącego ćwiczenia (ID: {pe.ExerciseId}).");
        }

        foreach (var session in envelope.Sessions)
        {
            if (session.PlanId.HasValue && !planIds.Contains(session.PlanId.Value))
                throw new InvalidDataException($"Sesja odwołuje się do nieistniejącego planu (ID: {session.PlanId.Value}).");
        }

        foreach (var set in envelope.Sets)
        {
            if (!sessionIds.Contains(set.SessionId))
                throw new InvalidDataException($"Seria odwołuje się do nieistniejącej sesji (ID: {set.SessionId}).");
            if (!exerciseIds.Contains(set.ExerciseId))
                throw new InvalidDataException($"Seria odwołuje się do nieistniejącego ćwiczenia (ID: {set.ExerciseId}).");
            if (!double.IsFinite(set.WeightKg) || set.WeightKg < 0)
                throw new InvalidDataException($"Seria (ID: {set.Id}) ma nieprawidłowy ciężar ({set.WeightKg}).");
            if (set.Reps < 0)
                throw new InvalidDataException($"Seria (ID: {set.Id}) ma ujemną liczbę powtórzeń ({set.Reps}).");
        }

        return envelope;
    }

    private static void ValidateUniqueIds(IEnumerable<int> ids, string label)
    {
        var seen = new HashSet<int>();
        foreach (var id in ids)
        {
            if (id <= 0)
                throw new InvalidDataException($"Wykryto nieprawidłowe ID ({id}) w sekcji {label}.");
            if (!seen.Add(id))
                throw new InvalidDataException($"Wykryto zduplikowane ID ({id}) w sekcji {label}.");
        }
    }
}

public static class CsvExporter
{
    public const string Header = "DataUtc;Plan;Cwiczenie;Partia;CiezarKg;Powtorzenia;Rozgrzewka;Notatki";

    public static string BuildHistoryCsv(
        IReadOnlyList<WorkoutSessionEntity> completedSessions,
        IReadOnlyList<WorkoutSetEntity> allSets,
        IReadOnlyList<ExerciseEntity> exercises)
    {
        var exerciseMap = exercises.ToDictionary(e => e.Id);
        var setsBySession = allSets
            .Where(s => s.IsCompleted)
            .GroupBy(s => s.SessionId)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.ExerciseOrder).ThenBy(s => s.SetOrder).ToList());

        var sb = new StringBuilder();
        sb.AppendLine(Header);

        foreach (var session in completedSessions
                     .Where(s => s.IsCompleted)
                     .OrderBy(s => s.FinishedAtUtc ?? s.StartedAtUtc))
        {
            if (!setsBySession.TryGetValue(session.Id, out var sessionSets))
                continue;

            var dateUtc = (session.FinishedAtUtc ?? session.StartedAtUtc).ToUniversalTime().ToString("O");

            foreach (var set in sessionSets)
            {
                exerciseMap.TryGetValue(set.ExerciseId, out var exercise);
                var exerciseName = exercise?.Name ?? string.Empty;
                var muscleLabel = exercise is not null
                    ? MuscleGroupLabels.GetPolishName(exercise.MuscleGroup)
                    : string.Empty;

                var fields = new[]
                {
                    EscapeField(dateUtc),
                    EscapeField(session.PlanNameSnapshot),
                    EscapeField(exerciseName),
                    EscapeField(muscleLabel),
                    EscapeField(WeightParser.FormatKg(set.WeightKg)),
                    set.Reps.ToString(),
                    set.IsWarmup ? "1" : "0",
                    EscapeField(session.Notes ?? string.Empty)
                };

                sb.AppendLine(string.Join(';', fields));
            }
        }

        return sb.ToString();
    }

    public static string EscapeField(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var sanitized = value;
        if (sanitized[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            sanitized = "'" + sanitized;

        if (sanitized.Contains(';') || sanitized.Contains('"') || sanitized.Contains('\n') || sanitized.Contains('\r'))
            return "\"" + sanitized.Replace("\"", "\"\"") + "\"";

        return sanitized;
    }
}
