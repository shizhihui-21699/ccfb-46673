namespace CareLevelAssessment.Domain;

/// <summary>
/// 护理等级，数字越大护理强度越高。
/// 名称按常见养老机构四级护理体系设定，可在本院制度中映射为“能力完好/轻度失能/中度失能/重度失能”。
/// </summary>
public enum CareLevel
{
    /// <summary>一级护理（自理）</summary>
    Level1 = 1,

    /// <summary>二级护理（轻度失能）</summary>
    Level2 = 2,

    /// <summary>三级护理（中度失能）</summary>
    Level3 = 3,

    /// <summary>特级护理（重度失能）</summary>
    Level4 = 4,
}

/// <summary>
/// 单个能力条目的三档评分（参照老年人能力评估中“可独立/部分协助/完全协助”的简化分档）。
/// </summary>
public enum AbilityScore
{
    /// <summary>完全需要协助（0 分）</summary>
    FullAssistance = 0,

    /// <summary>部分需要协助（5 分）</summary>
    PartialAssistance = 5,

    /// <summary>可独立完成（10 分）</summary>
    Independent = 10,
}

/// <summary>认知障碍程度（由认知条目分值映射，供硬触发规则与报告使用）</summary>
public enum CognitionGrade
{
    /// <summary>认知正常</summary>
    Normal = 0,

    /// <summary>轻度认知障碍</summary>
    MildImpairment = 1,

    /// <summary>中度认知障碍</summary>
    ModerateImpairment = 2,

    /// <summary>重度认知障碍</summary>
    SevereImpairment = 3,
}

/// <summary>走失风险程度</summary>
public enum WanderingRisk
{
    /// <summary>无走失风险</summary>
    None = 0,

    /// <summary>低风险（关注项，不直接触发升级）</summary>
    Low = 1,

    /// <summary>高风险（硬触发项，直接定为特级）</summary>
    High = 2,
}
