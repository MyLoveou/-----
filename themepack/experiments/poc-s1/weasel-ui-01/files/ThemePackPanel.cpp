#ifndef NOMINMAX
#define NOMINMAX
#endif
#include "ThemePackPanel.h"

#include "themepack/InputPreview/Io/ThemeLoader.h"
#include "themepack/InputPreview/Models/Context.h"
#include "themepack/InputPreview/Models/PreviewLayout.h"
#include "themepack/InputPreview/Rendering/LayoutEngine.h"
#include "themepack/InputPreview/Rendering/PreviewCanvas.h"
#include "themepack/InputPreview/Rendering/PreviewRenderer.h"
#include "themepack/InputPreview/Rendering/TextMeasurer.h"

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <exception>
#include <string>
#include <vector>
#include <windowsx.h>

#pragma comment(lib, "windowscodecs.lib")

/// S1 面板的渲染/主题/布局缓存；定义在 cpp，头文件只前向声明。
struct ThemePackPanelState {
    /// DWrite/D2D/WIC 工厂持有者，首次 Refresh 时惰性创建。
    std::unique_ptr<TextMeasurer> measurer;
    /// 当前一次渲染的 WIC/D2D 画布。
    std::unique_ptr<PreviewCanvas> canvas;
    /// 从 THEMEPACK_S1_THEME 或默认主题文件加载的样式；加载失败时为默认 Style。
    ::Style style;
    /// 上游 Context 映射到 ThemePack 模型后的结果。
    ::Context context;
    /// 最近一次布局（DIP）。
    PreviewLayout layout;
    /// 最近一次渲染使用的 DPI。
    int dpi = 96;
    /// 主题文件是否成功加载（仅用于日志与诊断）。
    bool themeLoaded = false;
    /// 是否已尝试加载主题（失败也只记一次日志，避免每次 Refresh 重试）。
    bool themeAttempted = false;
    /// 主题文件路径（诊断用）。
    std::wstring themePath;
    /// UI 日志文件路径；为空则不写文件。
    std::wstring logPath;
};

