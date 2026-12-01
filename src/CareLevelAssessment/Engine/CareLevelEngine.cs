using CareLevelAssessment.Domain;

namespace CareLevelAssessment.Engine;

/// <summary>
/// 护理等级评定引擎（无状态、可单测、可被复评服务复用）。
/// 负责三件事：录入校验 → 分值计算（含卧床折算）→ 总分定级与硬触发取大。
/// </summary>
public sealed class CareLevelEngine
{
    private readonly IReadOnlyList<IHardTriggerRule> _triggerRules;

    public CareLevelEngine(IEnumerable<IHardTriggerRule>? triggerRules = null)
    {
        _triggerRules = triggerRules?.ToList()
                        ?? new List<IHardTriggerRule>
                        {
                            new CognitionHardTriggerRule(),
                            new WanderingHardTriggerRule(),
                        };
    }

    /// <summary>
    /// 认知条目分值到认知障碍程度的映射。
    /// 10 分正常；5 分轻度（只计总分）；0 分按中重度处理并触发保底升级。
    /// </summary>
    public static CognitionGrade GetCognitionGrade(AbilityScore score) => score switch
    {
        AbilityScore.Independent => CognitionGrade.Normal,
        AbilityScore.PartialAssistance => CognitionGrade.MildImpairment,
        AbilityScore.FullAssistance => CognitionGrade.SevereImpairment,
        _ => CognitionGrade.Normal,
    };

    public AssessmentResult Evaluate(AssessmentInput input)
    {
        Validate(input);

        var rawScore = 0;
        var applicableMax = 0;
        var prorationApplied = false;

        foreach (var item in ScaleDefinition.Items)
        {
            var entry = input.Find(item.Code)
                        ?? throw new AssessmentDomainException($"量表条目“{item.Name}”未录入");

            if (entry.NotApplicable)
            {
                if (!item.CanBeNotApplicable)
                {
                    throw new AssessmentDomainException($"条目“{item.Name}”不允许评定为不适用");
                }

                if (!input.Bedridden)
                {
                    throw new AssessmentDomainException("仅卧床老人可将行走项评定为不适用");
                }

                // 不适用项不计入分子也不计入分母，按适用项比例折算满分
                prorationApplied = true;
                continue;
            }

            if (entry.Score is null)
            {
                throw new AssessmentDomainException($"条目“{item.Name}”缺少评分");
            }

            rawScore += (int)entry.Score.Value;
            applicableMax += item.MaxScore;
        }

        var scaleMax = ScaleDefinition.Items.Sum(i => i.MaxScore);
        if (applicableMax == 0)
        {
            throw new AssessmentDomainException("适用条目不能为空，无法折算标准分");
        }

        // 卧床折算：实际得分 / 适用项满分 × 量表满分，保证与完整量表同量纲定级
        var standardScore = (double)rawScore / applicableMax * scaleMax;
        var scoreBasedLevel = ScoreBands.FromStandardScore(standardScore, scaleMax);

        var triggers = _triggerRules
            .Select(rule => rule.Evaluate(input))
            .Where(t => t is not null)
            .Cast<HardTrigger>()
            .ToList();

        var finalLevel = triggers.Aggregate(scoreBasedLevel, (current, trigger) =>
            trigger.FloorLevel > current ? trigger.FloorLevel : current);

        return new AssessmentResult(
            rawScore,
            applicableMax,
            scaleMax,
            Math.Round(standardScore, 2, MidpointRounding.AwayFromZero),
            scoreBasedLevel,
            triggers,
            finalLevel,
            prorationApplied);
    }

    private static void Validate(AssessmentInput input)
    {
        if (input.Items.Count == 0)
        {
            throw new AssessmentDomainException("评定条目不能为空");
        }

        var duplicates = input.Items
            .GroupBy(i => i.Code)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicates.Count > 0)
        {
            throw new AssessmentDomainException($"条目重复录入：{string.Join("、", duplicates)}");
        }

        var unknown = input.Items
            .Where(i => ScaleDefinition.Find(i.Code) is null)
            .Select(i => i.Code)
            .ToList();
        if (unknown.Count > 0)
        {
            throw new AssessmentDomainException($"存在量表未定义的条目：{string.Join("、", unknown)}");
        }
    }
}
