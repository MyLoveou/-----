#include "Diagnostics.h"
#include <stdexcept>

/// 以消息构造并抛出 std::runtime_error；顶层 wmain 捕获后写 stderr 并返回 2。
[[noreturn]] void Fail(const std::string& message) {
    throw std::runtime_error(message);
}