namespace {

/// 自研面板的窗口类名；与上游 WeaselPanel 区分，便于日志/查找。
constexpr wchar_t kWindowClass[] = L"ThemePackCandidatePanel";
/// 自动隐藏计时器 ID（与上游不同，避免多实例冲突）。
constexpr UINT_PTR kAutoHideTimerId = 0x7A31;
/// 默认主题路径；VM 中由部署脚本放置 aurora-dark 主题 JSON。
constexpr wchar_t kDefaultThemePath[] = L"C:\\ThemePack\\themes\\aurora-dark.json";

/// 读取环境变量；不存在或为空返回空串。
std::wstring ReadEnv(const wchar_t* name) {
    wchar_t buffer[2048] = {};
    const DWORD n = ::GetEnvironmentVariableW(name, buffer, 2048);
    return n > 0 && n < 2048 ? std::wstring(buffer, n) : std::wstring();
}

/// 把宽字符串转换为 UTF-8 窄字符串（仅用于诊断日志）。
std::string Narrow(const std::wstring& text) {
    if (text.empty()) return std::string();
    const int n = ::WideCharToMultiByte(CP_UTF8, 0, text.data(), (int)text.size(), nullptr, 0, nullptr, nullptr);
    std::string out((size_t)std::max(0, n), '\0');
    if (n > 0) ::WideCharToMultiByte(CP_UTF8, 0, text.data(), (int)text.size(), out.data(), n, nullptr, nullptr);
    return out;
}

/// 写一行 UI 诊断日志（UTF-8 → 文件/调试输出）；无日志路径时仅写 OutputDebugString。
void AppendUiLog(const ThemePackPanelState& state, const std::string& message) {
    const std::string line = "[THEMEPACK_UI] " + message + "\n";
    ::OutputDebugStringA(line.c_str());
    if (state.logPath.empty()) return;
    FILE* file = nullptr;
    if (_wfopen_s(&file, state.logPath.c_str(), L"ab") == 0 && file) {
        std::fwrite(line.data(), 1, line.size(), file);
        std::fclose(file);
    }
}

/// 取窗口 DPI；旧系统缺 GetDpiForWindow 时回退 96。
int WindowDpi(HWND hwnd) {
    using GetDpiForWindowFn = UINT(WINAPI*)(HWND);
    static auto fn = reinterpret_cast<GetDpiForWindowFn>(
        ::GetProcAddress(::GetModuleHandleW(L"user32.dll"), "GetDpiForWindow"));
    return (fn && hwnd) ? (int)fn(hwnd) : 96;
}

/// 把上游 Context/Status 映射为 ThemePack 预览模型；只取自研渲染器当前支持的字段。
void MapContext(const weasel::Context& in, const weasel::Status& status, ::Context& out) {
    out = ::Context{};
    out.name = L"weasel-inhost";
    out.preedit = in.preedit.str;
    if (out.preedit.empty() && !in.aux.str.empty()) out.preedit = in.aux.str;
    out.pageCurrent = in.cinfo.currentPage + 1;
    out.pageTotal = std::max(1, in.cinfo.totalPages);
    out.highlighted = in.cinfo.highlighted;
    out.asciiMode = status.ascii_mode;
    out.fullShape = status.full_shape;
    const size_t count = in.cinfo.candies.size();
    out.candidates.reserve(count);
    for (size_t i = 0; i < count; ++i) {
        ::Candidate c;
        c.text = in.cinfo.candies[i].str;
        if (i < in.cinfo.labels.size()) c.label = in.cinfo.labels[i].str;
        if (i < in.cinfo.comments.size()) c.comment = in.cinfo.comments[i].str;
        out.candidates.push_back(std::move(c));
    }
    if (!out.candidates.empty()) {
        out.highlighted = std::max(0, std::min(out.highlighted, (int)out.candidates.size() - 1));
    }
}

/// 返回候选条目 i 在画布像素坐标中的矩形；与 PreviewRenderer 的排版公式一致。
RECT ItemRectPixels(const ThemePackPanelState& state, int i, float scale) {
    const ::Style& style = state.style;
    const PreviewLayout& layout = state.layout;
    float x = layout.shadowPad + style.marginX;
    float y = layout.shadowPad + style.marginY;
    if (!state.context.preedit.empty()) y += layout.preeditH + style.spacing;
    if (style.layout == L"vertical") {
        for (int k = 0; k < i; ++k) y += layout.items[k].itemH + style.candidateSpacing;
    } else {
        for (int k = 0; k < i; ++k) x += layout.items[k].itemW + style.candidateSpacing;
        y += (layout.contentH - layout.items[i].itemH) / 2.0f;
    }
    const ItemLayout& item = layout.items[i];
    RECT rc;
    rc.left = (LONG)std::floor(x * scale);
    rc.top = (LONG)std::floor(y * scale);
    rc.right = (LONG)std::ceil((x + item.itemW) * scale);
    rc.bottom = (LONG)std::ceil((y + item.itemH) * scale);
    return rc;
}

/// 读 WIC 位图（32bpp PBGRA）并用 UpdateLayeredWindow 推送到分层窗口；返回是否成功。
bool PresentLayered(HWND hwnd, IWICBitmap* bitmap, UINT width, UINT height, int dpi, const RECT& inputPos,
                    const PreviewLayout& layout, bool previewMode, HWND parent) {
    if (!hwnd || !bitmap || width == 0 || height == 0) return false;
    Microsoft::WRL::ComPtr<IWICBitmapLock> lock;
    WICRect rect{ 0, 0, (INT)width, (INT)height };
    if (FAILED(bitmap->Lock(&rect, WICBitmapLockRead, lock.GetAddressOf()))) return false;
    UINT stride = 0;
    UINT size = 0;
    BYTE* data = nullptr;
    if (FAILED(lock->GetStride(&stride)) || FAILED(lock->GetDataPointer(&size, &data)) || !data) return false;

    BITMAPINFO bmi = {};
    bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
    bmi.bmiHeader.biWidth = (LONG)width;
    bmi.bmiHeader.biHeight = -(LONG)height;
    bmi.bmiHeader.biPlanes = 1;
    bmi.bmiHeader.biBitCount = 32;
    bmi.bmiHeader.biCompression = BI_RGB;
    HDC screen = ::GetDC(nullptr);
    HDC mem = ::CreateCompatibleDC(screen);
    void* bits = nullptr;
    HBITMAP dib = ::CreateDIBSection(screen, &bmi, DIB_RGB_COLORS, &bits, nullptr, 0);
    if (!screen || !mem || !dib || !bits) {
        if (dib) ::DeleteObject(dib);
        if (mem) ::DeleteDC(mem);
        if (screen) ::ReleaseDC(nullptr, screen);
        return false;
    }
    const size_t rowBytes = (size_t)width * 4;
    for (UINT y = 0; y < height; ++y) std::memcpy((BYTE*)bits + (size_t)y * rowBytes, data + (size_t)y * stride, rowBytes);
    HGDIOBJ old = ::SelectObject(mem, dib);

    const float scale = dpi / 96.0f;
    POINT anchor{ inputPos.left, inputPos.bottom };
    if (inputPos.left == 0 && inputPos.right == 0 && inputPos.bottom == 0) anchor = { 160, 160 };
    HMONITOR mon = ::MonitorFromPoint(anchor, MONITOR_DEFAULTTOPRIMARY);
    MONITORINFO mi = {};
    mi.cbSize = sizeof(MONITORINFO);
    ::GetMonitorInfoW(mon, &mi);
    const int padPx = (int)std::lround(layout.shadowPad * scale);
    int x = inputPos.left - padPx;
    int y = inputPos.bottom + 6 - padPx;
    if (previewMode && parent) {
        RECT pr = {};
        if (::GetWindowRect(parent, &pr)) {
            x = pr.left + ((pr.right - pr.left) - (int)width) / 2;
            y = pr.top - (int)height;
        }
    }
    const int minX = mi.rcWork.left;
    const int minY = mi.rcWork.top;
    const int maxX = std::max(minX, (int)mi.rcWork.right - (int)width);
    const int maxY = std::max(minY, (int)mi.rcWork.bottom - (int)height);
    x = std::max(minX, std::min(x, maxX));
    y = std::max(minY, std::min(y, maxY));

    POINT dst{ x, y };
    SIZE sz{ (LONG)width, (LONG)height };
    POINT src{ 0, 0 };
    BLENDFUNCTION blend{ AC_SRC_OVER, 0, 255, AC_SRC_ALPHA };
    const BOOL ok = ::UpdateLayeredWindow(hwnd, screen, &dst, &sz, mem, &src, 0, &blend, ULW_ALPHA);

    ::SelectObject(mem, old);
    ::DeleteObject(dib);
    ::DeleteDC(mem);
    ::ReleaseDC(nullptr, screen);
    return ok != FALSE;
}

}  // namespace

