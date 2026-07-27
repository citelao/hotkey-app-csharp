using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

class ErrorHelpers
{
    
    [DoesNotReturn]
    public static void ThrowLastError(string apiName) =>
        throw new Win32Exception(Marshal.GetLastPInvokeError(), $"{apiName} failed.");

    public static bool ThrowIfFalse(bool result, string apiName)
    {
        if (!result)
        {
            throw new InvalidOperationException($"{apiName} failed.");
        }

        return result;
    }

    public static bool ThrowLastErrorIfFalse(bool result, string apiName)
    {
        if (!result)
        {
            ThrowLastError(apiName);
        }

        return result;
    }

    public static HINSTANCE ThrowLastErrorIfNull(HINSTANCE result, string apiName)
    {
        if (result.IsNull)
        {
            ThrowLastError(apiName);
        }

        return result;
    }

    public static HICON ThrowLastErrorIfNull(HICON result, string apiName)
    {
        if (result.IsNull)
        {
            ThrowLastError(apiName);
        }

        return result;
    }

    public static HCURSOR ThrowLastErrorIfNull(HCURSOR result, string apiName)
    {
        if (result.IsNull)
        {
            ThrowLastError(apiName);
        }

        return result;
    }

    public static HHOOK ThrowLastErrorIfNull(HHOOK result, string apiName)
    {
        if (result.IsNull)
        {
            ThrowLastError(apiName);
        }

        return result;
    }

    public static HWND ThrowLastErrorIfNull(HWND result, string apiName)
    {
        if (result.IsNull)
        {
            ThrowLastError(apiName);
        }

        return result;
    }

}