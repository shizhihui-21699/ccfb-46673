namespace CareLevelAssessment.Api.Contracts;

// ---- 请求 DTO ----

public sealed record ItemInputDto(string? Code, int? Score, bool NotApplicable);

public sealed record SubmitAssessmentRequest(
    DateOnly AssessmentDate,
    List<ItemInputDto> Items,
    string WanderingRisk,
    bool Bedridden);

public sealed record ConfirmDowngradeRequest(
    DateOnly ConfirmDate,
    List<ItemInputDto> Items,
    string WanderingRisk,
    bool Bedridden);

// ---- 响应 DTO ----

public sealed record HardTriggerDto(string Code, string Name, string Reason, string FloorLevel);

public sealed record AssessmentResultDto(
    int RawScore,
    int ApplicableMaxScore,
    int ScaleMaxScore,
    double StandardScore,
    string ScoreBasedLevel,
    string FinalLevel,
    bool UpgradedByTrigger,
    bool BedriddenProrationApplied,
    List<HardTriggerDto> Triggers);

public sealed record PendingDowngradeDto(
    string FromLevel,
    string ProposedLevel,
    DateOnly AssessmentDate,
    DateOnly EarliestConfirmDate);

public sealed record SubmitAssessmentResponse(
    string Outcome,
    DateOnly AssessmentDate,
    AssessmentResultDto Result,
    string CurrentEffectiveLevel,
    PendingDowngradeDto? PendingDowngrade);

public sealed record ResidentStatusResponse(
    string ResidentId,
    string CurrentLevel,
    DateOnly CurrentLevelSince,
    PendingDowngradeDto? PendingDowngrade,
    List<AssessmentRecordDto> History);

public sealed record AssessmentRecordDto(DateOnly AssessmentDate, AssessmentResultDto Result);

public sealed record LevelPeriodDto(string Level, DateOnly FromDate, DateOnly? ToDate);

public sealed record FeeSegmentDto(
    string Level,
    DateOnly FromDate,
    DateOnly ToDate,
    int Days,
    decimal DailyRate,
    decimal Amount);

public sealed record FeeSummaryResponse(
    string ResidentId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int TotalDays,
    List<FeeSegmentDto> Segments,
    decimal TotalAmount);