ThemePackPanel::ThemePackPanel(weasel::UI& ui)
    : m_ui(ui), m_uiCallback(ui.uiCallback()), m_state(std::make_unique<ThemePackPanelState>()) {
    m_state->themePath = ReadEnv(L"THEMEPACK_S1_THEME");
    if (m_state->themePath.empty()) m_state->themePath = kDefaultThemePath;
    m_state->logPath = ReadEnv(L"THEMEPACK_S1_UI_LOG");
}

ThemePackPanel::~ThemePackPanel() {
    ReleaseAllResources();
}

BOOL ThemePackPanel::Create(HWND parent, bool preview_mode) {
    if (m_hWnd) return TRUE;
    m_parent = parent;
    m_previewMode = preview_mode;
    WNDCLASSW wc = {};
    wc.lpfnWndProc = &ThemePackPanel::WindowProc;
    wc.hInstance = ::GetModuleHandleW(nullptr);
    wc.hCursor = ::LoadCursorW(nullptr, IDC_ARROW);
    wc.lpszClassName = kWindowClass;
    ATOM atom = ::RegisterClassW(&wc);
    if (!atom && ::GetLastError() != ERROR_CLASS_ALREADY_EXISTS) return FALSE;
    const DWORD exStyle = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE |
                          (preview_mode ? 0 : WS_EX_TOPMOST);
    m_hWnd = ::CreateWindowExW(exStyle, kWindowClass, L"ThemePackCandidate", WS_POPUP | WS_CLIPSIBLINGS,
                               CW_USEDEFAULT, CW_USEDEFAULT, 10, 10, parent, nullptr, wc.hInstance, this);
    if (!m_hWnd) return FALSE;
    AppendUiLog(*m_state, "panel.created preview=" + std::string(preview_mode ? "1" : "0"));
    return TRUE;
}

