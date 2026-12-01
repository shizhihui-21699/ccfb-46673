using CareLevelAssessment.Domain;
using CareLevelAssessment.Engine;
using Xunit;

namespace CareLevelAssessment.Tests;

public class CareLevelEngineTests
{
    private readonly CareLevelEngine _engine = new();

    [Fact]
    public void 全部独立_满分50_定为一级护理()
    {
        var result = _engine.Evaluate(TestData.Input());

        Assert.Equal(50, result.RawScore);
        Assert.Equal(50, result.StandardScore);
        Assert.Equal(CareLevel.Level1, result.ScoreBasedLevel);
        Assert.Equal(CareLevel.Level1, result.FinalLevel);
        Assert.Empty(result.Triggers);
        Assert.False(result.UpgradedByTrigger);
    }

    [Theory]
    [InlineData(AbilityScore.PartialAssistance, AbilityScore.Independent,
        AbilityScore.Independent, AbilityScore.Independent, AbilityScore.Independent)] // 45 分
    public void 标准分40到50之间_定为二级护理(
        AbilityScore eating, AbilityScore dressing, AbilityScore toileting,
        AbilityScore walking, AbilityScore cognition)
    {
        var result = _engine.Evaluate(
            TestData.Input(eating, dressing, toileting, walking, cognition));

        Assert.Equal(45, result.RawScore);
        Assert.Equal(CareLevel.Level2, result.FinalLevel);
    }

    [Fact]
    public void 标准分25到40之间_定为三级护理()
    {
        // 35 分：三项 5 分 + 两项 10 分
        var result = _engine.Evaluate(TestData.Input(
            AbilityScore.PartialAssistance,
            AbilityScore.PartialAssistance,
            AbilityScore.PartialAssistance,
            AbilityScore.Independent,
            AbilityScore.Independent));

        Assert.Equal(35, result.StandardScore);
        Assert.Equal(CareLevel.Level3, result.FinalLevel);
    }

    [Fact]
    public void 标准分低于25_定为特级护理()
    {
        // 5 分：一项 5 分 + 四项 0 分，低于特级阈值 10，兜底仍为特级
        var result = _engine.Evaluate(TestData.Input(
            AbilityScore.PartialAssistance,
            AbilityScore.FullAssistance,
            AbilityScore.FullAssistance,
            AbilityScore.FullAssistance,
            AbilityScore.FullAssistance));

        Assert.Equal(5, result.StandardScore);
        Assert.Equal(CareLevel.Level4, result.FinalLevel);
    }

    [Fact]
    public void 认知0分_即使总分应属一级_也保底升级到三级()
    {
        // 其余四项满分 = 40 分，本应二级；认知 0 分触发硬触发保底三级
        var result = _engine.Evaluate(TestData.Input(
            cognition: AbilityScore.FullAssistance));

        Assert.Equal(40, result.RawScore);
        Assert.Equal(CareLevel.Level2, result.ScoreBasedLevel);
        Assert.Equal(CareLevel.Level3, result.FinalLevel);
        Assert.True(result.UpgradedByTrigger);
        Assert.Contains(result.Triggers, t => t.Code == "COGNITION_IMPAIRMENT");
    }

    [Fact]
    public void 认知5分_轻度障碍不触发升级_只按总分定级()
    {
        var result = _engine.Evaluate(TestData.Input(
            cognition: AbilityScore.PartialAssistance));

        Assert.Equal(45, result.StandardScore);
        Assert.Equal(CareLevel.Level2, result.FinalLevel);
        Assert.DoesNotContain(result.Triggers, t => t.Code == "COGNITION_IMPAIRMENT");
    }

    [Fact]
    public void 走失高风险_直接定为特级_无视高分总分()
    {
        var result = _engine.Evaluate(TestData.Input(
            wandering: WanderingRisk.High));

        Assert.Equal(50, result.RawScore);
        Assert.Equal(CareLevel.Level1, result.ScoreBasedLevel);
        Assert.Equal(CareLevel.Level4, result.FinalLevel);
        Assert.Contains(result.Triggers, t => t.Code == "WANDERING_HIGH");
    }

    [Fact]
    public void 走失低风险_不触发升级()
    {
        var result = _engine.Evaluate(TestData.Input(
            wandering: WanderingRisk.Low));

        Assert.Equal(CareLevel.Level1, result.FinalLevel);
        Assert.DoesNotContain(result.Triggers, t => t.Code == "WANDERING_HIGH");
    }

