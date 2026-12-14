// 파일 작업과 되돌리기. 윈도우의 IFileOperation 을 써서 진행률 창, 권한 요청, 휴지통이 탐색기와 같게 동작한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace WDir
{
    /// 되돌릴 수 있는 일 하나. Undo 는 작업 스레드(STA)에서 불린다.
    public sealed class Step
    {
        public string Say; public Action Undo;                      // 파일 일
        public Action OnUi;                                         // 화면만 되돌리는 일(프리셋, 목록)
    }
    public sealed class Done
    {
        public List<KeyValuePair<string, string>> Moved = new List<KeyValuePair<string, string>>();   // 원래 → 새 자리
        public string Error; public bool Aborted;
        public List<string> Made { get { return Moved.ConvertAll(x => x.Value); } }
    }

    public static class Ops
    {
        public static readonly List<Step> Past = new List<Step>();
        public static void Remember(Step s) { lock (Past) { Past.Add(s); if (Past.Count > 50) Past.RemoveAt(0); } }
        public static IntPtr Owner;          // 진행률 창의 주인
        public static bool Quiet;            // 시험할 때 창을 띄우지 않는다

        /// W-Dir 가 만든 파일. 새 파일 상자에 띄우지 않는다.
        static readonly Dictionary<string, DateTime> own = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        public static void Own(string p) { lock (own) { own[p] = DateTime.UtcNow; if (own.Count > 5000) own.Clear(); } }
        public static bool IsOwn(string p) { lock (own) { DateTime t; return own.TryGetValue(p, out t) && (DateTime.UtcNow - t).TotalMinutes < 30; } }

        /// 파일 일은 모두 한 줄로 서서 STA 스레드에서 한다.
        static readonly object line = new object();
        public static void Run(Action a, Action<Exception> then)
        {
            var t = new Thread(() => { Exception x = null; lock (line) { try { a(); } catch (Exception e) { x = e; } } if (then != null) then(x); });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = false; t.Start();
        }

        public static string Free(string dir, string name)
        {
            string p = Path.Combine(dir, name); if (!There(p)) return name;
            bool d = Directory.Exists(p); string ext = d ? "" : Path.GetExtension(name), stem = ext.Length == name.Length ? name : name.Substring(0, name.Length - ext.Length); if (stem == name) ext = "";
            for (int i = 2; ; i++) { string n = stem + " (" + i + ")" + ext; if (!There(Path.Combine(dir, n))) return n; }
        }
        public static bool There(string p) { return File.Exists(p) || Directory.Exists(p); }
        public static bool SameDrive(string a, string b) { return string.Equals(Path.GetPathRoot(a), Path.GetPathRoot(b), StringComparison.OrdinalIgnoreCase); }
        public static bool Inside(string child, string parent) { return (child.TrimEnd('\\') + "\\").StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }
        public static string BadName(string n)
        {
            if (string.IsNullOrWhiteSpace(n)) return Tr._("이름을 적어 주세요."); if (n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return Tr._("이름에 \\ / : * ? \" < > | 는 쓸 수 없습니다.");
            if (n.EndsWith(".") || n.EndsWith(" ")) return Tr._("이름 끝에는 점이나 빈칸을 쓸 수 없습니다."); return null;
        }

        sealed class Sink : IFileOperationProgressSink
        {
            public List<KeyValuePair<string, string>> Got = new List<KeyValuePair<string, string>>(); public int Bad;
            static string P(IShellItem i) { IntPtr n; if (i == null || i.GetDisplayName(0x80058000, out n) != 0) return null; try { return Marshal.PtrToStringUni(n); } finally { Win.CoTaskMemFree(n); } }
            int Add(IShellItem i, int hr, IShellItem made) { try { if (hr < 0) Bad = hr; else Got.Add(new KeyValuePair<string, string>(P(i), P(made))); } catch { } return 0; }
            public int StartOperations() { return 0; } public int FinishOperations(int hr) { return 0; }
            public int PreRenameItem(uint f, IShellItem i, string n) { return 0; } public int PostRenameItem(uint f, IShellItem i, string n, int hr, IShellItem m) { return Add(i, hr, m); }
            public int PreMoveItem(uint f, IShellItem i, IShellItem t, string n) { return 0; } public int PostMoveItem(uint f, IShellItem i, IShellItem t, string n, int hr, IShellItem m) { return Add(i, hr, m); }
            public int PreCopyItem(uint f, IShellItem i, IShellItem t, string n) { return 0; } public int PostCopyItem(uint f, IShellItem i, IShellItem t, string n, int hr, IShellItem m) { return Add(i, hr, m); }
            public int PreDeleteItem(uint f, IShellItem i) { return 0; } public int PostDeleteItem(uint f, IShellItem i, int hr, IShellItem m) { return Add(i, hr, m); }
            public int PreNewItem(uint f, IShellItem t, string n) { return 0; } public int PostNewItem(uint f, IShellItem t, string n, string tn, uint a, int hr, IShellItem m) { return 0; }
            public int UpdateProgress(uint t, uint d) { return 0; } public int ResetTimer() { return 0; } public int PauseTimer() { return 0; } public int ResumeTimer() { return 0; }
        }

        /// 여러 건을 한 번에. kind: copy, move, delete. to 는 건마다 (원래, 대상 폴더, 새 이름).
        static Sink Perform(string kind, List<string[]> jobs, out bool aborted)
        {
            var op = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09"))); var sink = new Sink(); uint ck; aborted = false;
            try
            {
                // ALLOWUNDO | NOCONFIRMMKDIR | RENAMEONCOLLISION, 지울 때는 휴지통으로만(못 넣으면 윈도우가 먼저 묻는다)
                uint f = 0x40 | 0x200 | 0x8; if (kind == "delete") f = 0x40 | 0x10 | 0x4000 | 0x80000; if (Quiet) f |= 0x4 | 0x400 | (kind == "delete" ? 0u : 0x10u);
                op.SetOperationFlags(f); if (Owner != IntPtr.Zero && !Quiet) op.SetOwnerWindow(Owner); op.Advise(sink, out ck);
                foreach (var j in jobs)
                {
                    var i = Win.Item(j[0]);
                    if (kind == "copy") op.CopyItem(i, Win.Item(j[1]), j[2], null); else if (kind == "move") op.MoveItem(i, Win.Item(j[1]), j[2], null); else op.DeleteItem(i, null);
                }
                int hr = op.PerformOperations(); op.GetAnyOperationsAborted(out aborted); op.Unadvise(ck);
                if (hr < 0 && !aborted && sink.Got.Count == 0 && (uint)hr != 0x80270000) Marshal.ThrowExceptionForHR(hr); return sink;
            }
            finally { Marshal.ReleaseComObject(op); }
        }

        /// 복사나 이동. 같은 이름이 있으면 (2) 를 붙인다.
        public static Done Put(IList<string> paths, string to, bool move, bool remember)
        {
            var r = new Done(); var jobs = new List<string[]>(); var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in paths)
            {
                if (!There(p)) continue; string d = Path.GetDirectoryName(p); if (d == null) continue;
                if (Directory.Exists(p) && Inside(to, p)) { r.Error = Tr._("폴더를 자기 안으로 옮길 수 없습니다."); continue; }
                if (move && string.Equals(d.TrimEnd('\\'), to.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) { r.Error = Tr._("이미 그 폴더에 있습니다."); continue; }
                string n = Free(to, Path.GetFileName(p)), n0 = n; for (int i = 2; !taken.Add(n); i++) { string x = Directory.Exists(p) ? "" : Path.GetExtension(n0); n = Free(to, n0.Substring(0, n0.Length - x.Length) + " (" + i + ")" + x); }
                jobs.Add(new[] { p, to, n }); Own(Path.Combine(to, n));
            }
            if (jobs.Count == 0) return r; bool ab; var s = Perform(move ? "move" : "copy", jobs, out ab); r.Aborted = ab;
            foreach (var j in jobs) { string dst = Path.Combine(to, j[2]); if (There(dst) && (!move || !There(j[0]))) r.Moved.Add(new KeyValuePair<string, string>(j[0], dst)); }
            r.Error = r.Moved.Count == jobs.Count && s.Bad >= 0 && !ab ? r.Error : ab ? Tr._("중지했습니다.") : (move ? Tr.F("일부를 이동하지 못했습니다.", "Couldn't move some items.") : Tr.F("일부를 복사하지 못했습니다.", "Couldn't copy some items."));
            if (remember && r.Moved.Count > 0) { var L = r.Moved; Remember(new Step { Say = (move ? Tr._("이동") : Tr._("복사")) + Tr._("을 되돌렸습니다."), Undo = () => { if (move) Back(L); else Must(Trash(L.ConvertAll(x => x.Value), false)); } }); }
            return r;
        }
        /// 옮긴 것을 원래 자리로
        static void Back(List<KeyValuePair<string, string>> L)
        {
            var jobs = new List<string[]>();
            foreach (var m in L) { if (!There(m.Value)) continue; string d = Path.GetDirectoryName(m.Key); if (!Directory.Exists(d)) Directory.CreateDirectory(d); string n = Free(d, Path.GetFileName(m.Key)); Own(Path.Combine(d, n)); jobs.Add(new[] { m.Value, d, n }); }
            bool ab = false; if (jobs.Count > 0) Perform("move", jobs, out ab);
            int bad = 0; foreach (var m in L) if (There(m.Value) || !There(m.Key)) bad++; if (bad > 0) throw new IOException(ab ? Tr._("중지했습니다.") : bad + Tr._("개는 원래 자리로 옮기지 못했습니다."));
        }
        /// 되돌리기에 쓴 휴지통 보내기가 다 됐는지
        public static void Must(Done r) { if (r != null && r.Error != null) throw new IOException(r.Error); }

        /// 휴지통으로
        public static Done Trash(IList<string> paths, bool remember)
        {
            var r = new Done(); var jobs = new List<string[]>(); foreach (var p in paths) if (There(p)) jobs.Add(new[] { p }); if (jobs.Count == 0) return r;
            bool ab; var s = Perform("delete", jobs, out ab); r.Aborted = ab; foreach (var g in s.Got) if (g.Key != null && !There(g.Key)) r.Moved.Add(g);
            int left = 0; foreach (var j in jobs) if (There(j[0])) left++; if (left > 0) r.Error = ab ? Tr._("중지했습니다.") : left + Tr._("개를 지우지 못했습니다.");
            if (remember && r.Moved.Count > 0) { var L = r.Moved; var back = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Remember(new Step { Say = Tr._("휴지통에서 되돌렸습니다."), Undo = () => { int bad = 0; foreach (var m in L) { if (back.Contains(m.Key)) continue; if (Restore(m.Key, m.Value)) back.Add(m.Key); else bad++; } if (bad > 0) throw new IOException(bad + Tr._("개는 되살리지 못했습니다. 휴지통에 없거나 같은 이름이 이미 있습니다.")); } }); }
            return r;
        }
        /// 휴지통에 들어간 것을 원래 자리로. 윈도우의 "복원"을 부르고, 안 되면 직접 옮긴다.
        public static bool Restore(string orig, string bin)
        {
            if (string.IsNullOrEmpty(bin) || There(orig)) return false; Own(orig);
            try
            {
                var item = Win.Item(bin); var bh = new Guid("3981e225-f559-11d3-8e3a-00c04f6837d5"); var ci = typeof(IContextMenu).GUID; object o;
                if (item.BindToHandler(IntPtr.Zero, ref bh, ref ci, out o) == 0)
                {
                    var cm = (IContextMenu)o; var m = Win.CreatePopupMenu(); IntPtr verb = Marshal.StringToHGlobalAnsi("undelete");
                    try { cm.QueryContextMenu(m, 0, 1, 0x7fff, 0); var v = new CMINVOKE { cb = Marshal.SizeOf(typeof(CMINVOKE)), mask = 0x400, verb = verb, show = 1 }; cm.InvokeCommand(ref v); }
                    finally { Win.DestroyMenu(m); Marshal.FreeHGlobal(verb); }
                }
            }
            catch { }
            for (int i = 0; i < 20 && !There(orig); i++) { if (i == 5 && There(bin)) break; Thread.Sleep(30); }
            if (There(orig)) return true; if (!There(bin)) return false; string d = Path.GetDirectoryName(orig); Directory.CreateDirectory(d); if (Directory.Exists(bin)) Directory.Move(bin, orig); else File.Move(bin, orig); return There(orig);
        }

        /// 이름 바꾸기. 새 주소를 돌려준다.
        public static string Rename(string p, string name)
        {
            string bad = BadName(name); if (bad != null) throw new IOException(bad); string d = Path.GetDirectoryName(p), to = Path.Combine(d, name), from = Path.GetFileName(p); if (name == from) return p;
            bool caseOnly = string.Equals(name, from, StringComparison.OrdinalIgnoreCase); if (!caseOnly && There(to)) throw new IOException(Tr._("같은 이름이 이미 있습니다: ") + name);
            Swap(p, to, caseOnly); Remember(new Step { Say = Tr._("이름을 되돌렸습니다."), Undo = () => { if (There(to) && (caseOnly || !There(p))) Swap(to, p, caseOnly); } }); return to;
        }
        static void Swap(string a, string b, bool caseOnly)
        {
            Own(b);
            bool d = Directory.Exists(a); if (d && caseOnly) { string t = a + "~" + Guid.NewGuid().ToString("N").Substring(0, 6); Directory.Move(a, t); Directory.Move(t, b); }
            else if (d) Directory.Move(a, b); else File.Move(a, b);
        }
        public static string NewFolder(string dir)
        {
            string p = Path.Combine(dir, Free(dir, Tr._("새 폴더"))); Own(p); Directory.CreateDirectory(p); Made(p, Tr._("새 폴더를 되돌렸습니다.")); return p;
        }
        /// 새로 만든 것 하나. 되돌리면 휴지통으로 간다.
        public static void Made(string p, string say) { Remember(new Step { Say = say, Undo = () => Must(Trash(new[] { p }, false)) }); }
        public static string WriteText(string dir, string name, string text)
        {
            string p = Path.Combine(dir, Free(dir, name)); Own(p); using (var s = new FileStream(p, FileMode.CreateNew, FileAccess.Write)) using (var w = new StreamWriter(s, new System.Text.UTF8Encoding(true))) w.Write(text.Replace("\r\n", "\n").Replace("\n", "\r\n")); return p;
        }
    }
}
