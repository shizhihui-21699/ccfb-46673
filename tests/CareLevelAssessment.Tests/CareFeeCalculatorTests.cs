using CareLevelAssessment.Domain;
using CareLevelAssessment.Services;
using Xunit;

namespace CareLevelAssessment.Tests;

public class CareFeeCalculatorTests
{
    private const string ResidentId = "R100";

    private static AssessmentInput Level1Input() => TestData.Input();

    private static AssessmentInput Level3Input() => TestData.Input(
        AbilityScore.PartialAssistance,
        AbilityScore.PartialAssistance,
        AbilityScore.PartialAssistance,
        AbilityScore.Independent,
        AbilityScore.Independent);

    [Fact]
    public void 单一等级整月_按日费率乘以天数()
    {
        var service = new ResidentAssessmentService();
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level1Input());
        var calculator = new CareFeeCalculator(service);

        var summary = calculator.Calculate(
            ResidentId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Equal(31, summary.TotalDays);
        Assert.Single(summary.Segments);
        Assert.Equal(60m * 31, summary.TotalAmount);
    }

    [Fact]
    public void 月中升级_账单按等级分段且天数无缝衔接()
    {
        var service = new ResidentAssessmentService();
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level1Input());
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 11), Level3Input());
        var calculator = new CareFeeCalculator(service);

        var summary = calculator.Calculate(
            ResidentId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Equal(2, summary.Segments.Count);
        Assert.Equal(10, summary.Segments[0].Days);
        Assert.Equal(21, summary.Segments[1].Days);
        Assert.Equal(31, summary.TotalDays);
        Assert.Equal(60m * 10 + 160m * 21, summary.TotalAmount);
        Assert.Equal(CareLevel.Level1, summary.Segments[0].Level);
        Assert.Equal(CareLevel.Level3, summary.Segments[1].Level);
    }

    [Fact]
    public void 降级观察期内_账单仍按原等级计收()
    {
        var service = new ResidentAssessmentService(observationDays: 14);
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level3Input());
        // 1 月 20 日提出降级（三级→二级），观察期到 2 月 3 日
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 20), Level1Input());
        var calculator = new CareFeeCalculator(service);

        var summary = calculator.Calculate(
            ResidentId, new DateOnly(2026, 1, 20), new DateOnly(2026, 2, 2));

        // 整个观察期账单只有一个时段，按三级费率
        Assert.Single(summary.Segments);
        Assert.Equal(CareLevel.Level3, summary.Segments[0].Level);
        Assert.Equal(14, summary.TotalDays);
        Assert.Equal(160m * 14, summary.TotalAmount);
    }

    [Fact]
    public void 降级确认生效后_账单从确认日起按新等级计收()
    {
        var service = new ResidentAssessmentService(observationDays: 14);
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level3Input());
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 20), Level1Input());
        service.ConfirmDowngrade(ResidentId, new DateOnly(2026, 2, 3), Level1Input());
        var calculator = new CareFeeCalculator(service);

        var summary = calculator.Calculate(
            ResidentId, new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 10));

        Assert.Equal(2, summary.Segments.Count);
        // 2 月 1–2 日按三级（2 天），2 月 3 日确认降级起按一级（8 天）
        Assert.Equal((CareLevel.Level3, 2), (summary.Segments[0].Level, summary.Segments[0].Days));
        Assert.Equal((CareLevel.Level1, 8), (summary.Segments[1].Level, summary.Segments[1].Days));
        Assert.Equal(160m * 2 + 60m * 8, summary.TotalAmount);
    }

    [Fact]
    public void 账单区间早于首次评定_报错而非静默按零计收()
    {
        var service = new ResidentAssessmentService();
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 10), Level1Input());
        var calculator = new CareFeeCalculator(service);

        Assert.Throws<AssessmentDomainException>(() =>
            calculator.Calculate(ResidentId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void 自定义费率表_按配置费率计收()
    {
        var policy = new CareFeePolicy
        {
            DailyRates = new Dictionary<CareLevel, decimal>
            {
                [CareLevel.Level1] = 80m,
                [CareLevel.Level2] = 120m,
                [CareLevel.Level3] = 200m,
                [CareLevel.Level4] = 300m,
            }
        };
        var service = new ResidentAssessmentService();
        service.SubmitAssessment(ResidentId, new DateOnly(2026, 1, 1), Level1Input());
        var calculator = new CareFeeCalculator(service, policy);

        var summary = calculator.Calculate(
            ResidentId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 10));

        Assert.Equal(80m * 10, summary.TotalAmount);
        Assert.Equal(80m, summary.Segments[0].DailyRate);
    }
}
