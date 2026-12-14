using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace War3ChatTranslator;

public static class NativeMethods
{
    internal const int WH_KEYBOARD_LL = 13;
    internal const int WM_KEYDOWN = 0x0100;
    internal const int WM_KEYUP = 0x0101;
    internal const int VK_RETURN = 0x0D;
    internal const int VK_SHIFT = 0x10;
    internal const int VK_CONTROL = 0x11;
    internal const int VK_MENU = 0x12;
    internal const int VK_ESCAPE = 0x1B;
    internal const int SW_HIDE = 0;
    internal const int SW_SHOWNOACTIVATE = 4;
    internal const int SW_RESTORE = 9;
    internal const int GWL_EXSTYLE = -20;
    internal const uint WS_EX_TRANSPARENT = 0x00000020;
    internal const uint WS_EX_TOOLWINDOW = 0x00000080;
    internal const uint WS_EX_LAYERED = 0x00080000;
    internal const uint WS_EX_NOACTIVATE = 0x08000000;
    internal const uint LWA_ALPHA = 0x00000002;
    internal const uint SWP_NOACTIVATE = 0x0010;
    internal const uint SWP_SHOWWINDOW = 0x0040;
    internal const uint SWP_HIDEWINDOW = 0x0080;
    internal static readonly nint HWND_TOPMOST = new(-1);
    internal const uint LLKHF_INJECTED = 0x10;
    internal const uint KEYEVENTF_KEYUP = 0x0002;
    internal const uint KEYEVENTF_UNICODE = 0x0004;
    internal const uint KEYEVENTF_SCANCODE = 0x0008;
    internal const uint INPUT_KEYBOARD = 1;
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    internal delegate nint KeyboardProc(int code, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    internal struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public nint extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct INPUT
    {
        public uint type;
        public KEYBDINPUT keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KEYBDINPUT
    {
        public ushort virtualKey;
        public ushort scanCode;
        public uint flags;
        public uint time;
        public nint extra;
    }

    [DllImport("user32.dll")] internal static extern nint SetWindowsHookEx(int idHook, KeyboardProc callback, nint module, uint threadId);
    [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] internal static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] internal static extern nint SetFocus(nint hwnd);
    [DllImport("user32.dll")] internal static extern bool BringWindowToTop(nint hwnd);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32.dll")] internal static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] internal static extern bool GetClientRect(nint hwnd, out RECT rect);
    [DllImport("user32.dll")] internal static extern bool ClientToScreen(nint hwnd, ref POINT point);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] internal static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] internal static extern nint SetWindowLongPtr(nint hwnd, int index, nint newLong);
    [DllImport("user32.dll")] internal static extern bool SetLayeredWindowAttributes(nint hwnd, uint crKey, byte alpha, uint flags);
    [DllImport("user32.dll")] internal static extern bool AttachThreadInput(uint attach, uint attachTo, bool value);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern uint SendInput(uint count, INPUT[] inputs, int size);
    [DllImport("user32.dll")] internal static extern short VkKeyScan(char value);
    [DllImport("user32.dll")] internal static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("kernel32.dll")] internal static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] internal static extern nint GetModuleHandle(string? moduleName);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(nint hWndNewOwner);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern nint GetClipboardData(uint uFormat);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetClipboardData(uint uFormat, nint hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalLock(nint hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalUnlock(nint hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalFree(nint hMem);

    public static nint FindWarcraftWindow()
    {
        foreach (var proc in Process.GetProcessesByName("Warcraft III"))
        {
            using (proc)
            {
                if (proc.MainWindowHandle != nint.Zero)
                {
                    return proc.MainWindowHandle;
                }
            }
        }
        return nint.Zero;
    }

    public static bool IsWarcraftForeground()
    {
        var foreground = GetForegroundWindow();
        if (foreground == nint.Zero) return false;
        GetWindowThreadProcessId(foreground, out var pid);
        try
        {
            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName.Equals("Warcraft III", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void FocusWarcraft()
    {
        var hwnd = FindWarcraftWindow();
        if (hwnd != nint.Zero)
        {
            ActivateWindow(hwnd);
        }
    }

    public static void BringTranslatorToFront(nint hwnd) => ActivateWindow(hwnd);

    public static void ConfigureClickThroughOverlay(nint hwnd, byte alpha = 215)
    {
        if (hwnd == nint.Zero) return;
        var exStyle = (ulong)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        exStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, (nint)exStyle);
        SetLayeredWindowAttributes(hwnd, 0, alpha, LWA_ALPHA);
    }

    public static bool TryGetWarcraftClientBounds(out int x, out int y, out int width, out int height)
    {
        x = y = width = height = 0;
        var hwnd = FindWarcraftWindow();
        if (hwnd == nint.Zero || IsIconic(hwnd)) return false;
        if (!GetClientRect(hwnd, out var rect)) return false;

        var origin = new POINT();
        if (!ClientToScreen(hwnd, ref origin)) return false;

        width = rect.Right - rect.Left;
        height = rect.Bottom - rect.Top;
        x = origin.X;
        y = origin.Y;
        return width >= 640 && height >= 480;
    }

    public static (int X, int Y, int Width, int Height) CalculateOverlayBounds(
        int clientX, int clientY, int clientWidth, int clientHeight)
    {
        var width = Math.Clamp((int)(clientWidth * 0.42), 380, 620);
        var height = Math.Clamp((int)(clientHeight * 0.26), 190, 300);
        var x = clientX + 16;
        // Vị trí cũ (0.14 * clientHeight) + dịch xuống đúng kích thước overlay + 20% (1.20 * height).
        var baseTop = (int)(clientHeight * 0.14);
        var offsetDown = (int)Math.Round(height * 1.20);
        var y = Math.Min(clientY + baseTop + offsetDown, clientY + clientHeight - height - 8);
        return (x, Math.Max(clientY + 8, y), width, height);
    }

    public static (int X, int Y) CalculateBottomRightPinPosition(
        int workX, int workY, int workWidth, int workHeight, int windowWidth, int windowHeight, int margin = 12)
    {
        var x = Math.Max(workX, workX + workWidth - windowWidth - margin);
        var y = Math.Max(workY, workY + workHeight - windowHeight - margin);
        return (x, y);
    }

    public static void PositionTopMostOverlay(nint hwnd, int x, int y, int width, int height, bool visible)
    {
        if (hwnd == nint.Zero) return;
        var flags = SWP_NOACTIVATE | (visible ? SWP_SHOWWINDOW : SWP_HIDEWINDOW);
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, width, height, flags);
    }

    private static void ActivateWindow(nint hwnd)
    {
        if (hwnd == nint.Zero) return;
        var foreground = GetForegroundWindow();
        var foregroundThread = foreground == nint.Zero ? 0 : GetWindowThreadProcessId(foreground, out _);
        var currentThread = GetCurrentThreadId();
        var attached = foregroundThread != 0 &&
                       foregroundThread != currentThread &&
                       AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            if (IsIconic(hwnd))
            {
                ShowWindow(hwnd, SW_RESTORE);
            }
            BringWindowToTop(hwnd);
            SetForegroundWindow(hwnd);
            SetFocus(hwnd);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }

    public static async Task SendWarcraftChatAsync(string message, CancellationToken ct = default)
    {
        var cleanMessage = NormalizeChatForPaste(message);
        if (cleanMessage.Length == 0) return;

        var hwnd = FindWarcraftWindow();
        if (hwnd == nint.Zero)
        {
            throw new InvalidOperationException("Không tìm thấy cửa sổ Warcraft III.");
        }

        if (IsIconic(hwnd))
        {
            ShowWindow(hwnd, SW_RESTORE);
            await Task.Delay(120, ct);
        }

        GetWindowThreadProcessId(hwnd, out var processId);
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        var shell = shellType is not null ? Activator.CreateInstance(shellType) : null;

        try
        {
            if (shellType is not null && shell is not null)
            {
                var activated = shellType.InvokeMember(
                    "AppActivate",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    [(int)processId]);

                if (activated is bool ok && !ok)
                {
                    ActivateWindow(hwnd);
                }

                var focused = false;
                for (var i = 0; i < 20; i++)
                {
                    if (GetForegroundWindow() == hwnd)
                    {
                        focused = true;
                        break;
                    }
                    await Task.Delay(20, ct);
                }

                if (!focused)
                {
                    ActivateWindow(hwnd);
                    await Task.Delay(200, ct);
                }
            }
            else
            {
                ActivateWindow(hwnd);
                await Task.Delay(250, ct);
            }

            if (GetForegroundWindow() != hwnd)
            {
                throw new InvalidOperationException("Không chuyển được focus về Warcraft III.");
            }

            ReleaseStuckModifiers();
            await Task.Delay(90, ct);

            var hasPrevText = TryGetClipboardText(out var previousClipboardText);
            var pastedViaClipboard = await TrySetClipboardTextAsync(cleanMessage, ct);

            if (shellType is not null && shell is not null)
            {
                SendShellKeys(shellType, shell, "{ENTER}");
                await Task.Delay(220, ct);

                if (pastedViaClipboard)
                {
                    SendShellKeys(shellType, shell, "^v");
                    await Task.Delay(110, ct);
                }
                else
                {
                    SendShellKeys(shellType, shell, EscapeSendKeys(cleanMessage));
                    await Task.Delay(180, ct);
                }

                SendShellKeys(shellType, shell, "{ENTER}");
            }
            else
            {
                SendScanKey(VK_RETURN);
                await Task.Delay(220, ct);

                if (pastedViaClipboard)
                {
                    SendCtrlV();
                    await Task.Delay(110, ct);
                }
                else
                {
                    await SendTextFastAsync(cleanMessage, ct);
                    await Task.Delay(160, ct);
                }

                SendScanKey(VK_RETURN);
            }

            if (pastedViaClipboard && hasPrevText && previousClipboardText is not null)
            {
                await Task.Delay(140, ct);
                await TrySetClipboardTextAsync(previousClipboardText, ct);
            }
        }
        finally
        {
            if (shell is not null && Marshal.IsComObject(shell))
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }

    internal static string NormalizeChatForPaste(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        return string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static void SendCtrlV()
    {
        const ushort vkV = 0x56;
        var ctrlSc = (ushort)MapVirtualKey(VK_CONTROL, 0);
        var vSc = (ushort)MapVirtualKey(vkV, 0);
        SendInput(4,
        [
            new INPUT { type = INPUT_KEYBOARD, keyboard = new KEYBDINPUT { virtualKey = VK_CONTROL, scanCode = ctrlSc, flags = KEYEVENTF_SCANCODE } },
            new INPUT { type = INPUT_KEYBOARD, keyboard = new KEYBDINPUT { virtualKey = vkV, scanCode = vSc, flags = KEYEVENTF_SCANCODE } },
            new INPUT { type = INPUT_KEYBOARD, keyboard = new KEYBDINPUT { virtualKey = vkV, scanCode = vSc, flags = KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP } },
            new INPUT { type = INPUT_KEYBOARD, keyboard = new KEYBDINPUT { virtualKey = VK_CONTROL, scanCode = ctrlSc, flags = KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP } }
        ], Marshal.SizeOf<INPUT>());
    }

    private static bool TryGetClipboardText(out string? text)
    {
        text = null;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (OpenClipboard(nint.Zero))
            {
                try
                {
                    var handle = GetClipboardData(CF_UNICODETEXT);
                    if (handle == nint.Zero) return false;
                    var ptr = GlobalLock(handle);
                    if (ptr == nint.Zero) return false;
                    try
                    {
                        text = Marshal.PtrToStringUni(ptr);
                        return text is not null;
                    }
                    finally
                    {
                        GlobalUnlock(handle);
                    }
                }
                finally
                {
                    CloseClipboard();
                }
            }
            Thread.Sleep(10);
        }
        return false;
    }

    private static async Task<bool> TrySetClipboardTextAsync(string text, CancellationToken ct)
    {
        var bytes = Encoding.Unicode.GetBytes(text + "\0");
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (OpenClipboard(nint.Zero))
            {
                nint hGlobal = nint.Zero;
                try
                {
                    if (!EmptyClipboard()) continue;

                    hGlobal = GlobalAlloc(GMEM_MOVEABLE, (nuint)bytes.Length);
                    if (hGlobal == nint.Zero) continue;

                    var ptr = GlobalLock(hGlobal);
                    if (ptr == nint.Zero)
                    {
                        GlobalFree(hGlobal);
                        hGlobal = nint.Zero;
                        continue;
                    }

                    try
                    {
                        Marshal.Copy(bytes, 0, ptr, bytes.Length);
                    }
                    finally
                    {
                        GlobalUnlock(hGlobal);
                    }

                    if (SetClipboardData(CF_UNICODETEXT, hGlobal) == nint.Zero)
                    {
                        GlobalFree(hGlobal);
                        hGlobal = nint.Zero;
                        continue;
                    }

                    // Sau khi SetClipboardData thành công, hệ thống sở hữu hGlobal.
                    hGlobal = nint.Zero;
                    return true;
                }
                finally
                {
                    if (hGlobal != nint.Zero) GlobalFree(hGlobal);
                    CloseClipboard();
                }
            }
            await Task.Delay(12, ct);
        }
        return false;
    }

    private static void SendShellKeys(Type shellType, object shell, string keys)
        => shellType.InvokeMember("SendKeys", BindingFlags.InvokeMethod, null, shell, [keys]);

    internal static string EscapeSendKeys(string text)
    {
        var sb = new StringBuilder(text.Length + 16);
        foreach (var ch in text)
        {
            if (ch is '\r' or '\n') continue;
            sb.Append(ch switch
            {
                '+' => "{+}",
                '^' => "{^}",
                '%' => "{%}",
                '!' => "{!}",
                '~' => "{~}",
                '(' => "{(}",
                ')' => "{)}",
                '[' => "{[}",
                ']' => "{]}",
                '{' => "{{}",
                '}' => "{}}",
                _ => ch.ToString()
            });
        }
        return sb.ToString();
    }

    internal static INPUT[] BuildInputsForText(string text, Func<char, short>? vkKeyScan = null, Func<uint, uint>? mapVirtualKey = null)
    {
        var scanFunc = vkKeyScan ?? VkKeyScan;
        var mapFunc = mapVirtualKey ?? (code => MapVirtualKey(code, 0));
        var inputs = new List<INPUT>(text.Length * 4);

        foreach (var ch in text)
        {
            if (ch is '\r' or '\n') continue;

            var mapped = scanFunc(ch);
            if (mapped != -1)
            {
                var vk = mapped & 0xFF;
                var mods = (mapped >> 8) & 0xFF;
                var scanCode = (ushort)mapFunc((uint)vk);
                if (scanCode != 0)
                {
                    if ((mods & 1) != 0) AppendScanKey(inputs, (ushort)mapFunc(VK_SHIFT), keyUp: false);
                    if ((mods & 2) != 0) AppendScanKey(inputs, (ushort)mapFunc(VK_CONTROL), keyUp: false);
                    if ((mods & 4) != 0) AppendScanKey(inputs, (ushort)mapFunc(VK_MENU), keyUp: false);

                    AppendScanKey(inputs, scanCode, keyUp: false);
                    AppendScanKey(inputs, scanCode, keyUp: true);

                    if ((mods & 4) != 0) AppendScanKey(inputs, (ushort)mapFunc(VK_MENU), keyUp: true);
                    if ((mods & 2) != 0) AppendScanKey(inputs, (ushort)mapFunc(VK_CONTROL), keyUp: true);
                    if ((mods & 1) != 0) AppendScanKey(inputs, (ushort)mapFunc(VK_SHIFT), keyUp: true);
                    continue;
                }
            }

            inputs.Add(new INPUT
            {
                type = INPUT_KEYBOARD,
                keyboard = new KEYBDINPUT { scanCode = ch, flags = KEYEVENTF_UNICODE }
            });
            inputs.Add(new INPUT
            {
                type = INPUT_KEYBOARD,
                keyboard = new KEYBDINPUT { scanCode = ch, flags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP }
            });
        }

        return [.. inputs];
    }

    private static async Task SendTextFastAsync(string text, CancellationToken ct)
    {
        var inputs = BuildInputsForText(text);
        if (inputs.Length == 0) return;

        const int batchSize = 16;
        var inputSize = Marshal.SizeOf<INPUT>();
        for (var i = 0; i < inputs.Length; i += batchSize)
        {
            var count = Math.Min(batchSize, inputs.Length - i);
            var slice = new INPUT[count];
            Array.Copy(inputs, i, slice, 0, count);
            SendInput((uint)count, slice, inputSize);
            if (i + count < inputs.Length)
            {
                await Task.Delay(5, ct);
            }
        }
    }

    private static void ReleaseStuckModifiers()
    {
        foreach (var vk in new[] { VK_SHIFT, VK_CONTROL, VK_MENU })
        {
            if ((GetAsyncKeyState(vk) & 0x8000) != 0)
            {
                var sc = (ushort)MapVirtualKey((uint)vk, 0);
                if (sc != 0)
                {
                    SendInput(1,
                        [new INPUT { type = INPUT_KEYBOARD, keyboard = new KEYBDINPUT { scanCode = sc, flags = KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP } }],
                        Marshal.SizeOf<INPUT>());
                }
            }
        }
    }

    private static void SendScanKey(int vk)
    {
        var scanCode = (ushort)MapVirtualKey((uint)vk, 0);
        SendInput(2,
        [
            new INPUT { type = INPUT_KEYBOARD, keyboard = new KEYBDINPUT { virtualKey = (ushort)vk, scanCode = scanCode, flags = KEYEVENTF_SCANCODE } },
            new INPUT { type = INPUT_KEYBOARD, keyboard = new KEYBDINPUT { virtualKey = (ushort)vk, scanCode = scanCode, flags = KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP } }
        ], Marshal.SizeOf<INPUT>());
    }

    private static void AppendScanKey(List<INPUT> inputs, ushort scanCode, bool keyUp)
    {
        inputs.Add(new INPUT
        {
            type = INPUT_KEYBOARD,
            keyboard = new KEYBDINPUT
            {
                scanCode = scanCode,
                flags = keyUp ? KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP : KEYEVENTF_SCANCODE
            }
        });
    }
}
