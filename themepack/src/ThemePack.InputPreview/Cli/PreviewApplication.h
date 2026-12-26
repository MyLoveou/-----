#pragma once
#include "CliOptions.h"

/// 预览应用编排：加载主题/上下文 → 初始化 COM 与工厂 → 布局 → 渲染 PNG → 生成并发布报告。
class PreviewApplication {
public:
    /// 执行一次完整预览并返回进程退出码（成功 0）；失败以异常上抛给 wmain 统一转成 2。
    int Run(const CliOptions& options);
};
