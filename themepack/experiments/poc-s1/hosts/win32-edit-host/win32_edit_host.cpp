// Classic Win32 EDIT host for S1 host-matrix checks (separate process from the WinForms host).
// No .NET/WinForms; creates a plain top-level window with a multiline EDIT control, exposes its HWNDs
// to the controller via THEMEPACK_HOST_HWND_FILE, and snapshots EDIT text on WM_APP+1 into
// THEMEPACK_HOST_TEXT_FILE. The controller does focus/click/SendKeys/screenshots.
#include <windows.h>
#include <cstdio>
#include <string>

namespace {
constexpr UINT kAppSnapshotText = WM_APP + 1;
constexpr int kEditId = 1001;
HWND g_main = nullptr;
HWND g_edit = nullptr;
std::wstring g_hwndFile;
std::wstring g_textFile;

/// Read an environment variable (empty if unset).
std::wstring ReadEnv(const wchar_t* name) {
    wchar_t buffer[2048] = {};
    const DWORD n = ::GetEnvironmentVariableW(name, buffer, 2048);
    return n > 0 && n < 2048 ? std::wstring(buffer, n) : std::wstring();
}

/// Write UTF-8 text to a file atomically-ish (create/truncate); used for HWND/text snapshots.
void WriteText(const std::wstring& path, const std::wstring& text) {
    if (path.empty()) return;
    int size = ::WideCharToMultiByte(CP_UTF8, 0, text.data(), (int)text.size(), nullptr, 0, nullptr, nullptr);
    std::string utf8((size_t)(size > 0 ? size : 0), '\0');
    if (size > 0) ::WideCharToMultiByte(CP_UTF8, 0, text.data(), (int)text.size(), utf8.data(), size, nullptr, nullptr);
    FILE* file = nullptr;
    if (_wfopen_s(&file, path.c_str(), L"wb") == 0 && file) {
        std::fwrite(utf8.data(), 1, utf8.size(), file);
        std::fclose(file);
    }
}

/// Snapshot current EDIT text and write it for the controller.
void SnapshotEdit() {
    if (!g_edit) return;
    const int len = ::GetWindowTextLengthW(g_edit);
    std::wstring text((size_t)(len > 0 ? len : 0), L'\0');
    if (len > 0) ::GetWindowTextW(g_edit, text.data(), len + 1);
    WriteText(g_textFile, text);
}

/// Window procedure for the tiny host window and its EDIT child.
LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    switch (msg) {
        case WM_CREATE:
            g_edit = ::CreateWindowExW(WS_EX_CLIENTEDGE, L"EDIT", L"",
                                       WS_CHILD | WS_VISIBLE | WS_VSCROLL | ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN,
                                       0, 0, 720, 220, hwnd, (HMENU)(INT_PTR)kEditId, ::GetModuleHandleW(nullptr), nullptr);
            return g_edit ? 0 : -1;
        case WM_SIZE:
            if (g_edit) ::MoveWindow(g_edit, 0, 0, LOWORD(lParam), HIWORD(lParam), TRUE);
            return 0;
        case WM_SETFOCUS:
            if (g_edit) ::SetFocus(g_edit);
            return 0;
        case kAppSnapshotText:
            SnapshotEdit();
            return 0;
        case WM_CLOSE:
            ::DestroyWindow(hwnd);
            return 0;
        case WM_DESTROY:
            ::PostQuitMessage(0);
            return 0;
        default:
            return ::DefWindowProcW(hwnd, msg, wParam, lParam);
    }
}

}  // namespace

/// Entry point: create/show window, publish HWNDs, run message loop.
int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, PWSTR, int show) {
    // S1 DPI matrix: opt into per-monitor v2 before creating any window so GetDpiForWindow returns the
    // real display DPI (144 at 150%, 192 at 200%) and our layered candidate bitmap stays crisp.
    ::SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    g_hwndFile = ReadEnv(L"THEMEPACK_HOST_HWND_FILE");
    g_textFile = ReadEnv(L"THEMEPACK_HOST_TEXT_FILE");
    WNDCLASSW wc = {};
    wc.lpfnWndProc = WndProc;
    wc.hInstance = instance;
    wc.hCursor = ::LoadCursorW(nullptr, IDC_IBEAM);
    wc.lpszClassName = L"ThemePackWin32EditHost";
    if (!::RegisterClassW(&wc)) return 1;
    g_main = ::CreateWindowExW(0, wc.lpszClassName, L"ThemePack S1 Win32 Host", WS_OVERLAPPEDWINDOW,
                               120, 100, 760, 300, nullptr, nullptr, instance, nullptr);
    if (!g_main) return 2;
    ::ShowWindow(g_main, show);
    ::UpdateWindow(g_main);
    ::SetForegroundWindow(g_main);
    if (g_edit) ::SetFocus(g_edit);
    wchar_t info[256] = {};
    swprintf_s(info, L"main=%llu\nedit=%llu\n", (unsigned long long)(uintptr_t)g_main, (unsigned long long)(uintptr_t)g_edit);
    WriteText(g_hwndFile, info);
    MSG msg = {};
    while (::GetMessageW(&msg, nullptr, 0, 0) > 0) {
        ::TranslateMessage(&msg);
        ::DispatchMessageW(&msg);
    }
    return 0;
}
