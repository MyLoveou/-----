#pragma once
#include <WeaselUI.h>

#include <memory>
#include <string>
#include <vector>
#include <windows.h>

/// S1 自研候选窗接缝：在不改 WeaselUI facade / WeaselTSF / IPC 的前提下，替换上游 WeaselPanel 的窗口与绘制实现。
/// 使用 ThemePack.InputPreview 的布局与渲染器把候选/预编辑画到 32bpp 预乘位图，再通过 UpdateLayeredWindow 显示。
/// 不接管键盘（由 WeaselTSF 处理），只提供候选窗显示、输入位置跟随、鼠标悬停/点击选择与滚轮翻页。
class ThemePackPanel {
 public:
    /// 绑定 weasel::UI 的上下文/样式/状态与回调引用（与原 WeaselPanel 相同的数据来源）。
    explicit ThemePackPanel(weasel::UI& ui);
    /// 释放资源；窗口销毁由 DestroyWindow/ReleaseAllResources 负责。
    ~ThemePackPanel();

    /// 创建分层弹出窗口（不激活、不抢焦点、置顶），初始隐藏；parent 作为 owner。
    BOOL Create(HWND parent, bool preview_mode = false);
    /// 只更新输入光标矩形；已显示时按新位置重排窗口（不重绘内容）。
    void MoveTo(RECT rc);
    /// 依据当前 weasel::Context/UIStyle 重新映射、布局、渲染并更新分层窗口。
    void Refresh();
    /// 预览模式：把窗口摆到 parent 上方居中（S1 仅基础支持，不实现拖动）。
    void RepositionPreview();
    /// 释放窗口句柄与计时器（保留渲染缓存对象；随后 ReleaseAllResources 释放全部）。
    void DestroyWindow();
    /// 释放 WIC/D2D/DWrite 工厂与缓存。
    void ReleaseAllResources();
    /// 窗口是否有效。
    BOOL IsWindow() const;
    /// 返回原生窗口句柄（供 WeaselTSF 判断与预热检查）。
    HWND hwnd() const;
    /// ShowWindow 包装；显示时保持不激活。
    void ShowWindow(int nCmdShow);
    /// 显示并在 milliseconds 后自动隐藏（鼠标悬停/提示路径）。
    void ShowWithTimeout(size_t millisec);
    /// 是否正在自动隐藏倒计时。
    bool IsCountingDown() const;
    /// 预览模式标记（S1 只记录，不改变核心绘制）。
    void SetPreviewMode(bool enabled) { m_previewMode = enabled; }
    /// 兼容 WeaselPanel：S1 不使用上下翻转重排，固定返回 false。
    bool GetIsReposition() const { return false; }

 private:
    /// 窗口过程：WM_NCCREATE 绑定 this；其余转发到 MsgHandler。
    static LRESULT CALLBACK WindowProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam);
    /// 实例消息处理：鼠标、滚轮、计时器、DPI 变化与销毁。
    LRESULT MsgHandler(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam);

    /// 窗口句柄。
    HWND m_hWnd = nullptr;
    /// 所属窗口（owner），用于预览定位。
    HWND m_parent = nullptr;
    /// 绑定的 WeaselUI 实例；每次 Refresh 从这里取最新 Context/Status/UIStyle。
    weasel::UI& m_ui;
    /// weasel::UI 回调引用；鼠标选择必须使用同一回调，不能自行伪造。
    weasel::UICallbackFunc& m_uiCallback;
    /// 上游输入光标矩形（物理像素）；候选窗据此定位。
    RECT m_inputPos{ 0, 0, 0, 0 };
    /// 最近一次鼠标位置（客户区物理像素），避免重复 hover 回调。
    POINT m_lastHoverPoint{ -1, -1 };
    /// 最近一次 hover 回调的候选索引。
    int m_lastHoverIndex = -1;
    /// 鼠标按下时的候选索引（S1 主要用于日志与调试）。
    int m_pressedIndex = -1;
    /// 自动隐藏计时器 ID；0 表示未计时。
    UINT_PTR m_autoHideTimer = 0;
    /// 预览模式标记。
    bool m_previewMode = false;
    /// 最近一次渲染的窗口物理宽高与 DPI；MoveTo 重定位时复用。
    int m_widthPx = 0;
    int m_heightPx = 0;
    /// 最近一次布局的 DIP 几何与上下文，用于命中测试与重定位。
    std::unique_ptr<struct ThemePackPanelState> m_state;
};
