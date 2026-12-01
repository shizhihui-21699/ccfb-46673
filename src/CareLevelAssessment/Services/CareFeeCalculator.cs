using CareLevelAssessment.Domain;

namespace CareLevelAssessment.Services;

/// <summary>
/// 护理费费率表：按护理等级配置日费率（元/天）。
/// 数值为示例值，机构可在配置文件或收费系统中覆盖。
/// </summary>
public sealed class CareFeePolicy
{
    public decimal this[CareLevel level] => DailyRates[level];

    public IReadOnlyDictionary<CareLevel, decimal> DailyRates { get; init; } =
        new Dictionary<CareLevel, decimal>
        {
            [CareLevel.Level1] = 60m,
            [CareLevel.Level2] = 100m,
            [CareLevel.Level3] = 160m,
            [CareLevel.Level4] = 240m,
        };

    /// <summary>按月估算费额（30 天），仅用于展示参考；实际出账走按日分段计算。</summary>
    public decimal MonthlyEstimate(CareLevel level) => DailyRates[level] * 30m;
}

/// <summary>账单中的一个连续等级时段。</summary>
public sealed record FeeSegment(CareLevel Level, DateOnly FromDate, DateOnly ToDate, int Days, decimal DailyRate, decimal Amount);

/// <summary>一期护理费账单。</summary>
public sealed record FeeSummary(
    string ResidentId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int TotalDays,
    IReadOnlyList<FeeSegment> Segments,
    decimal TotalAmount);

/// <summary>
/// 护理费计费服务：依据等级时间线按日费率分段计收。
/// 观察期内未生效的降级不会产生时间线段，因此账单天然按原等级计收。
/// </summary>
public sealed class CareFeeCalculator
{
    private readonly ResidentAssessmentService _assessmentService;
    private readonly CareFeePolicy _policy;

    public CareFeeCalculator(ResidentAssessmentService assessmentService, CareFeePolicy? policy = null)
    {
        _assessmentService = assessmentService;
        _policy = policy ?? new CareFeePolicy();
    }

    public CareFeePolicy Policy => _policy;

    /// <summary>
    /// 计算 [periodStart, periodEnd] 闭区间内的护理费，跨等级按天分段。
    /// </summary>
    public FeeSummary Calculate(string residentId, DateOnly periodStart, DateOnly periodEnd)
    {
        if (periodEnd < periodStart)
        {
            throw new AssessmentDomainException("账单结束日期不能早于开始日期");
        }

        var timeline = _assessmentService.GetTimeline(residentId);
        if (timeline.Count == 0)
        {
            throw new AssessmentDomainException($"老人 {residentId} 尚无评定记录，无法计收护理费");
        }

        var segments = new List<FeeSegment>();
        var cursor = periodStart;

        while (cursor <= periodEnd)
        {
            var period = timeline.FirstOrDefault(p =>
                p.FromDate <= cursor && (p.ToDate is null || p.ToDate >= cursor));

            if (period is null)
            {
                throw new AssessmentDomainException(
                    $"老人 {residentId} 在 {cursor:yyyy-MM-dd} 没有生效中的护理等级，无法计费");
            }

            // 本时段截止：账单结束日、该等级区间结束日，取较早者
            var segmentEnd = periodEnd;
            if (period.ToDate is { } to && to < segmentEnd)
            {
                segmentEnd = to;
            }

            var days = segmentEnd.DayNumber - cursor.DayNumber + 1;
            var rate = _policy[period.Level];
            segments.Add(new FeeSegment(
                period.Level, cursor, segmentEnd, days, rate, rate * days));

            cursor = segmentEnd.AddDays(1);
        }

        return new FeeSummary(
            residentId,
            periodStart,
            periodEnd,
            segments.Sum(s => s.Days),
            segments,
            segments.Sum(s => s.Amount));
    }
}
