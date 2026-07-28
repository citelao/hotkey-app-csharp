using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

using static Crayon.Output;

// // Process all combos into map.
// foreach (var combo in s_hotkeyCombinations)
// {
//     foreach (var key in combo)
//     {
//         if (!s_combosForKey.TryGetValue(key, out var comboIndexes))
//         {
//             comboIndexes = new List<int>();
//             s_combosForKey[key] = comboIndexes;
//         }

//         comboIndexes.Add(s_hotkeyCombinations.IndexOf(combo));
//     }
// }

HINSTANCE hinst = ErrorHelpers.ThrowLastErrorIfNull(PInvoke.GetModuleHandle((PCWSTR)null), nameof(PInvoke.GetModuleHandle));
HICON hIcon = ErrorHelpers.ThrowLastErrorIfNull(PInvoke.LoadIcon(HINSTANCE.Null, PInvoke.IDI_APPLICATION), nameof(PInvoke.LoadIcon));
HCURSOR hCursor = ErrorHelpers.ThrowLastErrorIfNull(PInvoke.LoadCursor(HINSTANCE.Null, PInvoke.IDC_ARROW), nameof(PInvoke.LoadCursor));

nint classNamePtr = Marshal.StringToHGlobalUni("Scratch");
try
{
    HWND hwnd = CreateMainWindow(hinst, hIcon, hCursor, classNamePtr);

    // Return value is the window's *previous* visibility state, not a success code.
    _ = PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_SHOWNORMAL);

    ErrorHelpers.ThrowIfFalse(PInvoke.UpdateWindow(hwnd), nameof(PInvoke.UpdateWindow));
}
finally
{
    Marshal.FreeHGlobal(classNamePtr);
}

// Start the keyhook message loop
Console.WriteLine("Starting keyboard hook thread...");
var keyhookThread = new Thread(RegisterAndListenToKeyboardHook);
keyhookThread.IsBackground = true; // Won't hold app open.
keyhookThread.Start();

try
{
    RunMessageLoop();
}
finally
{
    if (!s_keyboardHook.IsNull)
    {
        ErrorHelpers.ThrowLastErrorIfFalse(PInvoke.UnhookWindowsHookEx(s_keyboardHook), nameof(PInvoke.UnhookWindowsHookEx));
    }
}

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
        ErrorHelpers.ThrowLastError(nameof(PInvoke.RegisterClassEx));
    }

    HWND hwnd = ErrorHelpers.ThrowLastErrorIfNull(PInvoke.CreateWindowEx(
        0,
        className,
        className,
        WINDOW_STYLE.WS_OVERLAPPEDWINDOW,
        PInvoke.CW_USEDEFAULT, PInvoke.CW_USEDEFAULT,
        PInvoke.CW_USEDEFAULT, PInvoke.CW_USEDEFAULT,
        HWND.Null,
        HMENU.Null,
        hinst,
        null), nameof(PInvoke.CreateWindowEx));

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
            ErrorHelpers.ThrowLastError(nameof(PInvoke.GetMessage));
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
    s_keyboardHook = ErrorHelpers.ThrowLastErrorIfNull(PInvoke.SetWindowsHookEx(
        WINDOWS_HOOK_ID.WH_KEYBOARD_LL, 
        &KeyboardHookCallback, 
        HINSTANCE.Null,
        0), nameof(PInvoke.SetWindowsHookEx));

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
                    Console.WriteLine($"Key down: {string.Join(", ", s_pressedKeys.Select(key => key.ToString("X")))} {Bold(keyboardStruct->vkCode.ToString("X"))}");
                    s_pressedKeys.Add(keyboardStruct->vkCode);

                    // Check for hotkey combinations
                    // TODO: this can be done in O(1) by keeping a couple maps in memory.
                    foreach (var combo in s_hotkeyCombinations)
                    {
                        // TODO: eat the keypresses for the hotkey combos so they don't propagate to other apps.
                        // TODO: we must eat the keyups, too, as they are lifted.
                        if (IsHotkeyCombinationPressed(combo))
                        {
                            Console.WriteLine($"Hotkey combination pressed: {string.Join(" + ", combo)}");
                        }
                    }

                    break;
                case PInvoke.WM_KEYUP:
                case PInvoke.WM_SYSKEYUP:
                    foreach (var combo in s_hotkeyCombinations)
                    {
                        // Translate keys to convert modifiers into their L/R variants.
                        var translatedKeys = combo.SelectMany(key => TranslateVirtualKey(key)).ToList();
                        if (IsHotkeyCombinationPressed(combo) && translatedKeys.Contains((VIRTUAL_KEY)keyboardStruct->vkCode))
                        {
                            Console.WriteLine($"Hotkey combination released: {string.Join(" + ", combo)}");
                        }
                    }

                    s_pressedKeys.Remove(keyboardStruct->vkCode);
                    Console.WriteLine($"Key up: {string.Join(", ", s_pressedKeys.Select(key => key.ToString("X")))} {Bold(keyboardStruct->vkCode.ToString("X"))}");
                    break;
                
                default:
                    throw new InvalidOperationException($"Unexpected keyboard message: {wParam.Value}");
            }
        }
    }

    // Return non-zero to handle the message.
    return PInvoke.CallNextHookEx(HHOOK.Null, nCode, wParam, lParam);
}

// Translate modifier keys into their left/right variants for checking pressed state.
static VIRTUAL_KEY[] TranslateVirtualKey(VIRTUAL_KEY key)
{
    // If key is a combined modifier, split.
    // VK_LWIN and VK_RWIN are treated separately. There is no unified VK_WIN key.
    return key switch
    {
        VIRTUAL_KEY.VK_CONTROL => new[] { VIRTUAL_KEY.VK_LCONTROL, VIRTUAL_KEY.VK_RCONTROL },
        VIRTUAL_KEY.VK_SHIFT => new[] { VIRTUAL_KEY.VK_LSHIFT, VIRTUAL_KEY.VK_RSHIFT },
        VIRTUAL_KEY.VK_MENU => new[] { VIRTUAL_KEY.VK_LMENU, VIRTUAL_KEY.VK_RMENU },
        _ => new[] { key }
    };
}

static bool IsHotkeyCombinationPressed(List<VIRTUAL_KEY> combo)
{
    return combo.All((key) =>
    {
        var translatedKeys = TranslateVirtualKey(key);
        return translatedKeys.Any(tk => s_pressedKeys.Contains((uint)tk));
    });
}

// Add static fields.
partial class Program
{
    private static readonly HashSet<uint> s_pressedKeys = new();

    private static HHOOK s_keyboardHook = HHOOK.Null;

    private static readonly List<List<VIRTUAL_KEY>> s_hotkeyCombinations = new List<List<VIRTUAL_KEY>>
    {
        // Win + Ctrl + Shift
        new List<VIRTUAL_KEY> { VIRTUAL_KEY.VK_LWIN, VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_SHIFT },
        new List<VIRTUAL_KEY> { VIRTUAL_KEY.VK_RWIN, VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_SHIFT },

        // Ctrl + Shift + I
        new List<VIRTUAL_KEY> { VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_SHIFT, VIRTUAL_KEY.VK_I },

        // I + J
        new List<VIRTUAL_KEY> { VIRTUAL_KEY.VK_I, VIRTUAL_KEY.VK_J },
    };

    // // Indexes into s_hotkeyCombinations.
    // private static Dictionary<VIRTUAL_KEY, List<int>> s_combosForKey = new();

    // // Count which keys are down for each combo.
    // private static List<int> s_keysDownForCombos = new();
}