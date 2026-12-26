#include "ContextLoader.h"
#include "../Json/JsonAccess.h"
#include "../Utilities/Diagnostics.h"
#include "FileIo.h"
#include <algorithm>

namespace {

/// 如果 page 是对象，读取 current/total（缺省 1）；非对象时保持 Context 默认值。
void LoadContextPage(const JsonValue& root, Context& context) {
    const JsonValue* page = root.Find("page");
    if (page && page->IsObject()) {
        context.pageCurrent = (int)GetJsonNumber(*page, "current", 1);
        context.pageTotal = (int)GetJsonNumber(*page, "total", 1);
    }
}

/// 如果 status 是对象，读取 ascii_mode/full_shape（缺省 false）；仅影响报告字段。
void LoadContextStatus(const JsonValue& root, Context& context) {
    const JsonValue* status = root.Find("status");
    if (status && status->IsObject()) {
        context.asciiMode = GetJsonBool(*status, "ascii_mode", false);
        context.fullShape = GetJsonBool(*status, "full_shape", false);
    }
}

/// 解析 candidates 数组：缺失或非数组报 "candidates[] missing"，元素非对象报 "candidate must be object"。
void LoadContextCandidates(const JsonValue& root, Context& context) {
    const JsonValue* array = root.Find("candidates");
    if (!array || !array->IsArray()) Fail("context: candidates[] missing");
    for (const JsonValue& item : array->array) {
        if (!item.IsObject()) Fail("context: candidate must be object");
        Candidate candidate;
        candidate.label = GetJsonString(item, "label", L"");
        candidate.text = GetJsonString(item, "text", L"");
        candidate.comment = GetJsonString(item, "comment", L"");
        context.candidates.push_back(candidate);
    }
}

} // namespace

/// 读取上下文文件：根对象校验 → 名称/预编辑/高亮 → page → status → candidates → 空列表校验 → 夹取与修正。
Context LoadContext(const std::wstring& path) {
    const JsonValue root = ReadJsonFile(path);
    if (!root.IsObject()) Fail("context: root must be an object");
    Context context;
    context.name = GetJsonString(root, "name", L"unnamed");
    context.preedit = GetJsonString(root, "preedit", L"");
    context.highlighted = (int)GetJsonNumber(root, "highlighted", 0);
    LoadContextPage(root, context);
    LoadContextStatus(root, context);
    LoadContextCandidates(root, context);
    if (context.candidates.empty()) Fail("context: at least one candidate required");
    context.highlighted = std::max(0, std::min(context.highlighted, (int)context.candidates.size() - 1));
    if (context.pageTotal < 1) context.pageTotal = 1;
    return context;
}
