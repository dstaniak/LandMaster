using System;
using System.Runtime.InteropServices;

namespace LandMaster.Input;

/// <summary>
/// Reads AppKit gestures for one SDL game window. Create, read and dispose on
/// the game thread; the local monitor never consumes events or calls managed code.
/// </summary>
internal sealed class MacTrackpadInput : IDisposable
{
    private const int CocoaSubsystem = 4;
    private IntPtr _handle;
    private bool _disposed;

    public bool IsSupported { get; }

    public MacTrackpadInput(IntPtr sdlWindowHandle)
    {
        // Other platforms keep the keyboard/mouse path without loading AppKit.
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfEqual(sdlWindowHandle, IntPtr.Zero);
        var windowInfo = new SdlWindowInfo { MajorVersion = 2 };
        if (NativeMethods.GetWindowInfo(sdlWindowHandle, ref windowInfo) != 1 ||
            windowInfo.Subsystem != CocoaSubsystem || windowInfo.CocoaWindow == IntPtr.Zero)
        {
            throw new InvalidOperationException("Cannot obtain the game's Cocoa window from SDL.");
        }

        _handle = NativeMethods.Create(windowInfo.CocoaWindow);
        if (_handle == IntPtr.Zero)
        {
            throw new InvalidOperationException("Cannot install the game's trackpad gesture monitor.");
        }

        IsSupported = true;
    }

    /// <summary>
    /// Drains the current deltas and sets the gate for subsequent events.
    /// Disabled reads discard pending input and gesture sequences. Focus loss
    /// does the same natively, so old phased gestures cannot resume afterward.
    /// </summary>
    public MacTrackpadFrame Read(bool enabled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsSupported)
        {
            return default;
        }

        NativeMethods.Read(_handle, enabled ? 1 : 0, out NativeFrame frame);
        return new MacTrackpadFrame((float)frame.PanX, (float)frame.PanY,
            (float)frame.Rotation, (float)frame.ZoomLog);
    }

    /// <summary>Discards input and disables collection until the next enabled read.</summary>
    public void Reset()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsSupported)
        {
            NativeMethods.Reset(_handle);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_handle != IntPtr.Zero)
        {
            NativeMethods.Destroy(_handle);
            _handle = IntPtr.Zero;
        }

        _disposed = true;
    }

    // SDL2's public SDL_SysWMinfo ABI: a 3-byte version, enum at offset 4,
    // then a 64-byte union at offset 8. Cocoa's first member is NSWindow*.
    // https://github.com/libsdl-org/SDL/blob/release-2.32.10/include/SDL_syswm.h
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct SdlWindowInfo
    {
        [FieldOffset(0)] public byte MajorVersion;
        [FieldOffset(4)] public int Subsystem;
        [FieldOffset(8)] public IntPtr CocoaWindow;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeFrame
    {
        public double PanX;
        public double PanY;
        public double Rotation;
        public double ZoomLog;
    }

    private static class NativeMethods
    {
        private const string Library = "LandMasterInput";

        [DllImport("libSDL2-2.0.0.dylib", EntryPoint = "SDL_GetWindowWMInfo", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int GetWindowInfo(IntPtr window, ref SdlWindowInfo info);

        [DllImport(Library, EntryPoint = "LandMasterTrackpadCreate", CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr Create(IntPtr window);

        [DllImport(Library, EntryPoint = "LandMasterTrackpadRead", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void Read(IntPtr input, int enabled, out NativeFrame frame);

        [DllImport(Library, EntryPoint = "LandMasterTrackpadReset", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void Reset(IntPtr input);

        [DllImport(Library, EntryPoint = "LandMasterTrackpadDestroy", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void Destroy(IntPtr input);
    }
}

/// <summary>
/// Content displacement in screen pixels (+right, +down), rotation in radians
/// (+Q), and logarithmic zoom (+in). AppKit already applies natural scrolling.
/// </summary>
internal readonly record struct MacTrackpadFrame(float PanX, float PanY, float Rotation, float ZoomLog);
