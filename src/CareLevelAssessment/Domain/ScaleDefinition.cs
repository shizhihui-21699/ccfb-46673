namespace CareLevelAssessment.Domain;

/// <summary>
/// 量表条目定义。
/// </summary>
/// <param name="Code">条目编码</param>
/// <param name="Name">条目名称</param>
/// <param name="Category">所属能力维度</param>
/// <param name="MaxScore">条目满分</param>
/// <param name="CanBeNotApplicable">是否允许评定为“不适用”（目前仅卧床老人的行走项允许）</param>
public sealed record ScaleItem(string Code, string Name, string Category, int MaxScore, bool CanBeNotApplicable);

/// <summary>
/// 护理等级评定量表。
/// 初始版本按常见老年人能力评估标准简化为五个条目、每条 0/5/10 三档、满分 50；
/// 后续若换用正式量表（如 MZ/T 039），只需调整此处定义与引擎分值映射，领域流程不变。
/// </summary>
public static class ScaleDefinition
{
    public const string Eating = "EATING";
    public const string Dressing = "DRESSING";
    public const string Toileting = "TOILETING";
    public const string Walking = "WALKING";
    public const string Cognition = "COGNITION";

    public static readonly IReadOnlyList<ScaleItem> Items = new List<ScaleItem>
    {
        new(Eating, "进食", "日常生活活动", 10, CanBeNotApplicable: false),
        new(Dressing, "穿衣", "日常生活活动", 10, CanBeNotApplicable: false),
        new(Toileting, "如厕", "日常生活活动", 10, CanBeNotApplicable: false),
        new(Walking, "行走", "日常生活活动", 10, CanBeNotApplicable: true),
        new(Cognition, "认知", "精神状态", 10, CanBeNotApplicable: false),
    };

    public static ScaleItem? Find(string code) => Items.FirstOrDefault(i => i.Code == code);
}
