// 스크립트 실행. 출력은 나오는 대로 모으고, 중지하면 딸린 프로세스까지 끝낸다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace WDir
{
    public sealed class Run
    {
        public string Name, Path, Args; public DateTime At = DateTime.Now; public string State = "run"; public double Sec; public bool Open = true; Process proc; readonly MemoryStream raw = new MemoryStream(); bool utf, tooBig; string extra = "";
        public string Text
        {
            get
            {
                byte[] b; lock (raw) b = raw.ToArray(); string s; if (utf) s = Encoding.UTF8.GetString(b); else try { s = new UTF8Encoding(false, true).GetString(b); } catch { s = Encoding.GetEncoding(949).GetString(b); }
                return s.TrimEnd() + (tooBig ? Tr._("\n… 출력이 너무 길어 여기까지만 보입니다.") : "") + (extra == "" ? "" : "\n" + extra).TrimStart(s.Trim() == "" ? '\n' : '\0');
            }
        }
        public string Last { get { var L = Text.Split('\n').Select(x => x.Trim()).Where(x => x != "").ToList(); return L.Count == 0 ? (State == "run" ? "" : Tr._("출력 없음")) : L[L.Count - 1]; } }
        static string Clean(string a) { return (a ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); }

        public void Start(Action changed)
        {
            string ext = System.IO.Path.GetExtension(Path).ToLowerInvariant(), a = Clean(Args), q = "\"" + Path + "\""; ProcessStartInfo i;
            if (ext == ".py" || ext == ".pyw") { if (!File.Exists(St.O.py)) { Fail(Tr._("파이썬을 찾을 수 없습니다. 설정에서 python.exe 경로를 지정해 주세요."), changed); return; } i = new ProcessStartInfo(St.O.py, "-u " + q + " " + a); i.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8"; utf = true; }
            else if (ext == ".ps1") { if (!File.Exists(St.O.ps)) { Fail(Tr._("파워쉘을 찾을 수 없습니다. 설정에서 경로를 지정해 주세요."), changed); return; } i = new ProcessStartInfo(St.O.ps, "-NoProfile -NonInteractive -File " + q + " " + a); }
            else i = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"" + q + " " + a + "\"");
            i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardInput = i.RedirectStandardOutput = i.RedirectStandardError = true; i.WorkingDirectory = System.IO.Path.GetDirectoryName(Path);
            try { proc = Process.Start(i); proc.StandardInput.Close(); } catch (Exception e) { Fail(Tr._("실행하지 못했습니다: ") + e.Message, changed); return; }
            var w = Stopwatch.StartNew(); var A = Pump(proc.StandardOutput.BaseStream, changed); var B = Pump(proc.StandardError.BaseStream, changed);
            new Thread(() =>
            {
                proc.WaitForExit(); A.Join(2000); B.Join(2000); Sec = w.Elapsed.TotalSeconds; if (State == "run") State = proc.ExitCode == 0 ? "ok" : "bad";
                if (State == "bad" && ext == ".ps1" && (Text.Contains("PSSecurityException") || Text.Contains("UnauthorizedAccess"))) extra = Tr._("\n윈도우의 파워쉘 실행 정책이 이 스크립트를 막았습니다. W-Dir는 이 설정을 바꾸지 않습니다.\n직접 허용하려면 파워쉘에서: Set-ExecutionPolicy -Scope CurrentUser RemoteSigned"); changed();
            }) { IsBackground = true }.Start();
        }
        void Fail(string s, Action changed) { State = "bad"; extra = s; changed(); }
        Thread Pump(Stream s, Action changed)
        {
            var t = new Thread(() => { var b = new byte[8192]; try { for (int n; (n = s.Read(b, 0, b.Length)) > 0;) { lock (raw) if (raw.Length < 1 << 20) raw.Write(b, 0, n); else tooBig = true; changed(); } } catch { } }) { IsBackground = true }; t.Start(); return t;
        }
        public void Stop()
        {
            if (State != "run" || proc == null) return; State = "stop"; try { using (var k = Process.Start(new ProcessStartInfo("taskkill.exe", "/PID " + proc.Id + " /T /F") { CreateNoWindow = true, UseShellExecute = false })) k.WaitForExit(5000); } catch { try { proc.Kill(); } catch { } }
        }
    }

    public static class Scripts
    {
        public static bool Is(string p) { return new[] { ".py", ".pyw", ".bat", ".cmd", ".ps1" }.Contains(Path.GetExtension(p).ToLowerInvariant()) && File.Exists(p); }
        /// 입력을 받는 스크립트는 콘솔 창으로
        public static void InConsole(string p, string a)
        {
            string ext = Path.GetExtension(p).ToLowerInvariant(), q = "\"" + p + "\" " + a, c = ext == ".py" || ext == ".pyw" ? "\"" + St.O.py + "\" " + q : ext == ".ps1" ? "\"" + St.O.ps + "\" -NoProfile -File " + q : q;
            Process.Start(new ProcessStartInfo("cmd.exe", "/k \"" + c + "\"") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(p) });
        }
        public static string FindPython()
        {
            foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
                try
                {
                    using (var k = root.OpenSubKey(@"Software\Python\PythonCore")) if (k != null) foreach (var v in k.GetSubKeyNames().OrderByDescending(x => { Version r; return Version.TryParse(x.Split('-')[0], out r) ? r : new Version(0, 0); }))
                                using (var i = k.OpenSubKey(v + @"\InstallPath")) { if (i == null) continue; string e = i.GetValue("ExecutablePath") as string ?? Path.Combine(i.GetValue("") as string ?? "", "python.exe"); if (File.Exists(e)) return e; }
                }
                catch { }
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')) try { string e = Path.Combine(d.Trim(), "python.exe"); if (d.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) < 0 && File.Exists(e)) return e; } catch { }
            return null;
        }
    }
}
