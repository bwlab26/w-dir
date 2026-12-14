// PC 전체 검색: 찾는 말 적용과 정렬(Hunter), 목록을 만들고 답하는 쪽(IndexHost), 창 쪽 연결(IndexClient)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace WDir
{
    public static class Hunter
    {
        static string Lit(Query.Term t) { return t.Wild == null ? t.Text : t.Text.Split('*', '?').OrderByDescending(x => x.Length).First(); }
        /// 맞는 것을 모두 세고, 정렬한 앞쪽 max 개를 돌려준다. 폴더가 먼저 온다.
        public static List<Entry> Find(IList<Volume> V, string text, bool hid, string key, bool asc, int max, out int total)
        {
            var q = new Query(text); total = 0; var outL = new List<Entry>(); if (q.Empty) return outL; var lits = q.Yes.Select(Lit).Where(x => x != "").Select(x => Encoding.UTF8.GetBytes(x.ToLowerInvariant())).OrderByDescending(x => x.Length).ToList();
            bool check = q.No.Count > 0 || q.Yes.Any(t => t.Wild != null), tree = !hid || q.No.Count > 0; int slices = Environment.ProcessorCount * 4; var keys = new List<ulong[]>(); var ids = new List<int[]>(); foreach (var v in V) v.Gate.EnterReadLock();
            try
            {
                for (int vi = 0; vi < V.Count; vi++)
                {
                    var v = V[vi]; int n = v.Count; var memo = new byte[v.First.Length]; var K = new ulong[slices][]; var I = new int[slices][];
                    Parallel.For(0, slices, s =>
                    {
                        int a = (int)((long)n * s / slices), b = (int)((long)n * (s + 1) / slices); var L = new List<int>(); if (lits.Count > 0) Finder.Scan(v, a, b, lits, int.MaxValue, L); else for (int i = a; i < b; i++) if ((v.Flag[i] & 2) == 0) L.Add(i);
                        var k = new List<ulong>(); var d = new List<int>(); foreach (int i in L) { if (!hid && (v.Flag[i] & 4) != 0 || v.Rec[i] < 24 && v.Rec[i] != 5 || v.Rec[i] == 5) continue; if (check) { string nm = v.Name(i); if (!q.Yes.All(t => t.In(nm)) || q.No.Any(t => t.In(nm))) continue; } if (tree && Bad(v, v.Parent[i], q, hid, memo, 0)) continue; k.Add(Key(v, i, key, asc)); d.Add(i); }
                        K[s] = k.ToArray(); I[s] = d.ToArray();
                    });
                    keys.Add(K.SelectMany(x => x).ToArray()); ids.Add(I.SelectMany(x => x).ToArray()); total += keys[vi].Length;
                }
                var ak = new ulong[total]; var ai = new long[total]; int o = 0; for (int vi = 0; vi < V.Count; vi++) for (int j = 0; j < ids[vi].Length; j++, o++) { ak[o] = keys[vi][j]; ai[o] = (long)vi << 32 | (uint)ids[vi][j]; }
                Array.Sort(ak, ai); var e0 = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                for (int j = 0; j < Math.Min(max, total); j++) { var v = V[(int)(ai[j] >> 32)]; int i = (int)ai[j]; string p = v.Path(i); if (p == null) continue; string dir = p.Substring(0, p.LastIndexOf('\\')); outL.Add(new Entry { Name = v.Name(i), Path = p, Rel = dir, Dir = (v.Flag[i] & 1) != 0, Hidden = (v.Flag[i] & 4) != 0, Size = (v.Flag[i] & 1) != 0 ? -1 : Math.Max(0, v.Size[i]), Time = e0.AddSeconds(v.Time[i]) }); }
            }
            finally { foreach (var v in V) v.Gate.ExitReadLock(); }
            var by = Entry.By(key, asc); outL.Sort(by); return outL;
        }
        /// 위 폴더 가운데 숨긴 것이나 제외하는 말이 든 것이 있나. 1 괜찮음, 2 걸림.
        static bool Bad(Volume v, int rec, Query q, bool hid, byte[] memo, int deep)
        {
            if (rec == 5 || rec < 0 || rec >= memo.Length || deep > 400) return false; byte m = memo[rec]; if (m != 0) return m == 2; int e = v.First[rec]; bool bad = false;
            if (e >= 0) { if (!hid && (v.Flag[e] & 4) != 0) bad = true; else if (q.No.Count > 0) { string n = v.Name(e); foreach (var t in q.No) if (t.In(n)) { bad = true; break; } } if (!bad) bad = Bad(v, v.Parent[e], q, hid, memo, deep + 1); } memo[rec] = (byte)(bad ? 2 : 1); return bad;
        }
        static ulong Key(Volume v, int i, string key, bool asc)
        {
            ulong k = 0; if (key == "t") k = v.Time[i]; else if (key == "s") k = (ulong)Math.Max(0, v.Size[i]); else { int a = v.Off[i], b = Math.Min(v.Off[i + 1], a + 8); for (int j = 0; j < 8; j++) { int c = a + j < b ? v.Names[a + j] : 0; if (c >= 65 && c <= 90) c += 32; k = k << 8 | (uint)c; } k >>= 1; }
            k &= 0x7fffffffffffffffUL; if (!asc) k ^= 0x7fffffffffffffffUL; return (v.Flag[i] & 1) != 0 ? k : k | 0x8000000000000000UL;
        }
    }

    /// 파일 이름 목록을 만들고, 이어진 창의 물음에 답한다. 찾기 말고 다른 일은 하지 않는다.
    /// 윈도우 서비스로 돌거나(일반 권한), 관리자로 켠 W-Dir가 직접 띄운다.
    public static class IndexHost
    {
        public static int Proto = 1;   // 주고받는 방식이 바뀌면 올린다. 서비스가 옛것이면 창이 업데이트하자고 한다.
        public static readonly List<Volume> Vols = new List<Volume>(); static readonly List<string> skip = new List<string>(); static readonly Dictionary<string, string> fail = new Dictionary<string, string>(); static volatile bool ready; static int live; static long left; static int dirty, used;   // 쓰고 난 자리가 있나, 마지막으로 쓴 때

        [StructLayout(LayoutKind.Sequential)] struct Sec { public int Len; public IntPtr Sd; public int Inherit; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafePipeHandle CreateNamedPipe(string n, uint open, uint mode, uint max, uint o, uint i, uint t, ref Sec s);
        /// 첫 파이프는 같은 이름이 이미 있으면 실패하게 만든다. 다른 프로그램이 먼저 만들어 두고 허용 범위를 넓히지 못한다.
        static NamedPipeServerStream Make(string name, byte[] sd, bool first)
        {
            var g = GCHandle.Alloc(sd, GCHandleType.Pinned); try { var s = new Sec { Len = Marshal.SizeOf(typeof(Sec)), Sd = g.AddrOfPinnedObject() }; var h = CreateNamedPipe(@"\\.\pipe\" + name, 3u | (first ? 0x80000u : 0), 8 /* 다른 PC에서 오는 연결 거절 */, 8, 1 << 16, 1 << 16, 0, ref s); if (h.IsInvalid) throw new System.ComponentModel.Win32Exception(); return new NamedPipeServerStream(PipeDirection.InOut, false, false, h); } finally { g.Free(); }
        }
        /// 이어진 창이 없는 채로 idle 밀리초가 지나면 done 을 부르고 끝낸다. once 면 이어졌던 창이 닫히자마자 끝낸다.
        public static void Listen(string name, IEnumerable<SecurityIdentifier> who, int idle, bool once, Action done)
        {
            var sec = new PipeSecurity(); using (var me = WindowsIdentity.GetCurrent()) sec.AddAccessRule(new PipeAccessRule(me.User, PipeAccessRights.FullControl, AccessControlType.Allow)); foreach (var w in who) sec.AddAccessRule(new PipeAccessRule(w, PipeAccessRights.ReadWrite, AccessControlType.Allow)); sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            var sd = sec.GetSecurityDescriptorBinaryForm(); bool ever = false; left = Environment.TickCount; var p = Make(name, sd, true); new Thread(Watch) { IsBackground = true }.Start();
            new Thread(() => { for (; ; ) { Thread.Sleep(500); if (Volatile.Read(ref live) == 0) Slim(); if (Volatile.Read(ref live) == 0 && (once && ever || unchecked(Environment.TickCount - (int)Interlocked.Read(ref left)) > idle)) { done(); return; } } }) { IsBackground = true }.Start();
            for (; ; )
            {
                var q = p; try { q.WaitForConnection(); } catch (IOException) { q.Dispose(); q = null; }
                if (q != null) { Interlocked.Increment(ref live); ever = true; new Thread(() => { try { Serve(q); } catch { } finally { try { q.Dispose(); } catch { } Interlocked.Exchange(ref left, Environment.TickCount); Interlocked.Decrement(ref live); } }) { IsBackground = true }.Start(); }
                for (p = null; p == null;) try { p = Make(name, sd, false); } catch (System.ComponentModel.Win32Exception) { Thread.Sleep(200); }   // 동시에 여덟까지
            }
        }
        static void Soon() { Volatile.Write(ref used, Environment.TickCount); Volatile.Write(ref dirty, 1); }
        /// 목록을 만들거나 찾느라 쓴 자리를 윈도우에 돌려준다. 조금 쉴 때만 한다.
        /// 물음을 기다리는 동안에는 작은 버퍼가 고정되어 그 앞의 빈자리를 돌려주지 못하므로, 답한 바로 뒤에 부른다.
        static void Slim() { if (Volatile.Read(ref dirty) == 0 || unchecked(Environment.TickCount - Volatile.Read(ref used)) < 3000) return; Volatile.Write(ref dirty, 0); GC.Collect(); GC.WaitForPendingFinalizers(); /* 끝난 스레드가 붙들고 있던 것은 두 번째에 풀린다 */ System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(2, GCCollectionMode.Forced, true, true); }
        /// 글 하나. 터무니없이 긴 것은 받지 않는다.
        static string Text(BinaryReader r) { int n = r.ReadInt32(); if (n < 0 || n > 4000) throw new InvalidDataException(); var b = r.ReadBytes(n); if (b.Length < n) throw new EndOfStreamException(); return Encoding.UTF8.GetString(b); }
        static void Serve(Stream p)
        {
            var r = new BinaryReader(p, Encoding.UTF8); var w = new BinaryWriter(new BufferedStream(p, 1 << 16), Encoding.UTF8);
            for (; ; )
            {
                byte c = r.ReadByte();
                if (c == 'H') w.Write(Proto);
                else if (c == 'S') { lock (Vols) { w.Write(ready); w.Write(Vols.Sum(v => (long)v.Live)); w.Write(string.Join(", ", skip)); w.Write(string.Join(", ", fail.Select(x => x.Key + " " + x.Value))); w.Write(Vols.Sum(v => (long)v.Count * 2 - v.Live)); } }
                else if (c == 'Q')
                {
                    string q = Text(r), key = Text(r); bool asc = r.ReadBoolean(), hid = r.ReadBoolean(); int max = Math.Max(0, Math.Min(r.ReadInt32(), 100000)), total; Volume[] V; lock (Vols) V = Vols.ToArray(); var L = Hunter.Find(V, q, hid, key, asc, max, out total); Soon();
                    w.Write(total); w.Write(L.Count); foreach (var e in L) { w.Write(e.Name); w.Write(e.Rel); w.Write(e.Dir); w.Write(e.Hidden); w.Write(e.Size); w.Write(e.Time.Ticks); }
                }
                else return;
                w.Flush(); if (c == 'S') Slim();
            }
        }
        /// 관리자로 켠 W-Dir가 띄웠을 때. 창이 닫히면 같이 끝난다.
        public static int Main(string pipe) { var end = new ManualResetEvent(false); new Thread(() => { try { Listen(pipe, new SecurityIdentifier[0], 20000, true, () => end.Set()); } catch { end.Set(); } }) { IsBackground = true }.Start(); end.WaitOne(); return 0; }

        /// 드라이브가 새로 꽂히거나 빠지는 것을 본다
        static void Watch()
        {
            for (bool first = true; ; first = false, Thread.Sleep(4000))
            {
                var now = new List<string>(); var no = new List<string>(); foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable || !d.IsReady) continue; (d.DriveFormat == "NTFS" ? now : no).Add(d.Name.TrimEnd('\\')); } catch { }
                List<string> add; lock (Vols) { skip.Clear(); skip.AddRange(no); Vols.RemoveAll(v => !now.Contains(v.Drive)); foreach (var k in fail.Keys.Where(x => !now.Contains(x)).ToList()) fail.Remove(k); add = now.Where(x => !fail.ContainsKey(x) && !Vols.Any(v => v.Drive == x)).ToList(); }
                foreach (var d in add) One(d); if (add.Count > 0) Soon(); if (first) ready = true;
            }
        }
        static void One(string d)
        {
            try { var v = Volume.Build(d, Math.Max(2, Environment.ProcessorCount / 2)); lock (Vols) { Vols.RemoveAll(x => x.Drive == d); Vols.Add(v); } new Thread(() => { if (v.UsnId != 0) Follow(v); else Glance(v); }) { IsBackground = true }.Start(); }
            catch (Exception e) { lock (Vols) { Vols.RemoveAll(x => x.Drive == d); fail[d] = e.Message; } }
        }
        /// 윈도우의 변경 기록이 꺼진 드라이브(외장 디스크에 흔하다). 기록을 켜면 디스크에 쓰게 되므로, 쓰는 양이 바뀌었을 때 목록을 다시 읽는다.
        static void Glance(Volume v)
        {
            try
            {
                string was = null; var t0 = DateTime.Now;
                for (; ; Thread.Sleep(3000))
                {
                    lock (Vols) if (!Vols.Contains(v)) return; var d = new byte[96]; int g; long id, next; using (var h = Native.Volume(v.Drive, 0)) { if (!Native.DeviceIoControl(h, 0x90064, null, 0, d, 96, out g, IntPtr.Zero)) throw new IOException(); Volume.JournalInfo(h, out id, out next); }
                    string now = Convert.ToBase64String(d); if (was == null) was = now; if (id == 0 && (now == was || (DateTime.Now - t0).TotalSeconds < 5 + v.Count / 100000)) continue; One(v.Drive); Soon(); return;
                }
            }
            catch { lock (Vols) Vols.Remove(v); }
        }
        /// 바뀐 것을 짧게 물어보고 바로 닫는다. 기다리는 채로 열어 두면 "하드웨어 안전하게 제거"가 막히고, 다 쓴 메모리도 윈도우에 돌아가지 않는다.
        static void Follow(Volume v)
        {
            var buf = new byte[1 << 16];
            try
            {
                for (; ; )
                {
                    Thread.Sleep(400); lock (Vols) if (!Vols.Contains(v)) return; int n; using (var h = Native.Volume(v.Drive, 0)) do n = v.Follow(h, buf, false); while (n > 0);
                    if (n < 0 || v.Count - v.Live > 400000 + v.Live / 4) { Thread.Sleep(1000); lock (Vols) if (!Vols.Contains(v)) return; One(v.Drive); Soon(); return; }   // 기록이 넘쳤거나 빈자리가 많으면 새로 만든다
                }
            }
            catch { lock (Vols) Vols.Remove(v); }   // 뽑힌 드라이브. 다시 보이면 Watch 가 새로 만든다.
        }
    }

    /// 창 쪽. 검색 서비스(일반 권한)나 직접 띄운 도우미(관리자)에게 묻고 답을 받는다.
    public sealed class IndexClient
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetNamedPipeServerProcessId(SafePipeHandle p, out uint id);
        public static readonly IndexClient I = new IndexClient(); NamedPipeClientStream pipe; BinaryReader r; BinaryWriter w; readonly object lk = new object(); volatile int run; public volatile string State = "off"; public string Note = "", Skip = "", Via = ""; public long Files, Stamp; public volatile bool Ready; public event Action Changed;
        void Tell() { var c = Changed; if (c != null) c(); }
        void Set(string s, string note) { State = s; Note = note; if (s != "on") Ready = false; Tell(); }
        /// 허용 창 없이 켤 수 있으면 켠다. 관리자도 아니고 서비스도 없으면 그대로 꺼진 채 둔다.
        public void Start() { if (State != "off") return; Set("wait", ""); int me = ++run; new Thread(() => Loop(me)) { IsBackground = true }.Start(); }
        /// 서비스를 설치하고 켠다. 윈도우의 허용 창이 뜬다.
        public void Install() { if (State != "off") return; Set("ask", ""); int me = ++run; new Thread(() => { string no = Svc.Elevate("--search-install " + Svc.Me); if (me != run) return; if (no != null) Set("off", no); else { State = "wait"; Loop(me); } }) { IsBackground = true }.Start(); }
        /// 서비스를 없앤다. 성공이면 null.
        public string Remove() { Stop(); string no = Svc.Elevate("--search-remove"); State = "off"; Note = ""; Start(); return no; }
        public void Stop() { run++; State = "off"; Ready = false; try { if (pipe != null) pipe.Dispose(); } catch { } }

        static Exception Over(string s) { return new InvalidOperationException(s); }   // 다시 해도 소용없는 까닭
        void Open(string name, int pid)
        {
            // 쓰기 권한만 청한다(GENERIC_WRITE 에는 파이프를 새로 만드는 권한이 들어 있어 거절된다). 상대가 우리를 흉내 내지 못하게 한다.
            var p = new NamedPipeClientStream(".", name, PipeAccessRights.ReadWrite, PipeOptions.None, TokenImpersonationLevel.Anonymous, HandleInheritability.None);
            try
            {
                p.Connect(8000); uint is_; if (!GetNamedPipeServerProcessId(p.SafePipeHandle, out is_) || is_ != pid) throw Over(Tr._("다른 프로그램이 검색 서비스인 척해서 연결을 끊었습니다."));
                lock (lk) { pipe = p; r = new BinaryReader(new BufferedStream(p, 1 << 16), Encoding.UTF8); w = new BinaryWriter(new BufferedStream(p, 1 << 12), Encoding.UTF8); w.Write((byte)'H'); w.Flush(); if (r.ReadInt32() != IndexHost.Proto) throw Over(Tr._("W-Dir가 바뀌어 검색 서비스도 한 번 업데이트해야 합니다.")); }
            }
            catch { p.Dispose(); throw; }
        }
        void Connect()
        {
            bool admin = Svc.Admin;
            if (Svc.Installed) try { Open(Svc.Pipe, Svc.Run()); Via = "service"; return; } catch (Exception e) { var x = e as System.ComponentModel.Win32Exception; if (!admin) { if (e is UnauthorizedAccessException || x != null && x.NativeErrorCode == 5) throw Over(Tr._("검색 서비스를 다른 사용자가 설치했습니다. 이 계정에서도 한 번 켜야 합니다.")); if (x != null && x.NativeErrorCode == 1058) throw Over(Tr._("검색 서비스가 사용 안 함으로 바뀌어 있습니다.")); throw; } }
            if (!admin) throw Over(""); string name = "W-Dir-" + Guid.NewGuid().ToString("N");
            using (var p = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--index " + name) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory })) Open(name, p.Id); Via = "helper";
        }
        void Loop(int me)
        {
            for (int bad = 0; me == run;)
            {
                var t0 = DateTime.Now; string why;
                try
                {
                    Connect(); if (me != run) { pipe.Dispose(); return; } Set("on", "");
                    while (me == run) { lock (lk) { w.Write((byte)'S'); w.Flush(); bool y = r.ReadBoolean(); Files = r.ReadInt64(); Skip = r.ReadString(); Note = r.ReadString(); Stamp = r.ReadInt64(); Ready = y; } if (me == run) Tell(); Thread.Sleep(Ready ? 700 : 300); }
                    return;
                }
                catch (InvalidOperationException e) { if (me == run) Set("off", e.Message); return; }
                catch (Exception e) { try { if (pipe != null) pipe.Dispose(); } catch { } why = e is IOException ? Tr._("검색 서비스와 연결이 끊겼습니다.") : e.Message; }
                if (me != run) return; if ((DateTime.Now - t0).TotalSeconds > 60) bad = 0; if (++bad > 3) { Set("off", why); return; } Ready = false; Tell(); Thread.Sleep(400 * bad);   // 잠깐 끊긴 것이면 다시 잇는다
            }
        }
        void Put(string s) { var b = Encoding.UTF8.GetBytes(s); w.Write(b.Length); w.Write(b); }
        public List<Entry> Find(string q, bool hid, string key, bool asc, int max, out int total)
        {
            if (q.Length > 1000) q = q.Substring(0, 1000);
            lock (lk)
            {
                w.Write((byte)'Q'); Put(q); Put(key); w.Write(asc); w.Write(hid); w.Write(max); w.Flush(); total = r.ReadInt32(); int n = r.ReadInt32(); var L = new List<Entry>(n);
                for (int i = 0; i < n; i++) { var e = new Entry { Name = r.ReadString(), Rel = r.ReadString(), Dir = r.ReadBoolean(), Hidden = r.ReadBoolean(), Size = r.ReadInt64(), Time = new DateTime(r.ReadInt64(), DateTimeKind.Utc).ToLocalTime() }; e.Path = e.Rel + "\\" + e.Name; L.Add(e); } return L;
            }
        }
    }
}
