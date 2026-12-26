#pragma once

/// 管理当前线程的 COM 初始化：构造时以单线程公寓调用 CoInitializeEx，析构时调用 CoUninitialize。
class ComGuard {
public:
    /// 调用 CoInitializeEx(COINIT_APARTMENTTHREADED)；失败时抛出异常且不完成构造（因此不会配对反初始化）。
    ComGuard();
    /// 调用 CoUninitialize 释放构造时初始化的 COM 公寓。
    ~ComGuard();
};
