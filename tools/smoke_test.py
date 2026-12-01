"""端到端冒烟测试：验证护理等级评定 API 的四个核心业务规则。仅用标准库。"""
import json
import urllib.error
import urllib.request

BASE = "http://localhost:5188/api/residents"


def call(method, path, body=None):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(BASE + path, data=data, method=method,
                                 headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req) as resp:
            return resp.status, json.loads(resp.read())
    except urllib.error.HTTPError as ex:
        return ex.code, json.loads(ex.read())


def full_items(score=10, walking_n_a=False):
    codes = ["EATING", "DRESSING", "TOILETING", "WALKING", "COGNITION"]
    items = []
    for code in codes:
        n_a = walking_n_a and code == "WALKING"
        items.append({"code": code, "score": None if n_a else score,
                      "notApplicable": n_a})
    return items


def show(title, status, payload):
    print(f"\n== {title} [{status}] ==")
    print(json.dumps(payload, ensure_ascii=False, indent=2))


# 场景 1：走失高风险硬触发——全满分也直接特级
status, r = call("POST", "/R-HARD/assessments", {
    "assessmentDate": "2026-01-05",
    "items": full_items(10),
    "wanderingRisk": "High",
    "bedridden": False,
})
show("硬触发：走失高风险直接特级", status, r)
assert r["result"]["finalLevel"].startswith("特级")
assert r["result"]["upgradedByTrigger"] is True

# 场景 2：卧床老人行走不适用——四项各 5 分，折算 25 分定三级
status, r = call("POST", "/R-BED/assessments", {
    "assessmentDate": "2026-01-06",
    "items": full_items(5, walking_n_a=True),
    "wanderingRisk": "None",
    "bedridden": True,
})
show("卧床折算：行走不适用，标准分 25 定三级", status, r)
assert r["result"]["bedriddenProrationApplied"] is True
assert r["result"]["standardScore"] == 25.0
assert r["result"]["finalLevel"].startswith("三级")

# 校验：非卧床不允许行走不适用
status, r = call("POST", "/R-BAD/assessments", {
    "assessmentDate": "2026-01-06",
    "items": full_items(5, walking_n_a=True),
    "wanderingRisk": "None",
    "bedridden": False,
})
show("校验拦截：非卧床评定行走不适用", status, r)
assert status == 400

# 场景 3：降级观察期——三级降到二级，观察期 14 天
# 35 分（三项 5 分 + 两项 10 分）→ 三级
level3 = [
    {"code": "EATING", "score": 5, "notApplicable": False},
    {"code": "DRESSING", "score": 5, "notApplicable": False},
    {"code": "TOILETING", "score": 5, "notApplicable": False},
    {"code": "WALKING", "score": 10, "notApplicable": False},
    {"code": "COGNITION", "score": 10, "notApplicable": False},
]
status, r = call("POST", "/R-DOWN/assessments", {
    "assessmentDate": "2026-01-01", "items": level3,
    "wanderingRisk": "None", "bedridden": False,
})
assert r["currentEffectiveLevel"].startswith("三级")

status, r = call("POST", "/R-DOWN/assessments", {
    "assessmentDate": "2026-03-01", "items": full_items(10),
    "wanderingRisk": "None", "bedridden": False,
})
show("降级复评：进入观察期，当前仍为三级", status, r)
assert r["outcome"] == "DowngradePending"
assert r["currentEffectiveLevel"].startswith("三级")
assert r["pendingDowngrade"]["earliestConfirmDate"] == "2026-03-15"

# 观察期未满确认 → 400
status, r = call("POST", "/R-DOWN/assessments/confirm-downgrade", {
    "confirmDate": "2026-03-10", "items": full_items(10),
    "wanderingRisk": "None", "bedridden": False,
})
show("观察期未满确认降级被拒", status, r)
assert status == 400

# 期满确认 → 生效
status, r = call("POST", "/R-DOWN/assessments/confirm-downgrade", {
    "confirmDate": "2026-03-15", "items": full_items(10),
    "wanderingRisk": "None", "bedridden": False,
})
show("观察期满确认降级生效", status, r)
assert r["confirmed"] is True
assert r["result"]["finalLevel"].startswith("一级")

# 场景 4：分段计费——观察期按原等级、确认后按新等级
status, r = call("GET", "/R-DOWN/fees?from=2026-03-01&to=2026-03-20")
show("分段计费：3/1-3/14 三级，3/15 起一级", status, r)
assert len(r["segments"]) == 2
assert r["segments"][0]["days"] == 14 and r["segments"][0]["level"].startswith("三级")
assert r["segments"][1]["days"] == 6 and r["segments"][1]["level"].startswith("一级")
assert r["totalAmount"] == 160 * 14 + 60 * 6

print("\n全部端到端断言通过 ✔")
