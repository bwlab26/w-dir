// 실행 창(Ctrl 두 번). 다른 프로그램을 쓰는 중에도 위에 뜬다. 초성, 한/영을 잘못 둔 글자, 계산식도 알아듣는다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace WDir
{
    public static class Hangul
    {
        const string CHO = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ", JU = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ", JO = "ㄳㄵㄶㄺㄻㄼㄽㄾㄿㅀㅄ"; static readonly string[] CK = "r R s e E f a q Q t T d w W c z x v g".Split(' '), JK = "k o i O j p u P h hk ho hl y n nj np nl b m ml l".Split(' '), TK = (" r R rt s sw sg e f fr fa fq ft fx fv fg a q qt t T d w c z x v g").Split(' '), OK = "rt sw sg fr fa fq ft fx fv fg qt".Split(' ');
        static string Ja(char c) { int i = CHO.IndexOf(c); if (i >= 0) return CK[i]; i = JU.IndexOf(c); if (i >= 0) return JK[i]; i = JO.IndexOf(c); return i >= 0 ? OK[i] : c.ToString(); }
        /// 자판으로 친 글쇠로 바꾼다: 정산 → wjdtks
        public static string Typed(string t) { var b = new StringBuilder(); foreach (char c in t) { int n = c - 0xac00; if (n >= 0 && n < 11172) b.Append(CK[n / 588]).Append(JK[n % 588 / 28]).Append(TK[n % 28]); else b.Append(Ja(c)); } return b.ToString().ToLowerInvariant(); }
        public static string First(string t) { var b = new StringBuilder(); foreach (char c in t) { int n = c - 0xac00; b.Append(n >= 0 && n < 11172 ? CK[n / 588] : Ja(c)); } return b.ToString(); }
        public static int Score(string n, string q, string more = "")
        {
            string a = n.ToLowerInvariant(); int i = a.IndexOf(q, StringComparison.Ordinal); if (a == q) return 100; if (i == 0) return 90; if (i > 0) return " _-.(".IndexOf(a[i - 1]) >= 0 ? 80 : 60; if (more != "" && more.ToLowerInvariant().Split(' ').Any(w => w.StartsWith(q, StringComparison.Ordinal))) return 75;
            if (Regex.IsMatch(q, "^[ㄱ-ㅎ]+$")) { int j = First(n).IndexOf(First(q), StringComparison.Ordinal); return j == 0 ? 70 : j > 0 ? 50 : 0; } string k = Typed(q); if (k.Length < 2) return 0; int z = Typed(n).IndexOf(k, StringComparison.Ordinal); return z == 0 ? 72 : z > 0 ? 45 : more.Split(' ').Any(w => w != "" && Typed(w).StartsWith(k, StringComparison.Ordinal)) ? 44 : 0;
        }
    }
    /// 더하기·빼기·곱하기·나누기·괄호·퍼센트
    public static class Calc
    {
        public static double? Of(string q)
        {
            if (!Regex.IsMatch(q, @"^[\d\s.,+\-*/()%×÷]+$") || !Regex.IsMatch(q, @"[\d)]\s*%?\s*[+\-*/×÷]\s*[\d(.\-]") || Regex.IsMatch(q, @"//|\*\*|/\*|^(\d{4}-\d\d?-\d\d?|0\d+-[\d-]+)$")) return null; int i = 0; string s = Regex.Replace(q, @"[\s,]", "").Replace('×', '*').Replace('÷', '/');
            try { double v = Sum(s, ref i); if (i != s.Length || double.IsNaN(v) || double.IsInfinity(v)) return null; return double.Parse(v.ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture); } catch { return null; }
        }
        static double Sum(string s, ref int i) { double v = Mul(s, ref i); while (i < s.Length && (s[i] == '+' || s[i] == '-')) { char c = s[i++]; double b = Mul(s, ref i); v = c == '+' ? v + b : v - b; } return v; }
        static double Mul(string s, ref int i) { double v = One(s, ref i); while (i < s.Length && (s[i] == '*' || s[i] == '/')) { char c = s[i++]; double b = One(s, ref i); v = c == '*' ? v * b : v / b; } return v; }
        static double One(string s, ref int i)
        {
            if (s[i] == '-') { i++; return -One(s, ref i); } if (s[i] == '+') { i++; return One(s, ref i); } double v; if (s[i] == '(') { i++; v = Sum(s, ref i); if (s[i] != ')') throw new FormatException(); i++; } else { int a = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; v = double.Parse(s.Substring(a, i - a), CultureInfo.InvariantCulture); } while (i < s.Length && s[i] == '%') { v /= 100; i++; } return v;
        }
    }

    public sealed class Launcher : Window
    {
        public sealed class It { public string Id, N, S = "", M = "", K; public int W; public Action Go, At; public App_ App; public string P; public bool Dir; }
        readonly TextBox box; readonly StackPanel list = new StackPanel(); readonly ScrollViewer sc; readonly Border line; public List<It> R = new List<It>(); public int On; static List<It> files = new List<It>(); static DateTime filesAt; static List<App_> apps = new List<App_>(); static MainWindow M { get { return MainWindow.I; } }
        static readonly Dictionary<string, string> Also = new Dictionary<string, string> { { "엑셀", "excel" }, { "excel", "엑셀" }, { "워드", "word" }, { "word", "워드" }, { "powerpoint", "파워포인트 ppt 피피티" }, { "파워포인트", "powerpoint ppt 피피티" }, { "chrome", "크롬" }, { "크롬", "chrome" }, { "edge", "엣지" }, { "메모장", "notepad" }, { "계산기", "calc calculator" }, { "그림판", "paint mspaint" }, { "한글", "hwp 한컴" }, { "탐색기", "explorer" }, { "카카오톡", "카톡 kakaotalk" }, { "캡처", "캡쳐 snip capture" }, { "powershell", Tr._("파워쉘") }, { "outlook", "아웃룩" }, { "터미널", "terminal cmd" } };
        public Launcher()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = T.Clear; ShowInTaskbar = false; Topmost = true; Width = 640; SizeToContent = SizeToContent.Height; FontFamily = T.Font; Title = Tr._("W-Dir 실행"); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); ResizeMode = ResizeMode.NoResize;
            box = T.Input(Tr._("프로그램, 스크립트, 폴더, 파일 이름"), 58); box.BorderThickness = new Thickness(0); box.Background = T.Clear; box.FontSize = 20; box.FontWeight = FontWeights.SemiBold; box.Padding = new Thickness(16, 0, 16, 0); sc = new ScrollViewer { MaxHeight = 434, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Focusable = false, Padding = new Thickness(6) }; line = new Border { BorderBrush = T.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = sc };
            Content = new Border { Background = T.Paper, CornerRadius = new CornerRadius(12), BorderBrush = T.Edge, BorderThickness = new Thickness(1), Margin = new Thickness(24), Effect = T.Shadow(22, 8, .34), Child = T.V(0, box, line) }; box.TextChanged += (s, e) => Find(box.Text); Deactivated += (s, e) => Shut(); PreviewKeyDown += Keys_;
        }
        public string Text { get { return box.Text; } set { box.Text = value; } }
        public void Open()
        {
            if (IsVisible) { Shut(); return; } Win.POINT p; Win.GetCursorPos(out p); Show(); var a = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y)).WorkingArea; double k = T.Dpi; Left = a.Left / k + (a.Width / k - Width) / 2; Top = a.Top / k + a.Height / k * .14; box.Text = ""; Find(""); Activate(); Win.SetForegroundWindow(new WindowInteropHelper(this).Handle); box.Focus(); Warm();
        }
        public void Shut() { if (IsVisible) Hide(); }
        /// 설치된 프로그램과 자주 여는 폴더의 파일 이름을 미리 모은다
        public void Warm()
        {
            if (apps.Count == 0) Sh.WithInstalled(L => { apps = L; if (IsVisible) Find(box.Text); }); if ((DateTime.Now - filesAt).TotalSeconds < 45) return; filesAt = DateTime.Now; var roots = St.O.boards.SelectMany(b => b.panes.Select(p => p.At)).Concat(PaneView.Known().Where(x => x.Length > 3)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); bool hid = St.O.hid;
            new Thread(() =>
            {
                var L = new List<It>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var q = new Queue<KeyValuePair<string, int>>(); foreach (var r in roots) if (seen.Add(r)) { q.Enqueue(new KeyValuePair<string, int>(r, r.Length <= 3 ? 2 : 0)); L.Add(Make(r, true)); }
                while (q.Count > 0 && L.Count < 60000) { var d = q.Dequeue(); try { foreach (var i in new DirectoryInfo(d.Key).EnumerateFileSystemInfos()) { var a = i.Attributes; if ((a & (FileAttributes.Hidden | FileAttributes.System)) != 0 && !hid) continue; bool dir = (a & FileAttributes.Directory) != 0; if (!seen.Add(i.FullName)) continue; L.Add(Make(i.FullName, dir)); if (dir && d.Value < 3 && (a & FileAttributes.ReparsePoint) == 0) q.Enqueue(new KeyValuePair<string, int>(i.FullName, d.Value + 1)); } } catch { } }
                Dispatcher.BeginInvoke(new Action(() => { files = L; if (IsVisible && box.Text != "") Find(box.Text); }));
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }
        static It Make(string p, bool dir) { return new It { Id = (dir ? "폴더:" : "파일:") + p, N = St.Base(p), S = St.Show(Path.GetDirectoryName(p) ?? ""), K = dir ? Tr._("폴더") : Tr._("파일"), W = dir ? 4 : 2, P = p, Dir = dir }; }
        List<It> All()
        {
            var L = new List<It>(); var O = St.O; foreach (var v in O.scripts) { var x = v; if (Scripts.Is(v.p)) L.Add(new It { Id = "스크립트:" + v.p + "|" + v.a, N = v.n, S = v.a, K = Tr._("스크립트"), W = 9, P = v.p, Go = () => M.Quick.Go(x.p, x.a, x.n) }); }
            foreach (var a in O.apps.Concat(apps.Where(a => !O.apps.Any(x => x.id == a.id && a.id != null)))) { var x = a; string n = a.n.ToLowerInvariant(); L.Add(new It { Id = "프로그램:" + (a.id ?? a.p), N = a.n, M = string.Join(" ", Also.Where(k => n.Contains(k.Key)).Select(k => k.Value)), K = Tr._("프로그램"), W = O.apps.Contains(a) ? 8 : 6, App = a, Go = () => M.StartApp(x, null) }); }
            for (int i = 0; i < O.pres.Count; i++) { int k = i; L.Add(new It { Id = "프리셋:" + O.pres[i].name, N = O.pres[i].name, S = O.pres[i].panes.Count + Tr._("칸"), K = Tr._("프리셋"), W = 7, Go = () => { M.Reveal_(); M.LoadPre(k); } }); } for (int i = 0; i < O.boards.Count; i++) { int k = i; if (i != O.bi) L.Add(new It { Id = "공간:" + O.boards[i].name, N = O.boards[i].name, S = O.boards[i].panes.Count + Tr._("칸"), K = Tr._("작업 공간"), W = 5, Go = () => { M.Reveal_(); M.GoBoard(k); } }); } L.AddRange(files); return L;
        }
        static long Use(It o) { long t; return St.O.use.TryGetValue(o.Id, out t) ? t : 0; }
        public static string Only; // 설명서 사진을 찍을 때만: 이 폴더 밖 파일·폴더는 결과에서 뺀다
        public void Find(string text)
        {
            string t = text.Trim(), q = t.Trim('"').TrimEnd('\\').ToLowerInvariant(); var all = All(); List<It> L; bool path = q.IndexOf('\\') >= 0 || q.IndexOf(':') >= 0;
            if (q == "") { var known = all.Where(o => Use(o) > 0).OrderByDescending(Use).Take(5).ToList(); L = known.Concat(all.Where(o => Use(o) == 0 && o.W >= 7 && (o.K != Tr._("프로그램") || o.W == 8))).Take(8).ToList(); }
            else { L = all.AsParallel().AsOrdered().Select(o => new { o, v = path ? (o.P == null ? 0 : o.P.ToLowerInvariant() == q ? 100 : o.P.ToLowerInvariant().Contains(q) ? 60 : 0) : Hangul.Score(o.N, q, o.M) }).Where(x => x.v > 0).ToList().OrderByDescending(x => x.v + x.o.W + (Use(x.o) > 0 ? 6 : 0)).ThenBy(x => x.o.S.Length).ThenBy(x => x.o.N).Take(9).Select(x => x.o).ToList(); string real = Environment.ExpandEnvironmentVariables(t.Trim('"')); if (path && Ops.There(real) && !L.Any(x => St.Eq(x.P, real))) L.Insert(0, Make(real, Directory.Exists(real))); var c = Calc.Of(t); if (c != null) { string s = c.Value.ToString("#,0.##########"), raw = c.Value.ToString("0.##########", CultureInfo.InvariantCulture); L.Insert(0, new It { N = s, S = Tr._("Enter를 누르면 복사"), K = Tr._("계산"), Go = () => { M.Tray.Put(new DataObject(DataFormats.UnicodeText, raw)); M.Tray.TakeText(raw); M.Toast(Tr._("복사했습니다: ") + s); } }); } }
            if (Only != null) L = L.Where(o => o.P == null || (o.K != Tr._("파일") && o.K != Tr._("폴더")) || o.P.StartsWith(Only, StringComparison.OrdinalIgnoreCase)).ToList(); /* 설명서 사진: 이 PC 파일은 빼기 */ R = L; On = 0; list.Children.Clear(); for (int i = 0; i < L.Count; i++) list.Children.Add(Row(L[i], i, q)); if (L.Count == 0 && q != "") list.Children.Add(T.Txt(Tr._("찾은 것이 없습니다."), 14, T.Mute).At(12, 12, 12, 14)); line.Visibility = list.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed; Mark(); sc.ScrollToTop();
        }
        FrameworkElement Row(It o, int i, string q)
        {
            var im = new Image { Width = 24, Height = 24, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); UIElement ic = im; if (o.App != null) Icons.App(o.App, (int)Math.Round(28 * T.Dpi), s => im.Source = s); else if (o.P != null) { im.Width = im.Height = 18; im.Source = Icons.Of(o.P, o.Dir, () => im.Source = Icons.Of(o.P, o.Dir, null)); } else ic = T.Svg(o.K == Tr._("계산") ? "M3,5.5 H13 M3,10.5 H13" : T.Grid4, 20, 1.7, T.Ink);
            var n = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; int at = q == "" || o.K == Tr._("계산") ? -1 : o.N.IndexOf(q, StringComparison.OrdinalIgnoreCase); if (at < 0) n.Text = o.N; else { n.Inlines.Add(o.N.Substring(0, at)); n.Inlines.Add(new System.Windows.Documents.Run(o.N.Substring(at, q.Length)) { Foreground = T.B("#a32413") }); n.Inlines.Add(o.N.Substring(at + q.Length)); } n.MaxWidth = 330;
            var b = new Border { Height = 46, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 0, 12, 0), Cursor = Cursors.Hand, Background = T.Clear, Child = T.Cols("28 auto * auto", ic, n.At(12, 0, 12, 0), T.Txt(o.S, 13, T.Mute), T.Txt(o.K, 13, T.Mute).At(10, 0, 0, 0)) }; if (o.P != null && !o.Dir && o.K == Tr._("파일")) b.ToolTip = Tr._("Ctrl+Enter: 파일 위치 열기");
            Point last = new Point(-1, -1); b.MouseMove += (s, e) => { var p = e.GetPosition(this); if (last.X >= 0 && (p - last).Length > 1 && On != i) { On = i; Mark(); } last = p; }; b.MouseLeftButtonUp += (s, e) => Do(i, false); return b;
        }
        void Mark() { for (int i = 0; i < list.Children.Count; i++) { var b = list.Children[i] as Border; if (b == null) continue; b.Background = i == On ? T.B("#ffedb0") : T.Clear; if (i == On) b.BringIntoView(); } }
        void Keys_(object s, KeyEventArgs e)
        {
            if (T.K(e) == Key.Escape) { e.Handled = true; Shut(); } else if ((T.K(e) == Key.Down || T.K(e) == Key.Up) && R.Count > 0) { e.Handled = true; On = (On + (T.K(e) == Key.Down ? 1 : -1) + R.Count) % R.Count; Mark(); } else if (T.K(e) == Key.Enter) { e.Handled = true; Do(On, (Keyboard.Modifiers & ModifierKeys.Control) != 0); }
        }
        public void Do(int i, bool alt)
        {
            if (i < 0 || i >= R.Count) return; var o = R[i]; Shut(); if (o.Id != null) M.Used(o.Id); if (o.Go != null) { M.Try(o.Go); return; } if (o.P == null) return; if (o.Dir) M.OpenOut(o.P, true); else if (alt) M.Reveal(o.P); else if (Scripts.Is(o.P)) { M.Reveal_(); M.Quick.Put(o.P); } else M.Try(() => Sh.Open(o.P));
        }
    }
}
