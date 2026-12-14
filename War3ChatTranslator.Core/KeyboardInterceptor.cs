using System.Runtime.InteropServices;

namespace War3ChatTranslator;

public sealed class KeyboardInterceptor : IDisposable
{
    private nint _hook;
    private NativeMethods.KeyboardProc? _callback;
    private bool _nativeChatActive;
    private bool _enterDown;
    private bool _consumeEnter;

    public bool ChatCaptureEnabled { get; set; }

    public event Action? ChatRequested;

    public void Start()
    {
        if (_hook != nint.Zero) return;
        _callback = HookCallback;
        _hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_KEYBOARD_LL,
            _callback,
            NativeMethods.GetModuleHandle(null),
            0);
        if (_hook == nint.Zero)
        {
            throw new InvalidOperationException("Không thể đăng ký phím Enter toàn cục.");
        }
    }

    public void Stop()
    {
        _nativeChatActive = false;
        _enterDown = false;
        _consumeEnter = false;
        if (_hook != nint.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = nint.Zero;
        }
    }

    internal bool ProcessKeyEvent(int msg, int vkCode, bool isInjected, bool shiftDown, bool warcraftForeground, out bool shouldInvokeChat)
    {
        shouldInvokeChat = false;
        if (isInjected) return false;

        if (msg == NativeMethods.WM_KEYUP)
        {
            if (vkCode == NativeMethods.VK_RETURN)
            {
                _enterDown = false;
            }
            return false;
        }

        if (msg != NativeMethods.WM_KEYDOWN || !warcraftForeground)
        {
            return false;
        }

        if (vkCode == NativeMethods.VK_ESCAPE)
        {
            _nativeChatActive = false;
            return false;
        }

        if (vkCode != NativeMethods.VK_RETURN)
        {
            return false;
        }

        if (_enterDown)
        {
            return _consumeEnter;
        }

        _enterDown = true;
        _consumeEnter = false;

        if (_nativeChatActive)
        {
            _nativeChatActive = false;
            return false;
        }

        if (shiftDown || !ChatCaptureEnabled)
        {
            _nativeChatActive = true;
            return false;
        }

        _consumeEnter = true;
        shouldInvokeChat = true;
        return true;
    }

    private nint HookCallback(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var vkCode = Marshal.ReadInt32(lParam);
            // Chỉ xử lý Enter / Esc; mọi phím chữ cái (và chuỗi phím IME tiếng Việt UniKey/EVKey) đi thẳng không trễ.
            if (vkCode == NativeMethods.VK_RETURN || vkCode == NativeMethods.VK_ESCAPE)
            {
                var data = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                var isInjected = (data.flags & NativeMethods.LLKHF_INJECTED) != 0;
                var shiftDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;

                var suppress = ProcessKeyEvent(
                    (int)wParam,
                    vkCode,
                    isInjected,
                    shiftDown,
                    NativeMethods.IsWarcraftForeground(),
                    out var invokeChat);

                if (invokeChat)
                {
                    ChatRequested?.Invoke();
                }

                if (suppress)
                {
                    return 1;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hook, code, wParam, lParam);
    }

    public void Dispose() => Stop();
}