void ThemePackPanel::MoveTo(RECT rc) {
    m_inputPos = rc;
    if (!m_hWnd || m_widthPx <= 0 || m_heightPx <= 0 || !m_state || !m_state->canvas) return;
    // 只更新位置：以当前 DIP 布局与 DPI 重新计算目标点，不重建位图。
    IWICBitmap* bitmap = m_state->canvas->Bitmap();
    if (!bitmap) return;
    if (PresentLayered(m_hWnd, bitmap, (UINT)m_widthPx, (UINT)m_heightPx, m_state->dpi, m_inputPos,
                       m_state->layout, m_previewMode, m_parent)) {
        AppendUiLog(*m_state, "panel.move x=" + std::to_string(rc.left) + " y=" + std::to_string(rc.bottom));
    }
}

void ThemePackPanel::Refresh() {
    if (!m_hWnd || !m_state) return;
    try {
        if (!m_state->themeAttempted) {
            m_state->themeAttempted = true;
            try {
                ThemeDoc theme = LoadTheme(m_state->themePath);
                m_state->style = theme.style;
                m_state->themeLoaded = true;
                AppendUiLog(*m_state, "theme.loaded " + Narrow(m_state->themePath));
            } catch (const std::exception& e) {
                AppendUiLog(*m_state, std::string("theme.load.failed ") + e.what() + "; using built-in Style defaults");
            }
        }
        MapContext(m_ui.ctx(), m_ui.status(), m_state->context);
        m_state->dpi = WindowDpi(m_hWnd);
        if (!m_state->measurer) {
            m_state->measurer = std::make_unique<TextMeasurer>();
            m_state->measurer->Init();
        }
        m_state->layout = ComputePreviewLayout(*m_state->measurer, m_state->style, m_state->context);
        const float scale = m_state->dpi / 96.0f;
        const UINT width = (UINT)std::ceil((m_state->layout.windowW + 2 * m_state->layout.shadowPad) * scale);
        const UINT height = (UINT)std::ceil((m_state->layout.windowH + 2 * m_state->layout.shadowPad) * scale);
        if (width == 0 || height == 0) return;
        m_state->canvas = std::make_unique<PreviewCanvas>();
        m_state->canvas->Create(*m_state->measurer, width, height, m_state->dpi);
        m_state->canvas->BeginDraw();
        PreviewRenderer renderer(*m_state->measurer, *m_state->canvas, m_state->style, m_state->context,
                                 m_state->layout);
        renderer.Draw();
        m_state->canvas->EndDraw();
        m_state->canvas->ReleaseTargets();
        m_widthPx = (int)width;
        m_heightPx = (int)height;
        const bool ok = PresentLayered(m_hWnd, m_state->canvas->Bitmap(), width, height, m_state->dpi, m_inputPos,
                                       m_state->layout, m_previewMode, m_parent);
        AppendUiLog(*m_state, "render ok=" + std::to_string(ok ? 1 : 0) + " dpi=" + std::to_string(m_state->dpi) +
                                 " px=" + std::to_string(width) + "x" + std::to_string(height) +
                                 " cands=" + std::to_string(m_state->context.candidates.size()) +
                                 " preedit_len=" + std::to_string(m_state->context.preedit.size()) +
                                 " page=" + std::to_string(m_state->context.pageCurrent) + "/" +
                                 std::to_string(m_state->context.pageTotal));
    } catch (const std::exception& e) {
        AppendUiLog(*m_state, std::string("refresh.error ") + e.what());
    } catch (...) {
        AppendUiLog(*m_state, "refresh.error unknown");
    }
}

