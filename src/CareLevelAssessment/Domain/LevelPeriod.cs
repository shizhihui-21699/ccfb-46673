namespace CareLevelAssessment.Domain;

/// <summary>
/// 一段护理等级的生效区间（含首尾日期）。降级观察期内不会产生新区间，
/// 因此计费区间内每一天都能在时间线上找到唯一对应的等级。
/// </summary>
public sealed record LevelPeriod(CareLevel Level, DateOnly FromDate, DateOnly? ToDate);

public static class CareLevelExtensions
{
    public static string DisplayName(this CareLevel level) => level switch
    {
        CareLevel.Level1 => "一级护理（自理）",
        CareLevel.Level2 => "二级护理（轻度失能）",
        CareLevel.Level3 => "三级护理（中度失能）",
        CareLevel.Level4 => "特级护理（重度失能）",
        _ => level.ToString(),
    };

    public static string DisplayName(this CognitionGrade grade) => grade switch
    {
        CognitionGrade.Normal => "认知正常",
        CognitionGrade.MildImpairment => "轻度认知障碍",
        CognitionGrade.ModerateImpairment => "中度认知障碍",
        CognitionGrade.SevereImpairment => "重度认知障碍",
        _ => grade.ToString(),
    };

    public static string DisplayName(this WanderingRisk risk) => risk switch
    {
        WanderingRisk.None => "无走失风险",
        WanderingRisk.Low => "走失低风险",
        WanderingRisk.High => "走失高风险",
        _ => risk.ToString(),
    };
}
