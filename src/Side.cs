// 왼쪽 줄: 빠른 실행(프로그램, 스크립트)과 새 파일
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WDir
{
    public sealed class QuickBox : Border
    {
        public void EditScr(int i) { edit = i; Refresh(); } // 시험용
        readonly StackPanel box = new StackPanel(); public Scr Load; public int LoadAt = -1; int edit = -1; public readonly List<Run> Runs = new List<Run>(); public TextBox Arg, NameBox; readonly Border res = new Border(); static MainWindow M { get { return MainWindow.I; } }
        public QuickBox() { Child = box; AllowDrop = true; Background = T.Clear; CornerRadius = new CornerRadius(8); DragOver += Over; DragEnter += Over; DragLeave += (s, e) => Glow(false); Drop += Dropped; }
        void Glow(bool on) { Background = on ? T.Paler : T.Clear; BorderBrush = T.Ink; BorderThickness = new Thickness(0); box.Opacity = 1; Hint(on); }
        /// 스크립트가 하나라도 있으면 "여기에 놓으세요" 상자는 끌어 올 때만 보인다(agy 피드백: 늘 한 줄을 차지). 끄기는 살짝 늦춰 자식 사이를 지날 때 깜빡이지 않게
        Border hint; System.Windows.Threading.DispatcherTimer hintT; public void DragGlow(bool on) { Glow(on); } public bool HintShown { get { return hint != null && hint.Visibility == Visibility.Visible; } }
        void Hint(bool on) { if (hint == null) return; if (hintT == null) { hintT = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; hintT.Tick += (s, e) => { hintT.Stop(); if (St.O.scripts.Count > 0) hint.Visibility = Visibility.Collapsed; }; } hintT.Stop(); if (on) hint.Visibility = Visibility.Visible; else if (St.O.scripts.Count > 0) hintT.Start(); }
        public static string StateWord(string s) { return s == "run" ? Tr._("실행 중") : s == "ok" ? Tr._("완료") : s == "bad" ? Tr._("오류") : Tr._("중지됨"); }
        public static Brush StateColor(string s) { return s == "run" ? T.RunC : s == "ok" ? T.OkC : T.Red; }

        public void Refresh()
        {
            string typed = Arg != null && Load != null ? Arg.Text : null; if (typed != null) Load.a = typed; box.Children.Clear(); NameBox = null; hint = null; var O = St.O;
            var hintT = T.Txt(Tr._("빠른 실행"), 14, T.B("#74746c")); box.Children.Add(new Tap(T.Cols("auto * auto", T.Svg(T.Find, 16, 1.9, T.Mute), hintT.At(8, 0, 0, 0), T.Kbd(Tr._("Ctrl 두 번"))), () => M.Launch()).Look(T.Paper, T.Mute, T.Paper).Edge(T.Edge, T.Ink).Size(double.NaN, 36).Pad(10).R(8).Wide().Name_(Tr._("프로그램, 스크립트, 폴더, 파일을 이름으로 찾아 바로 엽니다 (Ctrl 두 번)")).At(8, 2, 8, 8));
            var w = new WrapPanel { Margin = new Thickness(6, 0, 6, 6) }; for (int i = 0; i < O.apps.Count; i++) w.Children.Add(AppTile(O.apps[i], i)); var plus = new Tap(T.Svg(T.Plus, 16, 1.9, T.Mute), () => M.Dlg.Apps(-1)).Look(T.Clear, T.Mute, T.Paper, T.Ink).Edge(T.Edge, T.Ink).Size(34, 34).R(8).Name_(Tr._("프로그램 추가/삭제. exe 파일을 끌어 놓아도 됩니다")); w.Children.Add(plus.At(2, 3, 0, 1)); box.Children.Add(w);
            for (int i = 0; i < O.scripts.Count; i++) box.Children.Add(LoadAt == i && Load != null && edit != i ? RunBox() : Row(O.scripts[i], i)); if (Load != null && LoadAt < 0) box.Children.Add(RunBox()); else if (Load == null) box.Children.Add(hint = new Border { Visibility = O.scripts.Count > 0 ? Visibility.Collapsed : Visibility.Visible, Margin = new Thickness(8, 4, 8, 2), Padding = new Thickness(8, 5, 8, 6), BorderBrush = T.Edge2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Child = new TextBlock { Text = Tr._("py, bat, ps1 파일을 여기에"), FontSize = 13, Foreground = T.Mute, TextAlignment = TextAlignment.Center } });
            box.Children.Add(res); Result(); if (NameBox != null) { NameBox.Focus(); NameBox.SelectAll(); }
        }
        FrameworkElement AppTile(App_ a, int i)
        {
            var img = new Image { Width = 28, Height = 28, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); Icons.App(a, (int)Math.Round(28 * T.Dpi), s => img.Source = s); var b = new Tap(img, () => M.StartApp(a, null)).Look(T.Clear, T.Ink, T.B("#dcdcd4")).Size(36, 36).R(8).Name_(a.n); b.ToolTip = a.n + Tr._("\n파일을 끌어 놓으면 이 프로그램으로 엽니다");
            var x = new Tap(T.Svg(T.X, 9, 2.6, Brushes.White), () => DelApp(i)).Look(T.Ink, Brushes.White, T.Red).Size(17, 17).R(9).Name_(Tr._("삭제")); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new Thickness(0, -5, -5, 0); x.Visibility = Visibility.Hidden; var g = new Grid { Width = 36, Height = 36, Margin = new Thickness(0, 2, 3, 2), AllowDrop = true, Background = T.Clear }; var ring = new Border { CornerRadius = new CornerRadius(8), BorderBrush = T.Amber, BorderThickness = new Thickness(3), Visibility = Visibility.Hidden, IsHitTestVisible = false }; g.Children.Add(b); g.Children.Add(ring); g.Children.Add(x);
            g.MouseEnter += (s, e) => x.Visibility = Visibility.Visible; g.MouseLeave += (s, e) => x.Visibility = Visibility.Hidden; Point at = new Point(); bool down = false; g.PreviewMouseLeftButtonDown += (s, e) => { at = e.GetPosition(g); down = !x.IsMouseOver; }; g.PreviewMouseMove += (s, e) => { if (down && e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(g) - at).Length > 5) { down = false; b.ReleaseMouseCapture(); Drag.StartOrder(g, "apps", i); } };
            g.MouseRightButtonUp += (s, e) => { e.Handled = true; M.Pop(null, Tr._("실행"), "", (Action)(() => M.StartApp(a, null)), Tr._("다른 프로그램으로 바꾸기"), "", (Action)(() => M.Dlg.Apps(i)), null, Tr._("삭제"), "", (Action)(() => DelApp(i))); };
            DragEventHandler over = (s, e) => { e.Handled = true; var L = Drag.FilesOf(e); bool mv = Drag.Order == "apps" && Drag.OrderAt != i; ring.Visibility = L != null || mv ? Visibility.Visible : Visibility.Hidden; e.Effects = L != null ? e.AllowedEffects & DragDropEffects.Copy : mv ? DragDropEffects.Move : DragDropEffects.None; if (L != null && e.Effects == DragDropEffects.None) e.Effects = e.AllowedEffects; M.ClearAims(); Glow(false); }; g.DragOver += over; g.DragEnter += over; g.DragLeave += (s, e) => ring.Visibility = Visibility.Hidden;
            g.Drop += (s, e) => { e.Handled = true; ring.Visibility = Visibility.Hidden; if (Drag.Order == "apps") { int f = Drag.OrderAt; M.Later(() => { var t = St.O.apps[f]; St.O.apps.RemoveAt(f); St.O.apps.Insert(Math.Min(i, St.O.apps.Count), t); Keep(); }); return; } var L = Drag.FilesOf(e); e.Effects = DragDropEffects.None; if (L != null) M.Later(() => M.StartApp(a, L)); }; return g;
        }
        FrameworkElement Row(Scr v, int i)
        {
            bool ok = Scripts.Is(v.p); var play = new Tap(new TextBlock { Text = "▶", FontSize = 11, Foreground = Brushes.White, Tag = Brushes.White }, () => Go(v.p, v.a, v.n)).Look(T.Green, Brushes.White, T.Green2).Size(24, 24).R(6).Name_(Tr._("바로 실행")); if (edit == i) { NameBox = T.Input("", 28); NameBox.Text = v.n; NameBox.FontSize = 13; bool end = false; Action<bool> fin = k => { if (end) return; end = true; string t = NameBox == null ? "" : NameBox.Text.Trim(); edit = -1; if (k && t != "") v.n = t; Keep(); }; NameBox.LostKeyboardFocus += (s, e) => fin(true); NameBox.KeyDown += (s, e) => { if (T.K(e) == Key.Enter || T.K(e) == Key.Escape) { e.Handled = true; fin(T.K(e) == Key.Enter); M.Refocus(); } }; return T.Cols("auto *", play, T.Enter(NameBox).At(8, 0, 4, 0)).At(8, 2, 6, 2); }
            var t1 = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, FontSize = 14, Opacity = ok ? 1 : .45 }; t1.Inlines.Add(v.n); if (v.a != "") t1.Inlines.Add(new System.Windows.Documents.Run("  " + v.a) { FontSize = 12, Foreground = T.Mute }); var x = Tap.Ico(T.X, Tr._("목록에서 빼기 (파일은 그대로)"), () => DelScr(i), 24, 14); x.Visibility = Visibility.Hidden; var g = T.Cols("auto * auto", play, t1.At(8, 0, 0, 0), x); var b = new Border { Child = g, Height = 32, Padding = new Thickness(8, 0, 4, 0), CornerRadius = new CornerRadius(6), Background = T.Clear, Cursor = Cursors.Hand, AllowDrop = true, ToolTip = v.p + (v.a == "" ? "" : " " + v.a) + (ok ? Tr._("\n클릭하면 인자를 수정합니다") : Tr._("\n파일을 찾을 수 없습니다")) };
            b.MouseEnter += (s, e) => { b.Background = T.Hover; x.Visibility = Visibility.Visible; }; b.MouseLeave += (s, e) => { b.Background = T.Clear; x.Visibility = Visibility.Hidden; }; Point at = new Point(); bool down = false; b.MouseLeftButtonDown += (s, e) => { at = e.GetPosition(b); down = true; }; b.MouseMove += (s, e) => { if (down && e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(b) - at).Length > 5) { down = false; Drag.StartOrder(b, "scripts", i); } }; b.MouseLeftButtonUp += (s, e) => { if (down) { down = false; Put(v.p, v.a, i); } };
            b.MouseRightButtonUp += (s, e) => { e.Handled = true; M.Pop(null, Tr._("실행"), "", (Action)(() => Go(v.p, v.a, v.n)), Tr._("콘솔 창에서 실행"), "", (Action)(() => M.Try(() => Scripts.InConsole(v.p, v.a))), Tr._("인자 수정"), "", (Action)(() => Put(v.p, v.a, i)), Tr._("이름 바꾸기"), "", (Action)(() => { edit = i; Refresh(); }), null, Tr._("파일 위치 열기"), "", (Action)(() => M.Reveal(v.p)), Tr._("목록에서 빼기"), "", (Action)(() => DelScr(i))); };
            b.DragOver += (s, e) => { if (Drag.Order != "scripts") return; e.Handled = true; e.Effects = DragDropEffects.Move; b.Background = T.Paler; }; b.DragLeave += (s, e) => b.Background = T.Clear; b.Drop += (s, e) => { if (Drag.Order != "scripts") return; e.Handled = true; int f = Drag.OrderAt; M.Later(() => { var z = St.O.scripts[f]; St.O.scripts.RemoveAt(f); St.O.scripts.Insert(Math.Min(i, St.O.scripts.Count), z); if (LoadAt >= 0) { Load = null; LoadAt = -1; } Keep(); }); }; return b.At(0, 0, 0, 0);
        }
        FrameworkElement RunBox()
        {
            string nm = LoadAt >= 0 ? St.O.scripts[LoadAt].n : St.Base(Load.p); Arg = T.Input(Tr._("인자 (없으면 비워 두세요)"), 32); Arg.FontSize = 13; Arg.Text = Load.a; Arg.AllowDrop = true; Arg.ToolTip = Tr._("파일을 끌어 놓으면 경로가 들어갑니다"); var box2 = Arg; Arg.KeyDown += (s, e) => { if (T.K(e) == Key.Enter) { e.Handled = true; Go(Load.p, box2.Text, nm); } else if (T.K(e) == Key.Escape) { e.Handled = true; Unload(); M.Refocus(); } };
            Arg.PreviewDragOver += (s, e) => { var L = Drag.FilesOf(e); if (L == null) return; e.Handled = true; e.Effects = (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : e.AllowedEffects; box2.BorderBrush = T.Amber; M.ClearAims(); Glow(false); }; Arg.DragLeave += (s, e) => box2.BorderBrush = T.Edge; Arg.PreviewDrop += (s, e) => { var L = Drag.FilesOf(e); if (L == null) return; e.Handled = true; e.Effects = DragDropEffects.None; box2.BorderBrush = T.Edge; string add = string.Join(" ", L.Select(Sh.Quote)); box2.Text = (box2.Text.TrimEnd() + " " + add).Trim(); box2.CaretIndex = box2.Text.Length; };
            var ic = new Image { Source = Icons.Of(Load.p, false, null), Width = 16, Height = 16 }; var run = new Tap(T.Txt(Tr._("▶ 실행"), 13, null, true), () => Go(Load.p, Arg.Text, nm)).Look(T.Green, Brushes.White, T.Green2).Size(double.NaN, 30); var save = new Tap(T.Txt(LoadAt >= 0 ? Tr._("인자 저장") : Tr._("목록에 저장"), 13), Save).Look(T.Paper, T.Ink, T.Paper).Edge(T.Edge2, T.Ink).Size(double.NaN, 30).Pad(9);
            return new Border { Margin = new Thickness(6, 4, 6, 2), Padding = new Thickness(7), Background = T.Paper, BorderBrush = T.Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = T.V(6, T.Cols("auto * auto", ic, T.Txt(nm, 13, null, true).Tip(Load.p).At(7, 0, 4, 0), Tap.Ico(T.X, Tr._("닫기"), Unload, 22, 14)), Arg, T.Cols("* auto", run, save.At(5, 0, 0, 0))) };
        }
        void Unload() { Load = null; LoadAt = -1; Arg = null; Refresh(); }
        public void Put(string p, string a = "", int i = -1) { Arg = null; Load = new Scr { p = p, n = St.Base(p), a = a ?? "" }; LoadAt = i; Refresh(); UpdateLayout(); M.Later(() => { if (Arg != null) { Arg.Focus(); Arg.CaretIndex = Arg.Text.Length; Arg.BringIntoView(); } }); }
        void Save()
        {
            string a = Arg.Text.Trim(); if (LoadAt >= 0) { St.O.scripts[LoadAt].a = a; M.Toast(Tr._("인자를 저장했습니다: ") + St.O.scripts[LoadAt].n); Load.a = a; Arg = null; Load = null; LoadAt = -1; Keep(); return; } if (St.O.scripts.Any(v => St.Eq(v.p, Load.p) && v.a == a)) { M.Toast(Tr._("이미 빠른 실행에 있습니다.")); return; } St.O.scripts.Add(new Scr { n = St.Base(Load.p), p = Load.p, a = a }); Arg = null; Load = null; edit = St.O.scripts.Count - 1; Keep();
        }
        public void AddScr(string p) { if (St.O.scripts.Any(v => St.Eq(v.p, p) && v.a == "")) { M.Toast(Tr._("이미 빠른 실행에 있습니다.")); return; } St.O.scripts.Add(new Scr { n = St.Base(p), p = p }); Keep(); M.Toast(Tr._("빠른 실행에 넣었습니다: ") + St.Base(p)); }
        void Keep() { St.Save(); Refresh(); }
        void UndoList(string say) { var a = St.O.apps.ToList(); var s = St.Copy(St.O.scripts); Ops.Remember(new Step { Say = say, OnUi = () => { St.O.apps = a; St.O.scripts = s; Load = null; LoadAt = -1; Keep(); } }); }
        public void DelApp(int i) { string n = St.O.apps[i].n; UndoList(Tr._("프로그램 목록을 되돌렸습니다.")); St.O.apps.RemoveAt(i); Keep(); M.Toast(Tr._("삭제했습니다: ") + n + Tr._(". Ctrl+Z로 되돌릴 수 있습니다.")); }
        void DelScr(int i) { UndoList(Tr._("스크립트 목록을 되돌렸습니다.")); St.O.scripts.RemoveAt(i); if (LoadAt >= 0) { Load = null; LoadAt = -1; Arg = null; } Keep(); M.Toast(Tr._("목록에서 뺐습니다. Ctrl+Z로 되돌릴 수 있습니다.")); }
        public bool AddApp(App_ a, int at = -1) { int i = St.O.apps.FindIndex(x => a.id != null ? x.id == a.id : St.Eq(x.p, a.p)); if (i >= 0 && i != at) { M.Toast(Tr._("이미 있는 프로그램입니다: ") + a.n); return false; } if (at >= 0) St.O.apps[at] = a; else St.O.apps.Add(a); Keep(); return true; }
        public static bool IsApp(string p) { string x = Path.GetExtension(p).ToLowerInvariant(); return (x == ".exe" || x == ".lnk") && File.Exists(p); }

        void Over(object s, DragEventArgs e)
        {
            if (Drag.Order != null) { e.Effects = Drag.Order == "apps" || Drag.Order == "scripts" ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; return; } var L = Drag.FilesOf(e); e.Handled = true; e.Effects = DragDropEffects.None; M.ClearAims(); if (L == null) return; bool ok = L.Any(Scripts.Is) || L.Any(IsApp); Glow(ok); if (ok) e.Effects = (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : e.AllowedEffects;
        }
        void Dropped(object s, DragEventArgs e) { Glow(false); if (Drag.Order != null) return; var L = Drag.FilesOf(e); e.Handled = true; e.Effects = DragDropEffects.None; if (L == null) return; L = L.ToList(); M.Later(() => { var sc = L.Where(Scripts.Is).ToList(); if (sc.Count == 1) Put(sc[0]); else foreach (var p in sc) AddScr(p); foreach (var p in L.Where(IsApp)) AddApp(new App_ { n = Path.GetFileNameWithoutExtension(p), p = p }); }); }

        public Run Go(string p, string a, string n)
        {
            if (!Scripts.Is(p)) { M.Toast(Tr._("스크립트를 찾을 수 없습니다: ") + St.Base(p)); return null; } var r = new Run { Name = n ?? St.Base(p), Path = p, Args = (a ?? "").Trim() }; Runs.Insert(0, r); while (Runs.Count > 5) { Runs[5].Stop(); Runs.RemoveAt(5); } foreach (var x in Runs.Skip(1)) x.Open = false; M.Used("스크립트:" + p + "|" + r.Args); bool told = false;
            r.Start(() => Dispatcher.BeginInvoke(new Action(() => { Result(); M.Dlg.RunsChanged(); if (r.State != "run" && !told) { told = true; if (!M.IsVisible) M.Balloon(r.Name + " — " + StateWord(r.State), r.Last); } }))); Result(); return r;
        }
        void Result()
        {
            if (Runs.Count == 0) { res.Child = null; return; } var r = Runs[0]; string last = r.Last; res.Child = new Tap(T.Cols("auto *", T.Txt(StateWord(r.State), 13, null, true).With(StateColor(r.State)), T.Txt(r.Name + (last == "" ? "" : " — " + last), 13).At(7, 0, 0, 0)), () => M.Dlg.Runs()).Look(T.Hover, T.Ink, T.B("#d6d6ce")).Size(double.NaN, 28).Pad(8).Wide().Name_(Tr.F("{0} 실행 결과 크게 보기", "View output of {0}", r.Name)).At(6, 6, 6, 2);
        }
    }

    public sealed class InboxView : Grid
    {
        public readonly List<InItem> Items; public readonly HashSet<string> Sel = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string anchor; InItem ren, dn, dnR; Point dnAt; bool late; TextBox renBox; int come; readonly Dictionary<string, FileSystemWatcher> eyes = new Dictionary<string, FileSystemWatcher>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, DateTime> waiting = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); readonly DispatcherTimer tick; readonly Dictionary<int, Border> rows = new Dictionary<int, Border>(); readonly List<ZipBar> bars = new List<ZipBar>(); static MainWindow M { get { return MainWindow.I; } }
        static readonly string[] Half = { ".crdownload", ".part", ".partial", ".tmp", ".download", ".opdownload", ".!ut", ".aria2" };
        public InboxView() { if (St.O.inbox == null) St.O.inbox = new List<InItem>(); Items = St.O.inbox; AllowDrop = true; Background = T.Clear; tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; tick.Tick += (s, e) => Ripe(); var slow = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) }; slow.Tick += (s, e) => { if (Sel.Count == 0 && ren == null) Refresh(); }; slow.Start(); DragOver += Over; DragEnter += Over; DragLeave += (s, e) => Glow(null); Drop += Dropped; }
        /* ---- 감시 ---- */
        public void Watch()
        {
            foreach (var d in eyes.Keys.ToList()) if (!St.O.dirs.Contains(d, StringComparer.OrdinalIgnoreCase)) { eyes[d].Dispose(); eyes.Remove(d); }
            foreach (var d in St.O.dirs) { if (eyes.ContainsKey(d) || !Directory.Exists(d)) continue; Missed(d); try { var w = new FileSystemWatcher(d) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName, InternalBufferSize = 32768 }; w.Created += (s, e) => Dispatcher.BeginInvoke(new Action(() => Heard(e.FullPath))); w.Renamed += (s, e) => Dispatcher.BeginInvoke(new Action(() => Renamed(e.OldFullPath, e.FullPath))); w.EnableRaisingEvents = true; eyes[d] = w; } catch { } } Mark();
        }
        /// 꺼져 있던 동안 들어온 것
        void Missed(string d) { long t; if (!St.O.seen.TryGetValue(d, out t)) return; var from = new DateTime(t, DateTimeKind.Utc); try { foreach (var f in new DirectoryInfo(d).GetFiles().Where(f => f.CreationTimeUtc > from).OrderBy(f => f.CreationTimeUtc)) if (!Items.Any(i => St.Eq(i.p, f.FullName)) && Fit(f.FullName)) Items.Insert(0, new InItem { id = St.Id(), p = f.FullName, at = f.CreationTime }); } catch { } }
        public void Mark() { foreach (var d in St.O.dirs) St.O.seen[d] = DateTime.UtcNow.Ticks; }
        static bool Fit(string p) { string n = Path.GetFileName(p); if (n.StartsWith("~$") || n.StartsWith("~") && n.EndsWith(".tmp") || Half.Contains(Path.GetExtension(n).ToLowerInvariant()) || n.EndsWith(".만드는 중")) return false; try { return (File.GetAttributes(p) & (FileAttributes.Hidden | FileAttributes.System)) == 0; } catch { return false; } }
        void Heard(string p) { if (Ops.IsOwn(p) || Ops.IsOwn(p.TrimEnd('\\'))) return; waiting[p] = DateTime.UtcNow; tick.Start(); }
        void Renamed(string a, string b) { var i = Items.FirstOrDefault(x => St.Eq(x.p, a)); if (i != null) { i.p = b; Refresh(); return; } bool half = waiting.Remove(a) | Half.Contains(Path.GetExtension(a).ToLowerInvariant()); if (half) Heard(b); }
        /// 다 받은(다른 프로그램이 놓아준) 파일부터 띄운다
        void Ripe()
        {
            bool got = false; foreach (var p in waiting.Keys.ToList()) { if (!Ops.There(p) || Ops.IsOwn(p)) { waiting.Remove(p); continue; } if (!Fit(p)) { if ((DateTime.UtcNow - waiting[p]).TotalHours > 6) waiting.Remove(p); continue; } if (File.Exists(p)) { try { using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read)) { } if (new FileInfo(p).Length == 0 && (DateTime.UtcNow - waiting[p]).TotalSeconds < 3) continue; } catch { continue; } } waiting.Remove(p); if (Items.Any(i => St.Eq(i.p, p))) continue; var it = new InItem { id = St.Id(), p = p, at = DateTime.Now }; Items.Insert(0, it); come = it.id; got = true; }
            if (waiting.Count == 0) tick.Stop(); if (got) { Mark(); Refresh(); St.Save(); come = 0; }
        }
        public void Prune() { int n = Items.RemoveAll(i => !Ops.There(i.p)); if (n > 0) { Sel.RemoveWhere(p => !Ops.There(p)); Refresh(); St.Save(); } }

        /* ---- 화면 ---- */
        public List<InItem> Seen { get { return Enumerable.Reverse(St.O.dirs).SelectMany(d => Items.Where(i => St.Eq(Path.GetDirectoryName(i.p), d)).Take(300)).ToList(); } } /* 상자마다 300개까지만 보인다 */
        public void Refresh()
        {
            Children.Clear(); RowDefinitions.Clear(); rows.Clear(); bars.Clear(); var O = St.O; RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); bool rc = O.side == "recent";
            if (!rc && Sel.Count > 0) { var vis = new HashSet<string>(Seen.Select(i => i.p), StringComparer.OrdinalIgnoreCase); Sel.RemoveWhere(p => !vis.Contains(p)); } /* 닫은 상자나 안 보이는 것은 고른 채로 두지 않는다(codex 검토 3) */
            Func<string, string, Tap> tab = (k, t) => { bool on = (k == "recent") == rc; return new Tap(T.Txt(t, 13, null, true), () => { if (!on) Side(k); }).Look(T.Clear, on ? T.Ink : T.B("#9a9a92"), T.Clear, T.Ink).Size(double.NaN, 26).Pad(2); };
            TabNew = tab("new", Tr._("새 파일")); TabRecent = tab("recent", Tr._("최근 문서")); rClear = rc ? new Tap(T.Txt(Tr._("비우기"), 13), RClear).Look(T.Clear, T.Sub, T.Ink, Brushes.White).Size(double.NaN, 24).Pad(5).R(5).Name_(Tr._("목록만 비웁니다. 파일은 그대로 있고, 다음에 여는 문서부터 다시 쌓입니다")) : null; if (rClear != null) rClear.Visibility = RecentSeen.Count > 0 ? Visibility.Visible : Visibility.Collapsed; var title = T.Cols("auto auto * auto", TabNew, TabRecent.At(10, 0, 0, 0), null, rc ? rClear : O.dirs.Count < 2 ? Tap.Ico(T.Plus, Tr._("모니터링 폴더 추가"), () => M.Dlg.PickDir(-1), 28, 15) : null); title.Height = 28; Children.Add(title.At(6, 0, 4, 2));
            if (rc) { RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); var r = Recent(); SetRow(r, 1); Children.Add(r); return; }
            for (int n = 0; n < O.dirs.Count; n++) { int k = O.dirs.Count - 1 - n; RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 88 }); var b = Box(O.dirs[k], k); SetRow(b, n + 1); Children.Add(b.At(0, n == 0 ? 0 : 7, 0, 0)); }
        }
        public FrameworkElement TabNew, TabRecent;
        /// 아래 목록을 "new" 또는 "recent" 로 바꾼다
        public void Side(string k) { St.O.side = k; Sel.Clear(); renR = null; St.Save(); Refresh(); }
        /* ---- 최근 문서 ---- */
        // 선택은 새 파일과 같은 Sel 을 쓴다: 복사·잘라내기·삭제·미리 보기가 그대로 된다.
        public static List<Entry> RecentNow; static DateTime readAt; public static bool RecentDirty; string renR; StackPanel rlist; Border rbox; readonly Dictionary<string, Border> rrows = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
        public bool RecentOn { get { return St.O.side == "recent"; } }
        public List<string> RecentSeen { get { return (RecentNow ?? new List<Entry>()).Where(Shown).Select(x => x.Path).ToList(); } }
        /// 목록에서 뺀 것과 비우기 전에 연 것은 감춘다(파일은 그대로)
        static bool Shown(Entry e) { return e.Time.Ticks > St.O.recentFrom && !St.O.recentOff.Contains(e.Path, StringComparer.OrdinalIgnoreCase); }
        Tap rClear;
        /// 파일을 지우거나 이름을 바꾼 뒤: 다시 읽는다
        public void RecentChanged() { RecentDirty = true; Sel.RemoveWhere(x => !Ops.There(x)); if (RecentOn) Refresh(); }
        FrameworkElement Recent()
        {
            var list = rlist = new StackPanel(); rrows.Clear(); var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Focusable = false }; var box = rbox = new Border { Background = T.Paper, BorderBrush = T.Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(4), Child = sv };
            box.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == box || e.OriginalSource == list || e.OriginalSource is ScrollViewer) Clear(); };
            Action<List<Entry>> fill = L => { double y = sv.VerticalOffset; list.Children.Clear(); rrows.Clear(); bool any = L.Count > 0; L = L.Where(Shown).ToList(); if (rClear != null) rClear.Visibility = L.Count > 0 ? Visibility.Visible : Visibility.Collapsed; if (L.Count == 0) { var none = T.Txt(any ? Tr._("목록을 비웠습니다. 문서를 열면 다시 쌓입니다.") : Tr._("최근에 연 문서가 없습니다."), 13, T.Mute); none.TextWrapping = TextWrapping.Wrap; list.Children.Add(none.At(8, 8, 8, 8)); } foreach (var e in L) list.Children.Add(Doc(e)); sv.ScrollToVerticalOffset(y); RPaint(); };
            if (RecentNow != null) fill(RecentNow); else list.Children.Add(T.Txt(Tr._("읽는 중입니다."), 13, T.Mute).At(8, 8, 8, 8));
            if (RecentNow == null || RecentDirty || (DateTime.Now - readAt).TotalSeconds > 4) { RecentDirty = false; readAt = DateTime.Now; var mine = St.O.opened.ToList(); System.Threading.ThreadPool.QueueUserWorkItem(_ => { var L = RecentDocs.Read(60, mine); M.Dispatcher.BeginInvoke(new Action(() => { RecentNow = L; readAt = DateTime.Now; if (box.Parent != null && renR == null) fill(L); if (pickNext) { pickNext = false; if (RecentOn) RNext(); } })); }); }
            return box;
        }
        static string Short(string d) { var p = d.TrimEnd('\\').Split('\\'); return p.Length <= 2 ? string.Join(" › ", p) : (p.Length > 3 ? "… › " : p[0] + " › ") + p[p.Length - 2] + " › " + p[p.Length - 1]; }
        static string When(DateTime t) { return t.Date == DateTime.Today ? t.ToString("HH:mm") : t.Date == DateTime.Today.AddDays(-1) ? Tr._("어제") : t.Year == DateTime.Now.Year ? t.ToString("MM.dd") : t.ToString("yy.MM.dd"); }
        void RPaint() { if (rbox != null) { bool h = Sel.Count > 0; rbox.BorderBrush = h ? T.Ink : T.Edge; rbox.BorderThickness = new Thickness(h ? 2.5 : 1); rbox.Padding = new Thickness(h ? 2.5 : 4); } foreach (var x in rrows) { bool on = Sel.Contains(x.Key); x.Value.Background = on ? T.Pale : x.Value.IsMouseOver ? T.RowHover : T.Clear; x.Value.Opacity = FileList.CutSet.Contains(x.Key) ? .45 : 1; } }
        /// 최근 문서에서 고르기(새 파일 목록을 다시 그리지 않고 색만 바꾼다)
        public void RPick(IEnumerable<string> L) { tail = null; Sel.Clear(); foreach (var p in L) Sel.Add(p); if (Sel.Count > 0) { anchor = Sel.First(); M.InboxTook(); } RPaint(); Border b; if (Sel.Count == 1 && rrows.TryGetValue(Sel.First(), out b)) b.BringIntoView(); }
        bool pickNext;
        /// Alt+R: 처음엔 맨 위, 다시 누르면 다음 문서. 아직 읽는 중이면 다 읽은 뒤 고른다.
        public void RNext() { if (RecentNow == null) { pickNext = true; return; } var S = RecentSeen; if (S.Count == 0) { M.Toast(Tr._("최근에 연 문서가 없습니다.")); return; } int at = S.FindIndex(x => Sel.Contains(x)); RPick(new[] { S[(at + 1) % S.Count] }); }
        public void RStep(int d) { var S = RecentSeen; if (S.Count == 0) return; int at = S.FindIndex(x => Sel.Contains(x)); RPick(new[] { S[Math.Max(0, Math.Min(S.Count - 1, at < 0 ? 0 : at + d))] }); }
        /// 한 줄: 이름은 굵고 크게, 그 아래 폴더와 연 때는 작고 흐리게
        UIElement Doc(Entry e)
        {
            string p = e.Path; var ic = new Image { Width = 16, Height = 16, Source = Icons.Of(p, false, null), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 8, 0) };
            FrameworkElement nm;
            if (renR != null && St.Eq(renR, p))
            {
                var t = new TextBox { Text = e.Name, FontSize = 13.5, FontWeight = FontWeights.Bold, Padding = new Thickness(3, 2, 3, 2) }; var wrap = T.Enter(t); bool done = false;
                Action<bool> end = ok => { if (done) return; done = true; renR = null; string v = t.Text.Trim(); if (ok && v != "" && v != e.Name) M.Rename(p, v); else Refresh(); };
                t.KeyDown += (s, a) => { var k = T.K(a); if (k == Key.Enter) { a.Handled = true; end(true); } else if (k == Key.Escape) { a.Handled = true; end(false); } }; t.LostKeyboardFocus += (s, a) => end(true);
                t.Loaded += (s, a) => { t.Focus(); int dot = e.Name.LastIndexOf('.'); t.Select(0, dot > 0 ? dot : e.Name.Length); }; nm = wrap;
            }
            else { var tb = T.Txt(e.Name, 13.5, null, true); tb.TextWrapping = TextWrapping.Wrap; tb.MaxHeight = 40; nm = tb; }
            var x1 = Tap.Ico(T.X, Tr._("목록에서 빼기 (파일은 그대로)"), () => ROff(new List<string> { p }), 22, 13); x1.Visibility = Visibility.Hidden; x1.VerticalAlignment = VerticalAlignment.Top; x1.Margin = new Thickness(2, -2, -4, 0);
            var g = T.Cols("auto * auto", ic, T.V(2, nm, T.Cols("* auto", T.Txt(Short(e.Rel), 11.5, T.Mute), T.Txt(When(e.Time), 11.5, T.Mute).At(6, 0, 0, 0))), x1);
            var row = new Border { Child = g, Padding = new Thickness(8), CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 0, 3), Background = T.Clear, ToolTip = p + Tr._("\n두 번 누르면 열기 · 칸으로 끌어 놓으면 복사") }; rrows[p] = row;
            row.MouseEnter += (s, a) => { x1.Visibility = renR == null ? Visibility.Visible : Visibility.Hidden; RPaint(); }; row.MouseLeave += (s, a) => { x1.Visibility = Visibility.Hidden; RPaint(); };
            Point at = new Point(); bool down = false;
            row.MouseLeftButtonDown += (s, a) =>
            {
                if (renR != null) return; a.Handled = true; if (a.ClickCount == 2) { down = false; RPick(new[] { p }); M.Try(() => Sh.Open(p)); return; }
                bool ct = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), sh = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift); at = a.GetPosition(row); down = true;
                if (ct) { var L = Sel.ToList(); if (!L.Remove(p)) L.Add(p); RPick(L); }
                else if (sh && anchor != null) { var S = RecentSeen; int i0 = S.FindIndex(x => St.Eq(x, anchor)), i1 = S.IndexOf(p); if (i0 < 0) i0 = i1; var keep = anchor; RPick(S.Skip(Math.Min(i0, i1)).Take(Math.Abs(i1 - i0) + 1)); anchor = keep; }
                else if (!Sel.Contains(p)) RPick(new[] { p });
            };
            row.MouseLeftButtonUp += (s, a) => { if (down && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && Sel.Count > 1) RPick(new[] { p }); down = false; };
            row.MouseMove += (s, a) => { if (down && a.LeftButton == MouseButtonState.Pressed && (a.GetPosition(row) - at).Length > 5) { down = false; var L = Sel.Contains(p) ? RecentSeen.Where(x => Sel.Contains(x)).ToList() : new List<string> { p }; Drag.StartFiles(row, L, null, false, false, null); } };
            row.MouseRightButtonUp += (s, a) => { a.Handled = true; if (!Sel.Contains(p)) RPick(new[] { p }); M.InMenu(); };
            return row;
        }
        public void RRename() { if (Sel.Count == 0) return; renR = RecentSeen.FirstOrDefault(x => Sel.Contains(x)) ?? Sel.First(); Refresh(); }
        void UndoRecent() { var off0 = St.O.recentOff.ToList(); long from0 = St.O.recentFrom; Ops.Remember(new Step { Say = Tr._("최근 문서 목록을 되돌렸습니다."), OnUi = () => { St.O.recentOff = off0; St.O.recentFrom = from0; St.Save(); Refresh(); } }); }
        /// 비우기: 지금까지 연 문서를 목록에서 감춘다. 다음에 여는 문서부터 다시 쌓인다.
        public void RClear() { var S = (RecentNow ?? new List<Entry>()).Where(Shown).ToList(); if (S.Count == 0) return; UndoRecent(); St.O.recentFrom = Math.Max(DateTime.Now.Ticks, S.Max(x => x.Time.Ticks)); Sel.Clear(); St.Save(); Refresh(); M.InboxLook(); M.Toast(Tr._("최근 문서 목록을 비웠습니다. 파일은 그대로입니다. Ctrl+Z로 되돌릴 수 있습니다.")); }
        public void ROff(List<string> L) { UndoRecent(); var off = St.O.recentOff; foreach (var p in L) if (!off.Contains(p, StringComparer.OrdinalIgnoreCase)) off.Insert(0, p); if (off.Count > 300) off.RemoveRange(300, off.Count - 300); foreach (var p in L) Sel.Remove(p); St.Save(); Refresh(); M.Toast(L.Count + Tr._("개를 최근 문서 목록에서 뺐습니다. 파일은 그대로입니다. Ctrl+Z로 되돌릴 수 있습니다.")); M.InboxLook(); }
        FrameworkElement Box(string d, int k)
        {
            var L = Items.Where(i => St.Eq(Path.GetDirectoryName(i.p), d)).ToList(); int c = L.Count(i => Sel.Contains(i.p)); var who = new Tap(T.H(6, new Image { Source = Icons.Of(d, true, null), Width = 16, Height = 16 }, T.Txt(St.Name(d), 14, null, true), T.Txt("▾", 10, T.Mute)), () => M.Dlg.PickDir(k)).Look(T.Clear, T.Ink, T.Hover).Size(double.NaN, 26).Pad(4).R(5).Name_(d + Tr._("\n클릭하면 폴더 변경")); who.Opacity = Directory.Exists(d) ? 1 : .45; who.MaxWidth = 120;
            var cnt = new Border { Background = T.Yellow, CornerRadius = new CornerRadius(10), Height = 20, MinWidth = 20, Padding = new Thickness(6, 0, 6, 1), Child = new TextBlock { Text = c > 1 ? c + Tr._("개 선택") : L.Count.ToString(), FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, Visibility = L.Count > 0 ? Visibility.Visible : Visibility.Collapsed }; var wipe = L.Count > 1 ? new Tap(T.Txt(Tr._("비우기"), 13), () => Off(L.Select(i => i.p).ToList())).Look(T.Clear, T.Sub, T.Ink, Brushes.White).Size(double.NaN, 24).Pad(5).R(5).Name_(Tr._("목록만 비웁니다. 파일은 폴더에 그대로 있습니다")) : null; var shut = St.O.dirs.Count > 1 ? Tap.Ico(T.X, Tr._("이 상자 닫기 (파일은 그대로)"), () => { St.O.dirs.RemoveAt(k); Watch(); Refresh(); St.Save(); }, 22, 13) : null;
            var head = T.Cols("auto auto * auto auto", who, cnt.At(3, 0, 0, 0), null, wipe, shut); var list = new StackPanel { Margin = new Thickness(4, 0, 4, 5) }; foreach (var i in L.Take(300)) list.Children.Add(Row(i)); UIElement mid = L.Count > 0 ? (UIElement)new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Focusable = false } : new TextBlock { Text = Tr._("새 파일이 들어오면 여기에 뜹니다."), FontSize = 13, Foreground = T.Mute, Margin = new Thickness(10, 2, 10, 9), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Top }; var zip = new ZipBar(); bars.Add(zip); var g = T.Rows("auto *", head.At(5, 5, 5, 3), mid); Grid.SetRowSpan(zip, 2); g.Children.Add(zip);
            return new Border { Background = T.Paper, BorderBrush = c > 0 ? T.Ink : T.Edge, BorderThickness = new Thickness(c > 0 ? 2.5 : 1), Padding = new Thickness(c > 0 ? 0 : 1.5), CornerRadius = new CornerRadius(9), Child = g, Tag = d, VerticalAlignment = L.Count == 0 && St.O.dirs.Count == 1 ? VerticalAlignment.Top : VerticalAlignment.Stretch };
        }
        FrameworkElement Row(InItem i)
        {
            bool dir = Directory.Exists(i.p), sel = Sel.Contains(i.p); long size = -1; try { if (!dir) size = new FileInfo(i.p).Length; } catch { } var ic = new Image { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center }; ic.Source = Icons.Of(i.p, dir, () => ic.Source = Icons.Of(i.p, dir, null)); string n = new Entry { Name = Path.GetFileName(i.p), Dir = dir }.Show(); FrameworkElement name;
            if (ren == i) { renBox = T.Input("", 24); renBox.FontSize = 13; renBox.Text = n; name = renBox; var rb = renBox; bool end = false; Action<bool> fin = ok => { if (end) return; end = true; string v = rb.Text.Trim(); ren = null; renBox = null; Refresh(); if (ok && v != "" && v != n) { if (!St.O.ext && !dir) v += Path.GetExtension(i.p); M.Rename(i.p, v); } }; rb.KeyDown += (s, e) => { if (T.K(e) == Key.Enter || T.K(e) == Key.Escape) { e.Handled = true; fin(T.K(e) == Key.Enter); M.Refocus(); } }; rb.LostKeyboardFocus += (s, e) => fin(true); rb.Loaded += (s, e) => { rb.Focus(); int x = dir || !St.O.ext ? -1 : n.LastIndexOf('.'); if (x > 0) rb.Select(0, x); else rb.SelectAll(); }; } else name = T.Txt(n, 13, null, true).Tip(Path.GetFileName(i.p));
            var meta = T.Txt((size < 0 ? "" : St.Fmt(size) + " · ") + St.Ago(i.at), 12, T.Mute); var to = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, HorizontalAlignment = HorizontalAlignment.Left, Height = 20, Visibility = Visibility.Hidden }; var P = St.B.panes; for (int j = 0; j < Math.Min(9, P.Count); j++) { int q = j; var b = new Tap(T.Txt((j + 1).ToString(), 12, null, true), () => M.Put(Sel.Contains(i.p) ? Sel.ToList() : new List<string> { i.p }, St.B.panes[q].At, DragDropEffects.Move)).Look(T.Pane(j), Brushes.White, T.Ink).Size(double.NaN, 20).R(4).Name_(Tr.F("{0}번 {1}(으)로 이동", "Move to pane {0} ({1})", j + 1, St.Base(P[j].At))); b.MinWidth = 15; b.MaxWidth = 30; b.Width = Math.Min(26, 168.0 / P.Count - 2); b.IsEnabled = !St.Eq(P[j].At, Path.GetDirectoryName(i.p)); to.Children.Add(b.At(0, 0, 2, 0)); }
            var x1 = Tap.Ico(T.X, Tr._("목록에서 빼기 (파일은 그대로)"), () => Off(new List<string> { i.p }), 22, 13); var g = T.Cols("18 * 22", ic, name.At(7, 0, 2, 0), x1); var low = new Grid { Height = 20, Margin = new Thickness(25, 0, 0, 0) }; low.Children.Add(meta); low.Children.Add(to); var b0 = new Border { Child = T.V(1, g, low), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 4, 3, 4), Background = sel ? T.Pale : come == i.id ? T.Yellow : T.Clear, Opacity = FileList.CutSet.Contains(i.p) ? .45 : 1 }; rows[i.id] = b0;
            Action<bool> hot = h => { to.Visibility = h || Sel.Contains(i.p) ? Visibility.Visible : Visibility.Hidden; meta.Visibility = h || Sel.Contains(i.p) ? Visibility.Hidden : Visibility.Visible; if (!Sel.Contains(i.p)) b0.Background = h ? T.RowHover : T.Clear; }; hot(false); if (come == i.id) { b0.Background = T.Yellow; M.After(1500, () => { if (!Sel.Contains(i.p)) b0.Background = b0.IsMouseOver ? T.RowHover : T.Clear; }); } b0.MouseEnter += (s, e) => hot(true); b0.MouseLeave += (s, e) => hot(false); 
            b0.MouseLeftButtonDown += (s, e) => { e.Handled = true; if (e.ClickCount == 2) { dn = null; M.OpenOut(i.p, dir); return; } dnAt = e.GetPosition(this); dn = i; late = false; bool ct = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), sh = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift); if (sh && anchor != null) { var S = Seen; int a = S.FindIndex(v => v.p == anchor), z = S.IndexOf(i); if (a >= 0) Pick(S.Skip(Math.Min(a, z)).Take(Math.Abs(a - z) + 1).Select(v => v.p)); } else if (ct) { if (!Sel.Remove(i.p)) Sel.Add(i.p); anchor = i.p; Picked(); } else if (Sel.Contains(i.p)) late = true; else { anchor = i.p; Pick(new[] { i.p }); } };
            b0.MouseLeftButtonUp += (s, e) => { if (late && dn == i) Pick(new[] { i.p }); dn = null; }; b0.MouseRightButtonDown += (s, e) => { e.Handled = true; dnAt = e.GetPosition(this); dnR = i; if (!Sel.Contains(i.p)) { anchor = i.p; Pick(new[] { i.p }); } }; b0.MouseRightButtonUp += (s, e) => { e.Handled = true; if (dnR == i) M.InMenu(); dnR = null; };
            MouseEventHandler mv = (s, e) => { bool L = dn == i && e.LeftButton == MouseButtonState.Pressed, R = dnR == i && e.RightButton == MouseButtonState.Pressed; if ((L || R) && (e.GetPosition(this) - dnAt).Length > 5) { dn = dnR = null; int kx = bars.Count == 2 && St.Eq(Path.GetDirectoryName(i.p), St.O.dirs[0]) ? 1 : 0; Drag.StartFiles(this, Sel.Contains(i.p) ? Sel.ToList() : new List<string> { i.p }, null, true, R, bars.Count > kx ? bars[kx] : null); } }; b0.MouseMove += mv; return b0;
        }
        void Picked() { if (RecentOn) { if (Sel.Count > 0) M.InboxTook(); RPaint(); M.InboxLook(); return; } if (Sel.Count > 0) M.InboxTook(); Refresh(); M.InboxLook(); }
        public void Pick(IEnumerable<string> L) { Sel.Clear(); foreach (var p in L) Sel.Add(p); if (Sel.Count > 0) anchor = Sel.First(); tail = null; Picked(); }
        /// 왼쪽 목록에서도 칸처럼 Ctrl+A, Shift+↑↓
        string tail; List<string> Order { get { return RecentOn ? RecentSeen : Seen.Select(i => i.p).ToList(); } }
        public void All() { var S = Order; if (!RecentOn) { var a0 = anchor ?? Sel.FirstOrDefault(); string d = a0 == null ? null : Path.GetDirectoryName(a0); if (d != null) S = S.Where(x => St.Eq(Path.GetDirectoryName(x), d)).ToList(); } /* 고른 것이 있는 상자 안에서만 */ if (S.Count == 0) return; var a = anchor; if (RecentOn) RPick(S); else Pick(S); anchor = a != null && S.Contains(a, StringComparer.OrdinalIgnoreCase) ? a : S[0]; tail = null; }
        public void Grow(int d) { var S = Order; if (S.Count == 0) return; int i0 = anchor == null ? -1 : S.FindIndex(x => St.Eq(x, anchor)); if (i0 < 0) i0 = Math.Max(0, S.FindIndex(x => Sel.Contains(x))); int it = tail == null ? -1 : S.FindIndex(x => St.Eq(x, tail)); if (it < 0) it = i0; it = Math.Max(0, Math.Min(S.Count - 1, it + d)); var keep = S[i0]; var L = S.Skip(Math.Min(i0, it)).Take(Math.Abs(it - i0) + 1).ToList(); if (RecentOn) RPick(L); else Pick(L); anchor = keep; tail = S[it]; }
        public void Clear() { if (Sel.Count == 0) return; Sel.Clear(); if (RecentOn && rrows.Count > 0) RPaint(); else Refresh(); M.InboxLook(); }
        public void Rename() { if (RecentOn) { RRename(); return; } var i = Items.FirstOrDefault(x => Sel.Contains(x.p)); if (i != null) { ren = i; Refresh(); } }
        public void Off(List<string> L) { if (RecentOn) { ROff(L); return; } var was = Items.ToList(); Items.RemoveAll(i => L.Contains(i.p)); foreach (var p in L) Sel.Remove(p); Refresh(); St.Save(); Ops.Remember(new Step { Say = Tr._("새 파일 목록을 되돌렸습니다."), OnUi = () => { Items.Clear(); Items.AddRange(was.Where(i => Ops.There(i.p))); Refresh(); St.Save(); } }); M.Toast(Tr._("목록에서만 삭제했습니다. 파일은 그대로 있습니다.")); }
        public void HideZips() { foreach (var z in bars) z.Hide(); }
        /// 모니터링 폴더를 정한다. at 이 -1 이면 새 상자.
        public void Eye(string p, int at) { var D = St.O.dirs; if (D.Any(d => St.Eq(d, p))) { M.Toast(Tr._("이미 모니터링 중인 폴더입니다.")); return; } if (at < 0 && D.Count >= 2) { M.Toast(Tr._("모니터링은 두 개까지 됩니다. 폴더 이름을 클릭하면 바꿀 수 있습니다.")); return; } if (at < 0) D.Add(p); else D[at] = p; St.O.seen[p] = DateTime.UtcNow.Ticks; Watch(); Refresh(); St.Save(); M.Toast(Tr._("모니터링합니다: ") + St.Name(p)); }
        string OneDir(DragEventArgs e) { if (Drag.FromInbox) return null; var L = Drag.FilesOf(e); return L != null && L.Count == 1 && Directory.Exists(L[0]) ? L[0] : null; }
        void Glow(Border b) { foreach (var x in Children.OfType<Border>()) x.Background = x == b ? T.Paler : T.Paper; }
        Border BoxAt(DragEventArgs e) { foreach (var x in Children.OfType<Border>()) { var p = e.GetPosition(x); if (p.X >= 0 && p.Y >= 0 && p.X <= x.ActualWidth && p.Y <= x.ActualHeight) return x; } return null; }
        void Over(object s, DragEventArgs e) { if (Drag.PaneD != null || Drag.Order != null) return; e.Handled = true; M.ClearAims(); bool ok = OneDir(e) != null; e.Effects = !ok ? DragDropEffects.None : (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : e.AllowedEffects; Glow(ok ? BoxAt(e) : null); }
        void Dropped(object s, DragEventArgs e) { Glow(null); string d = OneDir(e); var b = BoxAt(e); e.Handled = true; e.Effects = DragDropEffects.None; if (d == null) return; int at = St.O.dirs.Count > 1 ? b == null ? 1 : St.O.dirs.FindIndex(x => St.Eq(x, (string)b.Tag)) : -1; M.Later(() => Eye(d, at)); }
        public FrameworkElement RowOf(string p) { var i = Items.FirstOrDefault(x => St.Eq(x.p, p)); Border b; return i != null && rows.TryGetValue(i.id, out b) ? b : null; }
    }
    static class Ext2 { public static TextBlock With(this TextBlock t, Brush c) { t.Foreground = c; t.Tag = c; return t; } }
}
