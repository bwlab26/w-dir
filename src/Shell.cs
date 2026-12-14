// 윈도우 셸: 아이콘, 파일 열기, 우클릭 메뉴, 설치된 프로그램
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WDir
{
    static class Icons
    {
        [StructLayout(LayoutKind.Sequential)] struct BI { public int size, w, h; public short planes, bits; public int comp, img, xp, yp, used, imp, c1; }
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint from, uint n, byte[] bits, ref BI i, uint use);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        static readonly ConcurrentDictionary<string, ImageSource> kept = new ConcurrentDictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        static readonly BlockingCollection<Action> jobs = new BlockingCollection<Action>(); static Thread worker;
        static void Queue(Action a) { if (worker == null) { worker = new Thread(() => { foreach (var j in jobs.GetConsumingEnumerable()) try { j(); } catch { } }) { IsBackground = true, Name = "아이콘" }; worker.SetApartmentState(ApartmentState.STA); worker.Start(); } jobs.Add(a); }
        static ImageSource Info(string p, uint attr, bool real)
        {
            var i = new Win.SHFILEINFO(); uint f = 0x100 | (T.Dpi > 1.1 ? 0u : 1u) | (real ? 0u : 0x10u); if (Win.SHGetFileInfo(p, attr, ref i, Marshal.SizeOf(i), f) == IntPtr.Zero || i.hIcon == IntPtr.Zero) return null;
            try { var s = Imaging.CreateBitmapSourceFromHIcon(i.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; } finally { Win.DestroyIcon(i.hIcon); }
        }
        /// 확장자 아이콘을 바로 주고, 파일마다 다른 것은 뒤에서 읽어 ready 를 부른다.
        public static ImageSource Of(string path, bool dir, Action ready)
        {
            string ext = dir ? "" : Path.GetExtension(path).ToLowerInvariant(); bool own = ext == ".exe" || ext == ".lnk" || ext == ".ico" || ext == ".url" || dir && path.Length <= 3; string key = dir ? "|폴더" : "|" + ext; ImageSource s;
            if (own && kept.TryGetValue(path, out s) && s != null) return s;
            if (!kept.TryGetValue(key, out s)) kept[key] = s = Info(dir ? "x" : "x" + ext, dir ? 0x10u : 0x80u, false);
            if (own && ready != null && kept.TryAdd(path, null)) Queue(() => { var r = Info(path, 0, true); if (r != null) { kept[path] = r; Application.Current.Dispatcher.BeginInvoke(ready); } });
            return s;
        }
        /// 프로그램의 진짜 아이콘(투명 배경 포함)
        /// want 가 거짓이 되면(그 줄이 이미 사라졌으면) 읽지 않고 건너뛴다.
        public static void App(App_ a, int px, Action<ImageSource> got, Func<bool> want = null)
        {
            string p = a.id != null ? @"shell:AppsFolder\" + a.id : a.p, key = px + "#" + p; ImageSource s; if (p == null) return; if (kept.TryGetValue(key, out s)) { got(s); return; }
            Queue(() => { ImageSource had; if (kept.TryGetValue(key, out had)) { Application.Current.Dispatcher.BeginInvoke(new Action(() => got(had))); return; } if (want != null && !want()) return; var r = Big(p, px); kept[key] = r; Application.Current.Dispatcher.BeginInvoke(new Action(() => got(r))); });
        }
        /* ---- 큰 보기의 그림: 사진·문서는 미리 보기, 그 밖은 큰 아이콘 ---- */
        static readonly Dictionary<string, ImageSource> thumbs = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase); static readonly HashSet<string> tpend = new HashSet<string>(StringComparer.OrdinalIgnoreCase); static readonly Stack<Action> tjobs = new Stack<Action>(); static readonly object tl = new object(); static readonly AutoResetEvent tgo = new AutoResetEvent(false); static long tbytes; static Thread tw;
        /// 있으면 바로 주고, 없으면 null 을 주고 뒤에서 읽은 뒤 ready 를 부른다. 최근에 부탁한 것부터 읽고, 그새 안 보이게 된 것(want 가 거짓)은 건너뛴다.
        public static ImageSource Thumb(string path, DateTime t, int px, Func<string, bool> want, Action ready, out bool has)
        {
            string key = px + "#" + t.Ticks + "#" + path; ImageSource s;
            lock (tl)
            {
                if (thumbs.TryGetValue(key, out s)) { has = true; return s; } has = false; if (!tpend.Add(key)) return null;
                tjobs.Push(() => { bool go = want(path); BitmapSource r = null; if (go) try { r = Big(path, px, 0); } catch { } lock (tl) { tpend.Remove(key); if (go) { if (tbytes > 160L << 20) { thumbs.Clear(); tbytes = 0; } thumbs[key] = r; if (r != null) tbytes += (long)r.PixelWidth * r.PixelHeight * 4; } } Application.Current.Dispatcher.BeginInvoke(ready); });
            }
            if (tw == null) { tw = new Thread(() => { while (true) { Action j = null; lock (tl) if (tjobs.Count > 0) j = tjobs.Pop(); if (j == null) { tgo.WaitOne(); continue; } try { j(); } catch { } } }) { IsBackground = true, Name = Tr._("미리 보기") }; tw.SetApartmentState(ApartmentState.STA); tw.Start(); }
            tgo.Set(); return null;
        }
        static readonly ConcurrentDictionary<string, string> types = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// 탐색기의 "유형"(예: PDF 문서)
        public static string Type(string path, bool dir)
        {
            if (dir) return Tr._("파일 폴더"); string ext = Path.GetExtension(path);
            return types.GetOrAdd(ext, x => { var i = new Win.SHFILEINFO(); Win.SHGetFileInfo("x" + x, 0x80, ref i, Marshal.SizeOf(i), 0x410); return !string.IsNullOrWhiteSpace(i.type) ? i.type.Trim() : x == "" ? Tr._("파일") : x.TrimStart('.').ToUpperInvariant() + Tr._(" 파일"); });
        }
        /// flags 4 는 아이콘만, 0 은 미리 보기가 있으면 미리 보기
        public static BitmapSource Big(string parse, int px, int flags = 4)
        {
            var g = typeof(IShellItem).GUID; object o; try { Win.SHCreateItemFromParsingName(parse, IntPtr.Zero, ref g, out o); } catch { return null; }
            IntPtr h; if (((IShellItemImageFactory)o).GetImage(new Win.SIZE { W = px, H = px }, flags, out h) != 0) return null; var dc = GetDC(IntPtr.Zero);
            try
            {
                var bi = new BI { size = 40 }; GetDIBits(dc, h, 0, 0, null, ref bi, 0); int w = bi.w, H = Math.Abs(bi.h); if (w <= 0 || H <= 0) return null; bi = new BI { size = 40, w = w, h = -H, planes = 1, bits = 32 }; var d = new byte[w * H * 4]; GetDIBits(dc, h, 0, (uint)H, d, ref bi, 0);
                bool alpha = false; for (int i = 3; i < d.Length && !alpha; i += 4) alpha = d[i] != 0; var b = BitmapSource.Create(w, H, 96, 96, alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, d, w * 4); b.Freeze(); return b;
            }
            finally { ReleaseDC(IntPtr.Zero, dc); Win.DeleteObject(h); }
        }
    }

    static class Com
    {
        public static object New(string prog) { return Activator.CreateInstance(Type.GetTypeFromProgID(prog)); }
        public static object Call(object o, string m, params object[] a) { return o.GetType().InvokeMember(m, BindingFlags.InvokeMethod, null, o, a); }
        public static object Get(object o, string m, params object[] a) { return o.GetType().InvokeMember(m, BindingFlags.GetProperty, null, o, a); }
        public static void Set(object o, string m, object v) { o.GetType().InvokeMember(m, BindingFlags.SetProperty, null, o, new[] { v }); }
    }

    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationActivationManager
    {
        [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string args, int o, out uint pid);
        [PreserveSig] int ActivateForFile([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string verb, out uint pid);
    }

    static class Sh
    {
        [DllImport("shell32.dll")] static extern int SHCreateShellItemArrayFromShellItem(IShellItem i, [In] ref Guid iid, out IntPtr o);
        /// 시험할 때는 실제로 열지 않고 무엇을 열려 했는지만 남긴다
        public static List<string> Fake;
        static void Go(string f, string args) { if (Fake != null) { Fake.Add((f + " " + args).Trim()); return; } string d = null; try { d = Path.GetDirectoryName(f); } catch { } Process.Start(new ProcessStartInfo(f, args) { UseShellExecute = true, WorkingDirectory = d ?? "" }); }
        public static void Open(string p) { RecentDocs.Note(p); Go(p, ""); }
        public static string Quote(string p) { return p.IndexOf(' ') >= 0 || p == "" ? "\"" + p + "\"" : p; }
        static string Join(IList<string> f) { return string.Join(" ", f.Select(x => "\"" + x + "\"")); }

        public static void Start(App_ a, IList<string> files)
        {
            if (a.id == null) { Go(a.p, files == null ? a.args ?? "" : Join(files)); return; }
            if (files == null || files.Count == 0) { Go("explorer.exe", @"shell:AppsFolder\" + a.id); return; }
            string exe = Target(a.id); if (exe != null) { Go(exe, Join(files)); return; } if (Fake != null) { Fake.Add(a.id + " " + Join(files)); return; }
            var m = (IApplicationActivationManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45ba127d-10a8-46ea-8ab7-56ea9078943c")));
            foreach (var f in files)
            {
                var g = new Guid("b63ea76d-1f85-456f-a19c-48159efa858b"); IntPtr arr; uint pid; Marshal.ThrowExceptionForHR(SHCreateShellItemArrayFromShellItem(Win.Item(f), ref g, out arr));
                try { if (m.ActivateForFile(a.id, arr, null, out pid) < 0) throw new IOException(a.n + Tr._("은(는) 이 파일을 받아 열지 못합니다.")); } finally { Marshal.Release(arr); }
            }
        }
        static string Target(string id)
        {
            try { var i = Com.Call(Com.Call(Com.New("Shell.Application"), "NameSpace", "shell:AppsFolder"), "ParseName", id); string t = i == null ? null : Com.Call(i, "ExtendedProperty", "System.Link.TargetParsingPath") as string; return t != null && File.Exists(t) ? t : null; } catch { return null; }
        }
        static List<App_> all; static readonly object lk = new object();
        /// 설치된 프로그램(시작 메뉴의 "모든 앱"). STA 스레드에서 부를 것.
        public static List<App_> Installed()
        {
            lock (lk)
            {
                if (all != null) return all; var L = new List<App_>(); try
                {
                    var items = Com.Call(Com.Call(Com.New("Shell.Application"), "NameSpace", "shell:AppsFolder"), "Items"); int n = (int)Com.Get(items, "Count");
                    for (int i = 0; i < n; i++) { var it = Com.Call(items, "Item", i); string nm = (string)Com.Get(it, "Name"), id = (string)Com.Get(it, "Path"); if (!string.IsNullOrEmpty(nm) && !id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) L.Add(new App_ { n = nm, id = id }); }
                }
                catch { }
                L.Sort((a, b) => string.Compare(a.n, b.n, StringComparison.CurrentCultureIgnoreCase)); return all = L;
            }
        }
        public static void WithInstalled(Action<List<App_>> a)
        {
            if (all != null) { a(all); return; } var t = new Thread(() => { var L = Installed(); Application.Current.Dispatcher.BeginInvoke(new Action(() => a(L))); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        public static string Shortcut(string target, string dir)
        {
            string p = Path.Combine(dir, Ops.Free(dir, St.Base(target).Replace(":", "") + Tr._(" - 바로 가기.lnk"))); var l = Com.Call(Com.New("WScript.Shell"), "CreateShortcut", p); Com.Set(l, "TargetPath", target); Com.Set(l, "WorkingDirectory", Path.GetDirectoryName(target) ?? ""); Com.Call(l, "Save"); return p;
        }
        /// 윈도우 탐색기의 우클릭 메뉴. 같은 폴더의 것들만 받고, 아니면 거짓.
        /// top: 맨 위에 붙일 W-Dir 항목. mine: W-Dir가 대신 할 동사(delete, rename, copy, cut, open 등)를 받아 처리했으면 참.
        /// probe: 있으면 띄우지 않고 "글|동사" 로 항목만 적는다(시험).
        public static bool Menu(IntPtr w, IList<string> paths, int x, int y, IList<KeyValuePair<string, Action>> top = null, Func<string, bool> mine = null, List<string> probe = null)
        {
            if (paths.Count == 0) return false; string d0 = Path.GetDirectoryName(paths[0]) ?? ""; if (paths.Any(p => !St.Eq(Path.GetDirectoryName(p) ?? "", d0))) return false;
            var ids = new List<IntPtr>(); var kids = new List<IntPtr>(); IShellFolder f = null;
            try
            {
                foreach (var p in paths) { IntPtr id, last; uint o; if (Win.SHParseDisplayName(p, IntPtr.Zero, out id, 0, out o) != 0) continue; ids.Add(id); var g = typeof(IShellFolder).GUID; object fo; if (Win.SHBindToParent(id, ref g, out fo, out last) != 0) continue; if (f == null) f = (IShellFolder)fo; kids.Add(last); }
                if (f == null || kids.Count != paths.Count) return false; var gm = typeof(IContextMenu).GUID; object mo; if (f.GetUIObjectOf(w, (uint)kids.Count, kids.ToArray(), ref gm, IntPtr.Zero, out mo) != 0) return false;
                return Show(w, (IContextMenu)mo, 0x4 | 0x10, x, y, top, mine, probe); /* CMF_EXPLORE | CMF_CANRENAME */
            }
            finally { foreach (var i in ids) Win.CoTaskMemFree(i); }
        }
        /// 폴더 빈 곳의 윈도우 메뉴(새로 만들기, 붙여넣기 등). 폴더 자체의 메뉴가 아니다.
        public static bool Back(IntPtr w, string dir, int x, int y, Func<string, bool> mine = null, List<string> probe = null)
        {
            IntPtr id = IntPtr.Zero, last; uint o;
            try
            {
                if (Win.SHParseDisplayName(dir, IntPtr.Zero, out id, 0, out o) != 0) return false; var g = typeof(IShellFolder).GUID; object po; if (Win.SHBindToParent(id, ref g, out po, out last) != 0) return false;
                object fo; if (((IShellFolder)po).BindToObject(last, IntPtr.Zero, ref g, out fo) != 0) return false; var gm = typeof(IContextMenu).GUID; object mo; if (((IShellFolder)fo).CreateViewObject(w, ref gm, out mo) != 0 || mo == null) return false;
                return Show(w, (IContextMenu)mo, 0x4, x, y, null, mine, probe);
            }
            finally { if (id != IntPtr.Zero) Win.CoTaskMemFree(id); }
        }
        static bool Show(IntPtr w, IContextMenu cm, uint flags, int x, int y, IList<KeyValuePair<string, Action>> top, Func<string, bool> mine, List<string> probe)
        {
            var m3 = cm as IContextMenu3; var m = Win.CreatePopupMenu(); Action after = null;
            try
            {
                uint at = 0; if (top != null && top.Count > 0) { for (int i = 0; i < top.Count; i++) Win.AppendMenu(m, 0, (IntPtr)(0x7001 + i), top[i].Key); Win.AppendMenu(m, 0x800, IntPtr.Zero, null); at = (uint)top.Count + 1; }
                bool sh = System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.LeftShift) || System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.RightShift);
                if (cm.QueryContextMenu(m, at, 1, 0x7000, flags | (sh ? 0x100u : 0)) < 0) return false; /* (Shift면) CMF_EXTENDEDVERBS */
                if (probe != null) { int n = Win.GetMenuItemCount(m); for (int i = 0; i < n; i++) { var sb = new System.Text.StringBuilder(260); Win.GetMenuString(m, (uint)i, sb, 260, 0x400); uint id = Win.GetMenuItemID(m, i); probe.Add(sb.ToString().Replace("&", "") + "|" + (id >= 1 && id < 0x7000 ? Verb(cm, id - 1) : "")); } return true; }
                var src = HwndSource.FromHwnd(w); HwndSourceHook hook = (IntPtr h, int msg, IntPtr a, IntPtr b, ref bool done) => { if (m3 != null && (msg == 0x117 || msg == 0x2b || msg == 0x2c || msg == 0x120)) { IntPtr r; if (m3.HandleMenuMsg2((uint)msg, a, b, out r) == 0) { done = true; return r; } } return IntPtr.Zero; };
                int c; src.AddHook(hook); try { c = Win.TrackPopupMenuEx(m, 0x100 | 0x2, x, y, w, IntPtr.Zero); } finally { src.RemoveHook(hook); }
                if (c >= 0x7001 && top != null && c - 0x7001 < top.Count) after = top[c - 0x7001].Value;
                else if (c > 0) { string verb = Verb(cm, (uint)(c - 1)); if (mine == null || !mine(verb)) { var v = new CMINVOKE { cb = Marshal.SizeOf(typeof(CMINVOKE)), hwnd = w, verb = (IntPtr)(c - 1), show = 1 }; cm.InvokeCommand(ref v); } }
            }
            finally { Win.DestroyMenu(m); }
            if (after != null) after(); return true;
        }
        static string Verb(IContextMenu cm, uint id) { var b = Marshal.AllocHGlobal(1024); try { Marshal.WriteInt16(b, 0); return cm.GetCommandString((IntPtr)id, 4, IntPtr.Zero, b, 500) == 0 ? (Marshal.PtrToStringUni(b) ?? "") : ""; } catch { return ""; } finally { Marshal.FreeHGlobal(b); } }
    }
}
