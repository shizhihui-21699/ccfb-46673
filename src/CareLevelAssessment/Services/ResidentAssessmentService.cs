using CareLevelAssessment.Domain;
using CareLevelAssessment.Engine;

namespace CareLevelAssessment.Services;

/// <summary>一次评定记录，随老人档案长期保存。</summary>
public sealed record AssessmentRecord(
    string ResidentId,
    DateOnly AssessmentDate,
    AssessmentInput Input,
    AssessmentResult Result)
{
    public CareLevel Level => Result.FinalLevel;
}

/// <summary>降级复评在观察期内的挂起信息。</summary>
public sealed record PendingDowngrade(
    string ResidentId,
    CareLevel FromLevel,
    CareLevel ProposedLevel,
    DateOnly AssessmentDate,
    DateOnly EarliestConfirmDate);

public enum SubmitOutcome
{
    /// <summary>首次评定，立即生效</summary>
    InitialEffective,

    /// <summary>升级复评，立即生效</summary>
    UpgradeEffective,

    /// <summary>等级未变化，立即生效（刷新评定时间）</summary>
    SameLevel,

    /// <summary>降级复评，进入观察期，暂不生效</summary>
    DowngradePending,
}

public sealed record SubmitResult(SubmitOutcome Outcome, AssessmentRecord Record, PendingDowngrade? PendingDowngrade)
{
    public CareLevel EffectiveLevel => Record.Level;
}

/// <summary>老人在评档案的内部状态。</summary>
internal sealed class ResidentState
{
    public CareLevel? CurrentLevel { get; set; }
    public DateOnly? CurrentLevelSince { get; set; }
    public PendingDowngrade? PendingDowngrade { get; set; }
    public List<AssessmentRecord> Records { get; } = new();
    public List<LevelPeriod> Timeline { get; } = new();
}

/// <summary>
/// 入住老人护理等级复评服务（默认内存实现，线程安全；生产环境可替换为数据库实现）。
///
/// 核心规则：
/// 1. 首次评定与升级复评立即生效；
/// 2. 降级复评不立即生效，须经过观察期（默认 14 天）并再次确认复评后生效，
///    观察期内继续按原等级护理和计费；
/// 3. 观察期内提交更高等级评定，挂起的降级自动作废。
/// </summary>
public sealed class ResidentAssessmentService
{
    private readonly CareLevelEngine _engine;
    private readonly int _observationDays;
    private readonly Dictionary<string, ResidentState> _residents = new();
    private readonly object _lock = new();

    public ResidentAssessmentService(CareLevelEngine? engine = null, int observationDays = 14)
    {
        if (observationDays < 1)
        {
            throw new ArgumentException("观察期天数必须大于 0", nameof(observationDays));
        }

        _engine = engine ?? new CareLevelEngine();
        _observationDays = observationDays;
    }

    /// <summary>观察期天数（机构可配置，如 7/14/30 天）。</summary>
    public int ObservationDays => _observationDays;

    /// <summary>提交一次评定（首次评定或复评）。</summary>
    public SubmitResult SubmitAssessment(string residentId, DateOnly assessmentDate, AssessmentInput input)
    {
        if (string.IsNullOrWhiteSpace(residentId))
        {
            throw new AssessmentDomainException("老人编号不能为空");
        }

        var result = _engine.Evaluate(input);
        var record = new AssessmentRecord(residentId, assessmentDate, input, result);

        lock (_lock)
        {
            var state = GetOrCreate(residentId);

            if (state.Records.Count > 0 && assessmentDate < state.Records.Max(r => r.AssessmentDate))
            {
                throw new AssessmentDomainException("评定日期不能早于该老人已有的评定记录");
            }

            state.Records.Add(record);

            SubmitOutcome outcome;
            PendingDowngrade? pending = null;

            if (state.CurrentLevel is null)
            {
                state.CurrentLevel = record.Level;
                state.CurrentLevelSince = assessmentDate;
                state.Timeline.Add(new LevelPeriod(record.Level, assessmentDate, null));
                outcome = SubmitOutcome.InitialEffective;
            }
            else if (record.Level > state.CurrentLevel)
            {
                // 升级立即生效，观察期内的降级挂起自动作废
                CloseCurrentPeriod(state, assessmentDate.AddDays(-1));
                state.Timeline.Add(new LevelPeriod(record.Level, assessmentDate, null));
                state.CurrentLevel = record.Level;
                state.CurrentLevelSince = assessmentDate;
                state.PendingDowngrade = null;
                outcome = SubmitOutcome.UpgradeEffective;
            }
            else if (record.Level < state.CurrentLevel)
            {
                // 降级进入观察期，当前等级与计费时间线保持不变
                state.PendingDowngrade = new PendingDowngrade(
                    residentId,
                    state.CurrentLevel.Value,
                    record.Level,
                    assessmentDate,
                    assessmentDate.AddDays(_observationDays));
                pending = state.PendingDowngrade;
                outcome = SubmitOutcome.DowngradePending;
            }
            else
            {
                // 等级相同：无挂起事项需要保留
                state.PendingDowngrade = null;
                outcome = SubmitOutcome.SameLevel;
            }

            return new SubmitResult(outcome, record, pending);
        }
    }

