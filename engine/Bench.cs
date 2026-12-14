// 우리 엔진과 Everything 을 같은 PC, 같은 검색어로 재는 시험 프로그램
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using WDir;

static class Bench
{
    static readonly string[] Q = { "a", "정산", "report", "dll", "setup.exe", "index js", "zzqqxx", "한글", ".pdf", "2026" };
    static double Ms(Action a) { var s = Stopwatch.StartNew(); a(); return s.Elapsed.TotalMilliseconds; }
    static double Mid(int n, Action a) { var L = new List<double>(); a(); for (int i = 0; i < n; i++) L.Add(Ms(a)); L.Sort(); return L[n / 2]; }
    static void Main(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try { if (a[0] == "ours") Ours(a[1].Split(','), a[2]); else if (a[0] == "ev") Ev(a[1], a[2]); } catch (Exception e) { Console.WriteLine("중단: " + e); Environment.Exit(1); }
    }
    static string Db(string dir, string d) { return Path.Combine(dir, "ours_" + d[0] + ".db"); }
    static double Mem() { var p = Process.GetCurrentProcess(); p.Refresh(); return p.PrivateMemorySize64 / 1048576.0; }
    static void Ours(string[] drives, string dir)
    {
        var V = new Volume[drives.Length];
        if (!File.Exists(Db(dir, drives[0])))
        {
            double t = Ms(() => { for (int i = 0; i < V.Length; i++) { int k = i; double x = Ms(() => V[k] = Volume.Build(drives[k], 8)); Console.WriteLine("목록 만들기 {0} {1:N0}개 {2:N0} ms (못 읽은 레코드 {3})", V[k].Drive, V[k].Count, x, V[k].Bad); } }); Console.WriteLine("목록 만들기 합계 {0:N0} ms", t);
            double sv = Ms(() => { foreach (var v in V) v.Save(Db(dir, v.Drive)); }); Console.WriteLine("저장 {0:N0} ms", sv);
        }
        else
        {
            double ld = Ms(() => { for (int i = 0; i < V.Length; i++) V[i] = Volume.Load(Db(dir, drives[i])); }); long bytes = 0; foreach (var d in drives) bytes += new FileInfo(Db(dir, d)).Length;
            double cu = Ms(() => { foreach (var v in V) using (var h = Native.Volume(v.Drive, 0)) { var b = new byte[1 << 20]; long was; do { was = v.UsnNext; if (v.Follow(h, b, false) < 0) { Console.WriteLine("따라잡기 실패"); break; } } while (v.UsnNext != was); } });
            Console.WriteLine("다시 켤 때 불러오기 {0:N0} ms + 그동안 바뀐 것 따라잡기 {1:N0} ms (저장 파일 {2:N0} MB)", ld, cu, bytes / 1048576.0); Console.WriteLine("메모리 {0:N0} MB", Mem());
        }
        int all = 0; foreach (var v in V) all += v.Live; Console.WriteLine("전체 {0:N0}개", all); var H = new List<Finder.Hit>();
        foreach (var q in Q) { int n = 0; double m = Mid(15, () => { n = Finder.Find(V, q, 100, H); foreach (var x in H) V[x.Vol].Path(x.Item); }); Console.WriteLine("찾기 [{0}] {1:N0}개 {2:N2} ms", q, n, m); }
        // 변경 따라가기: 파일을 만들고 검색에 나올 때까지
        bool stop = false; foreach (var v0 in V) { var v = v0; new Thread(() => { using (var h = Native.Volume(v.Drive, 0)) { var b = new byte[1 << 16]; while (!stop) if (v.Follow(h, b, true) < 0) { Console.WriteLine("따라가기 실패 " + v.Drive); break; } } }) { IsBackground = true }.Start(); }
        Thread.Sleep(1500); var L = new List<double>();
        for (int i = 0; i < 20; i++)
        {
            string n = "wdirtest" + Guid.NewGuid().ToString("N"), p = Path.Combine(dir, n + ".tmp"), n2 = n.Replace("wdirtest", "wdirname"); var s = Stopwatch.StartNew(); File.WriteAllText(p, "x"); while (Finder.Find(V, n, 1, H) == 0 && s.ElapsedMilliseconds < 5000) { } L.Add(s.Elapsed.TotalMilliseconds);
            if (i > 0) { File.Delete(p); Thread.Sleep(30); continue; }
            Console.WriteLine("찾은 주소 맞음: " + (H.Count > 0 && string.Equals(V[H[0].Vol].Path(H[0].Item), p, StringComparison.OrdinalIgnoreCase))); string p2 = p.Replace(n, n2); File.Move(p, p2); Thread.Sleep(200);
            Console.WriteLine("이름 바꾸기 반영: {0} {1}", Finder.Find(V, n, 1, H) == 0, Finder.Find(V, n2, 1, H) == 1); File.Delete(p2); Thread.Sleep(200); Console.WriteLine("지우기 반영: " + (Finder.Find(V, n2, 1, H) == 0));
        }
        L.Sort(); Console.WriteLine("새 파일이 검색에 나오기까지 중앙 {0:N1} ms, 최대 {1:N1} ms", L[L.Count / 2], L[L.Count - 1]); stop = true;
        // 무작위 항목의 주소가 실제로 있는지, 크기가 맞는지
        var rnd = new Random(7); int ok = 0, no = 0, sz = 0, bad = 0, shut = 0, old = 0; for (int i = 0; i < 2000; i++) { var v = V[i % V.Length]; int e = rnd.Next(v.Count); if ((v.Flag[e] & 2) != 0) continue; string p = v.Path(e); if (p == null) { no++; continue; } int[] f = new int[9]; if (!GetFileAttributesEx(@"\\?\" + p, 0, f)) { int why = Marshal.GetLastWin32Error(); if (why == 5 || why == 32) shut++; else no++; continue; } ok++; if ((f[0] & 16) == 0) { if (((long)(uint)f[7] << 32 | (uint)f[8]) == v.Size[e]) sz++; else { bad++; long ft = (long)(uint)f[6] << 32 | (uint)f[5]; if (ft < File.GetLastWriteTimeUtc(Db(dir, drives[0])).ToFileTimeUtc()) old++; } } }
        Console.WriteLine("무작위 확인: 실제로 있음 {0}, 없음 {1} / 크기 맞음 {2}, 다름 {3} / 권한 없어 확인 못 함 {4} / 크기 다른 것 중 목록을 만든 뒤 안 바뀐 파일 {5}", ok, no, sz, bad, shut, old); Environment.Exit(0);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetFileAttributesEx(string n, int level, int[] data);
    /* ---- Everything: 시험용 창의 검색 칸에 글자를 넣고 아래 상태 줄의 개수가 바뀔 때까지를 잰다 ---- */
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint p);
    [DllImport("kernel32.dll")] static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr a, IntPtr n, uint t, uint p);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr a, byte[] b, IntPtr n, out IntPtr got);
    static IntPtr bar, box, far, proc; static readonly byte[] one = new byte[200];
    static string Bar() { SendMessage(bar, 0x40d, IntPtr.Zero, far); IntPtr g; ReadProcessMemory(proc, far, one, (IntPtr)200, out g); string t = Encoding.Unicode.GetString(one); int z = t.IndexOf('\0'); return z < 0 ? t : t.Substring(0, z); }
    static IntPtr Deep(IntPtr p, string c) { IntPtr x = IntPtr.Zero; while ((x = FindWindowEx(p, x, null, null)) != IntPtr.Zero) { var n = new StringBuilder(64); GetClassName(x, n, 64); if (n.ToString() == c) return x; var y = Deep(x, c); if (y != IntPtr.Zero) return y; } return IntPtr.Zero; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    static double Type(string q, string was, out string now) { var s = Stopwatch.StartNew(); SendMessage(box, 0xc, IntPtr.Zero, q); while ((now = Bar()) == was && s.ElapsedMilliseconds < 5000) { } return s.Elapsed.TotalMilliseconds; }
    static void Ev(string exe, string dir)
    {
        string inst = "wdirtest", ini = Path.Combine(dir, "ev.ini"), db = Path.Combine(dir, "ev.db"); bool fresh = !File.Exists(db);
        var sw = Stopwatch.StartNew(); var P = Process.Start(new ProcessStartInfo(exe, "-instance " + inst + " -config \"" + ini + "\" -db \"" + db + "\"") { UseShellExecute = false }); IntPtr win = IntPtr.Zero; string t = "";
        try
        {
            while (sw.Elapsed.TotalSeconds < 120 && !P.HasExited)
            {
                if (win == IntPtr.Zero) { win = FindWindow("EVERYTHING_(" + inst + ")", null); if (win != IntPtr.Zero) { bar = Deep(win, "msctls_statusbar32"); box = Deep(win, "Edit"); if (bar == IntPtr.Zero || box == IntPtr.Zero) { win = IntPtr.Zero; continue; } uint pid; GetWindowThreadProcessId(win, out pid); proc = OpenProcess(0x38, false, pid); far = VirtualAllocEx(proc, IntPtr.Zero, (IntPtr)4096, 0x3000, 4); } }
                else { t = Bar(); var d = new StringBuilder(); foreach (char c in t) if (char.IsDigit(c)) d.Append(c); if (d.Length >= 7 && d.Length < 10 && t.EndsWith("개")) break; } Thread.Sleep(2);
            }
            Console.WriteLine((fresh ? "목록 만들기 " : "다시 켤 때 창이 뜨고 준비되기까지 ") + "{0:N0} ms, 상태 줄 [{1}]", sw.Elapsed.TotalMilliseconds, t); Thread.Sleep(3000); P.Refresh(); Console.WriteLine("메모리 {0:N0} MB", P.PrivateMemorySize64 / 1048576.0); string all = Bar(), now;
            foreach (var q in Q) { var L = new List<double>(); string res = ""; for (int i = 0; i < 12; i++) { L.Add(Type(q, all, out res)); Thread.Sleep(30); Type("", res, out now); Thread.Sleep(60); } L.Sort(); Console.WriteLine("찾기 [{0}] {1} {2:N2} ms", q, res, L[6]); }
            var M = new List<double>(); for (int i = 0; i < 15; i++) { string n = "wdirtest" + Guid.NewGuid().ToString("N"), p = Path.Combine(dir, n + ".tmp"); Type(n, Bar(), out now); Thread.Sleep(100); string zero = Bar(); var s = Stopwatch.StartNew(); File.WriteAllText(p, "x"); while (Bar() == zero && s.ElapsedMilliseconds < 5000) { } M.Add(s.Elapsed.TotalMilliseconds); if (i == 0) Console.WriteLine("  없을 때 [{0}] 생긴 뒤 [{1}]", zero, Bar()); File.Delete(p); Thread.Sleep(50); }
            M.Sort(); Console.WriteLine("새 파일이 검색에 나오기까지 중앙 {0:N1} ms, 최대 {1:N1} ms", M[M.Count / 2], M[M.Count - 1]);
        }
        finally { if (!P.HasExited) { Process.Start(new ProcessStartInfo(exe, "-instance " + inst + " -exit") { UseShellExecute = false }).WaitForExit(5000); if (!P.WaitForExit(20000)) P.Kill(); } Console.WriteLine("시험용 Everything 종료: " + P.WaitForExit(3000)); }
    }
}
