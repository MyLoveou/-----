#pragma once

// 所有含 Windows 头文件的编译单元先包含本文件：WIN32_LEAN_AND_MEAN 跳过无关子系统头，
// NOMINMAX 防止 windows.h 的 min/max 宏破坏 std::min/std::max 和 std::max 初始化列表。
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