    [Fact]
    public void 认知障碍与走失高风险同时命中_取最高保底等级()
    {
        var result = _engine.Evaluate(TestData.Input(
            cognition: AbilityScore.FullAssistance,
            wandering: WanderingRisk.High));

        Assert.Equal(2, result.Triggers.Count);
        Assert.Equal(CareLevel.Level4, result.FinalLevel);
    }

    [Fact]
    public void 卧床老人行走不适用_按适用项比例折算满分并正确定级()
    {
        // 适用四项各得 5 分：原始 20 / 适用满分 40 → 折算标准分 25 → 三级
        var result = _engine.Evaluate(TestData.BedriddenWithoutWalking(
            AbilityScore.PartialAssistance,
            AbilityScore.PartialAssistance,
            AbilityScore.PartialAssistance,
            AbilityScore.PartialAssistance));

        Assert.True(result.BedriddenProrationApplied);
        Assert.Equal(20, result.RawScore);
        Assert.Equal(40, result.ApplicableMaxScore);
        Assert.Equal(25, result.StandardScore);
        Assert.Equal(CareLevel.Level3, result.FinalLevel);
    }

    [Fact]
    public void 卧床折算与完整量表同能力水平_定级保持一致()
    {
        // 完整量表五项各 5 分 = 25/50；卧床行走不适用、其余四项各 5 分 = 20/40 折算后同为 25
        var full = _engine.Evaluate(TestData.Input(
            AbilityScore.PartialAssistance, AbilityScore.PartialAssistance,
            AbilityScore.PartialAssistance, AbilityScore.PartialAssistance,
            AbilityScore.PartialAssistance));
        var bedridden = _engine.Evaluate(TestData.BedriddenWithoutWalking(
            AbilityScore.PartialAssistance, AbilityScore.PartialAssistance,
            AbilityScore.PartialAssistance, AbilityScore.PartialAssistance));

        Assert.Equal(full.StandardScore, bedridden.StandardScore);
        Assert.Equal(full.FinalLevel, bedridden.FinalLevel);
    }

    [Fact]
    public void 非卧床老人将行走评为不适用_拒绝评定()
    {
        var input = new AssessmentInput(
            new List<ItemInput>
            {
                new(ScaleDefinition.Eating, AbilityScore.Independent, false),
                new(ScaleDefinition.Dressing, AbilityScore.Independent, false),
                new(ScaleDefinition.Toileting, AbilityScore.Independent, false),
                new(ScaleDefinition.Walking, null, true),
                new(ScaleDefinition.Cognition, AbilityScore.Independent, false),
            },
            WanderingRisk.None,
            Bedridden: false);

        var ex = Assert.Throws<AssessmentDomainException>(() => _engine.Evaluate(input));
        Assert.Contains("卧床", ex.Message);
    }

    [Fact]
    public void 进食项评为不适用_拒绝评定()
    {
        var input = new AssessmentInput(
            new List<ItemInput>
            {
                new(ScaleDefinition.Eating, null, true),
                new(ScaleDefinition.Dressing, AbilityScore.Independent, false),
                new(ScaleDefinition.Toileting, AbilityScore.Independent, false),
                new(ScaleDefinition.Walking, AbilityScore.Independent, false),
                new(ScaleDefinition.Cognition, AbilityScore.Independent, false),
            },
            WanderingRisk.None,
            Bedridden: false);

        Assert.Throws<AssessmentDomainException>(() => _engine.Evaluate(input));
    }

    [Fact]
    public void 条目缺失_拒绝评定()
    {
        var input = new AssessmentInput(
            new List<ItemInput>
            {
                new(ScaleDefinition.Eating, AbilityScore.Independent, false),
            },
            WanderingRisk.None,
            Bedridden: false);

        Assert.Throws<AssessmentDomainException>(() => _engine.Evaluate(input));
    }

    [Fact]
    public void 重复条目_拒绝评定()
    {
        var input = new AssessmentInput(
            new List<ItemInput>
            {
                new(ScaleDefinition.Eating, AbilityScore.Independent, false),
                new(ScaleDefinition.Eating, AbilityScore.Independent, false),
                new(ScaleDefinition.Dressing, AbilityScore.Independent, false),
                new(ScaleDefinition.Toileting, AbilityScore.Independent, false),
                new(ScaleDefinition.Walking, AbilityScore.Independent, false),
            },
            WanderingRisk.None,
            Bedridden: false);

        Assert.Throws<AssessmentDomainException>(() => _engine.Evaluate(input));
    }
}
