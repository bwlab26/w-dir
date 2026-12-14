// 상태와 저장. 칸 배치 나무는 시안의 even/dock/cutLeaf/rects 와 같은 규칙이다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;

namespace WDir
{
    /// 배치 나무. k 가 없으면 칸 하나(id).
    public class Nd
    {
        public string d; public List<Nd> k; public List<double> w; public int id;
        public static Nd Leaf(int id) { return new Nd { id = id }; }
        public static Nd Wrap(string d, List<Nd> k, List<double> w = null) { return k.Count == 1 ? k[0] : new Nd { d = d, k = k, w = w ?? k.Select(_ => 1.0).ToList() }; }
        public static Nd Even(IList<int> a)
        {
            Func<IEnumerable<int>, Nd> R = x => Wrap("x", x.Select(Leaf).ToList()); int n = a.Count; if (n < 3) return R(a); if (n == 9) return Wrap("y", new List<Nd> { R(a.Take(3)), R(a.Skip(3).Take(3)), R(a.Skip(6)) });
            if (n % 2 == 1) { int h = (n + 1) / 2; return Wrap("x", new List<Nd> { Leaf(a[0]), Wrap("y", new List<Nd> { R(a.Skip(1).Take(h - 1)), R(a.Skip(h)) }) }, new List<double> { 1, h - 1 }); }
            return Wrap("y", new List<Nd> { R(a.Take(n / 2)), R(a.Skip(n / 2)) });
        }
        public IEnumerable<int> Leaves() { return k == null ? new[] { id } : k.SelectMany(x => x.Leaves()); }
        public Nd Map(Func<int, int> f) { return k == null ? Leaf(f(id)) : new Nd { d = d, w = w.ToList(), k = k.Select(x => x.Map(f)).ToList() }; }
        public Nd Cut(int x) { if (k == null) return id == x ? null : this; var K = new List<Nd>(); var W = new List<double>(); for (int i = 0; i < k.Count; i++) { var c = k[i].Cut(x); if (c != null) { K.Add(c); W.Add(w[i]); } } return K.Count == 0 ? null : Wrap(d, K, W); }
        public static Nd Dock(Nd t, int at, int nu, string side)
        {
            string D = side == "left" || side == "right" ? "x" : "y"; bool pre = side == "left" || side == "top"; if (t.k == null) return t.id != at ? t : Wrap(D, pre ? new List<Nd> { Leaf(nu), t } : new List<Nd> { t, Leaf(nu) });
            int i = t.k.FindIndex(c => c.k == null && c.id == at); if (i >= 0 && t.d == D) { double h = t.w[i] / 2; t.w[i] = h; t.k.Insert(pre ? i : i + 1, Leaf(nu)); t.w.Insert(i, h); } else t.k = t.k.Select(c => Dock(c, at, nu, side)).ToList(); return t;
        }
        int Span(string x) { return k == null ? 1 : d == x ? k.Sum(c => c.Span(x)) : k.Max(c => c.Span(x)); }
        /// 칸 크기만 처음대로
        public Nd Level() { return k == null ? this : new Nd { d = d, k = k.Select(c => c.Level()).ToList(), w = k.Select(c => (double)c.Span(d)).ToList() }; }
        public sealed class Grip { public Nd T; public int I; public Rect R; public double Span; }
        public void Rects(Rect r, int big, Dictionary<int, Rect> R, List<Grip> G)
        {
            if (k == null) { R[id] = r; return; } var W = big != 0 ? k.Select(c => c.Leaves().Contains(big) ? 2.1 : 1).ToList() : w; double S = W.Sum(), o = 0; bool x = d == "x";
            for (int i = 0; i < k.Count; i++)
            {
                double q = W[i] / S; if (i > 0 && G != null) G.Add(new Grip { T = this, I = i, R = x ? new Rect(r.X + o * r.Width, r.Y, 0, r.Height) : new Rect(r.X, r.Y + o * r.Height, r.Width, 0), Span = x ? r.Width : r.Height });
                k[i].Rects(x ? new Rect(r.X + o * r.Width, r.Y, q * r.Width, r.Height) : new Rect(r.X, r.Y + o * r.Height, r.Width, q * r.Height), big, R, G); o += q;
            }
        }
    }

