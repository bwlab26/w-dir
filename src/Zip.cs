// 압축과 압축 풀기. zip 은 .NET 으로 직접(진행률, 중지, 옛 한글 이름), 7z·rar·tar 는 윈도우의 tar.exe 로 푼다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace WDir
{
    /// 오래 걸리는 일의 진행 상태. 화면이 읽고, 중지를 누르면 Stop 이 참이 된다.
    public sealed class Job { public string Say; public long Done, Total; public volatile bool Stop; public void Check() { if (Stop) throw new OperationCanceledException(); } }

    public static class Zip
    {
        static readonly string[] Kinds = { ".zip", ".7z", ".rar", ".tar", ".tgz", ".gz", ".alz", ".egg", ".xz", ".txz" };
        public static bool Is(string p) { return Kinds.Contains(Path.GetExtension(p).ToLowerInvariant()) && File.Exists(p); }
        public static string Bare(string n) { string x = Path.GetFileNameWithoutExtension(n); if (x.EndsWith(".tar", StringComparison.OrdinalIgnoreCase)) x = x.Substring(0, x.Length - 4); x = x.TrimEnd(' ', '.'); return x == "" ? Tr._("압축 풀기") : x; }
        public static string NameFor(IList<string> L)
        {
            string to = Path.GetDirectoryName(L[0]), n = L.Count == 1 ? (Directory.Exists(L[0]) ? St.Base(L[0]) : Bare(St.Base(L[0]))) : Path.GetDirectoryName(to) == null ? Tr._("압축") : St.Base(to); return Ops.Free(to, n + ".zip");
        }

        /// 파일과 폴더를 원래 있던 폴더에 zip 으로. 만든 파일의 주소를 돌려준다.
        public static string Pack(IList<string> L, Job j)
        {
            string to = Path.GetDirectoryName(L[0]), dst = Path.Combine(to, NameFor(L)), tmp = dst + ".만드는 중"; if (Ops.There(tmp)) tmp = dst + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".만드는 중"; Ops.Own(dst); Ops.Own(tmp); var files = new List<KeyValuePair<string, string>>(); var tops = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in L)
            {
                string n = St.Base(p), n0 = n; for (int i = 2; !tops.Add(n); i++) n = Path.GetFileNameWithoutExtension(n0) + " (" + i + ")" + Path.GetExtension(n0);
                if (Directory.Exists(p)) Walk(p, n, files, j); else { files.Add(new KeyValuePair<string, string>(p, n)); j.Total += new FileInfo(p).Length; }
            }
            var buf = new byte[1 << 17]; bool ok = false, mine = false;
            try
            {
                var fs0 = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.Read); mine = true; /* 이번에 만든 것만 지운다(codex 검토 1) */
                using (var fs = fs0) using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
                    foreach (var f in files)
                    {
                        j.Check(); if (f.Key == null) { z.CreateEntry(f.Value); continue; }
                        using (var r = new FileStream(f.Key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        {
                            var e = z.CreateEntry(f.Value, Packed(f.Key) ? CompressionLevel.Fastest : CompressionLevel.Optimal); var t = File.GetLastWriteTime(f.Key); if (t.Year >= 1980 && t.Year < 2108) e.LastWriteTime = t;
                            using (var w = e.Open()) for (int n; (n = r.Read(buf, 0, buf.Length)) > 0;) { w.Write(buf, 0, n); j.Done += n; j.Check(); }
                        }
                    }
                if (Ops.There(dst)) { dst = Path.Combine(to, Ops.Free(to, Path.GetFileName(dst))); Ops.Own(dst); } File.Move(tmp, dst); ok = true; return dst;
            }
            finally { if (!ok && mine) try { File.Delete(tmp); } catch { } }   // 방금 만들던 미완성 파일
        }
        static bool Packed(string p) { return new[] { ".jpg", ".jpeg", ".png", ".gif", ".mp4", ".mp3", ".zip", ".7z", ".rar", ".hwpx", ".docx", ".xlsx", ".pptx", ".webp" }.Contains(Path.GetExtension(p).ToLowerInvariant()); }
        static void Walk(string dir, string rel, List<KeyValuePair<string, string>> L, Job j)
        {
            j.Check(); int n = 0; foreach (var i in new DirectoryInfo(dir).EnumerateFileSystemInfos())
            {
                n++; string r = rel + "/" + i.Name; var f = i as FileInfo; if (f != null) { L.Add(new KeyValuePair<string, string>(f.FullName, r)); j.Total += f.Length; } else if ((i.Attributes & FileAttributes.ReparsePoint) == 0) Walk(i.FullName, r, L, j);
            }
            if (n == 0) L.Add(new KeyValuePair<string, string>(null, rel + "/"));
        }

        /// 압축 파일 이름의 폴더를 만들어 그 안에 푼다. 만든 폴더를 돌려준다.
        public static string Unpack(string p, Job j)
        {
            string ext = Path.GetExtension(p).ToLowerInvariant(), to = Path.GetDirectoryName(p), dir = Path.Combine(to, Ops.Free(to, Bare(Path.GetFileName(p)))); if (ext == ".alz" || ext == ".egg") throw new NotSupportedException(ext.Substring(1) + Tr._(" 파일은 W-Dir에서 풀 수 없습니다. 두 번 클릭하면 연결된 압축 프로그램으로 열립니다."));
            string zone = ext == ".zip" ? Zone(p, null) : Zone(p, null); Ops.Own(dir); bool ok = false;
            try
            {
                if (ext == ".zip") { if (Locked(p)) throw new NotSupportedException(Tr._("암호가 걸린 압축 파일입니다. 두 번 클릭하면 연결된 압축 프로그램으로 열립니다.")); Directory.CreateDirectory(dir); UnZip(p, dir, zone, j); }
                else if (ext == ".gz" && !p.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)) { Directory.CreateDirectory(dir); Gz(p, Path.Combine(dir, Path.GetFileNameWithoutExtension(p)), j); if (zone != null) Zone(Path.Combine(dir, Path.GetFileNameWithoutExtension(p)), zone); }
                else { Directory.CreateDirectory(dir); Tar(p, dir, j); Level(dir); if (zone != null) foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) Zone(f, zone); }
                ok = true; return dir;
            }
            finally { if (!ok && Directory.Exists(dir)) try { Ops.Trash(new[] { dir }, false); } catch { } }
        }
        static void UnZip(string p, string dir, string zone, Job j)
        {
            using (var z = new ZipArchive(new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read, false, Encoding.GetEncoding(949)))   // 이름이 UTF-8 이라고 적혀 있지 않으면 옛 한글(CP949)로 읽는다
            {
                string root = Path.GetFullPath(dir) + "\\", only = null; bool same = true; foreach (var e in z.Entries) { string f = e.FullName.Replace('\\', '/').TrimStart('/'); int s = f.IndexOf('/'); string t = s < 0 ? null : f.Substring(0, s); if (t == null || only != null && t != only) { same = false; break; } only = t; }
                int cut = same && only != null && string.Equals(only, Bare(Path.GetFileName(p)), StringComparison.OrdinalIgnoreCase) ? only.Length + 1 : 0; j.Total = z.Entries.Sum(e => e.Length); var buf = new byte[1 << 17];
                foreach (var e in z.Entries)
                {
                    j.Check(); string n = e.FullName.Replace('\\', '/').TrimStart('/'); n = n.Length >= cut ? n.Substring(cut) : ""; if (n == "") continue; n = Safe(n); string dst = Path.GetFullPath(Path.Combine(dir, n)); if (!dst.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(Tr._("압축 파일 안의 경로가 폴더 밖을 가리켜 멈췄습니다: ") + e.FullName);
                    if (n.EndsWith("\\")) { Directory.CreateDirectory(dst); continue; } Directory.CreateDirectory(Path.GetDirectoryName(dst)); if (File.Exists(dst)) dst = Path.Combine(Path.GetDirectoryName(dst), Ops.Free(Path.GetDirectoryName(dst), Path.GetFileName(dst)));
                    using (var r = e.Open()) using (var w = new FileStream(dst, FileMode.CreateNew)) for (int k; (k = r.Read(buf, 0, buf.Length)) > 0;) { w.Write(buf, 0, k); j.Done += k; j.Check(); }
                    try { File.SetLastWriteTime(dst, e.LastWriteTime.LocalDateTime); } catch { } if (zone != null) Zone(dst, zone);
                }
            }
        }
        /// 윈도우에서 못 쓰는 글자는 _ 로. ".." 은 그대로 두어 뒤에서 걸러지게 한다.
        static string Safe(string n) { var a = n.Split('/'); for (int i = 0; i < a.Length; i++) { if (a[i] == ".." || a[i] == "") continue; foreach (var c in Path.GetInvalidFileNameChars()) a[i] = a[i].Replace(c, '_'); a[i] = a[i].TrimEnd(' ', '.'); if (a[i] == "") a[i] = "_"; } return string.Join("\\", a); }
        static void Gz(string p, string dst, Job j) { var buf = new byte[1 << 17]; using (var f = File.OpenRead(p)) using (var g = new GZipStream(f, CompressionMode.Decompress)) using (var w = new FileStream(dst, FileMode.CreateNew)) { j.Total = f.Length; for (int n; (n = g.Read(buf, 0, buf.Length)) > 0;) { w.Write(buf, 0, n); j.Done = f.Position; j.Check(); } } }
        static void Tar(string p, string dir, Job j)
        {
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe"), "-x -f \"" + p + "\" -C \"" + dir + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardInput = true };
            using (var q = Process.Start(i)) { q.StandardInput.Close(); var err = new StringBuilder(); q.ErrorDataReceived += (s, e) => { if (e.Data != null && err.Length < 2000) err.AppendLine(e.Data); }; q.BeginErrorReadLine(); while (!q.WaitForExit(100)) if (j.Stop) { try { q.Kill(); q.WaitForExit(3000); } catch { } throw new OperationCanceledException(); } q.WaitForExit(); string t = err.ToString(); if (q.ExitCode != 0) throw new InvalidDataException(t.IndexOf("assphrase", StringComparison.Ordinal) >= 0 || t.IndexOf("ncrypt", StringComparison.Ordinal) >= 0 ? Tr._("암호가 걸린 압축 파일입니다. 두 번 클릭하면 연결된 압축 프로그램으로 열립니다.") : Tr._("압축 파일을 끝까지 풀지 못했습니다. 파일이 깨졌거나 지원하지 않는 형식입니다.")); }
        }
        /// 안에 같은 이름의 폴더 하나만 있으면 한 겹 벗긴다
        static void Level(string dir)
        {
            var k = Directory.GetFileSystemEntries(dir); if (k.Length != 1 || !Directory.Exists(k[0])) return; string n = Path.GetFileName(k[0]), me = Path.GetFileName(dir); if (!string.Equals(n, me, StringComparison.OrdinalIgnoreCase) && !me.StartsWith(n + " (", StringComparison.OrdinalIgnoreCase)) return;
            string t = dir + "~" + Guid.NewGuid().ToString("N").Substring(0, 6); Directory.Move(dir, t); Directory.Move(Path.Combine(t, n), dir); Directory.Delete(t, false);
        }
        static bool Locked(string p)
        {
            using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                int n = (int)Math.Min(f.Length, 66000); var b = new byte[n]; f.Seek(-n, SeekOrigin.End); for (int g = 0, k; g < n && (k = f.Read(b, g, n - g)) > 0;) g += k; int e = n - 22; while (e >= 0 && BitConverter.ToUInt32(b, e) != 0x06054b50) e--; if (e < 0) throw new InvalidDataException(Tr._("zip 파일이 아니거나 깨졌습니다."));
                long at = BitConverter.ToUInt32(b, e + 16); int cnt = BitConverter.ToUInt16(b, e + 10); if (at == 0xffffffff) return false; f.Position = at; var r = new BinaryReader(f); for (int i = 0; i < Math.Min(cnt, 200) && f.Position + 46 <= f.Length; i++) { var h = r.ReadBytes(46); if (BitConverter.ToUInt32(h, 0) != 0x02014b50) break; if ((h[8] & 1) != 0) return true; f.Position += BitConverter.ToUInt16(h, 28) + BitConverter.ToUInt16(h, 30) + BitConverter.ToUInt16(h, 32); } return false;
            }
        }
        /// "인터넷에서 받은 파일" 표시를 읽거나(put 이 null) 붙인다. 압축을 풀어도 윈도우의 경고가 사라지지 않게 한다.
        static string Zone(string p, string put)
        {
            try
            {
                using (var h = Native.CreateFile(p + ":Zone.Identifier", put == null ? 0x80000000u : 0x40000000u, 1, IntPtr.Zero, put == null ? 3u : 2u, 0x80, IntPtr.Zero))
                { if (h.IsInvalid) return null; using (var f = new FileStream(h, put == null ? FileAccess.Read : FileAccess.Write)) { if (put == null) return new StreamReader(f, Encoding.Default).ReadToEnd(); var b = Encoding.Default.GetBytes(put); f.Write(b, 0, b.Length); return put; } }
            }
            catch { return null; }
        }
    }
}
