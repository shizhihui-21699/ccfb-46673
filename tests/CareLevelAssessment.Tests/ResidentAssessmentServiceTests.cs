using CareLevelAssessment.Domain;
using CareLevelAssessment.Engine;
using CareLevelAssessment.Services;
using Xunit;

namespace CareLevelAssessment.Tests;

public class ResidentAssessmentServiceTests
{
    private const string ResidentId = "R001";

    // 45 分 → 二级；30 分 → 三级；15 分 → 特级
    private static AssessmentInput Level2Input() => TestData.Input(
        AbilityScore.PartialAssistance,
        AbilityScore.Independent,
        AbilityScore.Independent,
        AbilityScore.Independent,
        AbilityScore.Independent);

    private static AssessmentInput Level3Input() => TestData.Input(
        AbilityScore.PartialAssistance,
        AbilityScore.PartialAssistance,
        AbilityScore.PartialAssistance,
        AbilityScore.Independent,
        AbilityScore.Independent);

    private static AssessmentInput Level4Input() => TestData.Input(
        AbilityScore.FullAssistance,
        AbilityScore.FullAssistance,
        AbilityScore.FullAssistance,
        AbilityScore.PartialAssistance,
        AbilityScore.PartialAssistance);

    [Fact]
    public void 首次评定_立即生效()
    {
        var service = new ResidentAssessmentService();

        var result = service.SubmitAssessment(
            ResidentId, new DateOnly(2026, 1, 1), Level2Input());

        Assert.Equal(SubmitOutcome.InitialEffective, result.Outcome);
        Assert.Equal(CareLevel.Level2, service.GetEffectiveLevel(ResidentId));
    }

    [Fact]
    public void 升级复评_立即生效并产生新的时间线段()
    {
        var service = new ResidentAssessmentService();
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level2Input());

        var result = service.SubmitAssessment(
            ResidentId, new DateOnly(2026, 2, 1), Level3Input());

        Assert.Equal(SubmitOutcome.UpgradeEffective, result.Outcome);
        Assert.Equal(CareLevel.Level3, service.GetEffectiveLevel(ResidentId));

