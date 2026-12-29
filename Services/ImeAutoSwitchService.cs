using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Eto.Forms;
using Rhino;
using Rhino.Commands;

namespace RhinoQuickCmd.Services
{
    public enum ImeTargetAction
    {
        None = 0,
        English = 1,
        Chinese = 2
    }

    /// <summary>
    /// Windows 输入法自动切换服务：
    /// 进 Rhino 主窗口自动切纯英文键盘（0x0409），保存/导出/打开文件弹窗、中文输入对话框及离开 Rhino 时自动切回中文（0x0804 微信输入法等）。
    /// 仅在焦点切换瞬间执行一次，不强锁，绝不干扰用户手动切换。
    /// </summary>
    public sealed class ImeAutoSwitchService
    {
        private static readonly ImeAutoSwitchService _instance = new ImeAutoSwitchService();

        public static ImeAutoSwitchService Instance
        {
            get { return _instance; }
        }

        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WM_INPUTLANGCHANGEREQUEST = 0x0050;
        private const uint WM_IME_CONTROL = 0x0283;
        private static readonly IntPtr IMC_SETCONVERSIONMODE = new IntPtr(0x0002);
        private static readonly IntPtr IME_CMODE_ALPHANUMERIC = IntPtr.Zero;
        private static readonly IntPtr IME_CMODE_NATIVE = new IntPtr(0x0001);

        private delegate void WinEventDelegate(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public RECT rcCaret;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin,
            uint eventMax,
            IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc,
            uint idProcess,
            uint idThread,
            uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[] lpList);

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

        [DllImport("imm32.dll")]
        private static extern IntPtr ImmGetDefaultIMEWnd(IntPtr hWnd);

        private static readonly string[] ChineseTitleKeywords = new string[]
        {
            "保存", "另存", "导出", "打开", "导入",
            "Save", "Export", "Open", "Import",
            "添加常用命令", "编辑常用命令", "查找 Rhino",
            "编号查询", "从 Rhino 现有别名导入",
            "设置快捷键", "板材工具箱",
            "文字", "Text", "注解", "Dot"
        };

        // 持久持有委托引用，防止 GC 回收引发非托管回调崩溃
        private WinEventDelegate _winEventDelegate;
        private IntPtr _hookHandle = IntPtr.Zero;
        private uint _currentProcessId = 0;
        private IntPtr _hklEnglish = IntPtr.Zero;
        private IntPtr _hklChinese = IntPtr.Zero;
        private bool _started = false;
        private bool _lastWasInRhino = false;
        private UITimer _deferredTimer;
        private IntPtr _deferredHwnd = IntPtr.Zero;
        private bool _deferredChinese = false;

        public static bool IsSupportedPlatform
        {
            get { return RuntimeInformation.IsOSPlatform(OSPlatform.Windows); }
        }

        public bool Enabled { get; set; }
        public bool SwitchChineseOnLeave { get; set; }

        private ImeAutoSwitchService()
        {
            Enabled = true;
            SwitchChineseOnLeave = true;
        }

