namespace CareLevelAssessment.Engine;

/// <summary>
/// 标准分（量纲为量表满分，当前满分 50）对应的等级边界。
/// 边界按常见老年人能力评估标准的四级划分设定，机构换用量表或调整制度时只改这里。
/// 规则：标准分 ≥ 阈值即落入对应等级（分数越高能力越好）。
/// </summary>
public static class ScoreBands
{
    public const double Level2Threshold = 40.0; // [40, 50) 二级；50 为一级
    public const double Level3Threshold = 25.0; // [25, 40) 三级
    public const double Level4Threshold = 10.0; // [10, 25) 四级；&lt; 10 也为特级

    public static Domain.CareLevel FromStandardScore(double standardScore, int scaleMaxScore)
    {
        if (standardScore >= scaleMaxScore) return Domain.CareLevel.Level1;
        if (standardScore >= Level2Threshold) return Domain.CareLevel.Level2;
        if (standardScore >= Level3Threshold) return Domain.CareLevel.Level3;
        if (standardScore >= Level4Threshold) return Domain.CareLevel.Level4;
        return Domain.CareLevel.Level4;
    }
}