        var timeline = service.GetTimeline(ResidentId);
        Assert.Equal(2, timeline.Count);
        Assert.Equal(CareLevel.Level2, timeline[0].Level);
        Assert.Equal(new DateOnly(2026, 1, 31), timeline[0].ToDate);
        Assert.Equal(new DateOnly(2026, 2, 1), timeline[1].FromDate);
        Assert.Null(timeline[1].ToDate);
    }

    [Fact]
    public void 降级复评_进入观察期_当前等级保持不变()
    {
        var service = new ResidentAssessmentService(observationDays: 14);
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level3Input());

        var result = service.SubmitAssessment(
            ResidentId, new DateOnly(2026, 3, 1), Level2Input());

        Assert.Equal(SubmitOutcome.DowngradePending, result.Outcome);
        Assert.NotNull(result.PendingDowngrade);
        Assert.Equal(CareLevel.Level3, result.PendingDowngrade!.FromLevel);
        Assert.Equal(CareLevel.Level2, result.PendingDowngrade.ProposedLevel);
        Assert.Equal(new DateOnly(2026, 3, 15), result.PendingDowngrade.EarliestConfirmDate);

        // 观察期内仍按原等级
        Assert.Equal(CareLevel.Level3, service.GetEffectiveLevel(
            ResidentId, new DateOnly(2026, 3, 10)));
        Assert.Equal(CareLevel.Level3, service.GetEffectiveLevel(
            ResidentId, new DateOnly(2026, 3, 14)));
        Assert.Single(service.GetTimeline(ResidentId));
    }

    [Fact]
    public void 观察期未满确认降级_拒绝生效()
    {
        var service = new ResidentAssessmentService(observationDays: 14);
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level3Input());
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 3, 1), Level2Input());

        var ex = Assert.Throws<AssessmentDomainException>(() =>
            service.ConfirmDowngrade(ResidentId, new DateOnly(2026, 3, 10), Level2Input()));

        Assert.Contains("观察期", ex.Message);
        Assert.Equal(CareLevel.Level3, service.GetEffectiveLevel(ResidentId));
    }

    [Fact]
    public void 观察期满确认降级_复评一致时降级生效()
    {
        var service = new ResidentAssessmentService(observationDays: 14);
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level3Input());
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 3, 1), Level2Input());

        var record = service.ConfirmDowngrade(
            ResidentId, new DateOnly(2026, 3, 15), Level2Input());

        Assert.Equal(CareLevel.Level2, record.Level);
        Assert.Equal(CareLevel.Level2, service.GetEffectiveLevel(
            ResidentId, new DateOnly(2026, 3, 15)));
        Assert.Null(service.GetPendingDowngrade(ResidentId));

        var timeline = service.GetTimeline(ResidentId);
        Assert.Equal(2, timeline.Count);
        Assert.Equal(new DateOnly(2026, 3, 14), timeline[0].ToDate);
        Assert.Equal(new DateOnly(2026, 3, 15), timeline[1].FromDate);
    }

    [Fact]
    public void 观察期内病情加重升级_挂起的降级自动作废()
    {
        var service = new ResidentAssessmentService(observationDays: 14);
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level3Input());
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 3, 1), Level2Input());

        var upgrade = service.SubmitAssessment(
            ResidentId, new DateOnly(2026, 3, 8), Level4Input());

        Assert.Equal(SubmitOutcome.UpgradeEffective, upgrade.Outcome);
        Assert.Null(service.GetPendingDowngrade(ResidentId));
        Assert.Equal(CareLevel.Level4, service.GetEffectiveLevel(ResidentId));
    }

    [Fact]
    public void 确认复评等级与挂起目标不一致_挂起作废并拒绝静默生效()
    {
        var service = new ResidentAssessmentService(observationDays: 14);
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level3Input());
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 3, 1), Level2Input());

        // 观察期满但复评仍是三级，与挂起的二级不一致
        var ex = Assert.Throws<AssessmentDomainException>(() =>
            service.ConfirmDowngrade(ResidentId, new DateOnly(2026, 3, 15), Level3Input()));

        Assert.Contains("不一致", ex.Message);
        Assert.Null(service.GetPendingDowngrade(ResidentId));
        Assert.Equal(CareLevel.Level3, service.GetEffectiveLevel(ResidentId));
    }

    [Fact]
    public void 没有挂起降级时调用确认_报错()
    {
        var service = new ResidentAssessmentService();
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level2Input());

        Assert.Throws<AssessmentDomainException>(() =>
            service.ConfirmDowngrade(ResidentId, new DateOnly(2026, 2, 1), Level2Input()));
    }

    [Fact]
    public void 复评日期早于历史评定_拒绝录入()
    {
        var service = new ResidentAssessmentService();
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 3, 1), Level2Input());

        Assert.Throws<AssessmentDomainException>(() =>
            service.SubmitAssessment(ResidentId, new DateOnly(2026, 2, 1), Level2Input()));
    }

    [Fact]
    public void 同等级复评_不产生新时间线段()
    {
        var service = new ResidentAssessmentService();
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level2Input());

        var result = service.SubmitAssessment(
            ResidentId, new DateOnly(2026, 4, 1), Level2Input());

        Assert.Equal(SubmitOutcome.SameLevel, result.Outcome);
        Assert.Single(service.GetTimeline(ResidentId));
        Assert.Equal(2, service.GetHistory(ResidentId).Count);
    }

    [Fact]
    public void 未评定老人查询等级_报错()
    {
        var service = new ResidentAssessmentService();
        Assert.Throws<AssessmentDomainException>(() =>
            service.GetEffectiveLevel("NOBODY"));
    }
}
