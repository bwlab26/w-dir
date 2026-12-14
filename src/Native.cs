// 윈도우 함수 선언. 구조체는 x64 기준.
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace WDir
{
    static class Win
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        public static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [In] ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SHGetFileInfo(string p, uint attr, ref SHFILEINFO i, int cb, uint flags);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHParseDisplayName(string n, IntPtr bc, out IntPtr pidl, uint a, out uint b);
        [DllImport("shell32.dll")] public static extern int SHBindToParent(IntPtr pidl, [In] ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o, out IntPtr last);
        [DllImport("shell32.dll")] public static extern int SHGetKnownFolderPath([In] ref Guid id, uint f, IntPtr t, out IntPtr p);
        [DllImport("shell32.dll")] public static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] public static extern int StrCmpLogicalW(string a, string b);
        [DllImport("ole32.dll")] public static extern void CoTaskMemFree(IntPtr p);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool AppendMenu(IntPtr m, uint f, IntPtr id, string text);
        [DllImport("user32.dll")] public static extern int GetMenuItemCount(IntPtr m);
        [DllImport("user32.dll")] public static extern uint GetMenuItemID(IntPtr m, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetMenuString(IntPtr m, uint i, System.Text.StringBuilder s, int n, uint f);
        [DllImport("user32.dll")] public static extern bool DestroyMenu(IntPtr h);
        [DllImport("user32.dll")] public static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr w, IntPtr r);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr w, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr w, int id);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool AddClipboardFormatListener(IntPtr w);
        [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr w);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, IntPtr b);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr w, int m, IntPtr a, IntPtr b);
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }

        public static string Known(string guid)
        {
            var g = new Guid(guid); IntPtr p; if (SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out p) != 0) return null;
            try { return Marshal.PtrToStringUni(p); } finally { CoTaskMemFree(p); }
        }
        public static IShellItem Item(string path) { var g = typeof(IShellItem).GUID; object o; SHCreateItemFromParsingName(path, IntPtr.Zero, ref g, out o); return (IShellItem)o; }
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        [PreserveSig] int BindToHandler(IntPtr bc, [In] ref Guid bhid, [In] ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object o);
        void GetParent(out IShellItem p);
        [PreserveSig] int GetDisplayName(uint kind, out IntPtr name);
        void GetAttributes(uint mask, out uint a);
        void Compare(IShellItem o, uint hint, out int order);
    }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(Win.SIZE s, int flags, out IntPtr bmp); }

    [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperationProgressSink
    {
        [PreserveSig] int StartOperations();
        [PreserveSig] int FinishOperations(int hr);
        [PreserveSig] int PreRenameItem(uint f, IShellItem i, [MarshalAs(UnmanagedType.LPWStr)] string n);
        [PreserveSig] int PostRenameItem(uint f, IShellItem i, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem made);
        [PreserveSig] int PreMoveItem(uint f, IShellItem i, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string n);
        [PreserveSig] int PostMoveItem(uint f, IShellItem i, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem made);
        [PreserveSig] int PreCopyItem(uint f, IShellItem i, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string n);
        [PreserveSig] int PostCopyItem(uint f, IShellItem i, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem made);
        [PreserveSig] int PreDeleteItem(uint f, IShellItem i);
        [PreserveSig] int PostDeleteItem(uint f, IShellItem i, int hr, IShellItem made);
        [PreserveSig] int PreNewItem(uint f, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string n);
        [PreserveSig] int PostNewItem(uint f, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string n, [MarshalAs(UnmanagedType.LPWStr)] string t, uint a, int hr, IShellItem made);
        [PreserveSig] int UpdateProgress(uint total, uint done);
        [PreserveSig] int ResetTimer();
        [PreserveSig] int PauseTimer();
        [PreserveSig] int ResumeTimer();
    }
    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation
    {
        void Advise(IFileOperationProgressSink s, out uint cookie);
        void Unadvise(uint cookie);
        void SetOperationFlags(uint f);
        void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string m);
        void SetProgressDialog(IntPtr d);
        void SetProperties(IntPtr p);
        void SetOwnerWindow(IntPtr w);
        void ApplyPropertiesToItem(IShellItem i);
        void ApplyPropertiesToItems([MarshalAs(UnmanagedType.IUnknown)] object i);
        void RenameItem(IShellItem i, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink s);
        void RenameItems([MarshalAs(UnmanagedType.IUnknown)] object i, [MarshalAs(UnmanagedType.LPWStr)] string n);
        void MoveItem(IShellItem i, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink s);
        void MoveItems([MarshalAs(UnmanagedType.IUnknown)] object i, IShellItem to);
        void CopyItem(IShellItem i, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink s);
        void CopyItems([MarshalAs(UnmanagedType.IUnknown)] object i, IShellItem to);
        void DeleteItem(IShellItem i, IFileOperationProgressSink s);
        void DeleteItems([MarshalAs(UnmanagedType.IUnknown)] object i);
        void NewItem(IShellItem to, uint a, [MarshalAs(UnmanagedType.LPWStr)] string n, [MarshalAs(UnmanagedType.LPWStr)] string t, IFileOperationProgressSink s);
        [PreserveSig] int PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CMINVOKE { public int cb, mask; public IntPtr hwnd, verb; [MarshalAs(UnmanagedType.LPStr)] public string par, dir; public int show, hot; public IntPtr icon; }
    [ComImport, Guid("000214e4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu
    {
        [PreserveSig] int QueryContextMenu(IntPtr m, uint at, uint first, uint last, uint f);
        [PreserveSig] int InvokeCommand(ref CMINVOKE i);
        [PreserveSig] int GetCommandString(IntPtr id, uint f, IntPtr r, IntPtr name, uint max);
    }
    [ComImport, Guid("bcfce0a0-ec17-11d0-8d10-00a0c90f2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu3
    {
        [PreserveSig] int QueryContextMenu(IntPtr m, uint at, uint first, uint last, uint f);
        [PreserveSig] int InvokeCommand(ref CMINVOKE i);
        [PreserveSig] int GetCommandString(IntPtr id, uint f, IntPtr r, IntPtr name, uint max);
        [PreserveSig] int HandleMenuMsg(uint m, IntPtr w, IntPtr l);
        [PreserveSig] int HandleMenuMsg2(uint m, IntPtr w, IntPtr l, out IntPtr r);
    }
    [ComImport, Guid("000214e6-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellFolder
    {
        [PreserveSig] int ParseDisplayName(IntPtr w, IntPtr bc, [MarshalAs(UnmanagedType.LPWStr)] string n, out uint eaten, out IntPtr pidl, ref uint a);
        [PreserveSig] int EnumObjects(IntPtr w, int f, out IntPtr e);
        [PreserveSig] int BindToObject(IntPtr pidl, IntPtr bc, [In] ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
        [PreserveSig] int BindToStorage(IntPtr pidl, IntPtr bc, [In] ref Guid iid, out IntPtr o);
        [PreserveSig] int CompareIDs(IntPtr l, IntPtr a, IntPtr b);
        [PreserveSig] int CreateViewObject(IntPtr w, [In] ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
        [PreserveSig] int GetAttributesOf(uint n, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IntPtr[] p, ref uint a);
        [PreserveSig] int GetUIObjectOf(IntPtr w, uint n, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] IntPtr[] p, [In] ref Guid iid, IntPtr r, [MarshalAs(UnmanagedType.Interface)] out object o);
        [PreserveSig] int GetDisplayNameOf(IntPtr pidl, uint f, IntPtr n);
        [PreserveSig] int SetNameOf(IntPtr w, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string n, uint f, out IntPtr o);
    }
}
