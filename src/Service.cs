// 검색 서비스. 일반 권한으로 쓰는 PC에서 관리자 허용을 처음 한 번만 받으려고 쓴다.
// 관리자 권한으로 도는 프로그램이므로: 실행 파일은 관리자만 고칠 수 있는 자리에 두고, 설치한 사용자만 연결할 수 있고,
// 권한은 하나만 남기고, 하는 일은 파일 이름 찾기뿐이다. W-Dir가 켜져 있을 때만 돌고 안 쓰면 스스로 멈춘다.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Threading;

namespace WDir
{
    public static class Svc
    {
        public const string Name = "WDirSearch", Pipe = "W-Dir-Search"; public const int Idle = 5 * 60 * 1000;
        const string Key = @"SYSTEM\CurrentControlSet\Services\" + Name;
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "W-Dir", "Search"); } }
        public static string Exe { get { return Path.Combine(Dir, "W-Dir-Search.exe"); } }
        public static string Me { get { using (var w = WindowsIdentity.GetCurrent()) return w.User.Value; } }
        public static bool Admin { get { using (var w = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(w).IsInRole(WindowsBuiltInRole.Administrator); } }

        [StructLayout(LayoutKind.Sequential)] struct Status { public int Type, State, Controls, Exit, Special, Check, Wait, Pid, Flags; }
        [StructLayout(LayoutKind.Sequential)] struct Text1 { public IntPtr P; }
        const string A = "advapi32.dll";
        [DllImport(A, CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManager(string m, string d, uint a);
        [DllImport(A, CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenService(IntPtr m, string n, uint a);
        [DllImport(A, CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateService(IntPtr m, string n, string show, uint a, uint type, uint start, uint err, string path, string grp, IntPtr tag, string dep, string user, string pw);
        [DllImport(A, CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ChangeServiceConfig(IntPtr s, uint type, uint start, uint err, string path, string grp, IntPtr tag, string dep, string user, string pw, string show);
        [DllImport(A, EntryPoint = "ChangeServiceConfig2W", SetLastError = true)] static extern bool ChangeServiceConfig2(IntPtr s, int level, ref Text1 v);
        [DllImport(A, SetLastError = true)] static extern bool QueryServiceStatusEx(IntPtr s, int level, out Status st, int n, out int need);
        [DllImport(A, SetLastError = true)] static extern bool StartService(IntPtr s, int n, IntPtr a);
        [DllImport(A, SetLastError = true)] static extern bool ControlService(IntPtr s, int c, byte[] st);
        [DllImport(A, SetLastError = true)] static extern bool DeleteService(IntPtr s);
        [DllImport(A, SetLastError = true)] static extern bool SetServiceObjectSecurity(IntPtr s, int what, byte[] sd);
        [DllImport(A)] static extern bool CloseServiceHandle(IntPtr h);

        static Win32Exception Err() { return new Win32Exception(Marshal.GetLastWin32Error()); }
        static void Must(bool ok) { if (!ok) throw Err(); }
        static void With(uint scm, uint svc, Action<IntPtr, IntPtr> a)
        {
            IntPtr m = OpenSCManager(null, null, scm), s = IntPtr.Zero; Must(m != IntPtr.Zero);
            try { s = OpenService(m, Name, svc); if (s == IntPtr.Zero && Marshal.GetLastWin32Error() != 1060) throw Err(); a(m, s); } finally { if (s != IntPtr.Zero) CloseServiceHandle(s); CloseServiceHandle(m); }
        }
        static Status Look(IntPtr s) { Status st; int n; Must(QueryServiceStatusEx(s, 0, out st, Marshal.SizeOf(typeof(Status)), out n)); return st; }

        public static bool Installed { get { try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(Key)) return k != null; } catch { return false; } } }
        /// 서비스가 돌고 있게 하고 그 프로세스 번호를 준다. 설치한 사용자는 관리자가 아니어도 켤 수 있다.
        public static int Run()
        {
            int pid = 0; With(1, 0x14, (m, s) =>    // 상태 보기와 켜기
            {
                if (s == IntPtr.Zero) throw new Win32Exception(1060); var end = DateTime.Now.AddSeconds(20); bool asked = false;
                for (; ; )
                {
                    var st = Look(s); if (st.State == 4) { pid = st.Pid; return; }
                    if (st.State == 1) { if (asked) throw new IOException(Tr._("검색 서비스가 켜지자마자 멈췄습니다.")); if (!StartService(s, 0, IntPtr.Zero)) { if (Marshal.GetLastWin32Error() != 1056) throw Err(); } asked = Look(s).State != 1; }
                    if (DateTime.Now > end) throw new IOException(Tr._("검색 서비스가 응답하지 않습니다.")); Thread.Sleep(50);
                }
            }); return pid;
        }

        /* ---- 설치와 제거. 관리자로 다시 실행한 W-Dir.exe 안에서 돈다 ---- */
        /// 돌려주는 값은 윈도우 오류 번호, 0 은 성공
        public static int Setup(string[] a)
        {
            try { if (a[0] == "--search-install") Install(new SecurityIdentifier(a[1])); else Remove(); return 0; }
            catch (Win32Exception e) { return e.NativeErrorCode != 0 ? e.NativeErrorCode : 1; } catch (UnauthorizedAccessException) { return 5; } catch (Exception e) { int c = e.HResult & 0xffff; return c != 0 ? c : 1; }
        }
        static void Halt(IntPtr s)
        {
            var st = Look(s); if (st.State == 1) return;
            if (st.State != 3 && !ControlService(s, 1, new byte[28]) && Marshal.GetLastWin32Error() != 1062) throw Err();
            for (int i = 0; Look(s).State != 1; i++) { if (i > 200) throw new Win32Exception(1053); Thread.Sleep(50); }
        }
        /// 멈췄다고 한 뒤에도 프로세스가 끝나기까지 잠깐 걸려서 그동안은 파일을 지울 수 없다
        static void Erase(string f)
        {
            for (int i = 0; File.Exists(f); i++) try { File.Delete(f); } catch (Exception e) { if (i > 100 || !(e is IOException || e is UnauthorizedAccessException)) throw; Thread.Sleep(100); }
        }
        static void Say(IntPtr s, int level, string t) { var v = new Text1 { P = Marshal.StringToHGlobalUni(t) }; try { Must(ChangeServiceConfig2(s, level, ref v)); } finally { Marshal.FreeHGlobal(v.P); } }
        static void Install(SecurityIdentifier who)
        {
            if (!who.IsAccountSid()) throw new Win32Exception(87); var ids = new List<string>();
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(Key)) if (k != null) foreach (Match x in Regex.Matches(k.GetValue("ImagePath", "") as string ?? "", @"S-1-5-21-[\d-]+")) ids.Add(x.Value);   // 이 PC에서 먼저 설치한 다른 사용자도 계속 쓰게
            ids.Remove(who.Value); ids.Add(who.Value); if (ids.Count > 20) ids.RemoveAt(0);
            With(0xf003f, 0xf01ff, (m, s) =>
            {
                bool made = false; if (s != IntPtr.Zero) Halt(s);
                // 관리자만 쓸 수 있는 자리에 둔다. 사용자가 고칠 수 있는 자리의 파일을 서비스로 돌리면 다른 프로그램이 바꿔치기할 수 있다.
                var sec = new DirectorySecurity(); sec.SetSecurityDescriptorSddlForm("O:BAG:SYD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1200a9;;;BU)"); Directory.CreateDirectory(Dir); if ((File.GetAttributes(Dir) & FileAttributes.ReparsePoint) != 0) throw new Win32Exception(4390); Directory.SetAccessControl(Dir, sec);
                string t = Exe + ".new"; File.Copy(Assembly.GetExecutingAssembly().Location, t, true); Erase(Exe); File.Move(t, Exe); var fs = new FileSecurity(); fs.SetSecurityDescriptorSddlForm("O:BAG:SYD:AI"); File.SetAccessControl(Exe, fs);
                string cmd = "\"" + Exe + "\" --service " + string.Join(" ", ids), show = Tr._("W-Dir 검색");
                if (s == IntPtr.Zero) { s = CreateService(m, Name, show, 0xf01ff, 0x10, 3, 1, cmd, null, IntPtr.Zero, null, null, null); Must(s != IntPtr.Zero); made = true; } else Must(ChangeServiceConfig(s, 0x10, 3, 1, cmd, null, IntPtr.Zero, null, "LocalSystem", "", show));
                try
                {
                    Say(s, 1, Tr._("W-Dir의 PC 전체 검색에 쓰는 파일 이름 목록을 만듭니다. W-Dir를 쓰는 동안만 실행됩니다."));
                    Say(s, 6, "SeChangeNotifyPrivilege\0");    // 이 권한만 남기고 모두 버린다
                    var sd = new RawSecurityDescriptor("D:(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCLCSWLORC;;;IU)" + string.Concat(ids.Select(x => "(A;;CCLCSWRPLORC;;;" + x + ")"))); var b = new byte[sd.BinaryLength]; sd.GetBinaryForm(b, 0); Must(SetServiceObjectSecurity(s, 4, b));
                }
                catch { if (made) DeleteService(s); throw; } finally { if (made) CloseServiceHandle(s); }
            });
        }
        static void Remove()
        {
            With(1, 0xf01ff, (m, s) => { if (s != IntPtr.Zero) { Halt(s); if (!DeleteService(s) && Marshal.GetLastWin32Error() != 1072) throw Err(); } });
            Erase(Exe); Erase(Exe + ".new"); foreach (var d in new[] { Dir, Path.GetDirectoryName(Dir) }) if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
        }
        /// 관리자로 실행해 끝날 때까지 기다린다. 성공이면 null, 아니면 까닭.
        public static string Elevate(string args, string exe = null)
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(exe ?? Assembly.GetExecutingAssembly().Location, args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Environment.SystemDirectory })) { p.WaitForExit(); return p.ExitCode == 0 ? null : new Win32Exception(p.ExitCode).Message; }
            }
            catch (Win32Exception e) { return e.NativeErrorCode == 1223 ? Tr._("허용하지 않아 그만두었습니다.") : e.Message; }
        }
    }

    /// 윈도우가 띄우는 쪽
    public sealed class SearchService : ServiceBase
    {
        readonly List<SecurityIdentifier> who; public SearchService(IEnumerable<string> ids) { ServiceName = Svc.Name; AutoLog = false; CanShutdown = true; who = ids.Select(x => new SecurityIdentifier(x)).ToList(); }
        protected override void OnStart(string[] ignored)   // 켤 때 주는 말은 쓰지 않는다
        {
            new Thread(() => { try { IndexHost.Listen(Svc.Pipe, who, Svc.Idle, false, Stop); } catch { ExitCode = 1; Stop(); } }) { IsBackground = true }.Start();
        }
        protected override void OnStop() { }
    }
}
