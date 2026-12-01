using CareLevelAssessment.Api.Contracts;
using CareLevelAssessment.Api.Mapping;
using CareLevelAssessment.Domain;
using CareLevelAssessment.Engine;
using CareLevelAssessment.Services;

var builder = WebApplication.CreateBuilder(args);

// 观察期天数可由配置覆盖：Assessment:ObservationDays
var observationDays = builder.Configuration.GetValue("Assessment:ObservationDays", 14);

builder.Services.AddSingleton(new CareLevelEngine());
builder.Services.AddSingleton(new ResidentAssessmentService(observationDays: observationDays));
builder.Services.AddSingleton<CareFeeCalculator>();

var app = builder.Build();

// 领域校验失败统一返回 400 + ProblemDetails，不向调用方泄露堆栈
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (AssessmentDomainException ex)
    {
        await Results.Problem(
            title: "评定业务规则校验失败",
            detail: ex.Message,
            statusCode: StatusCodes.Status400BadRequest).ExecuteAsync(context);
    }
});

var api = app.MapGroup("/api/residents");

// 提交评定（首次评定或复评）
api.MapPost("/{residentId}/assessments", (
    string residentId,
    SubmitAssessmentRequest request,
    ResidentAssessmentService service) =>
{
    var input = request.ToDomain();
    var result = service.SubmitAssessment(residentId, request.AssessmentDate, input);
    var response = result.ToResponse() with
    {
        // 降级观察期内生效等级仍是原等级，不能取本次评定等级
        CurrentEffectiveLevel = service.GetEffectiveLevel(residentId).DisplayName(),
    };
    return Results.Ok(response);
});

// 观察期满后确认降级
api.MapPost("/{residentId}/assessments/confirm-downgrade", (
    string residentId,
    ConfirmDowngradeRequest request,
    ResidentAssessmentService service) =>
{
    var input = request.ToDomain();
    var record = service.ConfirmDowngrade(residentId, request.ConfirmDate, input);
    return Results.Ok(new
    {
        confirmed = true,
        residentId,
        confirmDate = request.ConfirmDate,
        result = record.Result.ToDto(),
    });
});

// 查询当前等级与挂起的降级
api.MapGet("/{residentId}/status", (string residentId, ResidentAssessmentService service) =>
{
    var level = service.GetEffectiveLevel(residentId);
    var timeline = service.GetTimeline(residentId);
    var pending = service.GetPendingDowngrade(residentId);
    var history = service.GetHistory(residentId)
        .Select(r => new AssessmentRecordDto(r.AssessmentDate, r.Result.ToDto()))
        .ToList();

    return Results.Ok(new ResidentStatusResponse(
        residentId,
        level.DisplayName(),
        timeline.Last(p => p.ToDate is null).FromDate,
        pending.ToDto(),
        history));
});

// 等级时间线（护理部核查与审计用）
api.MapGet("/{residentId}/timeline", (string residentId, ResidentAssessmentService service) =>
{
    var timeline = service.GetTimeline(residentId);
    if (timeline.Count == 0)
    {
        throw new AssessmentDomainException($"老人 {residentId} 尚无评定记录");
    }

    return Results.Ok(timeline.Select(p => new LevelPeriodDto(
        p.Level.DisplayName(), p.FromDate, p.ToDate)));
});

// 计算一期护理费
api.MapGet("/{residentId}/fees", (
    string residentId,
    DateOnly from,
    DateOnly to,
    CareFeeCalculator calculator) =>
{
    var summary = calculator.Calculate(residentId, from, to);
    return Results.Ok(summary.ToResponse());
});

// 量表定义（前端渲染录入表单用）
api.MapGet("/scale", () => Results.Ok(ScaleDefinition.Items.Select(i => new
{
    i.Code,
    i.Name,
    i.Category,
    i.MaxScore,
    i.CanBeNotApplicable,
    allowedScores = new[] { 0, 5, 10 },
})));

app.Run();

/// <summary>供集成测试使用的 Program 入口。</summary>
public partial class Program;