        public void Start(bool enabled, bool switchChineseOnLeave)
        {
            Enabled = enabled;
            SwitchChineseOnLeave = switchChineseOnLeave;

            if (!IsSupportedPlatform || _started)
            {
                return;
            }

            try
            {
                _currentProcessId = (uint)Process.GetCurrentProcess().Id;
                DiscoverKeyboardLayouts();

                _winEventDelegate = new WinEventDelegate(OnForegroundChanged);
                _hookHandle = SetWinEventHook(
                    EVENT_SYSTEM_FOREGROUND,
                    EVENT_SYSTEM_FOREGROUND,
                    IntPtr.Zero,
                    _winEventDelegate,
                    0,
                    0,
                    WINEVENT_OUTOFCONTEXT);

                Rhino.Commands.Command.EndCommand += OnEndCommand;
                _started = true;

                // 启动时若当前就在 Rhino 主窗口，主动切一次英文
                if (Enabled)
                {
                    IntPtr fg = GetForegroundWindow();
                    if (fg != IntPtr.Zero)
                    {
                        uint pid;
                        GetWindowThreadProcessId(fg, out pid);
                        if (pid == _currentProcessId)
                        {
                            _lastWasInRhino = true;
                            HandleWindowActivation(fg);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public void Stop()
        {
            if (!IsSupportedPlatform || !_started)
            {
                return;
            }
            _started = false;

            try
            {
                if (_deferredTimer != null)
                {
                    _deferredTimer.Stop();
                    _deferredTimer.Dispose();
                    _deferredTimer = null;
                }
            }
            catch
            {
            }

            try
            {
                Rhino.Commands.Command.EndCommand -= OnEndCommand;
            }
            catch
            {
            }

            try
            {
                if (_hookHandle != IntPtr.Zero)
                {
                    UnhookWinEvent(_hookHandle);
                    _hookHandle = IntPtr.Zero;
                }
            }
            catch
            {
            }

            _winEventDelegate = null;
        }

        /// <summary>
        /// 窗口分类纯逻辑方法（便于脱离 Rhino 进行单元测试）
        /// </summary>
        public static ImeTargetAction ClassifyWindow(
            bool isSameProcess,
            bool isMainWindow,
            string className,
            string windowTitle,
            bool switchChineseOnLeave,
            bool lastWasInRhino)
        {
            if (!isSameProcess)
            {
                if (lastWasInRhino && switchChineseOnLeave)
                {
                    return ImeTargetAction.Chinese;
                }
                return ImeTargetAction.None;
            }

            if (isMainWindow)
            {
                return ImeTargetAction.English;
            }

            if (string.Equals(className, "#32770", StringComparison.Ordinal))
            {
                return ImeTargetAction.Chinese;
            }

            if (!string.IsNullOrEmpty(windowTitle))
            {
                for (int i = 0; i < ChineseTitleKeywords.Length; i++)
                {
                    if (windowTitle.IndexOf(ChineseTitleKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return ImeTargetAction.Chinese;
                    }
                }
            }

            return ImeTargetAction.None;
        }

        public void NotifyChineseInputFocused()
        {
            if (!IsSupportedPlatform || !Enabled)
            {
                return;
            }
            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                SwitchToChinese(fg);
            }
        }

        public void NotifyChineseInputBlurred()
        {
            if (!IsSupportedPlatform || !Enabled)
            {
                return;
            }
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero)
            {
                return;
            }
            uint pid;
            GetWindowThreadProcessId(fg, out pid);
            if (pid == _currentProcessId)
            {
                IntPtr mainHwnd = GetRhinoMainWindowHandle();
                if (mainHwnd != IntPtr.Zero && fg == mainHwnd)
                {
                    SwitchToEnglish(fg);
                }
            }
        }

        public void ManualTestSwitch(bool toEnglish)
        {
            if (!IsSupportedPlatform)
            {
                return;
            }
            DiscoverKeyboardLayouts();
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero)
            {
                fg = GetRhinoMainWindowHandle();
            }
            if (fg == IntPtr.Zero)
            {
                return;
            }
            if (toEnglish)
            {
                SwitchToEnglish(fg);
            }
            else
            {
                SwitchToChinese(fg);
            }
        }

        private void DiscoverKeyboardLayouts()
        {
            _hklEnglish = IntPtr.Zero;
            _hklChinese = IntPtr.Zero;

            try
            {
                int count = GetKeyboardLayoutList(0, null);
                if (count > 0)
                {
                    IntPtr[] list = new IntPtr[count];
                    int got = GetKeyboardLayoutList(count, list);
                    for (int i = 0; i < got; i++)
                    {
                        long raw = list[i].ToInt64() & 0xFFFFFFFFL;
                        long langId = raw & 0xFFFFL;
                        if (langId == 0x0409L && _hklEnglish == IntPtr.Zero)
                        {
                            _hklEnglish = list[i];
                        }
                        else if (langId == 0x0804L && _hklChinese == IntPtr.Zero)
                        {
                            _hklChinese = list[i];
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private void OnForegroundChanged(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime)
        {
            if (!_started || !Enabled || hwnd == IntPtr.Zero)
            {
                return;
            }

            try
            {
                HandleWindowActivation(hwnd);
            }
            catch
            {
            }
        }

        private void HandleWindowActivation(IntPtr hwnd)
        {
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            bool isSameProcess = (pid == _currentProcessId);
            IntPtr mainHwnd = GetRhinoMainWindowHandle();
            bool isMainWindow = isSameProcess && (mainHwnd != IntPtr.Zero && hwnd == mainHwnd);

            string className = "";
            string title = "";
            if (isSameProcess && !isMainWindow)
            {
                StringBuilder clsSb = new StringBuilder(128);
                GetClassName(hwnd, clsSb, clsSb.Capacity);
                className = clsSb.ToString();

                StringBuilder ttlSb = new StringBuilder(256);
                GetWindowText(hwnd, ttlSb, ttlSb.Capacity);
                title = ttlSb.ToString();
            }

            ImeTargetAction action = ClassifyWindow(
                isSameProcess,
                isMainWindow,
                className,
                title,
                SwitchChineseOnLeave,
                _lastWasInRhino);

            _lastWasInRhino = isSameProcess;

            if (action == ImeTargetAction.English)
            {
                SwitchToEnglish(hwnd);
            }
            else if (action == ImeTargetAction.Chinese)
            {
                SwitchToChinese(hwnd);
                // 针对 Windows 标准文件弹窗（#32770），延迟 70ms 再次向获得焦点的文件名框补发一次，确保 100% 切入中文
                if (isSameProcess && string.Equals(className, "#32770", StringComparison.Ordinal))
                {
                    ScheduleDeferredSwitch(hwnd, true);
                }
            }
        }

        private void OnEndCommand(object sender, CommandEventArgs e)
        {
            if (!_started || !Enabled || e == null)
            {
                return;
            }

            try
            {
                string eng = e.CommandEnglishName == null ? "" : e.CommandEnglishName;
                bool isDialogCmd =
                    string.Equals(eng, "Save", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eng, "SaveAs", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eng, "SaveSmall", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eng, "Export", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eng, "ExportWithOrigin", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eng, "Open", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eng, "Import", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eng, "Text", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eng, "Dot", StringComparison.OrdinalIgnoreCase);

                if (!isDialogCmd)
                {
                    return;
                }

                IntPtr fg = GetForegroundWindow();
                IntPtr mainHwnd = GetRhinoMainWindowHandle();
                if (fg != IntPtr.Zero && mainHwnd != IntPtr.Zero && fg == mainHwnd)
                {
                    SwitchToEnglish(fg);
                }
            }
            catch
            {
            }
        }

        private void ScheduleDeferredSwitch(IntPtr hwnd, bool toChinese)
        {
            try
            {
                _deferredHwnd = hwnd;
                _deferredChinese = toChinese;

                RhinoApp.InvokeOnUiThread((Action)delegate
                {
                    try
                    {
                        if (_deferredTimer == null)
                        {
                            _deferredTimer = new UITimer();
                            _deferredTimer.Interval = 0.07;
                            _deferredTimer.Elapsed += OnDeferredTimerElapsed;
                        }
                        _deferredTimer.Stop();
                        _deferredTimer.Start();
                    }
                    catch
                    {
                    }
                });
            }
            catch
            {
            }
        }

        private void OnDeferredTimerElapsed(object sender, EventArgs e)
        {
            try
            {
                if (_deferredTimer != null)
                {
                    _deferredTimer.Stop();
                }
                if (!_started || !Enabled || _deferredHwnd == IntPtr.Zero)
                {
                    return;
                }
                IntPtr fg = GetForegroundWindow();
                if (fg != _deferredHwnd)
                {
                    return;
                }
                if (_deferredChinese)
                {
                    SwitchToChinese(_deferredHwnd);
                }
                else
                {
                    SwitchToEnglish(_deferredHwnd);
                }
            }
            catch
            {
            }
        }

        private void SwitchToEnglish(IntPtr hwnd)
        {
            try
            {
                if (_hklEnglish == IntPtr.Zero)
                {
                    DiscoverKeyboardLayouts();
                }
                IntPtr focusHwnd = GetFocusControlHandle(hwnd);
                if (_hklEnglish != IntPtr.Zero)
                {
                    PostMessage(hwnd, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, _hklEnglish);
                    if (focusHwnd != IntPtr.Zero && focusHwnd != hwnd)
                    {
                        PostMessage(focusHwnd, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, _hklEnglish);
                    }
                }
                else
                {
                    IntPtr imeTarget = focusHwnd != IntPtr.Zero ? focusHwnd : hwnd;
                    IntPtr imeWnd = ImmGetDefaultIMEWnd(imeTarget);
                    if (imeWnd != IntPtr.Zero)
                    {
                        SendMessage(imeWnd, WM_IME_CONTROL, IMC_SETCONVERSIONMODE, IME_CMODE_ALPHANUMERIC);
                    }
                }
            }
            catch
            {
            }
        }

        private void SwitchToChinese(IntPtr hwnd)
        {
            try
            {
                if (_hklChinese == IntPtr.Zero)
                {
                    DiscoverKeyboardLayouts();
                }
                IntPtr focusHwnd = GetFocusControlHandle(hwnd);
                if (_hklChinese != IntPtr.Zero)
                {
                    PostMessage(hwnd, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, _hklChinese);
                    if (focusHwnd != IntPtr.Zero && focusHwnd != hwnd)
                    {
                        PostMessage(focusHwnd, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, _hklChinese);
                    }
                }

                // 补发一次汉字态控制消息，确保中文输入法不是卡在它内置的“英”状态
                IntPtr imeTarget = focusHwnd != IntPtr.Zero ? focusHwnd : hwnd;
                IntPtr imeWnd = ImmGetDefaultIMEWnd(imeTarget);
                if (imeWnd != IntPtr.Zero)
                {
                    SendMessage(imeWnd, WM_IME_CONTROL, IMC_SETCONVERSIONMODE, IME_CMODE_NATIVE);
                }
            }
            catch
            {
            }
        }

        private static IntPtr GetFocusControlHandle(IntPtr hwnd)
        {
            try
            {
                uint pid;
                uint tid = GetWindowThreadProcessId(hwnd, out pid);
                if (tid == 0)
                {
                    return IntPtr.Zero;
                }
                GUITHREADINFO info = new GUITHREADINFO();
                info.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
                if (GetGUIThreadInfo(tid, ref info) && info.hwndFocus != IntPtr.Zero)
                {
                    return info.hwndFocus;
                }
            }
            catch
            {
            }
            return IntPtr.Zero;
        }

        private static IntPtr GetRhinoMainWindowHandle()
        {
            try
            {
                return RhinoApp.MainWindowHandle();
            }
            catch
            {
                return IntPtr.Zero;
            }
        }
    }
}
