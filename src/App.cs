// 시작점. 한 번만 뜨고, 두 번째로 실행하면 떠 있는 창을 앞으로 부른다.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("W-Dir")]
[assembly: AssemblyProduct("W-Dir")]
[assembly: AssemblyDescription("여러 폴더를 한 화면에 열어 두는 탐색기")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace WDir
{
    public static class App
    {
        public static string WakeName { get { return "W-Dir 앞으로 " + Environment.UserName; } }
        /// 설정을 둘 자리. exe 옆에 쓸 수 없으면 사용자 폴더.
        static string Home()
        {
            string d = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); try { Directory.CreateDirectory(Path.Combine(d, "데이터")); string t = Path.Combine(d, "데이터", "쓰기 확인"); File.WriteAllText(t, ""); File.Delete(t); return d; } catch { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "W-Dir"); }
        }
        public static Application Make() { var a = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; T.Install(a); return a; }
#if !TEST
        [STAThread]
        public static int Main(string[] a)
        {
            if (a.Length == 2 && a[0] == "--index") return IndexHost.Main(a[1]); if (a.Length == 2 && a[0] == "--search-install" || a.Length == 1 && a[0] == "--search-remove") return Svc.Setup(a);
            if (a.Length > 1 && a[0] == "--service") { System.ServiceProcess.ServiceBase.Run(new SearchService(a.Skip(1))); return 0; }
            if (a.Length == 2 && a[0] == "--after") { int pid; if (int.TryParse(a[1], out pid)) try { System.Diagnostics.Process.GetProcessById(pid).WaitForExit(15000); } catch { } } /* 언어를 바꿔 다시 시작할 때: 앞 것이 끝나길 기다린다 */ return Show();
        }
        /// 창. 따로 떼어 두어 서비스로 돌 때는 화면 쪽을 불러오지 않는다.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int Show()
        {
            bool first; using (var one = new Mutex(true, @"Local\W-Dir 하나만 " + Environment.UserName, out first))
            {
                if (!first) { Win.PostMessage((IntPtr)0xffff, Win.RegisterWindowMessage(WakeName), IntPtr.Zero, IntPtr.Zero); return 0; } var app = Make(); St.Load(Home()); Tr.Set(St.O.lang);
                app.DispatcherUnhandledException += (s, e) => { e.Handled = true; try { File.AppendAllText(Path.Combine(St.Home, "데이터", "오류.log"), DateTime.Now + "\r\n" + e.Exception + "\r\n\r\n"); } catch { } if (MainWindow.I != null && MainWindow.I.IsLoaded) MainWindow.I.Toast(Tr._("문제가 생겼습니다: ") + e.Exception.Message); else { MessageBox.Show(Tr._("W-Dir를 켜지 못했습니다.\n") + e.Exception.Message, "W-Dir"); app.Shutdown(1); } };
                var w = new MainWindow(); w.Tray.Restore(); w.Tray.FromHistory(); w.Begin(); w.ContentRendered += (s, e) => IndexClient.I.Start(); app.Run(w); return 0;
            }
        }
#endif
    }
}
