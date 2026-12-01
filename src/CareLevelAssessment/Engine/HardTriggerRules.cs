using CareLevelAssessment.Domain;

namespace CareLevelAssessment.Engine;

/// <summary>
/// 硬触发规则：不按总分走，命中后把最终等级保底提升到 <see cref="HardTrigger.FloorLevel"/>。
/// 规则与总分定级解耦，便于后续新增触发项（如噎食风险、压疮风险）。
/// </summary>
public interface IHardTriggerRule
{
    HardTrigger? Evaluate(AssessmentInput input);
}

/// <summary>
/// 认知障碍硬触发：认知条目达到中度及以上（0 分）即保底三级护理。
/// 5 分对应轻度认知障碍，只计入总分、不直接升级。
/// </summary>
public sealed class CognitionHardTriggerRule : IHardTriggerRule
{
    public HardTrigger? Evaluate(AssessmentInput input)
    {
        var cognition = input.Find(ScaleDefinition.Cognition);
        if (cognition is null || cognition.NotApplicable || cognition.Score is null)
        {
            return null;
        }

        var grade = CareLevelEngine.GetCognitionGrade(cognition.Score.Value);
        if (grade is CognitionGrade.ModerateImpairment or CognitionGrade.SevereImpairment)
        {
            return new HardTrigger(
                "COGNITION_IMPAIRMENT",
                "认知障碍",
                $"认知评定为{grade.DisplayName()}，按硬触发规则直接保底为{CareLevel.Level3.DisplayName()}",
                CareLevel.Level3);
        }

        return null;
    }
}

/// <summary>
/// 走失风险硬触发：评定为高风险即直接定为特级护理。
/// 低风险仅作为关注项，不触发升级。
/// </summary>
public sealed class WanderingHardTriggerRule : IHardTriggerRule
{
    public HardTrigger? Evaluate(AssessmentInput input)
    {
        if (input.WanderingRisk == WanderingRisk.High)
        {
            return new HardTrigger(
                "WANDERING_HIGH",
                "走失风险",
                "走失风险评定为高风险，按硬触发规则直接定为特级护理",
                CareLevel.Level4);
        }

        return null;
    }
}
