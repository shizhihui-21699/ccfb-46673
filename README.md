# 养老院护理等级评定服务

护理员按量表逐项录入入住老人的进食、穿衣、如厕、行走、认知情况，服务汇总评定护理等级，
并依据等级时间线计收护理费。基于 .NET 11 / C# / ASP.NET Core Minimal API。

## 业务规则

### 1. 量表与总分定级

初始量表按常见老年人能力评估标准简化为 5 个条目，每条 0/5/10 三档，满分 50：

| 条目 | 维度 | 可选分值 | 可否不适用 |
| --- | --- | --- | --- |
| EATING 进食 | 日常生活活动 | 0 / 5 / 10 | 否 |
| DRESSING 穿衣 | 日常生活活动 | 0 / 5 / 10 | 否 |
| TOILETING 如厕 | 日常生活活动 | 0 / 5 / 10 | 否 |
| WALKING 行走 | 日常生活活动 | 0 / 5 / 10 | 仅卧床可标记不适用 |
| COGNITION 认知 | 精神状态 | 0 / 5 / 10 | 否 |

总分与护理等级的对应关系集中在 `Engine/ScoreBands.cs`，换量表或调整制度只改这一处：

| 标准分 | 护理等级 |
| --- | --- |
| 50 | 一级护理（自理） |
| [40, 50) | 二级护理（轻度失能） |
| [25, 40) | 三级护理（中度失能） |
| &lt; 25 | 特级护理（重度失能） |

### 2. 硬触发：一项达到直接升级，不按总分走

最终等级 = 总分定级与全部硬触发保底等级中的**最高者**，规则实现 `IHardTriggerRule`，可继续追加：

- **认知障碍**：认知条目 0 分（中重度）→ 保底三级；5 分（轻度）只计总分不升级
- **走失高风险**：`WanderingRisk.High` → 直接特级；低风险仅作关注项

### 3. 卧床老人不适用项的满分折算

行走项标记为不适用时，该项既不计分子也不计分母，按适用条目比例折算回量表满分量纲：

```
标准分 = 适用条目实得分之和 / 适用条目满分之和 × 量表满分
```

这样卧床老人与完整量表下同等能力水平的定级保持一致（有单测覆盖）。
非卧床老人不允许把行走项评为不适用，接口直接返回 400。

### 4. 复评降级的观察期（默认 14 天，可配置）

- 首次评定、升级复评、同等级复评：**立即生效**
- 降级复评：进入观察期，当前等级与护理费不变，返回 `pendingDowngrade` 和最早确认日
- 观察期内升级：挂起的降级**自动作废**
- 观察期满后需重新录入确认复评，结果与挂起目标等级一致才生效；不一致则挂起作废，需重新提交
- 观察期天数：构造 `ResidentAssessmentService(observationDays: n)`，或配置 `Assessment:ObservationDays`

### 5. 护理费计收

`CareFeePolicy` 按等级配置日费率（示例：60/100/160/240 元/天，可整体替换）。
`CareFeeCalculator` 按等级时间线对账单区间**按天分段**计收，跨等级无缝衔接；
观察期内未生效的降级不产生时间线段，账单天然按原等级计收。
账单区间早于首次评定等无生效等级的情况直接报错，不静默按零计收。

## 项目结构

```
src/CareLevelAssessment/          核心类库（无框架依赖，可单独复用）
  Domain/                         枚举、量表定义、录入/结果模型、等级时间线
  Engine/                         评定引擎、分值边界、硬触发规则
  Services/                       复评服务（观察期状态机）、护理费计费
src/CareLevelAssessment.Api/      Minimal API 宿主（内存存储，单例 + 锁）
tests/CareLevelAssessment.Tests/  xUnit 单元测试（32 个用例）
tools/smoke_test.py               API 端到端冒烟脚本（仅标准库）
```

## API

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/api/residents/scale` | 量表定义（前端渲染录入表单） |
| POST | `/api/residents/{id}/assessments` | 提交评定（首次/复评） |
| POST | `/api/residents/{id}/assessments/confirm-downgrade` | 观察期满确认降级 |
| GET | `/api/residents/{id}/status` | 当前等级、挂起降级、评定历史 |
| GET | `/api/residents/{id}/timeline` | 等级生效时间线（审计用） |
| GET | `/api/residents/{id}/fees?from=yyyy-MM-dd&to=yyyy-MM-dd` | 分段护理费账单 |

请求示例：

```json
{
  "assessmentDate": "2026-03-01",
  "items": [
    { "code": "EATING", "score": 5, "notApplicable": false },
    { "code": "DRESSING", "score": 5, "notApplicable": false },
    { "code": "TOILETING", "score": 5, "notApplicable": false },
    { "code": "WALKING", "score": null, "notApplicable": true },
    { "code": "COGNITION", "score": 10, "notApplicable": false }
  ],
  "wanderingRisk": "None",
  "bedridden": true
}
```

领域校验失败统一返回 `400 + ProblemDetails`（中文 detail 说明原因）。

## 运行与测试

```bash
dotnet test                                  # 单元测试
dotnet run --project src/CareLevelAssessment.Api
python3 -I tools/smoke_test.py               # API 启动后的端到端冒烟
```

## 后续落地建议

- 当前为内存存储，生产环境把 `ResidentAssessmentService` 换成数据库实现（接口方法已按聚合边界收敛），
  评定记录、等级时间线、挂起降级各落一张表
- 量表替换为正式标准（如民政行业标准老年人能力评估）时，调整 `ScaleDefinition` 与 `ScoreBands`，
  硬触发与观察期流程不变
- 费率表接入收费系统配置，账单增加月度汇总与导出
