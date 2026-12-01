namespace CareLevelAssessment.Domain;

/// <summary>
/// 硬触发记录：某一项一旦达到条件，直接把护理等级保底提升到 <see cref="FloorLevel"/>，不按总分走。
/// </summary>
/// <param name="Code">触发规则编码</param>
/// <param name="Name">触发规则名称</param>
/// <param name="Reason">触发原因说明，用于评定报告和家属告知</param>
/// <param name="FloorLevel">保底护理等级（取总分定级与所有保底等级中的最高者）</param>
public sealed record HardTrigger(string Code, string Name, string Reason, CareLevel FloorLevel);

/// <summary>一次评定的完整计算结果。</summary>
public sealed record AssessmentResult
{
    public AssessmentResult(
        int rawScore,
        int applicableMaxScore,
        int scaleMaxScore,
        double standardScore,
        CareLevel scoreBasedLevel,
        IReadOnlyList<HardTrigger> triggers,
        CareLevel finalLevel,
        bool bedriddenProrationApplied)
    {
        RawScore = rawScore;
        ApplicableMaxScore = applicableMaxScore;
        ScaleMaxScore = scaleMaxScore;
        StandardScore = standardScore;
        ScoreBasedLevel = scoreBasedLevel;
        Triggers = triggers;
        FinalLevel = finalLevel;
        BedriddenProrationApplied = bedriddenProrationApplied;
    }

    /// <summary>适用条目实际得分之和（不含不适用项）</summary>
    public int RawScore { get; }

    /// <summary>适用条目满分之和（不适用项不计入分母）</summary>
    public int ApplicableMaxScore { get; }

    /// <summary>量表满分（当前为 50）</summary>
    public int ScaleMaxScore { get; }

    /// <summary>折算后的标准分（百分制思路折算回量表满分量纲），用于总分定级</summary>
    public double StandardScore { get; }

    /// <summary>仅按标准分落入的等级</summary>
    public CareLevel ScoreBasedLevel { get; }

    /// <summary>命中的硬触发规则（可能为空或多条）</summary>
    public IReadOnlyList<HardTrigger> Triggers { get; }

    /// <summary>最终护理等级 = 总分定级与全部硬触发保底等级中的最高者</summary>
    public CareLevel FinalLevel { get; }

    /// <summary>本次评定是否应用了卧床不适用项的满分折算</summary>
    public bool BedriddenProrationApplied { get; }

    /// <summary>是否因硬触发而在总分定级基础上被升级</summary>
    public bool UpgradedByTrigger => Triggers.Count > 0 && FinalLevel > ScoreBasedLevel;
}