    /// <summary>
    /// 观察期满后确认降级：重新录入复评数据，结果与挂起的目标等级一致时降级生效。
    /// 复评结果与挂起等级不一致时，原挂起作废，需作为新的复评重新提交。
    /// </summary>
    public AssessmentRecord ConfirmDowngrade(
        string residentId,
        DateOnly confirmDate,
        AssessmentInput confirmInput)
    {
        var confirmResult = _engine.Evaluate(confirmInput);
        var record = new AssessmentRecord(residentId, confirmDate, confirmInput, confirmResult);

        lock (_lock)
        {
            var state = GetOrCreate(residentId);
            var pending = state.PendingDowngrade
                          ?? throw new AssessmentDomainException("该老人没有待确认的降级复评");

            if (confirmDate < pending.EarliestConfirmDate)
            {
                throw new AssessmentDomainException(
                    $"观察期未满，最早可确认日期为 {pending.EarliestConfirmDate:yyyy-MM-dd}");
            }

            state.PendingDowngrade = null;

            if (record.Level != pending.ProposedLevel)
            {
                throw new AssessmentDomainException(
                    $"确认复评等级为{record.Level.DisplayName()}，与观察期挂起的目标等级" +
                    $"{pending.ProposedLevel.DisplayName()}不一致，原降级挂起已作废，请重新提交复评");
            }

            if (state.CurrentLevel is null || confirmResult.FinalLevel >= state.CurrentLevel)
            {
                // 理论上不可达：挂起存在意味着当前等级更高。防御性处理，避免时间线错乱
                throw new AssessmentDomainException("当前状态与挂起记录不一致，无法确认降级");
            }

            state.Records.Add(record);
            CloseCurrentPeriod(state, confirmDate.AddDays(-1));
            state.Timeline.Add(new LevelPeriod(record.Level, confirmDate, null));
            state.CurrentLevel = record.Level;
            state.CurrentLevelSince = confirmDate;
            return record;
        }
    }

    /// <summary>查询老人当前生效的护理等级（观察期内的降级不影响该结果）。</summary>
    public CareLevel GetEffectiveLevel(string residentId, DateOnly? onDate = null)
    {
        lock (_lock)
        {
            if (!_residents.TryGetValue(residentId, out var state) || state.CurrentLevel is null)
            {
                throw new AssessmentDomainException($"老人 {residentId} 尚无评定记录");
            }

            var date = onDate ?? DateOnly.FromDateTime(DateTime.Today);
            var period = state.Timeline.FirstOrDefault(p =>
                p.FromDate <= date && (p.ToDate is null || p.ToDate >= date));

            if (period is null)
            {
                throw new AssessmentDomainException(
                    $"老人 {residentId} 在 {date:yyyy-MM-dd} 没有生效中的护理等级（首次评定日期为 " +
                    $"{state.Timeline[0].FromDate:yyyy-MM-dd}）");
            }

            return period.Level;
        }
    }

    public IReadOnlyList<AssessmentRecord> GetHistory(string residentId)
    {
        lock (_lock)
        {
            return _residents.TryGetValue(residentId, out var state)
                ? state.Records.ToList()
                : Array.Empty<AssessmentRecord>();
        }
    }

    public PendingDowngrade? GetPendingDowngrade(string residentId)
    {
        lock (_lock)
        {
            return _residents.TryGetValue(residentId, out var state) ? state.PendingDowngrade : null;
        }
    }

    /// <summary>等级生效时间线，供计费分段使用。</summary>
    public IReadOnlyList<LevelPeriod> GetTimeline(string residentId)
    {
        lock (_lock)
        {
            return _residents.TryGetValue(residentId, out var state)
                ? state.Timeline.ToList()
                : Array.Empty<LevelPeriod>();
        }
    }

    public IReadOnlyList<string> ListResidentIds()
    {
        lock (_lock)
        {
            return _residents.Keys.OrderBy(k => k).ToList();
        }
    }

    private ResidentState GetOrCreate(string residentId)
    {
        if (!_residents.TryGetValue(residentId, out var state))
        {
            state = new ResidentState();
            _residents[residentId] = state;
        }

        return state;
    }

    private static void CloseCurrentPeriod(ResidentState state, DateOnly lastDay)
    {
        var current = state.Timeline.LastOrDefault();
        if (current is not null && current.ToDate is null)
        {
            state.Timeline[^1] = current with { ToDate = lastDay };
        }
    }
}
