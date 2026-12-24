using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Repbase.Core.Helpers;
using Repbase.Core.Models;

namespace Repbase.Core.Services;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(BackupEnvelope))]
public partial class BackupJsonContext : JsonSerializerContext
{
}

public sealed class BackupEnvelope
{
    public const int CurrentSchemaVersion = 2;

    public int? SchemaVersion { get; set; }
    public string AppName { get; set; } = "Repbase";
    public string AppVersion { get; set; } = "1.0";
    public DateTimeOffset ExportedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public List<ExerciseEntity> Exercises { get; set; } = [];
    public List<WorkoutPlanEntity> Plans { get; set; } = [];
    public List<PlanExerciseEntity> PlanExercises { get; set; } = [];
    public List<WorkoutSessionEntity> Sessions { get; set; } = [];
    public List<WorkoutSetEntity> Sets { get; set; } = [];
    public List<BodyMeasurementEntity> BodyMeasurements { get; set; } = [];
}

public static class BackupSerializer
{
    private static readonly string[] KnownMvpSectionKeys =
    [
        "exercises",
        "plans",
        "planExercises",
        "sessions",
        "sets"
    ];

    public static string SerializeJson(BackupEnvelope envelope)
    {
        envelope.SchemaVersion ??= BackupEnvelope.CurrentSchemaVersion;
        return JsonSerializer.Serialize(envelope, BackupJsonContext.Default.BackupEnvelope);
    }

    public static BackupEnvelope DeserializeAndValidateJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidDataException("Plik kopii zapasowej jest pusty.");

        bool hasNonNullSchemaVersionKey;
        bool hasAnyMvpSection;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Nieprawidłowy format JSON — oczekiwano obiektu.");

            hasNonNullSchemaVersionKey = doc.RootElement.EnumerateObject()
                .Any(p => string.Equals(p.Name, "schemaVersion", StringComparison.OrdinalIgnoreCase)
                          && p.Value.ValueKind == JsonValueKind.Number);