    public class Pane
    {
        public int id; public List<string> tabs = new List<string>(); public int t; public string key = "n", view = "det"; public bool asc = true; // view: 보기 방식(Vw.All)
        [ScriptIgnore] public List<string> Hist = new List<string>(); [ScriptIgnore] public string Q = "";
        [ScriptIgnore] public string At { get { return tabs[Math.Max(0, Math.Min(t, tabs.Count - 1))]; } set { t = Math.Max(0, Math.Min(t, tabs.Count - 1)); tabs[t] = value; } }
        public static Pane New(string p) { return new Pane { id = St.Id(), tabs = new List<string> { p } }; }
    }
    public class Board
    {
        public string name; public List<Pane> panes = new List<Pane>(); public int on; public Nd tree; public bool own; public string pn;
        [ScriptIgnore] public Pane A { get { return panes[Math.Max(0, Math.Min(on, panes.Count - 1))]; } }
        public Nd Tree() { var ids = panes.Select(p => p.id).ToList(); if (tree == null || !new HashSet<int>(tree.Leaves()).SetEquals(ids)) tree = Nd.Even(ids); return tree; }
        public Dictionary<int, Rect> Rects(int big = 0, List<Nd.Grip> G = null) { var R = new Dictionary<int, Rect>(); Tree().Rects(new Rect(0, 0, 1, 1), big, R, G); return R; }
        /// 번호는 화면 자리 순서로 다시 매긴다
        public void Renum(int id) { var R = Rects(); panes = panes.OrderBy(p => Math.Round(R[p.id].Y * 100)).ThenBy(p => Math.Round(R[p.id].X * 100)).ToList(); on = Math.Max(0, panes.FindIndex(p => p.id == id)); }
    }
    public class Scr { public string n, p, a = ""; }
    public class App_ { public string n, p, id, args; }          // p 는 exe·lnk 주소, id 는 윈도우 앱 목록의 이름표
    public class PrePane { public List<string> tabs; public int t; public string key, view; public bool asc; }
    public class Preset { public string name, lay; public bool own, ext, hid; public int on; public Nd tree; public List<PrePane> panes; }
    public class InItem { public int id; public string p; public DateTime at; }
    public class Opt
    {
        public Dictionary<string, string> keys = new Dictionary<string, string>(); // 바꾼 단축키만
        public string lang = ""; /* 화면 언어: "" 윈도우 따라, ko, en */ public string side = "new"; public List<string> opened = new List<string>(), recentOff = new List<string>(); public long recentFrom; // 왼쪽 아래: 새 파일/최근 문서, W-Dir 에서 연 문서("시각|경로")
        public string py, ps, lay = "grid", clips = "seq"; public bool ext = true, hid, tabs, findSub = true; /* findSub: 칸 찾기에서 하위 폴더까지 */ public double cut = 55;
        public List<Scr> scripts = new List<Scr>(); public List<App_> apps; public List<string> dirs; public List<Board> boards = new List<Board>(); public int bi; public List<Preset> pres = new List<Preset>();
        public Dictionary<string, long> use = new Dictionary<string, long>(); public List<InItem> inbox = new List<InItem>(); public Dictionary<string, long> seen = new Dictionary<string, long>(); public double[] win; public bool max;
    }

    /// 프로그램 전체가 함께 쓰는 상태
    public static class St
    {
        public static Opt O = new Opt(); public static string Home, BadFile; static int uid; public static bool NoSave;
        public static int Id() { return ++uid; }
        public static Board B { get { O.bi = Math.Max(0, Math.Min(O.bi, O.boards.Count - 1)); return O.boards[O.bi]; } }
        public static bool Strip { get { return O.lay == "strip"; } }
        static string FileAt { get { return Path.Combine(Home, "데이터", "설정.json"); } }
        public static string Tmp { get { return Path.Combine(Home, "임시"); } }
        static readonly JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = 1 << 28 };

