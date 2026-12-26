#pragma once
#include "../../Utilities/Win32Headers.h"

/// 检查 HRESULT：失败时抛出 "<what> failed (HRESULT 0xXXXXXXXX)"，成功时无副作用。
void CheckHr(HRESULT result, const char* what);
