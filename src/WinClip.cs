// 윈도우 클립보드 기록(Win+V)과 최근 문서. W-Dir 를 켜기 전에 복사하거나 열어 본 것도 보이게 한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace WDir
{
    public static class WinClip
    {
        /// 최근 것부터 글(string)과 그림(byte[], png 등)을 준다. 기록이 꺼져 있거나 못 읽으면 빈 목록. 창 스레드가 아닌 곳에서 부른다.
        public static List<object> Read(int max, out string why)
        {
            var L = new List<object>(); why = null;
            try
            {
                if (!Windows.ApplicationModel.DataTransfer.Clipboard.IsHistoryEnabled()) { why = "꺼짐"; return L; }
                var r = Wait(Windows.ApplicationModel.DataTransfer.Clipboard.GetHistoryItemsAsync());
                if (r.Status != Windows.ApplicationModel.DataTransfer.ClipboardHistoryItemsResultStatus.Success) { why = r.Status.ToString(); return L; }
                foreach (var it in r.Items.Take(max))
                    try
                    {
                        var c = it.Content;
                        if (c.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Bitmap))
                        {
                            var s = Wait(Wait(c.GetBitmapAsync()).OpenReadAsync()); var d = new Windows.Storage.Streams.DataReader(s.GetInputStreamAt(0)); uint n = Wait(d.LoadAsync((uint)s.Size)); var bytes = new byte[n]; d.ReadBytes(bytes); L.Add(bytes);
                        }
                        else if (c.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text)) L.Add(Wait(c.GetTextAsync()));
                    }
                    catch { }
            }
            catch (Exception e) { why = e.GetBaseException().Message; }
            return L;
        }
        /// 윈도우 런타임의 비동기 일을 끝날 때까지 기다린다(5초까지)
        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            var end = DateTime.Now.AddSeconds(5); while (op.Status == Windows.Foundation.AsyncStatus.Started) { if (DateTime.Now > end) { op.Cancel(); throw new TimeoutException(); } System.Threading.Thread.Sleep(5); }
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new InvalidOperationException(op.Status.ToString()); return op.GetResults();
        }
    }

    public static class RecentDocs
    {
        /// 한글·MS 오피스·글 문서
        public static readonly HashSet<string> Ext = new HashSet<string>(new[] { ".txt", ".hwp", ".hwpx", ".hwt", ".hml", ".cell", ".show", ".doc", ".docx", ".docm", ".rtf", ".xls", ".xlsx", ".xlsm", ".csv", ".ppt", ".pptx", ".pptm" }, StringComparer.OrdinalIgnoreCase);
        /// 최근 연 문서. 윈도우 최근 항목(설정이 켜져 있을 때), 프로그램별 점프 목록(한글·메모장 등), 오피스 최근 파일을 합쳐 최근 것부터. 없어진 파일은 뺀다. 창 스레드가 아닌 곳에서 부른다.
        /// W-Dir 에서 연 문서도 적어 둔다(윈도우 최근 항목이 꺼져 있어도 보이게)
        public static void Note(string p) { try { if (!Ext.Contains(Path.GetExtension(p)) || St.O == null) return; var L = St.O.opened; L.RemoveAll(x => x.EndsWith("|" + p, StringComparison.OrdinalIgnoreCase)); L.Insert(0, DateTime.Now.Ticks + "|" + p); if (L.Count > 100) L.RemoveRange(100, L.Count - 100); St.O.recentOff.RemoveAll(x => St.Eq(x, p)); St.Save(); } catch { } }
        /// 이름을 바꾸면 W-Dir 기록도 따라간다
        public static void Moved(string p, string to) { try { var L = St.O.opened; for (int i = 0; i < L.Count; i++) if (L[i].EndsWith("|" + p, StringComparison.OrdinalIgnoreCase)) L[i] = L[i].Substring(0, L[i].Length - p.Length) + to; } catch { } }
        public static bool OnlyMine; // 시험용: 윈도우·오피스 기록은 읽지 않음
        public static List<Entry> Read(int max, List<string> mine)
        {
            var at = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); Action<string, DateTime> put = (p, t) => { if (string.IsNullOrEmpty(p) || !Ext.Contains(Path.GetExtension(p))) return; DateTime o; if (!at.TryGetValue(p, out o) || t > o) at[p] = t; };
            foreach (var x in mine ?? new List<string>()) { int i = x.IndexOf('|'); long k; if (i > 0 && long.TryParse(x.Substring(0, i), out k)) put(x.Substring(i + 1), new DateTime(k)); }
            string rec = OnlyMine ? "?" : Environment.GetFolderPath(Environment.SpecialFolder.Recent);
            try { object sh = null; foreach (var f in new DirectoryInfo(rec).GetFiles("*.lnk").OrderByDescending(x => x.LastWriteTime).Take(400)) { if (!Ext.Contains(Path.GetExtension(Path.GetFileNameWithoutExtension(f.Name)))) continue; try { if (sh == null) sh = Com.New("WScript.Shell"); put(Com.Get(Com.Call(sh, "CreateShortcut", f.FullName), "TargetPath") as string, f.LastWriteTime); } catch { } } } catch { }
            try { foreach (var f in new DirectoryInfo(Path.Combine(rec, "AutomaticDestinations")).GetFiles("*.automaticDestinations-ms")) try { foreach (var x in Jump(f.FullName)) put(x.Key, x.Value); } catch { } } catch { }
            if (!OnlyMine) try { foreach (var app in new[] { "Word", "Excel", "PowerPoint" }) using (var u = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Office\16.0\" + app + @"\User MRU")) if (u != null) foreach (var id in u.GetSubKeyNames()) using (var k = u.OpenSubKey(id + @"\File MRU")) if (k != null) foreach (var n in k.GetValueNames()) { var m = System.Text.RegularExpressions.Regex.Match(k.GetValue(n) as string ?? "", @"\[T([0-9A-Fa-f]+)\].*\*(.+)$"); if (m.Success) try { put(m.Groups[2].Value, DateTime.FromFileTime(Convert.ToInt64(m.Groups[1].Value, 16))); } catch { } } } catch { }
            var R = new List<Entry>(); foreach (var x in at.OrderByDescending(x => x.Value)) { if (R.Count >= max) break; try { if (!x.Key.Contains(":\\") && !x.Key.StartsWith("\\\\")) continue; var i = new FileInfo(x.Key); if (!i.Exists) continue; R.Add(new Entry { Name = i.Name, Path = i.FullName, Rel = i.DirectoryName, Size = i.Length, Time = x.Value }); } catch { } }
            return R;
        }
        [ComImport, Guid("0000000b-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IStorage { void CreateStream(); [PreserveSig] int OpenStream([MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr r1, uint mode, uint r2, out IStream st); }
        [DllImport("ole32.dll")] static extern int StgOpenStorageEx([MarshalAs(UnmanagedType.LPWStr)] string name, uint mode, int fmt, uint attrs, IntPtr opts, IntPtr sec, ref Guid riid, out IStorage stg);
        /// 점프 목록 파일의 DestList: 경로와 마지막으로 연 때. 쓰는 중인 파일이라 복사본을 연다.
        public static List<KeyValuePair<string, DateTime>> Jump(string file)
        {
            var R = new List<KeyValuePair<string, DateTime>>(); string tmp = Path.Combine(Path.GetTempPath(), "W-Dir 점프 " + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var a = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var b = File.Create(tmp)) a.CopyTo(b);
                var g = new Guid("0000000b-0000-0000-C000-000000000046"); IStorage st; if (StgOpenStorageEx(tmp, 0x10, 0, 0, IntPtr.Zero, IntPtr.Zero, ref g, out st) != 0) return R; IStream s;
                try { if (st.OpenStream("DestList", IntPtr.Zero, 0x10, 0, out s) != 0) return R; var m = new MemoryStream(); var buf = new byte[65536]; var got = Marshal.AllocHGlobal(4); try { while (true) { s.Read(buf, buf.Length, got); int n = Marshal.ReadInt32(got); if (n <= 0) break; m.Write(buf, 0, n); } } finally { Marshal.FreeHGlobal(got); Marshal.ReleaseComObject(s); } var d = m.ToArray();
                    int ver = BitConverter.ToInt32(d, 0), head = ver >= 3 ? 130 : 114, o = 32; while (o + head <= d.Length) { long ft = BitConverter.ToInt64(d, o + 100); int len = BitConverter.ToUInt16(d, o + head - 2); if (len <= 0 || o + head + len * 2 > d.Length) break; string p = System.Text.Encoding.Unicode.GetString(d, o + head, len * 2); try { R.Add(new KeyValuePair<string, DateTime>(p, DateTime.FromFileTime(ft))); } catch { } o += head + len * 2 + (ver >= 3 ? 4 : 0); } }
                finally { Marshal.ReleaseComObject(st); }
            }
            catch { }
            finally { try { File.Delete(tmp); } catch { } }
            return R;
        }
    }
}
