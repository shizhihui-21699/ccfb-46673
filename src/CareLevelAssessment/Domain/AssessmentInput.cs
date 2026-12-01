namespace CareLevelAssessment.Domain;

/// <summary>
/// 单个条目的录入结果。
/// 评定为“不适用”时 <see cref="Score"/> 为 null 且 <see cref="NotApplicable"/> 为 true。
/// </summary>
public sealed record ItemInput(string Code, AbilityScore? Score, bool NotApplicable);

/// <summary>
/// 一次护理等级评定的录入数据，由护理员按量表逐项录入。
/// </summary>
/// <param name="Items">各条目录入结果，须覆盖量表全部条目</param>
/// <param name="WanderingRisk">走失风险评定（独立于量表分值的硬触发项）</param>
/// <param name="Bedridden">是否卧床；卧床老人行走项可评定为不适用并按规则折算</param>
public sealed record AssessmentInput(
    IReadOnlyList<ItemInput> Items,
    WanderingRisk WanderingRisk,
    bool Bedridden)
{
    public ItemInput? Find(string code) => Items.FirstOrDefault(i => i.Code == code);
}