        public static string Downloads { get { return Win.Known("374de290-123f-4565-9164-39c4925e467b"); } }
        public static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        public static string Docs { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } }
        public static string Pics { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); } }

        public static void Load(string home)
        {
            Home = home; Directory.CreateDirectory(Path.Combine(home, "데이터"));
            try { if (File.Exists(FileAt)) O = J.Deserialize<Opt>(File.ReadAllText(FileAt, Encoding.UTF8)) ?? new Opt(); Fill(); }
            catch
            {   /* 못 읽거나 빈 값 때문에 채우다 죽으면: 떼어 두고, 저장할 때 남긴 .이전 것, 그것도 안 되면 처음 설정(codex 검토 15) */
                BadFile = FileAt + ".못 읽음_" + DateTime.Now.ToString("MMdd_HHmmss"); try { File.Copy(FileAt, BadFile); } catch { }
                try { O = J.Deserialize<Opt>(File.ReadAllText(FileAt + ".이전", Encoding.UTF8)) ?? new Opt(); Fill(); } catch { O = new Opt(); Fill(); }
            }
        }
        public static void Fill()
        {
            foreach (var f in typeof(Opt).GetFields()) { var t = f.FieldType; if (!t.IsGenericType) continue; var v = f.GetValue(O); if (v == null) { if (f.Name != "apps" && f.Name != "dirs") f.SetValue(O, Activator.CreateInstance(t)); continue; } /* apps·dirs 는 비어 있으면 처음 값을 채운다 */ var il = v as System.Collections.IList; if (il != null) for (int i = il.Count - 1; i >= 0; i--) if (il[i] == null) il.RemoveAt(i); } /* 빈 목록·빈 항목(null) 막기 */
            if (O.boards == null) O.boards = new List<Board>(); O.boards.RemoveAll(b => b.panes == null); foreach (var b in O.boards) b.panes.RemoveAll(p => p == null);
            foreach (var b in O.boards) { b.panes.RemoveAll(p => p.tabs == null || p.tabs.Count == 0); foreach (var p in b.panes) uid = Math.Max(uid, p.id); } O.boards.RemoveAll(b => b.panes.Count == 0);
            if (O.boards.Count == 0) { var b = new Board { name = Tr._("기본") }; foreach (var d in new[] { Downloads, Desktop, Docs, Pics }) if (d != null && Directory.Exists(d) && !b.panes.Any(p => p.At == d)) b.panes.Add(Pane.New(d)); if (b.panes.Count == 0) b.panes.Add(Pane.New(@"C:\")); O.boards.Add(b); }
            foreach (var i in O.inbox) if (i.at.Kind == DateTimeKind.Utc) i.at = i.at.ToLocalTime();   // 저장할 때 세계 표준시로 바뀐다
            if (O.dirs == null) { O.dirs = new List<string>(); if (Downloads != null) O.dirs.Add(Downloads); }
            if (string.IsNullOrEmpty(O.ps)) O.ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"); if (string.IsNullOrEmpty(O.py)) O.py = Scripts.FindPython() ?? "";
        }
        public static void Save()
        {
            if (NoSave) return;
            try { string f = FileAt, n = f + ".새것"; File.WriteAllText(n, J.Serialize(O), new UTF8Encoding(false)); if (File.Exists(f)) File.Replace(n, f, f + ".이전"); else File.Move(n, f); }
            catch (Exception e) { if (MainWindow.I != null) MainWindow.I.Toast(Tr._("설정을 저장하지 못했습니다: ") + e.Message); }
        }
        public static V Copy<V>(V v) { return J.Deserialize<V>(J.Serialize(v)); }
        public static string Json(object o) { return J.Serialize(o); }

        /// 없어진 폴더는 위 폴더로
        /// 화면에 보이는 경로. 설명서 사진을 찍을 때만 시험 폴더를 흔한 경로(예: C:\Users\User\Documents)로 바꿔 보인다.
        public static string FakeFrom, FakeTo;
        public static string Real(string p) { if (FakeFrom == null || string.IsNullOrEmpty(p) || !p.StartsWith(FakeTo, StringComparison.OrdinalIgnoreCase)) return p; return FakeFrom + p.Substring(FakeTo.Length); }
        public static string Show(string p) { if (FakeFrom == null || string.IsNullOrEmpty(p) || !p.StartsWith(FakeFrom, StringComparison.OrdinalIgnoreCase)) return p; return FakeTo + p.Substring(FakeFrom.Length); }
        /// 드라이브나 네트워크 공유가 있는지(끊긴 USB·네트워크면 거짓)
        public static bool RootThere(string p) { try { string r = Path.GetPathRoot(p); return string.IsNullOrEmpty(r) || Directory.Exists(r); } catch { return false; } }
        public static string Alive(string p) { string s = p; while (!string.IsNullOrEmpty(s) && !Directory.Exists(s)) s = Path.GetDirectoryName(s); return !string.IsNullOrEmpty(s) ? s : Directory.Exists(Desktop) ? Desktop : @"C:\"; }
        public static string Base(string p) { string n = Path.GetFileName(p.TrimEnd('\\')); return n == "" ? p.TrimEnd('\\') : n; }
        static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// 화면에 보일 폴더 이름. 다운로드, 바탕 화면, 드라이브는 윈도우가 부르는 이름으로.
        public static string Name(string p)
        {
            if (p == null) return ""; if (!(p.Length <= 3 || new[] { Downloads, Desktop, Docs, Pics }.Any(x => Eq(x, p)))) return Base(p); string n; if (names.TryGetValue(p, out n)) return n; var i = new Win.SHFILEINFO(); n = Win.SHGetFileInfo(p, 0, ref i, System.Runtime.InteropServices.Marshal.SizeOf(i), 0x200) != IntPtr.Zero && !string.IsNullOrEmpty(i.name) ? i.name : Base(p); return names[p] = n;
        }
        /// "보관으로", "업무로"
        public static string To(string n) { int c = n.Length > 0 ? n[n.Length - 1] - 0xac00 : -1; int j = c >= 0 && c < 11172 ? c % 28 : 0; return n + (j != 0 && j != 8 ? Tr._("으로") : Tr._("로")); }
        public static string Fmt(long b) { if (b < 0) return ""; if (b >= 1L << 30) return (b / (double)(1L << 30)).ToString("0.0") + " GB"; if (b >= 1 << 20) return (b / (double)(1 << 20)).ToString("0.0") + " MB"; return ((b + 1023) / 1024).ToString("#,0") + " KB"; }
        public static string Ago(DateTime t) { int m = (int)(DateTime.Now - t).TotalMinutes; return m < 1 ? Tr._("방금") : m < 60 ? m + Tr._("분 전") : m < 1440 ? m / 60 + Tr._("시간 전") : m / 1440 + Tr._("일 전"); }
        public static bool Eq(string a, string b) { return string.Equals(a == null ? null : a.TrimEnd('\\'), b == null ? null : b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
    }

    /// 목록 한 줄
    public sealed class Entry
    {
        public string Name, Path, Rel = ""; public bool Dir, Hidden; public long Size; public DateTime Time;
        public static Entry From(FileSystemInfo i, string rel)
        {
            var f = i as FileInfo; var e = new Entry { Name = i.Name, Path = i.FullName, Rel = rel, Dir = f == null, Size = -1 };
            try { e.Hidden = (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0; e.Time = i.LastWriteTime; if (f != null) e.Size = f.Length; } catch { } return e;
        }
        public string Show() { if (St.O.ext || Dir) return Name; string x = System.IO.Path.GetExtension(Name); return x.Length == 0 || x.Length == Name.Length ? Name : Name.Substring(0, Name.Length - x.Length); }
        public static Comparison<Entry> By(string key, bool asc)
        {
            int s = asc ? 1 : -1; return (a, b) => { if (a.Dir != b.Dir) return a.Dir ? -1 : 1; int c = key == "t" ? a.Time.CompareTo(b.Time) : key == "s" ? a.Size.CompareTo(b.Size) : 0; if (c == 0 && key != "n") return Win.StrCmpLogicalW(a.Name, b.Name); if (c == 0) c = Win.StrCmpLogicalW(a.Name, b.Name); if (c == 0) c = string.CompareOrdinal(a.Path, b.Path); return s * c; };
        }
        /// 폴더 하나의 목록. 못 읽으면 예외.
        public static List<Entry> List(string dir) { var L = new List<Entry>(); foreach (var i in new DirectoryInfo(dir).EnumerateFileSystemInfos()) { var e = From(i, ""); if (!e.Hidden || St.O.hid) L.Add(e); } return L; }
    }
}
