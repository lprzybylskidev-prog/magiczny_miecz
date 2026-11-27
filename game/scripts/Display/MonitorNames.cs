#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace MagicznyMiecz;

internal readonly record struct MonitorIdentity(string? Id, string? Name, bool Primary = false);

internal static class MonitorNames
{
    public static IReadOnlyDictionary<Vector2I, MonitorIdentity> Read()
    {
        var names = new Dictionary<Vector2I, MonitorIdentity>();
        try
        {
            switch (DisplayServer.GetName())
            {
                case "X11": ReadX11(names); break;
                case "Windows": ReadWindows(names); break;
            }
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            // The display remains usable without optional monitor metadata.
        }
        return names;
    }

    private static void ReadX11(Dictionary<Vector2I, MonitorIdentity> names)
    {
        var display = XOpenDisplay(0);
        if (display == 0)
            return;
        try
        {
            if (XRRQueryVersion(display, out var major, out var minor) == 0 || (major, minor).CompareTo((1, 5)) < 0)
                return;
            var monitors = XRRGetMonitors(display, XDefaultRootWindow(display), 1, out var count);
            if (monitors == 0)
                return;
            try
            {
                for (var index = 0; index < count; index++)
                {
                    var monitor = Marshal.PtrToStructure<RandrMonitor>(monitors + index * Marshal.SizeOf<RandrMonitor>());
                    var atom = XGetAtomName(display, monitor.Name);
                    if (atom == 0)
                        continue;
                    var name = Marshal.PtrToStringUTF8(atom);
                    XFree(atom);
                    if (!string.IsNullOrEmpty(name))
                        names[new Vector2I(monitor.X, monitor.Y)] = new MonitorIdentity($"x11:{name}", name, monitor.Primary != 0);
                }
            }
            finally { XRRFreeMonitors(monitors); }
        }
        finally { XCloseDisplay(display); }
    }

    private static void ReadWindows(Dictionary<Vector2I, MonitorIdentity> names)
    {
        MonitorCallback callback = (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(monitor, ref info))
                return true;
            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            var hasDevice = EnumDisplayDevicesW(info.Device, 0, ref device, 1);
            var id = hasDevice && !string.IsNullOrEmpty(device.Id) ? device.Id : info.Device;
            var name = hasDevice && !string.IsNullOrEmpty(device.Description) ? device.Description : info.Device;
            names[new Vector2I(info.Monitor.Left, info.Monitor.Top)] = new MonitorIdentity($"windows:{id}", name, (info.Flags & 1) != 0);
            return true;
        };
        EnumDisplayMonitors(0, 0, callback, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RandrMonitor
    {
        public nuint Name;
        public int Primary, Automatic, OutputCount, X, Y, Width, Height, WidthMm, HeightMm;
        public nint Outputs;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("libX11.so.6")] private static extern nint XOpenDisplay(nint name);
    [DllImport("libX11.so.6")] private static extern int XCloseDisplay(nint display);
    [DllImport("libX11.so.6")] private static extern nuint XDefaultRootWindow(nint display);
    [DllImport("libX11.so.6")] private static extern nint XGetAtomName(nint display, nuint atom);
    [DllImport("libX11.so.6")] private static extern int XFree(nint data);
    [DllImport("libXrandr.so.2")] private static extern int XRRQueryVersion(nint display, out int major, out int minor);
    [DllImport("libXrandr.so.2")] private static extern nint XRRGetMonitors(nint display, nuint window, int active, out int count);
    [DllImport("libXrandr.so.2")] private static extern void XRRFreeMonitors(nint monitors);
    private delegate bool MonitorCallback(nint monitor, nint context, nint bounds, nint data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint context, nint clip, MonitorCallback callback, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool EnumDisplayDevicesW(string device, uint index, ref DisplayDevice result, uint flags);
}
