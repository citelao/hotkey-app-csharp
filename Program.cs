using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

HINSTANCE hinst = PInvoke.GetModuleHandle((PCWSTR)null);
if (hinst.IsNull)
{
    ThrowLastError(nameof(PInvoke.GetModuleHandle));
}

HICON hIcon = PInvoke.LoadIcon(HINSTANCE.Null, PInvoke.IDI_APPLICATION);
if (hIcon.IsNull)
{
    ThrowLastError(nameof(PInvoke.LoadIcon));
}

HCURSOR hCursor = PInvoke.LoadCursor(HINSTANCE.Null, PInvoke.IDC_ARROW);
if (hCursor.IsNull)
{
    ThrowLastError(nameof(PInvoke.LoadCursor));
}

nint classNamePtr = Marshal.StringToHGlobalUni("Scratch");
try
{
    HWND hwnd = CreateMainWindow(hinst, hIcon, hCursor, classNamePtr);

    // Return value is the window's *previous* visibility state, not a success code.
    _ = PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_SHOWNORMAL);

    if (!PInvoke.UpdateWindow(hwnd))
    {
        // UpdateWindow isn't declared SetLastError, so there's no error code to report.
        throw new InvalidOperationException("UpdateWindow failed.");
    }
}
finally
{
    Marshal.FreeHGlobal(classNamePtr);
}

// Start the keyhook message loop
Console.WriteLine("Starting keyboard hook thread...");
var keyhookThread = new Thread(RegisterAndListenToKeyboardHook);
keyhookThread.IsBackground = true;
keyhookThread.Start();

RunMessageLoop();

[DoesNotReturn]
static void ThrowLastError(string apiName) =>
    throw new Win32Exception(Marshal.GetLastPInvokeError(), $"{apiName} failed.");

// The only parts of this program that actually touch raw pointers: building the window
// class (a native function pointer to WndProc, a native string pointer) and the message loop.
static unsafe HWND CreateMainWindow(HINSTANCE hinst, HICON hIcon, HCURSOR hCursor, nint classNamePtr)
{
    PCWSTR className = (char*)classNamePtr;

    WNDCLASSEXW wc = new()
    {
        cbSize = (uint)sizeof(WNDCLASSEXW),
        lpfnWndProc = &WndProc,
        hInstance = hinst,
        hIcon = hIcon,
        hCursor = hCursor,
        lpszClassName = className,
    };

    if (PInvoke.RegisterClassEx(wc) == 0)
    {
        ThrowLastError(nameof(PInvoke.RegisterClassEx));
    }

    HWND hwnd = PInvoke.CreateWindowEx(
        0,
        className,
        className,
        WINDOW_STYLE.WS_OVERLAPPEDWINDOW,
        PInvoke.CW_USEDEFAULT, PInvoke.CW_USEDEFAULT,
        PInvoke.CW_USEDEFAULT, PInvoke.CW_USEDEFAULT,
        HWND.Null,
        HMENU.Null,
        hinst,
        null);

    if (hwnd.IsNull)
    {
        ThrowLastError(nameof(PInvoke.CreateWindowEx));
    }

    return hwnd;
}

static unsafe void RunMessageLoop()
{
    MSG msg;
    int getMessageResult;
    while ((getMessageResult = PInvoke.GetMessage(&msg, HWND.Null, 0, 0)) != 0)
    {
        if (getMessageResult == -1)
        {
            ThrowLastError(nameof(PInvoke.GetMessage));
        }

        // Return values are informational (whether a translation happened / the WndProc's
        // result), not error codes.
        _ = PInvoke.TranslateMessage(&msg);
        _ = PInvoke.DispatchMessage(&msg);
    }
}

[UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
static LRESULT WndProc(HWND hwnd, uint uMsg, WPARAM wParam, LPARAM lParam)
{
    if (uMsg == PInvoke.WM_DESTROY)
    {
        PInvoke.PostQuitMessage(0);
        return (LRESULT)0;
    }

    return PInvoke.DefWindowProc(hwnd, uMsg, wParam, lParam);
}

// Keyhook mechanics

static unsafe void RegisterAndListenToKeyboardHook()
{
    Console.WriteLine("Registering keyboard hook...");
    PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, &KeyboardHookCallback, HINSTANCE.Null, 0);

    // Now, start the message loop to receive messages for the hook.
    RunMessageLoop();
}

// https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc
[UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
static LRESULT KeyboardHookCallback(int nCode, WPARAM wParam, LPARAM lParam)
{
    
    bool isKeyboardMessage = nCode == (uint)PInvoke.HC_ACTION;
    if (isKeyboardMessage)
    {
        unsafe
        {
            KBDLLHOOKSTRUCT* keyboardStruct = (KBDLLHOOKSTRUCT*)lParam.Value;
            
            switch (wParam.Value)
            {
                case PInvoke.WM_KEYDOWN:
                case PInvoke.WM_SYSKEYDOWN:
                    Console.WriteLine($"Key down: {keyboardStruct->vkCode}");
                    s_pressedKeys.Add(keyboardStruct->vkCode);
                    break;
                case PInvoke.WM_KEYUP:
                case PInvoke.WM_SYSKEYUP:
                    Console.WriteLine($"Key up: {keyboardStruct->vkCode}");
                    s_pressedKeys.Remove(keyboardStruct->vkCode);
                    break;
                
                default:
                    throw new InvalidOperationException($"Unexpected keyboard message: {wParam.Value}");
            }
        }
    }

    // Return non-zero to handle the message.
    return PInvoke.CallNextHookEx(HHOOK.Null, nCode, wParam, lParam);
}

// Add static fields.
partial class Program
{
    private static readonly HashSet<uint> s_pressedKeys = new();
}