void ThemePackPanel::RepositionPreview() {
    if (!m_hWnd || !m_previewMode || !m_parent || m_widthPx <= 0) return;
    RECT pr = {};
    if (!::GetWindowRect(m_parent, &pr)) return;
    const int x = pr.left + ((pr.right - pr.left) - m_widthPx) / 2;
    const int y = pr.top - m_heightPx;
    ::SetWindowPos(m_hWnd, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
}

BOOL ThemePackPanel::IsWindow() const {
    return m_hWnd && ::IsWindow(m_hWnd);
}

HWND ThemePackPanel::hwnd() const {
    return m_hWnd;
}

void ThemePackPanel::ShowWindow(int nCmdShow) {
    if (m_hWnd) ::ShowWindow(m_hWnd, nCmdShow);
}

void ThemePackPanel::ShowWithTimeout(size_t millisec) {
    if (!m_hWnd) return;
    ShowWindow(SW_SHOWNA);
    if (m_autoHideTimer) {
        ::KillTimer(m_hWnd, kAutoHideTimerId);
        m_autoHideTimer = 0;
    }
    m_autoHideTimer = ::SetTimer(m_hWnd, kAutoHideTimerId, (UINT)millisec, nullptr);
}

bool ThemePackPanel::IsCountingDown() const {
    return m_autoHideTimer != 0;
}

void ThemePackPanel::DestroyWindow() {
    if (m_autoHideTimer && m_hWnd) {
        ::KillTimer(m_hWnd, kAutoHideTimerId);
        m_autoHideTimer = 0;
    }
    if (m_hWnd) {
        HWND hwnd = m_hWnd;
        m_hWnd = nullptr;
        ::DestroyWindow(hwnd);
    }
}

void ThemePackPanel::ReleaseAllResources() {
    DestroyWindow();
    if (m_state) {
        m_state->canvas.reset();
        m_state->measurer.reset();
    }
}

LRESULT CALLBACK ThemePackPanel::WindowProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    if (msg == WM_NCCREATE) {
        auto self = static_cast<ThemePackPanel*>(reinterpret_cast<LPCREATESTRUCTW>(lParam)->lpCreateParams);
        ::SetWindowLongPtrW(hwnd, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(self));
    }
    auto self = reinterpret_cast<ThemePackPanel*>(::GetWindowLongPtrW(hwnd, GWLP_USERDATA));
    if (self) return self->MsgHandler(hwnd, msg, wParam, lParam);
    return ::DefWindowProcW(hwnd, msg, wParam, lParam);
}

