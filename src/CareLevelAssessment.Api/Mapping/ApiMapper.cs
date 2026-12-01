using CareLevelAssessment.Api.Contracts;
using CareLevelAssessment.Domain;
using CareLevelAssessment.Services;

namespace CareLevelAssessment.Api.Mapping;

public static class ApiMapper
{
    public static AssessmentInput ToDomain(this SubmitAssessmentRequest request)
    {
        var items = request.Items.Select(dto =>
        {
            if (string.IsNullOrWhiteSpace(dto.Code))
            {
                throw new AssessmentDomainException("条目编码不能为空");
            }

            AbilityScore? score = dto.NotApplicable ? null : ParseScore(dto.Code, dto.Score);
            return new ItemInput(dto.Code.Trim().ToUpperInvariant(), score, dto.NotApplicable);
        }).ToList();

        if (!Enum.TryParse<WanderingRisk>(request.WanderingRisk, ignoreCase: true, out var wandering))
        {
            throw new AssessmentDomainException(
                $"走失风险取值无效：{request.WanderingRisk}，允许值 None/Low/High");
        }

        return new AssessmentInput(items, wandering, request.Bedridden);
    }

    public static AssessmentInput ToDomain(this ConfirmDowngradeRequest request)
    {
        var items = request.Items.Select(dto =>
        {
            if (string.IsNullOrWhiteSpace(dto.Code))
            {
                throw new AssessmentDomainException("条目编码不能为空");
            }

            AbilityScore? score = dto.NotApplicable ? null : ParseScore(dto.Code, dto.Score);
            return new ItemInput(dto.Code.Trim().ToUpperInvariant(), score, dto.NotApplicable);
        }).ToList();

        if (!Enum.TryParse<WanderingRisk>(request.WanderingRisk, ignoreCase: true, out var wandering))
        {
            throw new AssessmentDomainException(
                $"走失风险取值无效：{request.WanderingRisk}，允许值 None/Low/High");
        }

        return new AssessmentInput(items, wandering, request.Bedridden);
    }

    public static AssessmentResultDto ToDto(this AssessmentResult result) => new(
        result.RawScore,
        result.ApplicableMaxScore,
        result.ScaleMaxScore,
        result.StandardScore,
        result.ScoreBasedLevel.DisplayName(),
        result.FinalLevel.DisplayName(),
        result.UpgradedByTrigger,
        result.BedriddenProrationApplied,
        result.Triggers.Select(t => new HardTriggerDto(
            t.Code, t.Name, t.Reason, t.FloorLevel.DisplayName())).ToList());

    public static PendingDowngradeDto? ToDto(this PendingDowngrade? pending) =>
        pending is null
            ? null
            : new PendingDowngradeDto(
                pending.FromLevel.DisplayName(),
                pending.ProposedLevel.DisplayName(),
                pending.AssessmentDate,
                pending.EarliestConfirmDate);

    public static SubmitAssessmentResponse ToResponse(this SubmitResult submit) => new(
        submit.Outcome.ToString(),
        submit.Record.AssessmentDate,
        submit.Record.Result.ToDto(),
        submit.Record.Level.DisplayName(),
        submit.PendingDowngrade.ToDto());

    public static FeeSummaryResponse ToResponse(this FeeSummary summary) => new(
        summary.ResidentId,
        summary.PeriodStart,
        summary.PeriodEnd,
        summary.TotalDays,
        summary.Segments.Select(s => new FeeSegmentDto(
            s.Level.DisplayName(), s.FromDate, s.ToDate, s.Days, s.DailyRate, s.Amount)).ToList(),
        summary.TotalAmount);

    private static AbilityScore ParseScore(string code, int? score)
    {
        if (score is null)
        {
            throw new AssessmentDomainException($"条目 {code} 缺少评分（允许值 0/5/10）");
        }

        if (!Enum.IsDefined(typeof(AbilityScore), score.Value))
        {
            throw new AssessmentDomainException($"条目 {code} 评分无效：{score}，允许值 0/5/10");
        }

        return (AbilityScore)score.Value;
    }
}
