using CareLevelAssessment.Domain;

namespace CareLevelAssessment.Tests;

/// <summary>构造评定录入数据的测试辅助方法。</summary>
internal static class TestData
{
    public static AssessmentInput Input(
        AbilityScore eating = AbilityScore.Independent,
        AbilityScore dressing = AbilityScore.Independent,
        AbilityScore toileting = AbilityScore.Independent,
        AbilityScore walking = AbilityScore.Independent,
        AbilityScore cognition = AbilityScore.Independent,
        WanderingRisk wandering = WanderingRisk.None,
        bool bedridden = false)
    {
        return new AssessmentInput(
            new List<ItemInput>
            {
                new(ScaleDefinition.Eating, eating, false),
                new(ScaleDefinition.Dressing, dressing, false),
                new(ScaleDefinition.Toileting, toileting, false),
                new(ScaleDefinition.Walking, walking, false),
                new(ScaleDefinition.Cognition, cognition, false),
            },
            wandering,
            bedridden);
    }

    /// <summary>卧床老人：行走项评定为不适用。</summary>
    public static AssessmentInput BedriddenWithoutWalking(
        AbilityScore eating,
        AbilityScore dressing,
        AbilityScore toileting,
        AbilityScore cognition,
        WanderingRisk wandering = WanderingRisk.None)
    {
        return new AssessmentInput(
            new List<ItemInput>
            {
                new(ScaleDefinition.Eating, eating, false),
                new(ScaleDefinition.Dressing, dressing, false),
                new(ScaleDefinition.Toileting, toileting, false),
                new(ScaleDefinition.Walking, null, true),
                new(ScaleDefinition.Cognition, cognition, false),
            },
            wandering,
            Bedridden: true);
    }
}
