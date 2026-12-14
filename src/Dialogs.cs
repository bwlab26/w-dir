// 창 안에 뜨는 작은 창들: 프로그램 고르기, 폴더 고르기, 실행 결과, 미리 보기, 단축키, 설정, 프리셋
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WDir
{
    public sealed class Dialogs
    {
        readonly Grid layer; Border card; public string Kind = ""; Action runs; static MainWindow M { get { return MainWindow.I; } } public TextBox Box;
        public Dialogs(Grid host) { layer = new Grid { Background = T.Veil, Visibility = Visibility.Collapsed }; layer.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == layer) Shut(); }; Panel.SetZIndex(layer, 50); host.Children.Add(layer); Grid.SetRowSpan(layer, 9); }
        public bool Open { get { return layer.Visibility == Visibility.Visible; } }
        public UIElement Card { get { return card; } }
        public void Shut() { if (!Open) return; if (catching != null) { catching = null; M.RegHide(); } layer.Visibility = Visibility.Collapsed; layer.Children.Clear(); Kind = ""; runs = null; Box = null; M.Refocus(); }
        void Show(string kind, object title, UIElement body, double w, double maxH = 0)
        {
            if (kind == "look") ((FrameworkElement)body).Margin = new Thickness(((FrameworkElement)body).Margin.Left, ((FrameworkElement)body).Margin.Top, ((FrameworkElement)body).Margin.Right, 10); layer.Children.Clear(); Kind = kind; var t = title as string; var head = T.Cols("* auto", t != null ? T.Txt(t, 16, null, true) : (UIElement)title, Tap.Ico(T.X, Tr._("닫기 (Esc)"), Shut)); head.Margin = new Thickness(18, 9, 10, 9); card = new Border { Background = T.Paper, CornerRadius = new CornerRadius(11), Width = w, MaxHeight = maxH > 0 ? maxH : double.PositiveInfinity, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(20), Child = T.Rows("auto auto *", head, new Border { Height = 1, Background = T.Line }, body) }; layer.Children.Add(card); layer.Visibility = Visibility.Visible; M.Tray.CloseBig(); M.Refocus();
        }
        void Focus(TextBox b) { Box = b; b.Loaded += (s, e) => { b.Focus(); b.SelectAll(); }; }

        /* ---- 프로그램 고르기 ---- */
        public Func<string> AppsNow; // 시험용: 맞는 수/만든 줄 수
        public void Apps(int at)
        {
            var q = T.Input(Tr._("프로그램 이름"), 38); var list = new StackPanel(); var sc = new ScrollViewer { Height = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Focusable = false, Margin = new Thickness(-6, 8, -6, 0) }; List<App_> all = null, hits = new List<App_>(); int shown = 0, gen = 0; Action<int> fill = null; int px = (int)Math.Round(28 * T.Dpi);
            // 보이는 만큼만 줄을 만들고, 내리면 더 만든다. 아이콘도 지금 보이는 줄 것만 읽는다.
            Func<App_, UIElement> row = a =>
            {
                var x = a; int g = gen, has = St.O.apps.FindIndex(y => y.id == a.id); var im = new Image { Width = 24, Height = 24 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); RoutedEventHandler ld = null; ld = (s, e) => { im.Loaded -= ld; Icons.App(x, px, i => im.Source = i, () => g == gen); }; im.Loaded += ld;
                return new Tap(T.Cols("auto * auto", im, T.Txt(a.n).At(10, 0, 8, 0), has >= 0 ? T.Txt(at < 0 ? Tr._("삭제") : Tr._("있음"), 12.5, null, true).With(T.Red) : T.Txt(at < 0 ? Tr._("추가") : Tr._("선택"), 12.5, T.Mute)), () => { if (at >= 0) { if (M.Quick.AddApp(x, at)) Shut(); return; } int i = St.O.apps.FindIndex(y => y.id == x.id); if (i >= 0) M.Quick.DelApp(i); else M.Quick.AddApp(x); double o = sc.VerticalOffset; fill(shown); sc.ScrollToVerticalOffset(o); }).Look(T.Clear, T.Ink, T.Hover).Size(double.NaN, 40).Pad(8).R(7).Wide();
            };
            Action<int> more = n => { for (int end = Math.Min(hits.Count, shown + n); shown < end; shown++) list.Children.Add(row(hits[shown])); };
            fill = n => { gen++; list.Children.Clear(); shown = 0; if (all == null) { list.Children.Add(T.Txt(Tr._("설치된 프로그램을 읽는 중입니다."), 14, T.Mute).At(8, 14, 8, 14)); return; } string k = q.Text.Trim().ToLowerInvariant(); hits = k == "" ? all : all.Where(a => Hangul.Score(a.n, k) > 0).ToList(); more(Math.Max(n, 20)); if (hits.Count == 0) list.Children.Add(T.Txt(Tr._("맞는 프로그램이 없습니다."), 14, T.Mute).At(8, 14, 8, 14)); };
            sc.ScrollChanged += (s, e) => { if (shown < hits.Count && sc.VerticalOffset + sc.ViewportHeight > sc.ExtentHeight - 160) more(20); };
            var typing = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) }; typing.Tick += (s, e) => { typing.Stop(); sc.ScrollToVerticalOffset(0); fill(0); };
            q.TextChanged += (s, e) => { typing.Stop(); typing.Start(); }; var file = Tap.Btn(T.Txt(Tr._("PC에서 파일 선택"), 14, null, true), () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = Tr._("프로그램 (*.exe;*.lnk)|*.exe;*.lnk"), DereferenceLinks = false, Title = Tr._("프로그램 선택") }; if (d.ShowDialog(M) == true && M.Quick.AddApp(new App_ { n = Path.GetFileNameWithoutExtension(d.FileName), p = d.FileName }, at)) Shut(); }).Size(double.NaN, 38).At(0, 10, 0, 0); Show("app", at < 0 ? Tr._("프로그램 추가/삭제") : Tr._("다른 프로그램으로 바꾸기"), T.V(0, q, sc, file).At(18, 14, 18, 18), 420); Focus(q); fill(0); Sh.WithInstalled(L => { all = L; if (Kind == "app") fill(0); });
            AppsNow = () => hits.Count + "/" + shown;
        }

        /* ---- 모니터링 폴더 고르기 ---- */
        public void PickDir(int at)
        {
            var q = T.Input(Tr._("폴더 이름이나 주소"), 38); var list = new StackPanel(); string into = null; List<string> L = new List<string>(); Action fill = null; Action<string> take = p => { Shut(); M.Inbox.Eye(p, at); };
            fill = () => { list.Children.Clear(); string k = q.Text.Trim().Trim('"'); if (into != null && k == "") { string here = into; L = PaneView.Places(into.TrimEnd('\\') + "\\", "").ToList(); list.Children.Add(new Tap(T.Txt("‹  " + into, 13, null, true), () => { into = Path.GetDirectoryName(here); fill(); }).Look(T.Soft, T.Sub, T.Hover).Size(double.NaN, 34).Pad(10).R(7).Wide().Name_(Tr._("위로"))); } else if (k == "") L = St.B.panes.Select(p => p.At).Concat(PaneView.Known()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); else L = PaneView.Places(k, ""); foreach (var p in L.Take(80)) { string to = p; bool has = St.O.dirs.Any(d => St.Eq(d, p)); var b = new Tap(T.Cols("auto auto *", Pict(p), T.Txt(St.Name(p), 14, null, true).At(10, 0, 10, 0), T.Txt(has ? Tr._("모니터링 중") : Path.GetDirectoryName(p) ?? "", 12, T.Mute)), () => take(to)).Look(T.Clear, T.Ink, T.Hover).Size(double.NaN, 38).Pad(8).R(7).Wide(); b.IsEnabled = !has; list.Children.Add(T.Cols("* 32", b, Tap.Ico(T.Next, Tr._("안의 폴더 보기"), () => { into = to; q.Text = ""; fill(); }, 30, 14))); } if (L.Count == 0) list.Children.Add(T.Txt(Tr._("맞는 폴더가 없습니다."), 14, T.Mute).At(10, 14, 8, 14)); };
            q.TextChanged += (s, e) => fill(); q.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; string v = q.Text.Trim().Trim('"'); if (Directory.Exists(v)) take(Path.GetFullPath(v)); else if (v != "" && L.Count > 0) take(L[0]); }; var own = Tap.Btn(T.Txt(Tr._("윈도우 폴더 선택 창 열기"), 14, null, true), () => { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = Tr._("모니터링할 폴더") }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) take(d.SelectedPath); }).Size(double.NaN, 38).At(0, 10, 0, 0);
            Show("dir", at < 0 ? Tr._("모니터링할 폴더 추가") : Tr._("모니터링할 폴더 변경"), T.V(0, q, new ScrollViewer { Height = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Focusable = false, Margin = new Thickness(-6, 8, -6, 0) }, own).At(18, 14, 18, 18), 440); Focus(q); fill();
        }

        /* ---- 실행 결과 ---- */
        public void RunsChanged() { if (Kind == "out" && runs != null) runs(); }
        public void Runs()
        {
            var list = new StackPanel(); var sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Focusable = false, Padding = new Thickness(18, 14, 18, 12) }; var outs = new Dictionary<Run, TextBox>(); var states = new Dictionary<Run, TextBlock>(); string shape = "";
            runs = () =>
            {
                string now = string.Join("|", M.Quick.Runs.Select(r => r.GetHashCode() + ":" + r.Open + ":" + (r.State == "run"))); if (now != shape)
                {
                    shape = now; list.Children.Clear(); outs.Clear(); states.Clear(); foreach (var r in M.Quick.Runs)
                    {
                        var x = r; var st = T.Txt("", 14, null, true); states[r] = st; var when = T.Txt((r.Args == "" ? "" : r.Args + "   ") + r.At.ToString("HH:mm:ss"), 13, T.Mute); var top = new Tap(T.Cols("auto auto *", st, T.Txt(r.Name, 14, null, true).At(8, 0, 10, 0), when), () => { x.Open = !x.Open; runs(); }).Look(T.Paper, T.Ink, T.Soft).Size(double.NaN, 36).Pad(11).R(7).Wide(); when.HorizontalAlignment = HorizontalAlignment.Right; var v = T.V(0, top); if (r.Open) { var o = new TextBox { IsReadOnly = true, BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = T.Line, Background = T.Soft, FontFamily = T.Mono, FontSize = 14, Padding = new Thickness(10), TextWrapping = TextWrapping.Wrap, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Foreground = T.Ink }; outs[r] = o; v.Children.Add(o); if (r.State == "run") { var h = new Tap(T.Txt(Tr._("중지"), 13, null, true), () => x.Stop()).Look(T.Red, Brushes.White, T.Danger).Size(64, 30); h.HorizontalAlignment = HorizontalAlignment.Left; v.Children.Add(h.At(9, 9, 9, 9)); } } list.Children.Add(new Border { BorderBrush = T.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = v, Margin = new Thickness(0, 0, 0, 7) });
                    }
                }
                foreach (var s in states) { s.Value.Text = QuickBox.StateWord(s.Key.State) + (s.Key.Sec > 0 ? " " + s.Key.Sec.ToString("0.0") + Tr._("초") : ""); s.Value.With(QuickBox.StateColor(s.Key.State)); } foreach (var o in outs) { string t = o.Key.Text; if (t == "") t = o.Key.State == "run" ? "…" : Tr._("(출력 없음)"); if (o.Value.Text != t) { o.Value.Text = t; if (o.Key.State == "run") o.Value.ScrollToEnd(); } }
            }; var f = runs; Show("out", Tr._("실행 결과"), sc, 620, Math.Max(300, M.ActualHeight * .84)); runs = f; runs();
        }

        /* ---- 미리 보기 ---- */
        static readonly string[] Pics = { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".ico", ".tif", ".tiff" }, Texts = { ".txt", ".md", ".csv", ".json", ".log", ".ini", ".xml", ".html", ".htm", ".css", ".js", ".py", ".bat", ".cmd", ".ps1", ".cs", ".sql", ".yml", ".yaml", ".reg", ".eml" };
        public void Look(string p)
        {
            var f = new FileInfo(p); string ext = f.Extension.ToLowerInvariant(); UIElement body; double w = 680; string info = f.Exists ? St.Fmt(f.Length) + "  ·  " + f.LastWriteTime.ToString("yyyy-MM-dd HH:mm") : Tr._("폴더  ·  ") + Directory.GetLastWriteTime(p).ToString("yyyy-MM-dd HH:mm"); try
            {
                if (f.Exists && Pics.Contains(ext)) { BitmapSource b = TrayBar.Load(p, 0); w = Math.Max(360, Math.Min(M.ActualWidth - 60, Math.Min(1000, b.PixelWidth + 40))); info += "  ·  " + b.PixelWidth + " × " + b.PixelHeight; body = new Image { Source = b, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(12), MaxHeight = M.ActualHeight * .7 }; }
                else if (f.Exists && (Texts.Contains(ext) || f.Length < 200000 && Plain(p))) body = new TextBox { Text = ReadText(p), IsReadOnly = true, BorderThickness = new Thickness(0), FontSize = 15, Padding = new Thickness(16), TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = M.ActualHeight * .66, FontFamily = ext == ".txt" || ext == ".md" ? T.Font : T.Mono, Foreground = T.Ink, Background = T.Paper };
                else if (!f.Exists) { var L = Entry.List(p); L.Sort(Entry.By("n", true)); body = new TextBlock { Text = L.Count == 0 ? Tr._("빈 폴더입니다.") : string.Join("\n", L.Take(40).Select(x => (x.Dir ? "📁 " : "") + x.Name)) + (L.Count > 40 ? "\n… " + Tr.F("모두 {0}개", "{0} items in total", L.Count) : ""), FontSize = 14, LineHeight = 24, Margin = new Thickness(20), TextTrimming = TextTrimming.CharacterEllipsis }; }
                else body = Big(p);
            }
            catch (Exception) { body = Big(p); }
            Show("look", T.V(1, T.Txt(St.Base(p), 15, null, true), T.Txt(info, 12.5, T.Mute)), body, w);
        }
        public static Image Pict(string p) { var im = new Image { Width = 16, Height = 16 }; im.Source = Icons.Of(p, true, () => im.Source = Icons.Of(p, true, null)); return im; }
        static UIElement Big(string p) { var im = new Image { Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Center }; Icons.App(new App_ { p = p }, 192, s => im.Source = s); var b = Tap.Btn(Tr._("연결된 프로그램으로 열기"), () => { M.Dlg.Shut(); M.Try(() => Sh.Open(p)); }); b.HorizontalAlignment = HorizontalAlignment.Center; return T.V(16, im, b).At(20, 28, 20, 28); }
        static bool Plain(string p) { var b = new byte[4096]; using (var f = File.OpenRead(p)) { int n = f.Read(b, 0, b.Length); for (int i = 0; i < n; i++) if (b[i] == 0) return false; return n > 0; } }
        public static string ReadText(string p)
        {
            byte[] b; using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { b = new byte[(int)Math.Min(f.Length, 1 << 20)]; int g = 0; for (int n; g < b.Length && (n = f.Read(b, g, b.Length - g)) > 0;) g += n; } if (b.Length >= 2 && (b[0] == 0xff && b[1] == 0xfe || b[0] == 0xfe && b[1] == 0xff)) return (b[0] == 0xff ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(b, 2, b.Length - 2); int o = b.Length >= 3 && b[0] == 0xef && b[1] == 0xbb && b[2] == 0xbf ? 3 : 0;
            int end = b.Length; if (end == 1 << 20) { while (end > 0 && (b[end - 1] & 0xc0) == 0x80) end--; if (end > 0 && b[end - 1] >= 0xc0) end--; } try { return new UTF8Encoding(false, true).GetString(b, o, end - o); } catch { return Encoding.GetEncoding(949).GetString(b); }
        }
        public void View(Clip c)
        {
            UIElement body; double w = 720; if (c.Image) { if (!File.Exists(c.File)) { M.Toast(Tr._("이미지 파일이 없어졌습니다.")); return; } w = Math.Max(420, Math.Min(M.ActualWidth - 60, Math.Min(1000, c.W + 40))); body = new Image { Source = TrayBar.Load(c.File, 0), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxHeight = M.ActualHeight * .64, Margin = new Thickness(10) }; } else body = new TextBox { Text = c.Text, IsReadOnly = true, BorderThickness = new Thickness(0), FontSize = 18, Padding = new Thickness(18), TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = M.ActualHeight * .62, Foreground = T.Ink, Background = T.Paper };
            string at = St.B.A.At; var foot = T.H(8, Tap.Dark(Tr._("복사"), () => { M.Tray.Again(c); Shut(); }), Tap.Btn(Tr.F("{0}에 파일로 저장", "Save as file in {0}", St.Name(at)), () => { Shut(); M.SaveItem(c, at); })); Show("view", T.V(1, T.Txt(c.Image ? St.Base(c.File) : Tr._("글"), 15, null, true), T.Txt((c.Image ? c.W + " × " + c.H + "  ·  " : c.Text.Length.ToString("#,0") + Tr._("자  ·  ")) + St.Ago(c.At), 12.5, T.Mute)), T.Rows("* auto", body, new Border { BorderBrush = T.Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(14, 10, 14, 10), Child = foot }), w); ViewC = c;
        }
        public Clip ViewC;

        static readonly string[] FIXED = { "Ctrl|Ctrl", Tr._("실행 창: 이름 몇 글자로 프로그램, 스크립트, 폴더, 파일 열기"), "Ctrl|1 ~ 9", Tr._("그 번호 칸 고르기"), "Tab", Tr._("다음 칸 고르기 (Shift+Tab은 앞 칸)"), Tr._("글자"), Tr._("그 글자로 시작하는 이름으로 이동 (숫자·초성도 됨)"), "Alt", Tr._("누르고 있으면 단축키 안내"), "Alt|1 ~ 9", Tr._("프리셋 불러오기"), Tr._("Ctrl|휠"), Tr._("보기 크기 바꾸기"), "test*.hwp", Tr._("찾을 때 별표는 아무 글자"), "-(a b c)", Tr._("찾을 때 a, b, c가 든 것은 제외") };
        Cmd catching; ScrollViewer keysSv; public Cmd Catching { get { return catching; } }
        static UIElement Chips(string g) { var p = g.Split('+'); return T.H(4, p.Select((x, i) => (UIElement)T.Kbd(i == p.Length - 1 ? KeyMap.Show(x) : x)).ToArray()); }
        /// 단축키 창. 줄을 누르면 새 키를 기다린다.
        public void Keys()
        {
            double at = Kind == "keys" && keysSv != null ? keysSv.VerticalOffset : 0; var v = new StackPanel { Margin = new Thickness(14, 0, 14, 16) };
            v.Children.Add(T.Txt(Tr._("줄을 누르고 새 키를 누르면 바뀝니다."), 13, T.Mute).At(6, 0, 0, 8));
            foreach (var c in KeyMap.All)
            {
                var cmd = c; string g = KeyMap.Of(c.Id); bool on = catching == c, changed = g != c.Def;
                UIElement keys = on ? T.Txt(Tr._("새 키를 누르세요 · Esc 취소"), 13, T.Ink, true) : g == "" ? T.Txt(Tr._("없음"), 13, T.Mute) : Chips(g);
                var row = new Tap(T.Cols("200 *", keys, T.Txt(c.Name)), () => StartCatch(cmd.Id)).Look(on ? T.Pale : T.Clear, T.Ink, on ? T.Pale : T.Hover).Size(double.NaN, 36).Pad(8).R(6).Wide().Name_(Tr._("눌러서 키 바꾸기"));
                var back = changed && !on ? (UIElement)Tap.Btn(T.Txt(Tr._("기본값 ") + KeyMap.Show(c.Def), 12.5), () => { var o = KeyMap.Find(cmd.Def); if (o != null && o != cmd) KeyMap.Set(o.Id, ""); KeyMap.Set(cmd.Id, cmd.Def); Done(cmd, o); }).Size(double.NaN, 28).Pad(8) : null;
                v.Children.Add(new Border { BorderBrush = T.B("#ebebe5"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 2, 0, 2), Child = T.Cols("* auto", row, back == null ? null : ((FrameworkElement)back).At(6, 0, 0, 0)) });
            }
            if (St.O.keys != null && St.O.keys.Count > 0) { var all = Tap.Btn(Tr._("모두 기본값으로"), () => { St.O.keys.Clear(); St.Save(); catching = null; M.RegHide(); M.KeyLabels(); Keys(); }); all.HorizontalAlignment = HorizontalAlignment.Left; v.Children.Add(all.At(6, 12, 0, 0)); }
            v.Children.Add(T.Txt(Tr._("바꿀 수 없는 키"), 14, null, true).At(6, 22, 0, 6));
            for (int i = 0; i < FIXED.Length; i += 2) v.Children.Add(new Border { BorderBrush = T.B("#ebebe5"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(8, 7, 8, 7), Child = T.Cols("200 *", T.H(4, FIXED[i].Split('|').Select(k => (UIElement)T.Kbd(k)).ToArray()), T.Txt(FIXED[i + 1], 14, T.Sub)) });
            keysSv = new ScrollViewer { Content = v, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; var sv = keysSv; Show("keys", Tr._("단축키"), sv, 660, Math.Max(300, M.ActualHeight * .86)); if (at > 0) sv.Loaded += (s, e) => sv.ScrollToVerticalOffset(at);
        }
        public void StartCatch(string id) { catching = KeyMap.Get(id); M.UnHide(); Keys(); }
        void Done(Cmd cmd, Cmd other) { St.Save(); if (other != null && other != cmd && other.Def != "") M.Toast("'" + other.Name + Tr._("'에 쓰던 키라 그쪽은 비워 두었습니다.")); M.RegHide(); M.KeyLabels(); Keys(); }
        /// 키를 기다리는 중이면 받는다
        public bool Catch(Key k, bool c, bool sh, bool alt)
        {
            if (Kind != "keys" || catching == null) return false; if (KeyMap.Lone(k)) return true; var cmd = catching;
            if (k == Key.Escape && !c && !sh && !alt) { catching = null; M.RegHide(); Keys(); return true; }
            string g = KeyMap.Gesture(k, c, sh, alt), nice = KeyMap.Show(g).Replace(" ", "+"), why = KeyMap.Fixed(k, c, sh, alt);
            if (why != null) { M.Toast(nice + Tr._(" 는 '") + why + Tr._("'에 쓰여 고를 수 없습니다.")); return true; }
            if (cmd.Id == "hide" && !c && !alt) { M.Toast(Tr._("숨기기 키는 Ctrl이나 Alt를 함께 눌러야 합니다. 다른 프로그램을 쓰는 중에도 듣는 키라서요.")); return true; }
            catching = null; var other = KeyMap.Find(g); if (other != null && other != cmd) KeyMap.Set(other.Id, ""); KeyMap.Set(cmd.Id, g); Done(cmd, other); return true;
        }

        /* ---- 설정 ---- */
        /// 검색 서비스를 설치한 PC에서만 보인다
        UIElement SearchRow()
        {
            if (!Svc.Installed) return new Border(); Tap b = null; b = Tap.Btn(Tr._("제거"), () => { b.IsEnabled = false; System.Threading.ThreadPool.QueueUserWorkItem(_ => { string no = IndexClient.I.Remove(); M.Dispatcher.BeginInvoke(new Action(() => { M.Toast(no == null ? Tr._("검색 서비스를 제거했습니다.") : Tr._("검색 서비스를 제거하지 못했습니다. ") + no); if (Kind == "set") Settings(); })); }); });
            return T.Cols("* auto", T.V(1, T.Txt(Tr._("PC 전체 검색 서비스"), 14, null, true), T.Txt(Tr._("설치됨. W-Dir를 쓰는 동안만 실행됩니다."), 13, T.Mute)), b.Size(double.NaN, 36));
        }
        /// 언어 고르기. 이름은 늘 그 언어로 적는다. 바꾸면 다시 시작한다.
        UIElement LangRow()
        {
            var h = T.H(0); string now = Tr.En ? "en" : "ko";
            foreach (var p in new[] { new[] { "ko", "한국어" }, new[] { "en", "English" } }) { string k = p[0]; bool on = k == now; var b = new Tap(T.Txt(p[1], 14, null, on), () => { if (k == now) return; St.O.lang = k; St.Save(); M.Toast(k == "en" ? "Restarting in English…" : "한국어로 다시 시작합니다…"); M.After(600, M.Restart); }).Look(on ? T.Ink : T.Soft, on ? Brushes.White : T.Ink, on ? T.Ink : T.Hover).Size(double.NaN, 34).Pad(16).R(7).Name_(p[1]); h.Children.Add(b.At(0, 0, 6, 0)); }
            return T.Cols("* auto", T.Txt("언어 · Language", 14, null, true), h);
        }
        public void Settings()
        {
            Func<string, Func<string>, Action<string>, string, UIElement> path = (name, get, set, filter) => { var b = T.Input("", 36); b.Text = St.Show(get()); var ok = T.Txt("", 13, null, true); Action mark = () => { bool y = File.Exists(St.Real(b.Text.Trim('"', ' '))); ok.Text = y ? Tr._("찾음") : Tr._("없음"); ok.With(y ? T.OkC : T.Red); }; mark(); b.TextChanged += (s, e) => { mark(); set(St.Real(b.Text.Trim('"', ' '))); St.Save(); }; b.AllowDrop = true; b.PreviewDragOver += (s, e) => { var L = Drag.FilesOf(e); if (L != null) { e.Effects = e.AllowedEffects & DragDropEffects.Copy; e.Handled = true; } }; b.PreviewDrop += (s, e) => { var L = Drag.FilesOf(e); if (L != null) { b.Text = L[0]; e.Handled = true; e.Effects = DragDropEffects.None; } }; return T.V(5, T.Cols("* auto", T.Txt(name, 14, null, true), ok), T.Cols("* auto", b, Tap.Btn(Tr._("찾아보기"), () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = filter }; if (d.ShowDialog(M) == true) b.Text = d.FileName; }).Size(double.NaN, 36).At(6, 0, 0, 0))); };
            var tab = new CheckBox { IsChecked = St.O.tabs, VerticalAlignment = VerticalAlignment.Center, Focusable = false }; var row = new Tap(T.Cols("24 *", tab, T.V(1, T.Txt(Tr._("칸 안에 탭 사용"), 14, null, true), T.Txt(Tr._("한 칸에 폴더 여러 개를 탭으로 열기"), 13, T.Mute))), () => { St.O.tabs = !St.O.tabs; tab.IsChecked = St.O.tabs; St.Save(); M.Looks(); }).Look(T.Soft, T.Ink, T.Hover).Size(double.NaN, 52).Pad(12).R(8).Wide(); tab.IsHitTestVisible = false;
            var auto = Tap.Btn(Tr._("자동으로 찾기"), () => { St.O.py = Scripts.FindPython() ?? ""; St.O.ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"); St.Save(); Settings(); }); auto.HorizontalAlignment = HorizontalAlignment.Left; Show("set", Tr._("설정"), T.V(16, LangRow(), row, path(Tr._("파이썬"), () => St.O.py, v => St.O.py = v, Tr._("python.exe|python*.exe|모든 파일|*.*")), path(Tr._("파워쉘"), () => St.O.ps, v => St.O.ps = v, Tr._("파워쉘|powershell.exe;pwsh.exe|모든 파일|*.*")), auto, SearchRow(), T.Txt("W-Dir " + Ver.Num + " · " + Ver.Built + Tr._(" 빌드"), 12.5, T.Mute)).At(18, 16, 18, 20), 520);
        }
    }

    /// 프리셋 목록
    public sealed class PreBox
    {
        public readonly Popup Pop; readonly StackPanel list = new StackPanel(); public TextBox New, Name; int edit = -1; static MainWindow M { get { return MainWindow.I; } }
        public PreBox(FrameworkElement at) { Pop = new Popup { PlacementTarget = at, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, Child = new Border { Background = T.Paper, CornerRadius = new CornerRadius(9), BorderBrush = T.Edge, BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 14, 16), Effect = T.Shadow(16, 5, .22), Width = 520, Padding = new Thickness(10), Child = new ScrollViewer { MaxHeight = 520, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Focusable = false } } }; Pop.Closed += (s, e) => { edit = -1; closed = DateTime.Now; }; }
        public void Edit(int i) { edit = i; Fill(); } // 시험용
        DateTime closed; public void Toggle() { if (Pop.IsOpen || (DateTime.Now - closed).TotalMilliseconds < 250) { Pop.IsOpen = false; return; } Fill(); Pop.HorizontalOffset = ((FrameworkElement)Pop.PlacementTarget).ActualWidth - 520; Pop.IsOpen = true; New.Focus(); }
        public void Fill()
        {
            list.Children.Clear(); New = T.Input(Tr._("프리셋 이름"), 36); New.KeyDown += (s, e) => { if (T.K(e) == Key.Enter) { e.Handled = true; M.SavePre(New.Text.Trim(), -1); Fill(); } else if (T.K(e) == Key.Escape) Pop.IsOpen = false; }; list.Children.Add(T.Cols("* auto", New, Tap.Dark(T.H(8, T.Txt(Tr._("지금 상태 저장"), 14, null, true), T.Kbd("Enter")), () => { M.SavePre(New.Text.Trim(), -1); Fill(); }, 36).At(6, 0, 0, 0)).At(0, 0, 0, 8)); var O = St.O.pres;
            for (int i = 0; i < O.Count; i++)
            {
                int k = i; var v = O[i]; bool mine = St.B.pn == v.name, ch = mine && !M.SamePre(v); if (edit == i) { Name = T.Input("", 36); Name.Text = v.name; bool end = false; var nb = Name; Action<bool> fin = ok => { if (end) return; end = true; string t = nb.Text.Trim(); edit = -1; if (ok && t != v.name && O.Any(z => z != v && z.name == t)) M.Toast(Tr._("같은 이름의 프리셋이 있습니다: ") + t); else if (ok && t != "") { foreach (var b in St.O.boards) if (b.pn == v.name) b.pn = t; v.name = t; St.Save(); } Fill(); }; Name.KeyDown += (s, e) => { if (T.K(e) == Key.Enter || T.K(e) == Key.Escape) { e.Handled = true; fin(T.K(e) == Key.Enter); } }; Name.LostKeyboardFocus += (s, e) => fin(true); Name.Loaded += (s, e) => { nb.Focus(); nb.SelectAll(); }; list.Children.Add(T.Cols("* auto", Name, Tap.Dark(T.H(8, T.Txt(Tr._("확인"), 14, null, true), T.Kbd("Enter")), () => fin(true), 36).Name_(Tr._("이름 바꾸기 (Esc는 취소)")).At(6, 0, 0, 0)).At(0, 4, 0, 4)); continue; }
                var nm = new TextBlock { FontSize = 14, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis }; nm.Inlines.Add(v.name); if (mine) nm.Inlines.Add(new System.Windows.Documents.Run(Tr._("   사용 중")) { FontSize = 12, Foreground = T.OkC }); var load = new Tap(T.Cols("auto * auto", Mini(v), T.V(1, nm, T.Txt(v.panes.Count + Tr._("칸 · ") + string.Join(", ", v.panes.Select(p => St.Name(p.tabs[Math.Min(p.t, p.tabs.Count - 1)]))), 12, T.Mute)).At(11, 0, 8, 0), i < 9 ? T.Kbd("Alt " + (i + 1)) : null), () => { Pop.IsOpen = false; M.LoadPre(k); }).Look(T.Clear, T.Ink, T.Hover).Size(double.NaN, 52).Pad(8).R(8).Wide().Name_(Tr._("지금 작업 공간에 불러옵니다"));
                Func<string, Action, bool, Tap> small = (t, a, up) => new Tap(T.Txt(t, 13, null, up), a).Look(up ? T.Green : T.Clear, up ? Brushes.White : T.Sub, up ? T.Green2 : T.Ink, Brushes.White).Size(double.NaN, 30).Pad(8); var x = Tap.Ico(T.X, Tr._("삭제"), () => { M.DelPre(k); Fill(); }, 28, 14); list.Children.Add(T.Cols("* auto auto auto", load, small(Tr._("업데이트"), () => { M.SavePre(v.name, k); Fill(); }, ch).Name_(Tr._("이 프리셋을 지금 열린 폴더와 배치로 바꿉니다")).At(4, 0, 0, 0), small(Tr._("이름"), () => { edit = k; Fill(); }, false).At(2, 0, 0, 0), x));
            }
            if (O.Count == 0) list.Children.Add(new TextBlock { Text = Tr._("열어 둔 폴더, 칸 배치, 확장자·숨김 파일 보기를 함께 저장합니다. 다음부터 한 번에 그대로 열립니다."), FontSize = 13, Foreground = T.Mute, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 4, 4, 6) });
        }
        static UIElement Mini(Preset v)
        {
            var c = new Canvas { Width = 54, Height = 36, VerticalAlignment = VerticalAlignment.Center }; int n = v.panes.Count; var R = new Dictionary<int, Rect>(); if (v.lay == "strip" || v.tree == null) for (int i = 0; i < n; i++) R[i] = new Rect((double)i / n, 0, 1.0 / n, 1); else v.tree.Rects(new Rect(0, 0, 1, 1), 0, R, null); for (int i = 0; i < n; i++) { Rect q; if (!R.TryGetValue(i, out q)) continue; var b = new Border { Width = Math.Max(1, q.Width * 54 - 2), Height = Math.Max(1, q.Height * 36 - 2), CornerRadius = new CornerRadius(2), Background = T.Pane(i) }; Canvas.SetLeft(b, q.X * 54 + 1); Canvas.SetTop(b, q.Y * 36 + 1); c.Children.Add(b); } return c;
        }
    }
}