LRESULT ThemePackPanel::MsgHandler(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    switch (msg) {
        case WM_MOUSEACTIVATE:
            return MA_NOACTIVATE;
        case WM_ERASEBKGND:
            return 1;
        case WM_PAINT: {
            PAINTSTRUCT ps;
            ::BeginPaint(hwnd, &ps);
            ::EndPaint(hwnd, &ps);
            return 0;
        }
        case WM_NCDESTROY:
            ::SetWindowLongPtrW(hwnd, GWLP_USERDATA, 0);
            return ::DefWindowProcW(hwnd, msg, wParam, lParam);
        case WM_MOUSEMOVE:
            if (!m_previewMode && m_state && !m_state->layout.items.empty()) {
                POINT pt{ GET_X_LPARAM(lParam), GET_Y_LPARAM(lParam) };
                if (pt.x != m_lastHoverPoint.x || pt.y != m_lastHoverPoint.y) {
                    m_lastHoverPoint = pt;
                    int idx = -1;
                    const float scale = m_state->dpi / 96.0f;
                    for (int i = 0; i < (int)m_state->layout.items.size(); ++i) {
                        RECT rc = ItemRectPixels(*m_state, i, scale);
                        if (::PtInRect(&rc, pt)) { idx = i; break; }
                    }
                    if (idx >= 0 && idx != m_lastHoverIndex && m_uiCallback) {
                        m_lastHoverIndex = idx;
                        size_t hover = (size_t)idx;
                        m_uiCallback(nullptr, &hover, nullptr, nullptr);
                    } else if (idx < 0) {
                        m_lastHoverIndex = -1;
                    }
                }
            }
            return 0;
        case WM_LBUTTONDOWN: {
            if (m_previewMode || !m_state) return 0;
            POINT pt{ GET_X_LPARAM(lParam), GET_Y_LPARAM(lParam) };
            const float scale = m_state->dpi / 96.0f;
            m_pressedIndex = -1;
            for (int i = 0; i < (int)m_state->layout.items.size(); ++i) {
                RECT rc = ItemRectPixels(*m_state, i, scale);
                if (::PtInRect(&rc, pt)) { m_pressedIndex = i; break; }
            }
            if (m_pressedIndex >= 0) {
                ::SetCapture(m_hWnd);
                size_t hover = (size_t)m_pressedIndex;
                if (m_uiCallback && m_pressedIndex != m_ui.ctx().cinfo.highlighted)
                    m_uiCallback(nullptr, &hover, nullptr, nullptr);
                AppendUiLog(*m_state, "mouse.down index=" + std::to_string(m_pressedIndex));
            }
            return 0;
        }
        case WM_LBUTTONUP: {
            if (m_previewMode || !m_state) return 0;
            if (::GetCapture() == m_hWnd) ::ReleaseCapture();
            POINT pt{ GET_X_LPARAM(lParam), GET_Y_LPARAM(lParam) };
            const float scale = m_state->dpi / 96.0f;
            int idx = -1;
            for (int i = 0; i < (int)m_state->layout.items.size(); ++i) {
                RECT rc = ItemRectPixels(*m_state, i, scale);
                if (::PtInRect(&rc, pt)) { idx = i; break; }
            }
            if (idx >= 0 && m_uiCallback) {
                size_t sel = (size_t)idx;
                AppendUiLog(*m_state, "mouse.select index=" + std::to_string(idx));
                m_uiCallback(&sel, nullptr, nullptr, nullptr);
            }
            m_pressedIndex = -1;
            return 0;
        }
        case WM_MOUSEWHEEL: {
            if (m_previewMode) return 0;
            const int delta = GET_WHEEL_DELTA_WPARAM(wParam);
            if (m_uiCallback && delta != 0) {
                bool scrollDown = delta < 0;
                if (m_state) AppendUiLog(*m_state, std::string("mouse.wheel ") + (scrollDown ? "down" : "up"));
                m_uiCallback(nullptr, nullptr, nullptr, &scrollDown);
            }
            return 0;
        }
        case WM_TIMER:
            if (wParam == kAutoHideTimerId) {
                ::KillTimer(m_hWnd, kAutoHideTimerId);
                m_autoHideTimer = 0;
                ShowWindow(SW_HIDE);
                if (m_state) AppendUiLog(*m_state, "autohide");
                return 0;
            }
            break;
        case WM_DPICHANGED:
            AppendUiLog(*m_state, "dpi.changed");
            Refresh();
            return 0;
        case WM_DESTROY:
            if (m_autoHideTimer) {
                ::KillTimer(hwnd, kAutoHideTimerId);
                m_autoHideTimer = 0;
            }
            return 0;
        default:
            break;
    }
    return ::DefWindowProcW(hwnd, msg, wParam, lParam);
}
