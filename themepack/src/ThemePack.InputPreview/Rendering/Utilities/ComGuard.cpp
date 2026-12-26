#include "ComGuard.h"
#include "HrCheck.h"
#include "../../Utilities/Win32Headers.h"
#include <objbase.h>

/// 以单线程公寓初始化 COM；HRESULT 失败时 CheckHr 抛出，对象构造不完成。
ComGuard::ComGuard() {
    CheckHr(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED), "CoInitializeEx");
}

/// 与构造函数配对反初始化 COM；仅当构造成功（析构会被调用）时执行。
ComGuard::~ComGuard() {
    CoUninitialize();
}
