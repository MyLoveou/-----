#!/usr/bin/env python3
"""设计期 schema / fixture 校验器（不是产品代码，不构建、不运行产品）。

用途：用 Python `jsonschema`（Draft 2020-12）校验
  - `schema/runtime-state.schema.json` 自身是合法 schema；
  - `fixtures/*.valid.json` 每个有效夹具通过对应 `$defs/<实体>` 的校验；
  - `fixtures/invalid/*.invalid.json` 每个负例被对应 `$defs/<实体>` 拒绝。

用法（在本目录或任意目录）：
    python "桌面主题包/设计/数据模型/validate.py"
依赖：Python 3 + jsonschema（已在 4.26.0 验证）。无网络、无产品调用、不读系统配置。
退出码：0 = 全部符合预期；1 = 有失败（或映射/发现不一致）。
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

from jsonschema import Draft202012Validator, FormatChecker
from referencing import Registry, Resource

try:  # Windows 控制台中文输出
    sys.stdout.reconfigure(encoding="utf-8")
except Exception:  # pragma: no cover
    pass

HERE = Path(__file__).resolve().parent
SCHEMA_PATH = HERE / "schema" / "runtime-state.schema.json"
FIXTURES = HERE / "fixtures"

# fixture 文件 → 被验证的 $defs 定义名
VALID_FIXTURES = {
    "profile.valid.json": "Profile",
    "active.valid.json": "ActiveState",
    "previous.valid.json": "PreviousState",
    "baseline.valid.json": "Baseline",
    "preferences.valid.json": "UserPreferences",
    "transaction-journal.valid.json": "TransactionJournal",
    "transaction-pre.valid.json": "TransactionPre",
    "live-mutation.valid.json": "LiveMutation",
    "live-mutation-pre.valid.json": "LiveMutationPre",
    "preview-stage.valid.json": "PreviewSession",
    "preview-desktop-trial.valid.json": "PreviewSession",
    # 追加的有效夹具（覆盖更多形状/决议）
    "live-mutation-profile-apply.valid.json": "LiveMutation",
    "transaction-journal-restore-baseline.valid.json": "TransactionJournal",
    "transaction-journal-uninstall.valid.json": "TransactionJournal",
    "baseline-incomplete.valid.json": "Baseline",
    "preview-stage-input-failed.valid.json": "PreviewSession",
}

# 负例文件 → 期望它被哪个定义拒绝（以及拒绝的性质，便于人读）
INVALID_FIXTURES = {
    "profile-missing-revision.invalid.json": ("Profile", "缺必填 revision"),
    "active-unknown-property.invalid.json": ("ActiveState", "未知顶层字段（additionalProperties:false）"),
    "preview-input-surface.invalid.json": ("PreviewSession", "input 出现在 surfaces[]（只允许 worker 表面）"),
    "preview-trial-input-harness.invalid.json": ("PreviewSession", "desktop-trial 带 input harness（U6）"),
    "live-mutation-degrade-client-trigger.invalid.json": ("LiveMutation", "surface.degrade 由 client 触发（U9）"),
}

REQUIRED_DEFS = [
    "Profile", "ActiveState", "PreviousState", "Baseline", "UserPreferences",
    "TransactionJournal", "TransactionPre", "LiveMutation", "LiveMutationPre",
    "PreviewSession", "PreviewHarness", "ExternalSnapshot", "Degradation",
    "ResolvedBinding", "Geometry", "ErrorObject", "Diagnostic",
]


def fmt_path(parts) -> str:
    """把 jsonschema 的 deque 路径变成 a.b[0].c 形式。"""
    out = ""
    for p in parts:
        if isinstance(p, int):
            out += f"[{p}]"
        else:
            out += ("." if out else "") + str(p)
    return out or "(root)"


def main() -> int:
    ok = True

    if not SCHEMA_PATH.is_file():
        print(f"[FAIL] schema missing: {SCHEMA_PATH}")
        return 1
    schema = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))

    print("== schema ==")
    expected_id = "https://themepack.invalid/schema/runtime-state.schema.json"
    if schema.get("$id") != expected_id:
        print(f"[FAIL] $id = {schema.get('$id')!r}, expected {expected_id!r}")
        ok = False
    if schema.get("$schema") != "https://json-schema.org/draft/2020-12/schema":
        print(f"[FAIL] $schema = {schema.get('$schema')!r}")
        ok = False
    defs = schema.get("$defs", {})
    missing = [n for n in REQUIRED_DEFS if n not in defs]
    if missing:
        print(f"[FAIL] missing required $defs: {missing}")
        ok = False
    try:
        Draft202012Validator.check_schema(schema)
    except Exception as exc:  # noqa: BLE001
        print(f"[FAIL] schema is not a valid Draft 2020-12 schema: {exc}")
        return 1

    # 本地 $ref 目标存在性（只查 #/$defs/<name> 形式）
    refs: list[str] = []

    def walk(node):
        if isinstance(node, dict):
            for k, v in node.items():
                if k == "$ref" and isinstance(v, str) and v.startswith("#/$defs/"):
                    refs.append(v[len("#/$defs/"):])
                else:
                    walk(v)
        elif isinstance(node, list):
            for v in node:
                walk(v)

    walk(schema)
    bad_refs = sorted({r for r in refs if r.split("/")[0] not in defs})
    if bad_refs:
        print(f"[FAIL] unresolved local $refs: {bad_refs}")
        ok = False
    print(f"[OK] {SCHEMA_PATH.name}: Draft 2020-12 meta-schema valid; {len(defs)} $defs; {len(refs)} local $refs resolve")
    print(f"[OK] $id = {schema['$id']}")
    print(f"[OK] required $defs present: {len(REQUIRED_DEFS)}/{len(REQUIRED_DEFS)}")

    resource = Resource.from_contents(schema)
    registry = Registry().with_resource(schema["$id"], resource)

    def validator_for(def_name: str) -> Draft202012Validator:
        wrapper = {
            "$schema": "https://json-schema.org/draft/2020-12/schema",
            "$ref": f"{schema['$id']}#/$defs/{def_name}",
        }
        return Draft202012Validator(wrapper, registry=registry, format_checker=FormatChecker())

    def first_error(def_name: str, instance):
        errs = list(validator_for(def_name).iter_errors(instance))
        errs.sort(key=lambda e: (list(map(str, e.absolute_path)), e.message))
        return errs

    def load_fixture(fname: str):
        return json.loads((FIXTURES / fname).read_text(encoding="utf-8"))

    def short(msg: str) -> str:
        return msg if len(msg) <= 180 else msg[:177] + "..."

    # ---- 文件发现 / 映射一致 ----
    found_valid = {p.name for p in FIXTURES.glob("*.valid.json")}
    expected_valid = set(VALID_FIXTURES)
    if found_valid != expected_valid:
        print(f"[FAIL] valid fixture mapping mismatch: unmapped={sorted(found_valid - expected_valid)} missing={sorted(expected_valid - found_valid)}")
        ok = False

    invalid_dir = FIXTURES / "invalid"
    found_invalid = {p.name for p in invalid_dir.glob("*.invalid.json")} if invalid_dir.is_dir() else set()
    expected_invalid = set(INVALID_FIXTURES)
    if found_invalid != expected_invalid:
        print(f"[FAIL] invalid fixture mapping mismatch: unmapped={sorted(found_invalid - expected_invalid)} missing={sorted(expected_invalid - found_invalid)}")
        ok = False

    # ---- valid fixtures ----
    print(f"\n== valid fixtures ({len(VALID_FIXTURES)}) ==")
    passed_valid = 0
    for fname in sorted(VALID_FIXTURES):
        def_name = VALID_FIXTURES[fname]
        path = FIXTURES / fname
        if not path.is_file():
            print(f"[FAIL] {fname}: file missing")
            ok = False
            continue
        try:
            instance = json.loads(path.read_text(encoding="utf-8"))
        except Exception as exc:  # noqa: BLE001
            print(f"[FAIL] {fname}: JSON parse error: {exc}")
            ok = False
            continue
        errs = first_error(def_name, instance)
        if errs:
            ok = False
            e = errs[0]
            print(f"[FAIL] {fname} -> {def_name}: {len(errs)} error(s); first at {fmt_path(e.absolute_path)}: {e.message}")
        else:
            passed_valid += 1
            print(f"[PASS] {fname} -> {def_name}")

    # ---- invalid fixtures ----
    print(f"\n== invalid fixtures ({len(INVALID_FIXTURES)}) ==")
    rejected = 0
    for fname in sorted(INVALID_FIXTURES):
        def_name, why = INVALID_FIXTURES[fname]
        path = invalid_dir / fname
        if not path.is_file():
            print(f"[FAIL] {fname}: file missing")
            ok = False
            continue
        try:
            instance = json.loads(path.read_text(encoding="utf-8"))
        except Exception as exc:  # noqa: BLE001
            print(f"[FAIL] {fname}: JSON parse error: {exc}")
            ok = False
            continue
        errs = first_error(def_name, instance)
        if errs:
            rejected += 1
            e = errs[0]
            print(f"[PASS-REJECT] {fname} -> {def_name} ({why}); first error at {fmt_path(e.absolute_path)}: {e.message}")
        else:
            ok = False
            print(f"[FAIL] {fname} -> {def_name}: expected rejection ({why}) but it PASSED")

    # ---- 额外不变量探针（在内存中改 fixture；不落盘）----
    # 目的：证明关键约束确实生效（而不只是 16 个正例碰巧通过）。
    print("\n== invariant probes (in-memory mutations; not saved) ==")
    probe_total = 0
    probe_passed = 0

    def probe(label: str, def_name: str, instance, expect_valid: bool) -> None:
        nonlocal ok, probe_total, probe_passed
        probe_total += 1
        errs = first_error(def_name, instance)
        got_valid = not errs
        if got_valid == expect_valid:
            probe_passed += 1
            print(f"[{'PASS' if expect_valid else 'PASS-REJECT'}] {label} -> {def_name}")
        else:
            ok = False
            detail = "" if got_valid else f"; first error: {short(errs[0].message)}"
            print(f"[FAIL] {label} -> {def_name}: expected {'accept' if expect_valid else 'reject'} but got {'accept' if got_valid else 'reject'}{detail}")

    def clone(obj):
        return json.loads(json.dumps(obj))

    a = load_fixture("active.valid.json")
    a1 = clone(a); a1["bindings"].append(clone(a1["bindings"][0]))
    probe("binding 同 surface 重复（每表面至多 1 个）", "ActiveState", a1, False)
    a2 = clone(a); a2["bindings"] = []
    probe("bindings 为空（U18 全部表面用户停用合法）", "ActiveState", a2, True)
    a3 = clone(a); a3["lastHealthyAt"] = None
    probe("lastHealthyAt=null 允许", "ActiveState", a3, True)
    a4 = clone(a); a4["transactionId"] = ""
    probe("transactionId 空串拒绝", "ActiveState", a4, False)
    a5 = clone(a); a5["disabledSurfaces"] = []
    probe("disabledSurfaces=[] 但有 input degradation 允许（degradation 不要求 disabled）", "ActiveState", a5, True)
    a6 = clone(a); a6["bindings"].append({
        "surface": "input", "routeId": "weasel", "providerId": "input.weasel", "providerVersion": "0.1.0",
        "capabilityVersions": {"input.candidate.font": "1.0.0"},
        "configDigest": "sha256:" + "0" * 64,
    })
    probe("disabledSurfaces 含 input 而 bindings 也有 input 拒绝（互斥）", "ActiveState", a6, False)
    a7 = clone(a); del a7["updatedAt"]
    probe("ActiveState.updatedAt 可缺席（可选兼容）", "ActiveState", a7, True)
    a8 = clone(a); del a8["disabledSurfaces"]
    probe("ActiveState.disabledSurfaces 缺席按 [] 处理（本轮宽松）", "ActiveState", a8, True)

    j = load_fixture("transaction-journal.valid.json")
    j1 = clone(j); j1["kind"] = "enable"
    probe("journal kind=enable 拒绝（enable 复用 apply）", "TransactionJournal", j1, False)
    j2 = clone(j); j2["state"] = "Aborted"
    probe("journal Aborted 缺 error 拒绝", "TransactionJournal", j2, False)
    j3 = clone(j); j3["error"] = {"code": "E_APPLY_ABORTED", "message": "x", "retryable": False}
    probe("journal Committed 带 error 拒绝", "TransactionJournal", j3, False)
    j4 = clone(j); j4["preRef"] = "transactions\\tx-01JAF3K8Z6Q2R7T9V1W2X3Y4Z5.pre.json"
    probe("journal preRef 反斜杠拒绝（POSIX 相对路径）", "TransactionJournal", j4, False)
    j5 = clone(j); j5["warnings"][0]["severity"] = "error"
    probe("journal warnings 只允许 warning", "TransactionJournal", j5, False)

    p = load_fixture("previous.valid.json")
    p1 = clone(p); p1["active"]["kind"] = "active"
    probe("Previous.active 带包装字段 kind 拒绝（ActiveSnapshot 无包装）", "PreviousState", p1, False)
    p2 = clone(p); p2["sessionId"] = "1"
    probe("PreviousState 顶层 sessionId 拒绝（在 active 内）", "PreviousState", p2, False)

    b = load_fixture("baseline.valid.json")
    b1 = clone(b); b1["gaps"] = [{"surface": "input", "code": "E_CAP_UNAVAILABLE", "detail": "x"}]
    probe("Baseline captureComplete=true 但有 gaps 拒绝", "Baseline", b1, False)
    b2 = clone(b); b2["externalDigest"] = None
    probe("Baseline captureComplete=true 但 externalDigest=null 拒绝", "Baseline", b2, False)
    b3 = clone(b); del b3["externalDigest"]
    probe("Baseline 缺 externalDigest 拒绝（必填可 null）", "Baseline", b3, False)

    s = load_fixture("preview-stage.valid.json")
    t = load_fixture("preview-desktop-trial.valid.json")
    s1 = clone(s); s1["trial"] = clone(t["trial"])
    probe("stage 带 trial 拒绝", "PreviewSession", s1, False)
    t1 = clone(t); del t1["trial"]
    probe("desktop-trial 缺 trial 拒绝", "PreviewSession", t1, False)
    t2 = clone(t); del t2["harnesses"]
    probe("desktop-trial 缺 harnesses（默认空）允许", "PreviewSession", t2, True)
    t3 = clone(t); t3["surfaces"] = []
    probe("desktop-trial surfaces=[] 拒绝", "PreviewSession", t3, False)
    s2 = clone(s); s2["surfaces"] = []
    probe("stage surfaces=[]（仅 input harness 场景）允许", "PreviewSession", s2, True)
    s3 = clone(s); s3["degradedSurfaces"] = ["input"]
    probe("degradedSurfaces 含 input 拒绝", "PreviewSession", s3, False)
    s4 = clone(s); s4["frames"][2]["fixture"] = {"id": "candidate-basic.zh-CN.dark", "locale": "zh-CN"}
    probe("frame fixture 对象形式允许", "PreviewSession", s4, True)
    s5 = clone(s); s5["degraded"] = True
    probe("degraded=true 但无任何原因（空 degradedSurfaces/无失败 harness）拒绝", "PreviewSession", s5, False)
    s6 = clone(s); s6["degradedSurfaces"] = ["widgets"]; s6["surfaces"] = ["wallpaper", "pet"]; s6["degraded"] = True
    probe("degradedSurfaces 不在 surfaces[] 内拒绝", "PreviewSession", s6, False)
    s7 = clone(s); s7["status"] = "ended"
    probe("status=ended 缺 endReason 拒绝", "PreviewSession", s7, False)
    s8 = clone(s); s8["generation"] = None; s8["lastGoodGeneration"] = None; s8["harnesses"] = []; s8["surfaces"] = []; s8["frames"] = []; s8["status"] = "preparing"
    probe("preparing 时 generation=null / lastGood=null 允许", "PreviewSession", s8, True)

    pr = load_fixture("profile.valid.json")
    pr1 = json.loads(json.dumps(pr)); pr1["overrides"]["wallpaper.extra"] = ["x"]
    probe("overrides 值为数组拒绝", "Profile", pr1, False)
    pr2 = json.loads(json.dumps(pr)); pr2["overrides"]["Bad Key"] = 1
    probe("overrides 非法 optionId key 拒绝", "Profile", pr2, False)
    pr3 = json.loads(json.dumps(pr)); pr3["overrides"]["widgets.clock-01.geometry"] = {"$ref": "widgets.clock-02.geometry"}
    probe("geometry 引用形式拒绝（v1 只接受完整内联对象）", "Profile", pr3, False)
    pr4 = json.loads(json.dumps(pr)); pr4["overrides"]["widgets.clock-01.geometry"] = {"displayId": "primary", "anchor": "center"}
    probe("geometry 半 patch 拒绝", "Profile", pr4, False)
    pr5 = json.loads(json.dumps(pr)); pr5["overrides"]["widgets.clock-01.geometry"]["displayId"] = "secondary"
    probe("geometry displayId!=primary 拒绝（v1 仅主屏）", "Profile", pr5, False)

    pref = load_fixture("preferences.valid.json")
    pref1 = json.loads(json.dumps(pref)); del pref1["motion"]
    probe("preferences 缺 motion 拒绝", "UserPreferences", pref1, False)
    pref2 = json.loads(json.dumps(pref)); pref2["themeManager"] = {}
    probe("preferences 未知顶层字段拒绝", "UserPreferences", pref2, False)

    tp = {"txFormatVersion": 1, "txId": "tx-01JAF3K8Z6Q2R7T9V1W2X3Y4Z5", "kind": "apply", "sessionId": "1",
          "capturedAt": "2026-12-26T10:00:00.000Z", "active": None, "previous": None, "profile": None,
          "externalSnapshots": [], "configDigests": {}}
    probe("TransactionPre 必填齐全但旧值全 null（首次 apply）允许", "TransactionPre", tp, True)
    tp1 = clone(tp); del tp1["active"]
    probe("TransactionPre 缺 active 拒绝", "TransactionPre", tp1, False)

    lp = load_fixture("live-mutation-pre.valid.json")
    lp1 = clone(lp); del lp1["active"]
    probe("LiveMutationPre 缺 active 拒绝", "LiveMutationPre", lp1, False)
    lp2 = clone(lp); del lp2["target"]
    probe("LiveMutationPre 缺 target 拒绝", "LiveMutationPre", lp2, False)
    m = load_fixture("live-mutation.valid.json")
    m1 = clone(m); del m1["requested"]["code"]
    probe("surface.degrade requested 缺 code 拒绝", "LiveMutation", m1, False)
    ma = load_fixture("live-mutation-profile-apply.valid.json")
    ma1 = clone(ma); del ma1["expectedRevision"]
    probe("profile.apply 缺 expectedRevision 拒绝", "LiveMutation", ma1, False)
    ma2 = clone(ma); ma2["trigger"] = "health"
    probe("profile.apply trigger=health 拒绝（仅 client）", "LiveMutation", ma2, False)

    probe("SourceRef 相对 POSIX 路径允许", "SourceRef", {"file": "surfaces/input/spec.json", "line": 14}, True)
    probe("SourceRef ../ 越界拒绝", "SourceRef", {"file": "../secret.json"}, False)
    probe("SourceRef 反斜杠拒绝", "SourceRef", {"file": "surfaces\\input\\spec.json"}, False)

    ju = load_fixture("transaction-journal-uninstall.valid.json")
    ju1 = clone(ju); ju1["steps"][0]["state"] = "complete"
    probe("TransactionStep 非法 state 拒绝", "TransactionJournal", ju1, False)
    ju2 = clone(ju); del ju2["steps"][0]["kind"]
    probe("TransactionStep 缺 kind 拒绝", "TransactionJournal", ju2, False)

    # ---- summary ----
    print("\n== summary ==")
    print(f"valid fixtures:   {passed_valid}/{len(VALID_FIXTURES)} passed")
    print(f"invalid fixtures: {rejected}/{len(INVALID_FIXTURES)} rejected as expected")
    print(f"invariant probes: {probe_passed}/{probe_total} as expected")
    print("RESULT:", "OK" if ok else "FAILED")
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
