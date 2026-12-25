using System;
using System.Runtime.InteropServices;

namespace LiteWallpaper
{
    /// <summary>
    /// Minimal DirectShow COM interop (quartz.dll) for low-memory video playback.
    /// Vtable orders follow the official DirectShow control.h / IGraphBuilder IDL.
    /// InterfaceIsDual interfaces call through the vtable (no IDispatch lookup),
    /// with IDispatch's 4 slots handled automatically by the CLR.
    /// </summary>
    internal static class DirectShow
    {
        private static readonly Guid ClsidFilterGraph = new Guid("e436ebb3-524f-11ce-9f53-0020af0ba770");

        public const int StateStopped = 0;
        public const int WsChild = 0x40000000;
        public const int WsVisible = 0x10000000;
        public const int WsClipSiblings = 0x04000000;

        public static bool Ok(int hr) { return hr >= 0; }

        [ComImport, Guid("56a868a9-0ad4-11ce-b03a-0020af0ba770"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IGraphBuilder
        {
            [PreserveSig] int AddFilter(IntPtr pFilter, [MarshalAs(UnmanagedType.LPWStr)] string name);
            [PreserveSig] int RemoveFilter(IntPtr pFilter);
            [PreserveSig] int EnumFilters(out IntPtr ppEnum);
            [PreserveSig] int FindFilterByName([MarshalAs(UnmanagedType.LPWStr)] string name, out IntPtr ppFilter);
            [PreserveSig] int ConnectDirect(IntPtr pinOut, IntPtr pinIn, IntPtr pmt);
            [PreserveSig] int Reconnect(IntPtr pin);
            [PreserveSig] int Disconnect(IntPtr pin);
            [PreserveSig] int SetDefaultSyncSource();
            [PreserveSig] int Connect(IntPtr pinOut, IntPtr pinIn);
            [PreserveSig] int Render(IntPtr pinIn);
            [PreserveSig] int RenderFile([MarshalAs(UnmanagedType.LPWStr)] string file,
                                         [MarshalAs(UnmanagedType.LPWStr)] string playlist);
        }

        [ComImport, Guid("56a868b1-0ad4-11ce-b03a-0020af0ba770"),
         InterfaceType(ComInterfaceType.InterfaceIsDual)]
        internal interface IMediaControl
        {
            [PreserveSig] int Run();
            [PreserveSig] int Pause();
            [PreserveSig] int Stop();
            [PreserveSig] int GetState(int msTimeout, out int state);
        }

        [ComImport, Guid("56a868b2-0ad4-11ce-b03a-0020af0ba770"),
         InterfaceType(ComInterfaceType.InterfaceIsDual)]
        internal interface IMediaPosition
        {
            [PreserveSig] int get_Duration(out double length);
            [PreserveSig] int put_CurrentPosition(double position);
            [PreserveSig] int get_CurrentPosition(out double position);
        }

        [ComImport, Guid("56a868b4-0ad4-11ce-b03a-0020af0ba770"),
         InterfaceType(ComInterfaceType.InterfaceIsDual)]
        internal interface IVideoWindow
        {
            [PreserveSig] int put_Caption([MarshalAs(UnmanagedType.BStr)] string caption);
            [PreserveSig] int get_Caption(out string caption);
            [PreserveSig] int put_WindowStyle(int style);
            [PreserveSig] int get_WindowStyle(out int style);
            [PreserveSig] int put_WindowStyleEx(int styleEx);
            [PreserveSig] int get_WindowStyleEx(out int styleEx);
            [PreserveSig] int put_AutoShow(int autoShow);
            [PreserveSig] int get_AutoShow(out int autoShow);
            [PreserveSig] int put_WindowState(int state);
            [PreserveSig] int get_WindowState(out int state);
            [PreserveSig] int put_BackgroundPalette(int palette);
            [PreserveSig] int get_BackgroundPalette(out int palette);
            [PreserveSig] int put_Visible(int visible);
            [PreserveSig] int get_Visible(out int visible);
            [PreserveSig] int put_Left(int left);
            [PreserveSig] int get_Left(out int left);
            [PreserveSig] int put_Width(int width);
            [PreserveSig] int get_Width(out int width);
            [PreserveSig] int put_Top(int top);
            [PreserveSig] int get_Top(out int top);
            [PreserveSig] int put_Height(int height);
            [PreserveSig] int get_Height(out int height);
            [PreserveSig] int put_Owner(IntPtr owner);
            [PreserveSig] int get_Owner(out IntPtr owner);
            [PreserveSig] int put_MessageDrain(IntPtr drain);
            [PreserveSig] int get_MessageDrain(out IntPtr drain);
            [PreserveSig] int get_BorderColor(out int color);
            [PreserveSig] int put_BorderColor(int color);
            [PreserveSig] int get_FullScreenMode(out int fullScreen);
            [PreserveSig] int put_FullScreenMode(int fullScreen);
            [PreserveSig] int SetWindowForeground(int focus);
            [PreserveSig] int NotifyOwnerMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
            [PreserveSig] int SetWindowPosition(int left, int top, int width, int height);
            [PreserveSig] int GetWindowPosition(out int left, out int top, out int width, out int height);
            [PreserveSig] int GetMinIdealImageSize(out int width, out int height);
            [PreserveSig] int GetMaxIdealImageSize(out int width, out int height);
        }

        [ComImport, Guid("56a868b3-0ad4-11ce-b03a-0020af0ba770"),
         InterfaceType(ComInterfaceType.InterfaceIsDual)]
        internal interface IBasicAudio
        {
            [PreserveSig] int put_Volume(int volume);
        }

        public static object CreateFilterGraph()
        {
            Type t = Type.GetTypeFromCLSID(ClsidFilterGraph, true);
            return Activator.CreateInstance(t);
        }
    }
}
