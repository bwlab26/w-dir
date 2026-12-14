// W-Dir 파일 찾기 엔진. NTFS 파일 목록(MFT)을 통째로 읽어 메모리에 올리고, 변경 기록(USN)으로 따라간다.
// 디스크는 읽기만 한다. 관리자 권한이 필요하다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace WDir
{
    static class Native
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint mode, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] i, int il, byte[] o, int ol, out int got, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetFilePointerEx(SafeFileHandle h, long to, IntPtr now, int how);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern unsafe bool ReadFile(SafeFileHandle h, byte* b, int n, out int got, IntPtr ov);
        [DllImport("kernel32.dll")] public static extern IntPtr VirtualAlloc(IntPtr a, IntPtr n, uint t, uint p);
        [DllImport("kernel32.dll")] public static extern bool VirtualFree(IntPtr a, IntPtr n, uint t);
        public static SafeFileHandle Volume(string drive, uint flags)
        {
            var h = CreateFile(@"\\.\" + drive, 0x80000000, 7, IntPtr.Zero, 3, flags, IntPtr.Zero);
            if (h.IsInvalid) throw new IOException(drive + Tr._(" 열기 실패 ") + Marshal.GetLastWin32Error());
            return h;
        }
    }

    /// 드라이브 하나의 이름 목록. 이름은 UTF-8 한 덩어리로 붙여 둔다.
    public sealed unsafe class Volume
    {
        public string Drive; public int Count, Live, Bad;
        public byte[] Names; public int NamesLen;      // 이름들을 이어 붙인 것
        public int[] Off;                              // 항목 i 의 이름 시작(끝은 Off[i+1])
        public int[] Parent, Rec;                      // 부모 파일 번호, 자기 파일 번호
        public long[] Size; public uint[] Time;        // 크기, 수정한 때(1970년부터 초)
        public byte[] Flag;                            // 1 폴더, 2 지워짐, 4 숨김
        public int[] First;                            // 파일 번호 → 첫 항목, 없으면 -1
        Dictionary<int, List<int>> more = new Dictionary<int, List<int>>();   // 이름이 여러 개인 파일의 나머지 항목
        public long UsnId, UsnNext; int recSize = 1024, secSize = 512;
        public readonly ReaderWriterLockSlim Gate = new ReaderWriterLockSlim();
        const long EPOCH = 116444736000000000L;

        sealed class Part
        {
            public int N, B, Bad; public byte[] Names = new byte[1 << 16];
            public int[] Len = new int[2100], Parent = new int[2100], Rec = new int[2100]; public long[] Size = new long[2100]; public uint[] Time = new uint[2100]; public byte[] Flag = new byte[2100];
            public List<KeyValuePair<int, long>> Far;  // 크기가 확장 레코드에 적힌 파일
        }

        static List<long[]> Runs(byte* p, int max)
        {
            var L = new List<long[]>(); long lcn = 0; byte* e = p + max;
            while (p < e && *p != 0)
            {
                int a = *p & 15, b = *p >> 4; p++; if (a == 0 || a > 8 || b > 8 || p + a + b > e) throw new InvalidDataException(Tr._("실행 목록"));
                long n = 0, d = 0; for (int i = 0; i < a; i++) n |= (long)p[i] << (8 * i); p += a;
                for (int i = 0; i < b; i++) d |= (long)p[i] << (8 * i); if (b > 0 && b < 8 && (p[b - 1] & 0x80) != 0) d |= -1L << (8 * b); p += b;
                lcn += d; L.Add(new[] { b == 0 ? -1 : lcn, n });
            }
            return L;
        }
        static bool Fix(byte* r, int size, int sector)
        {
            if (*(uint*)r != 0x454c4946) return false; int u = *(ushort*)(r + 4), c = *(ushort*)(r + 6);
            if (c != size / sector + 1 || u + c * 2 > size) return false; ushort m = *(ushort*)(r + u);
            for (int i = 1; i < c; i++) { ushort* t = (ushort*)(r + i * sector - 2); if (*t != m) return false; *t = *(ushort*)(r + u + i * 2); }
            return true;
        }
        static void Read(SafeFileHandle h, long at, byte* b, int n)
        {
            int got; if (!Native.SetFilePointerEx(h, at, IntPtr.Zero, 0) || !Native.ReadFile(h, b, n, out got, IntPtr.Zero) || got != n) throw new IOException(Tr._("읽기 실패 ") + at);
        }
        public static bool JournalInfo(SafeFileHandle h, out long id, out long next)
        {
            var o = new byte[80]; int g; id = next = 0; if (!Native.DeviceIoControl(h, 0x900f4, null, 0, o, o.Length, out g, IntPtr.Zero)) return false;
            id = BitConverter.ToInt64(o, 0); next = BitConverter.ToInt64(o, 16); return true;
        }
        static void DataRuns(byte* r, List<long[]> map) { for (byte* a = r + *(ushort*)(r + 20); *(uint*)a != 0xffffffff; a += *(int*)(a + 4)) if (*(uint*)a == 0x80 && a[9] == 0) map.AddRange(Runs(a + *(ushort*)(a + 32), *(int*)(a + 4) - *(ushort*)(a + 32))); }

        public static Volume Build(string drive, int threads)
        {
            var v = new Volume { Drive = drive }; int cluster, record, sector; long mft, total; var map = new List<long[]>();
            using (var h = Native.Volume(drive, 0))
            {
                JournalInfo(h, out v.UsnId, out v.UsnNext);   // 읽기 전 자리를 기억해 두면 읽는 사이 바뀐 것도 놓치지 않는다
                var d = new byte[96]; int g; if (!Native.DeviceIoControl(h, 0x90064, null, 0, d, 96, out g, IntPtr.Zero)) throw new IOException(Tr._("NTFS 가 아님"));
                v.recSize = BitConverter.ToInt32(d, 48); v.secSize = BitConverter.ToInt32(d, 40); sector = BitConverter.ToInt32(d, 40); cluster = BitConverter.ToInt32(d, 44); record = BitConverter.ToInt32(d, 48); total = BitConverter.ToInt64(d, 56); mft = BitConverter.ToInt64(d, 64);
                var buf = new byte[Math.Max(cluster, record)];
                fixed (byte* r = buf)
                {
                    Read(h, mft * cluster, r, buf.Length); if (!Fix(r, record, sector)) throw new InvalidDataException(Tr._("첫 레코드"));
                    DataRuns(r, map); var refs = new List<int>();
                    for (byte* a = r + *(ushort*)(r + 20); *(uint*)a != 0xffffffff; a += *(int*)(a + 4))
                    {
                        if (*(uint*)a != 0x20) continue; byte[] lst;
                        if (a[8] == 0) { lst = new byte[*(int*)(a + 16)]; Marshal.Copy((IntPtr)(a + *(ushort*)(a + 20)), lst, 0, lst.Length); }
                        else { var rr = Runs(a + *(ushort*)(a + 32), *(int*)(a + 4) - *(ushort*)(a + 32)); lst = new byte[rr[0][1] * cluster]; fixed (byte* l = lst) Read(h, rr[0][0] * cluster, l, lst.Length); Array.Resize(ref lst, (int)*(long*)(a + 48)); }
                        for (int q = 0; q + 26 <= lst.Length;) { int n = BitConverter.ToUInt16(lst, q + 4); if (n == 0) break; int rf = BitConverter.ToInt32(lst, q + 16); if (BitConverter.ToUInt32(lst, q) == 0x80 && rf != 0 && !refs.Contains(rf)) refs.Add(rf); q += n; }
                    }
                    foreach (int rf in refs)
                    {
                        long want = (long)rf * record, at = 0, where = -1; foreach (var m in map) { long n = m[1] * cluster; if (want < at + n) { where = m[0] * cluster + want - at; break; } at += n; }
                        if (where < 0) throw new InvalidDataException(Tr._("확장 레코드")); long al = where / cluster * cluster; Read(h, al, r, buf.Length); byte* x = r + (where - al);
                        if (!Fix(x, record, sector)) throw new InvalidDataException(Tr._("확장 레코드")); DataRuns(x, map);
                    }
                }
            }
            // 2MB씩 나눠 여러 스레드가 읽고 바로 푼다
            const int STEP = 2 << 20; var jobs = new List<long[]>(); long pos = 0;
            foreach (var m in map) { long n = m[1] * cluster, b = m[0] * cluster; for (long o = 0; o < n && pos + o < total; o += STEP) jobs.Add(new[] { b + o, Math.Min(STEP, Math.Min(n - o, (total - pos - o + cluster - 1) / cluster * cluster)), pos + o }); pos += n; }
            var parts = new Part[jobs.Count]; int nextJob = -1; Exception fail = null; var ts = new Thread[threads];
            for (int t = 0; t < threads; t++)
            {
                ts[t] = new Thread(() =>
                {
                    IntPtr mem = Native.VirtualAlloc(IntPtr.Zero, (IntPtr)STEP, 0x3000, 4);
                    try { using (var h = Native.Volume(drive, 0x20000000)) for (int j; fail == null && (j = Interlocked.Increment(ref nextJob)) < jobs.Count;) { var J = jobs[j]; Read(h, J[0], (byte*)mem, (int)J[1]); parts[j] = Parse((byte*)mem, (int)J[1], (int)(J[2] / record), record, sector); } }
                    catch (Exception e) { fail = e; }
                    finally { Native.VirtualFree(mem, IntPtr.Zero, 0x8000); }
                }); ts[t].Start();
            }
            foreach (var t in ts) t.Join(); if (fail != null) throw fail;
            v.Merge(parts, (int)(total / record)); return v;
        }

        static Part Parse(byte* b, int len, int rec0, int record, int sector, bool loose = false)
        {
            var P = new Part();
            for (int k = 0; k + record <= len; k += record)
            {
                byte* r = b + k; if (*(uint*)r != 0x454c4946 || (*(ushort*)(r + 22) & 1) == 0) continue;
                if (!Fix(r, record, sector) && !loose) { P.Bad++; continue; }
                int rec = rec0 + k / record; long bas = *(long*)(r + 32) & 0xffffffffffffL; int own = bas != 0 ? (int)bas : rec; bool dir = (*(ushort*)(r + 22) & 2) != 0;
                long size = -1; uint time = 0; bool hid = false; int from = P.N; byte* a = r + *(ushort*)(r + 20), end = r + record;
                while (a + 16 <= end)
                {
                    uint type = *(uint*)a; if (type == 0xffffffff) break; int n = *(int*)(a + 4); if (n < 24 || a + n > end) { P.Bad++; break; }
                    if (type == 0x10 && a[8] == 0) { byte* c = a + *(ushort*)(a + 20); time = Sec(*(long*)(c + 8)); hid = (*(uint*)(c + 32) & 6) != 0; }
                    else if (type == 0x30 && a[8] == 0)
                    {
                        byte* f = a + *(ushort*)(a + 20); int c = f[64];
                        if (f + 66 + c * 2 <= a + n && f[65] != 2)   // 2 = 짧은(8.3) 이름
                        {
                            if (P.N == P.Len.Length) { int m = P.N * 2; Array.Resize(ref P.Len, m); Array.Resize(ref P.Parent, m); Array.Resize(ref P.Rec, m); Array.Resize(ref P.Size, m); Array.Resize(ref P.Time, m); Array.Resize(ref P.Flag, m); }
                            if (P.B + c * 3 + 1 > P.Names.Length) Array.Resize(ref P.Names, P.Names.Length * 2);
                            int w; fixed (byte* o = &P.Names[P.B]) w = Utf8((char*)(f + 66), c, o);
                            P.Len[P.N] = w; P.B += w; P.Parent[P.N] = (int)(*(long*)f & 0xffffffffffffL); P.Rec[P.N] = own; P.Flag[P.N] = (byte)((dir ? 1 : 0) | (hid ? 4 : 0)); P.N++;
                        }
                    }
                    else if (type == 0x80 && a[9] == 0) { if (a[8] == 0) size = *(uint*)(a + 16); else if (*(long*)(a + 16) == 0) size = *(long*)(a + 48); }
                    a += n;
                }
                for (int i = from; i < P.N; i++) { P.Size[i] = size; P.Time[i] = time; }
                if (bas != 0 && size >= 0) { if (P.Far == null) P.Far = new List<KeyValuePair<int, long>>(); P.Far.Add(new KeyValuePair<int, long>(own, size)); }
            }
            return P;
        }
        static uint Sec(long ft) { long s = (ft - EPOCH) / 10000000; return s < 0 ? 0 : s > uint.MaxValue ? uint.MaxValue : (uint)s; }
        static int Utf8(char* s, int n, byte* o)
        {
            byte* b = o;
            for (int i = 0; i < n; i++)
            {
                int c = s[i];
                if (c < 0x80) *b++ = (byte)c;
                else if (c < 0x800) { *b++ = (byte)(0xc0 | c >> 6); *b++ = (byte)(0x80 | c & 63); }
                else { *b++ = (byte)(0xe0 | c >> 12); *b++ = (byte)(0x80 | c >> 6 & 63); *b++ = (byte)(0x80 | c & 63); }
            }
            return (int)(b - o);
        }

        void Merge(Part[] P, int recs)
        {
            int n = 0, b = 0; var at = new int[P.Length]; var bt = new int[P.Length]; for (int i = 0; i < P.Length; i++) { at[i] = n; bt[i] = b; n += P[i].N; b += P[i].B; Bad += P[i].Bad; }
            Room(n, b, recs + recs / 16 + 20000);
            Parallel.For(0, P.Length, i =>
            {
                var p = P[i]; Buffer.BlockCopy(p.Names, 0, Names, bt[i], p.B); Array.Copy(p.Parent, 0, Parent, at[i], p.N); Array.Copy(p.Rec, 0, Rec, at[i], p.N); Array.Copy(p.Size, 0, Size, at[i], p.N); Array.Copy(p.Time, 0, Time, at[i], p.N); Array.Copy(p.Flag, 0, Flag, at[i], p.N);
                int o = bt[i]; for (int k = 0; k < p.N; k++) { Off[at[i] + k] = o; o += p.Len[k]; }
            });
            Off[n] = b; NamesLen = b; Count = Live = n; for (int i = n - 1; i >= 0; i--) First[Rec[i]] = i;
            foreach (var p in P) if (p.Far != null) foreach (var f in p.Far) { int e = First[f.Key]; if (e >= 0 && Size[e] < 0) Size[e] = f.Value; }
            Link(); foreach (var m in more) { int e = First[m.Key]; foreach (int i in m.Value) { if (Size[e] < 0) Size[e] = Size[i]; if (Time[e] == 0) Time[e] = Time[i]; } foreach (int i in m.Value) { Size[i] = Size[e]; Time[i] = Time[e]; Flag[i] |= (byte)(Flag[e] & 4); } }
        }
        void Link() { for (int i = 0; i < Count; i++) if ((Flag[i] & 2) == 0 && First[Rec[i]] != i) { List<int> L; if (!more.TryGetValue(Rec[i], out L)) more[Rec[i]] = L = new List<int>(1); L.Add(i); } }
        void Room(int n, int bytes, int recs)
        {
            int cap = n + Math.Max(20000, n / 16); Names = new byte[bytes + bytes / 16 + 1000000]; Off = new int[cap + 1]; Parent = new int[cap]; Rec = new int[cap]; Size = new long[cap]; Time = new uint[cap]; Flag = new byte[cap];
            First = new int[recs]; for (int i = 0; i < recs; i++) First[i] = -1;
        }

        public string Name(int i) { return Encoding.UTF8.GetString(Names, Off[i], Off[i + 1] - Off[i]); }
        public string Path(int i)
        {
            var s = new List<string> { Name(i) }; int p = Parent[i];
            for (int k = 0; k < 512 && p != 5; k++) { int e = p < First.Length ? First[p] : -1; if (e < 0) return null; s.Add(Name(e)); p = Parent[e]; }
            s.Add(Drive); s.Reverse(); return string.Join("\\", s);
        }

        /* ---- 변경 따라가기 ---- */
        void Add(int rec, int parent, byte* nm, int len, bool dir, uint time)
        {
            if (Count + 1 >= Off.Length - 1) { int m = Count + Count / 8 + 10000; Array.Resize(ref Off, m + 1); Array.Resize(ref Parent, m); Array.Resize(ref Rec, m); Array.Resize(ref Size, m); Array.Resize(ref Time, m); Array.Resize(ref Flag, m); }
            if (NamesLen + len > Names.Length) Array.Resize(ref Names, Names.Length + Names.Length / 8 + len);
            if (rec >= First.Length) { int o = First.Length; Array.Resize(ref First, rec + rec / 16 + 1000); for (int i = o; i < First.Length; i++) First[i] = -1; }
            Marshal.Copy((IntPtr)nm, Names, NamesLen, len); int e = Count; Off[e] = NamesLen; NamesLen += len; Off[e + 1] = NamesLen; Parent[e] = parent; Rec[e] = rec; Size[e] = dir ? -1 : 0; Time[e] = time; Flag[e] = (byte)(dir ? 1 : 0); First[rec] = e; Count++; Live++;
        }
        bool Match(int e, int parent, byte* nm, int len) { if (Parent[e] != parent || Off[e + 1] - Off[e] != len) return false; for (int i = 0; i < len; i++) if (Names[Off[e] + i] != nm[i]) return false; return true; }
        void Del(int rec, int parent, byte* nm, int len)
        {
            int e = rec < First.Length ? First[rec] : -1; if (e < 0) return;
            List<int> L; more.TryGetValue(rec, out L);
            if (Match(e, parent, nm, len)) { Flag[e] |= 2; Live--; if (L == null || L.Count == 0) First[rec] = -1; else { First[rec] = L[0]; L.RemoveAt(0); } return; }
            if (L != null) for (int k = 0; k < L.Count; k++) if (Match(L[k], parent, nm, len)) { Flag[L[k]] |= 2; Live--; L.RemoveAt(k); return; }
        }

        /// 파일 하나의 레코드를 다시 읽어 크기·시각을 맞춘다. links 면 이름들도 새로 넣는다(하드 링크가 늘거나 준 때).
        void Refresh(SafeFileHandle h, int rec, bool links)
        {
            var o = new byte[recSize + 64]; int g; if (!Native.DeviceIoControl(h, 0x90068, BitConverter.GetBytes((long)rec), 8, o, o.Length, out g, IntPtr.Zero) || g < 12 + 48 || (BitConverter.ToInt64(o, 0) & 0xffffffffffffL) != rec) return;
            Part P; fixed (byte* r = &o[12]) P = Parse(r, recSize, rec, recSize, secSize, true); if (P.N == 0) return; int e = rec < First.Length ? First[rec] : -1; List<int> L; more.TryGetValue(rec, out L); long size = P.Size[0];
            if (size < 0 && P.Far == null && e >= 0) size = Size[e];
            if (links) { if (e >= 0) { Flag[e] |= 2; Live--; } if (L != null) { foreach (int i in L) { Flag[i] |= 2; Live--; } more.Remove(rec); } if (rec < First.Length) First[rec] = -1; int at = 0; for (int i = 0; i < P.N; i++) { int was = First[rec]; fixed (byte* n = &P.Names[at]) Add(rec, P.Parent[i], n, P.Len[i], (P.Flag[i] & 1) != 0, P.Time[i]); Flag[Count - 1] |= (byte)(P.Flag[i] & 4); Size[Count - 1] = size; at += P.Len[i]; if (was >= 0) { if (!more.TryGetValue(rec, out L)) more[rec] = L = new List<int>(1); L.Add(was); } } return; }
            if (e < 0) return; Size[e] = size; Time[e] = P.Time[0]; if (L != null) foreach (int i in L) { Size[i] = size; Time[i] = P.Time[0]; }
        }

        /// 새 기록을 읽어 적용한다. wait 가 참이면 생길 때까지 기다린다. 돌려주는 값은 기록 수, -1 은 처음부터 다시 만들어야 함.
        public int Follow(SafeFileHandle h, byte[] buf, bool wait)
        {
            var q = new byte[40]; BitConverter.GetBytes(UsnNext).CopyTo(q, 0); BitConverter.GetBytes(0xffffffffu).CopyTo(q, 8); BitConverter.GetBytes(wait ? 1L : 0L).CopyTo(q, 24); BitConverter.GetBytes(UsnId).CopyTo(q, 32);
            int got, n = 0; byte* u = stackalloc byte[800]; if (!Native.DeviceIoControl(h, 0x900bb, q, 40, buf, buf.Length, out got, IntPtr.Zero)) return -1; if (got < 8) return 0;
            Gate.EnterWriteLock();
            try
            {
                fixed (byte* b = buf)
                {
                    UsnNext = *(long*)b;
                    for (int o = 8; o + 60 <= got;)
                    {
                        byte* r = b + o; int len = *(int*)r; if (len < 60) break; o += len; n++; if (*(ushort*)(r + 4) != 2) continue;
                        uint why = *(uint*)(r + 40); bool closed = (why & 0x80000000) != 0, dir = (*(uint*)(r + 52) & 16) != 0; uint time = Sec(*(long*)(r + 32));
                        int rec = (int)(*(long*)(r + 8) & 0xffffffffffffL), par = (int)(*(long*)(r + 16) & 0xffffffffffffL), c = *(ushort*)(r + 56) / 2; if (c > 255) continue;
                        int w = Utf8((char*)(r + *(ushort*)(r + 58)), c, u), e = rec < First.Length ? First[rec] : -1;
                        if (closed) { if ((why & 0x200) != 0) Del(rec, par, u, w); else if ((why & 0x10000) != 0) Refresh(h, rec, true); else if (e >= 0) { Time[e] = time; Flag[e] = (byte)(Flag[e] & ~4 | ((*(uint*)(r + 52) & 6) != 0 ? 4 : 0)); if (!dir && (why & 0x107) != 0) Refresh(h, rec, false); } }        // 0x200 지움, 0x10000 하드 링크
                        else if ((why & 0x1000) != 0) Del(rec, par, u, w);                                                    // 이름 바꾸기 전
                        else if ((why & 0x2100) != 0 && (e < 0 || !Match(e, par, u, w)))                                      // 새로 만듦, 바꾼 뒤 이름
                        { if (why == 0x100 && e >= 0) { Flag[e] |= 2; Live--; } Add(rec, par, u, w, dir, time); }
                    }
                }
            }
            finally { Gate.ExitWriteLock(); }
            return n;
        }

        /* ---- 저장과 불러오기 ---- */
        static void Out<T>(Stream s, T[] a, int n, int w) where T : struct
        {
            var t = new byte[1 << 20]; long L = (long)n * w; var g = GCHandle.Alloc(a, GCHandleType.Pinned);
            try { for (long o = 0; o < L;) { int k = (int)Math.Min(t.Length, L - o); Marshal.Copy((IntPtr)((long)g.AddrOfPinnedObject() + o), t, 0, k); s.Write(t, 0, k); o += k; } } finally { g.Free(); }
        }
        static void In<T>(Stream s, T[] a, int n, int w) where T : struct
        {
            var t = new byte[1 << 20]; long L = (long)n * w; var g = GCHandle.Alloc(a, GCHandleType.Pinned);
            try { for (long o = 0; o < L;) { int k = s.Read(t, 0, (int)Math.Min(t.Length, L - o)); if (k <= 0) throw new EndOfStreamException(); Marshal.Copy(t, 0, (IntPtr)((long)g.AddrOfPinnedObject() + o), k); o += k; } } finally { g.Free(); }
        }
        public void Save(string f)
        {
            using (var s = new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                var w = new BinaryWriter(s, Encoding.UTF8); w.Write(Drive); w.Write(Count); w.Write(Live); w.Write(NamesLen); w.Write(First.Length); w.Write(UsnId); w.Write(UsnNext); w.Flush();
                Out(s, Names, NamesLen, 1); Out(s, Off, Count + 1, 4); Out(s, Parent, Count, 4); Out(s, Rec, Count, 4); Out(s, Size, Count, 8); Out(s, Time, Count, 4); Out(s, Flag, Count, 1);
            }
        }
        public static Volume Load(string f)
        {
            using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            {
                var r = new BinaryReader(s, Encoding.UTF8); var v = new Volume { Drive = r.ReadString(), Count = r.ReadInt32(), Live = r.ReadInt32(), NamesLen = r.ReadInt32() }; int recs = r.ReadInt32(), n = v.Count; v.UsnId = r.ReadInt64(); v.UsnNext = r.ReadInt64(); v.Room(n, v.NamesLen, recs);
                In(s, v.Names, v.NamesLen, 1); In(s, v.Off, n + 1, 4); In(s, v.Parent, n, 4); In(s, v.Rec, n, 4); In(s, v.Size, n, 8); In(s, v.Time, n, 4); In(s, v.Flag, n, 1);
                for (int i = n - 1; i >= 0; i--) if ((v.Flag[i] & 2) == 0) v.First[v.Rec[i]] = i; v.Link(); return v;
            }
        }
    }

    /// 이름 찾기. 영문은 대소문자를 가리지 않는다.
    public static unsafe class Finder
    {
        static readonly byte[] LOW = new byte[256]; static Finder() { for (int i = 0; i < 256; i++) LOW[i] = (byte)(i >= 65 && i <= 90 ? i + 32 : i); }
        // 흔히 나오는 글자일수록 큰 값. 가장 드문 글자를 먼저 찾아 헛걸음을 줄인다.
        static int Common(byte b) { if (b >= 0x80) return b >= 0xe0 ? 9 : 3; int i = "eaionrstldc.0mup1gf2bh_-v3kw4x5y689 7j".IndexOf((char)b); return i < 0 ? 0 : 40 - i; }
        public struct Hit { public int Vol, Item; }
        /// 전부 세고, 앞에서부터 max 개를 돌려준다.
        public static int Find(Volume[] V, string query, int max, List<Hit> hits)
        {
            hits.Clear(); var terms = new List<byte[]>(); foreach (var t in query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) terms.Add(Encoding.UTF8.GetBytes(t.ToLowerInvariant())); if (terms.Count == 0) return 0; terms.Sort((a, b) => b.Length - a.Length);
            int total = 0, slices = Environment.ProcessorCount * 4;
            for (int vi = 0; vi < V.Length; vi++)
            {
                var v = V[vi]; v.Gate.EnterReadLock();
                try
                {
                    int n = v.Count; var got = new List<int>[slices]; var cnt = new int[slices];
                    Parallel.For(0, slices, s => { int a = (int)((long)n * s / slices), b = (int)((long)n * (s + 1) / slices); var L = got[s] = new List<int>(); cnt[s] = Scan(v, a, b, terms, max, L); });
                    for (int s = 0; s < slices; s++) { total += cnt[s]; foreach (int i in got[s]) if (hits.Count < max) hits.Add(new Hit { Vol = vi, Item = i }); }
                }
                finally { v.Gate.ExitReadLock(); }
            }
            return total;
        }
        public static int Scan(Volume v, int a, int b, List<byte[]> terms, int max, List<int> L)
        {
            if (a >= b) return 0; byte[] q = terms[0]; int m = q.Length, rare = 0, cnt = 0; for (int i = 1; i < m; i++) if (Common(q[i]) < Common(q[rare])) rare = i;
            byte lo = q[rare], up = (byte)(lo >= 97 && lo <= 122 ? lo - 32 : lo); const ulong ONE = 0x0101010101010101UL, HI = 0x8080808080808080UL; ulong L1 = ONE * lo, U1 = ONE * up; bool two = lo != up;
            fixed (byte* N = v.Names, low = LOW, Q = q) fixed (int* off = v.Off)
            {
                int item = a; byte* p = N + off[a] + rare, end = N + off[b] - (m - rare - 1);
                while (p < end)
                {
                    // 8글자씩 건너뛴다
                    while (p + 8 <= end) { ulong w = *(ulong*)p, x = w ^ L1, z = (x - ONE) & ~x & HI; if (two) { ulong y = w ^ U1; z |= (y - ONE) & ~y & HI; } if (z != 0) break; p += 8; }
                    for (int k = 0; k < 8 && p < end; k++, p++)
                    {
                        if (*p != lo && *p != up) continue; byte* s = p - rare; int i = 0; while (i < m && low[s[i]] == Q[i]) i++; if (i < m) continue;
                        int at = (int)(s - N);
                        if (at >= off[item + 1]) { int l = item + 1, step = 1; while (l + step < b && off[l + step] <= at) { l += step; step <<= 1; } int r = Math.Min(b, l + step); while (r - l > 1) { int c = (l + r) >> 1; if (off[c] <= at) l = c; else r = c; } item = l; }
                        if (at < off[item] || at + m > off[item + 1]) continue;   // 두 이름에 걸친 것
                        if ((v.Flag[item] & 2) == 0 && Rest(N, off[item], off[item + 1], terms, low)) { cnt++; if (L.Count < max) L.Add(item); }
                        item++; if (item >= b) return cnt; p = N + off[item] + rare - 1; k = -1;
                    }
                }
            }
            return cnt;
        }
        static bool Rest(byte* N, int a, int b, List<byte[]> T, byte* low)
        {
            for (int t = 1; t < T.Count; t++) { byte[] q = T[t]; bool ok = false; for (int i = a; i + q.Length <= b && !ok; i++) { int k = 0; while (k < q.Length && low[N[i + k]] == q[k]) k++; ok = k == q.Length; } if (!ok) return false; }
            return true;
        }
    }
}
