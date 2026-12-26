#pragma once
#include <string>

/// 以消息构造并抛出 std::runtime_error；所有输入校验、IO 与渲染失败路径共用。
[[noreturn]] void Fail(const std::string& message);