            hasAnyMvpSection = doc.RootElement.EnumerateObject()
                .Any(p => KnownMvpSectionKeys.Any(k => string.Equals(p.Name, k, StringComparison.OrdinalIgnoreCase)));
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Nieprawidłowy format JSON: {ex.Message}", ex);
        }

        if (!hasNonNullSchemaVersionKey && !hasAnyMvpSection)
            throw new InvalidDataException("Plik nie zawiera pola schemaVersion ani danych kopii Repbase.");

        BackupEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize(json, BackupJsonContext.Default.BackupEnvelope);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Nieprawidłowy format JSON: {ex.Message}", ex);
        }

        if (envelope is null)
            throw new InvalidDataException("Nie udało się odczytać kopii zapasowej.");

        var effectiveVersion = envelope.SchemaVersion ?? 1;
        if (effectiveVersion < 1 || effectiveVersion > BackupEnvelope.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Nieobsługiwana wersja schematu kopii ({effectiveVersion}). Obsługiwane: 1–{BackupEnvelope.CurrentSchemaVersion}.");
        }

        envelope.SchemaVersion = effectiveVersion;
        envelope.Exercises ??= [];
        envelope.Plans ??= [];
        envelope.PlanExercises ??= [];
        envelope.Sessions ??= [];
        envelope.Sets ??= [];
        envelope.BodyMeasurements ??= [];

        ValidateUniqueIds(envelope.Exercises.Select(e => e.Id), "ćwiczeń");
        ValidateUniqueIds(envelope.Plans.Select(p => p.Id), "planów");
        ValidateUniqueIds(envelope.PlanExercises.Select(pe => pe.Id), "powiązań plan–ćwiczenie");
        ValidateUniqueIds(envelope.Sessions.Select(s => s.Id), "sesji");
        ValidateUniqueIds(envelope.Sets.Select(s => s.Id), "serii");
        ValidateUniqueIds(envelope.BodyMeasurements.Select(m => m.Id), "pomiarów ciała");

        var exerciseIds = envelope.Exercises.Select(e => e.Id).ToHashSet();
        var planIds = envelope.Plans.Select(p => p.Id).ToHashSet();
        var sessionIds = envelope.Sessions.Select(s => s.Id).ToHashSet();

        foreach (var ex in envelope.Exercises)
        {
            if (!Enum.IsDefined(typeof(MuscleGroup), ex.MuscleGroup))
                throw new InvalidDataException($"Ćwiczenie (ID: {ex.Id}) ma nieznaną partię mięśniową ({(int)ex.MuscleGroup}).");
        }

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
            if (set.EffortMode.HasValue && !Enum.IsDefined(typeof(EffortMode), set.EffortMode.Value))
                throw new InvalidDataException($"Seria (ID: {set.Id}) ma nieznany tryb wysiłku ({(int)set.EffortMode.Value}).");
            if (set.EffortValue.HasValue && (!double.IsFinite(set.EffortValue.Value) || set.EffortValue.Value < 0))
                throw new InvalidDataException($"Seria (ID: {set.Id}) ma nieprawidłową wartość wysiłku ({set.EffortValue.Value}).");
        }

        foreach (var m in envelope.BodyMeasurements)
        {
            ValidateOptionalPositive(m.WeightKg, m.Id, "wagi");
            ValidateOptionalPositive(m.WaistCm, m.Id, "pasa");
            ValidateOptionalPositive(m.ChestCm, m.Id, "klatki");
            ValidateOptionalPositive(m.BicepCm, m.Id, "bicepsa");
            ValidateOptionalPositive(m.ThighCm, m.Id, "uda");
            ValidateOptionalPositive(m.HipsCm, m.Id, "bioder");
        }

        return envelope;
    }

    private static void ValidateOptionalPositive(double? value, int measurementId, string fieldLabel)
    {
        if (value.HasValue && (!double.IsFinite(value.Value) || value.Value <= 0))
            throw new InvalidDataException($"Pomiar (ID: {measurementId}) ma nieprawidłową wartość {fieldLabel} ({value.Value}).");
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
    private const string CrLf = "\r\n";
    private const string ExcelDateFormat = "yyyy-MM-dd HH:mm:ss";

    public const string Header = "DataUtc;Plan;Cwiczenie;Partia;CiezarKg;Powtorzenia;Rozgrzewka;WysilekTryb;WysilekWartosc;Notatki;NotatkaSerii";
    public const string MeasurementsHeader = "DataUtc;WagaKg;PasCm;KlatkaCm;BicepsCm;UdoCm;BiodraCm;Notatki";

    public static string BuildMeasurementsCsv(IReadOnlyList<BodyMeasurementEntity> measurements)
    {
        var sb = new StringBuilder();
        sb.Append(MeasurementsHeader).Append(CrLf);

        foreach (var m in measurements.OrderBy(x => x.MeasuredAtUtc).ThenBy(x => x.Id))
        {
            var fields = new[]
            {
                EscapeField(m.MeasuredAtUtc.ToUniversalTime().ToString(ExcelDateFormat, CultureInfo.InvariantCulture)),
                m.WeightKg.HasValue ? EscapeField(WeightParser.FormatKg(m.WeightKg.Value)) : string.Empty,
                m.WaistCm.HasValue ? EscapeField(WeightParser.FormatKg(m.WaistCm.Value)) : string.Empty,
                m.ChestCm.HasValue ? EscapeField(WeightParser.FormatKg(m.ChestCm.Value)) : string.Empty,
                m.BicepCm.HasValue ? EscapeField(WeightParser.FormatKg(m.BicepCm.Value)) : string.Empty,
                m.ThighCm.HasValue ? EscapeField(WeightParser.FormatKg(m.ThighCm.Value)) : string.Empty,
                m.HipsCm.HasValue ? EscapeField(WeightParser.FormatKg(m.HipsCm.Value)) : string.Empty,
                EscapeField(m.Note ?? string.Empty)
            };

            sb.Append(string.Join(';', fields)).Append(CrLf);
        }

        return sb.ToString();
    }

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
        sb.Append(Header).Append(CrLf);

        foreach (var session in completedSessions
                     .Where(s => s.IsCompleted)
                     .OrderBy(s => s.FinishedAtUtc ?? s.StartedAtUtc))
        {
            if (!setsBySession.TryGetValue(session.Id, out var sessionSets))
                continue;

            var dateUtc = (session.FinishedAtUtc ?? session.StartedAtUtc)
                .ToUniversalTime()
                .ToString(ExcelDateFormat, CultureInfo.InvariantCulture);

            foreach (var set in sessionSets)
            {
                exerciseMap.TryGetValue(set.ExerciseId, out var exercise);
                var exerciseName = exercise?.Name ?? string.Empty;
                var muscleLabel = exercise is not null
                    ? MuscleGroupLabels.GetPolishName(exercise.MuscleGroup)
                    : string.Empty;
                var effortModeLabel = set.EffortMode switch
                {
                    EffortMode.Rpe => "RPE",
                    EffortMode.Rir => "RIR",
                    _ => string.Empty
                };
                var effortValueText = set.EffortValue.HasValue
                    ? EscapeField(WeightParser.FormatKg(set.EffortValue.Value))
                    : string.Empty;

                var fields = new[]
                {
                    EscapeField(dateUtc),
                    EscapeField(session.PlanNameSnapshot),
                    EscapeField(exerciseName),
                    EscapeField(muscleLabel),
                    EscapeField(WeightParser.FormatKg(set.WeightKg)),
                    set.Reps.ToString(CultureInfo.InvariantCulture),
                    set.IsWarmup ? "1" : "0",
                    EscapeField(effortModeLabel),
                    effortValueText,
                    EscapeField(session.Notes ?? string.Empty),
                    EscapeField(set.Note ?? string.Empty)
                };

                sb.Append(string.Join(';', fields)).Append(CrLf);
            }
        }

        return sb.ToString();
    }

    public static string EscapeField(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var sanitized = value;
        var trimmed = sanitized.TrimStart(' ');
        var first = trimmed.Length > 0 ? trimmed[0] : sanitized[0];
        if (sanitized[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n'
            || first is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n')
        {
            sanitized = "'" + sanitized;
        }

        if (sanitized.Contains(';') || sanitized.Contains('"') || sanitized.Contains('\n') || sanitized.Contains('\r'))
            return "\"" + sanitized.Replace("\"", "\"\"") + "\"";

        return sanitized;
    }
}
