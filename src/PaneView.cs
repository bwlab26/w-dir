// 칸 하나: 번호, 주소, 찾기, 제목 줄, 파일 목록
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WDir
{
    /// 제목 줄. 선택한 개수와 찾은 개수도 여기에 보인다.
    public sealed class ColHead : Grid
    {
        readonly Tap n, t, s; public readonly Tap scope; public Action ScopeFlip; readonly Border pill; readonly TextBlock cnt, found, at; public readonly StackPanel Acts; readonly bool hunt; string key = "n"; bool asc = true; int picked;
        public ColHead(bool hunt, Action<string> sort)
        {
            this.hunt = hunt; Height = hunt ? 34 : 26; Background = hunt ? T.Pale : T.Paper; double fs = hunt ? 13 : 12; Func<string, Tap> mk = k => { var x = new Tap(T.Txt("", fs), () => sort(k)).Look(T.Clear, hunt ? T.Ink : T.Mute, T.Clear, T.Ink); x.VerticalAlignment = VerticalAlignment.Stretch; x.HorizontalAlignment = HorizontalAlignment.Left; return x; };
            n = mk("n"); t = mk("t"); s = mk("s"); s.HorizontalContentAlignment = HorizontalAlignment.Right; s.HorizontalAlignment = HorizontalAlignment.Stretch; cnt = T.Txt("", 12, Brushes.White, true); pill = new Border { CornerRadius = new CornerRadius(10), Height = 20, Padding = new Thickness(8, 0, 8, 1), Child = cnt, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left }; found = T.Txt("", fs, T.Ink, true); at = T.Txt(Tr._("위치"), fs, T.Ink); Acts = T.H(4); Acts.VerticalAlignment = VerticalAlignment.Center;
            scope = new Tap(T.Txt("", 12), () => { if (ScopeFlip != null) ScopeFlip(); }).Look(T.Soft, T.Ink, T.Hover).Size(double.NaN, 20).Pad(7).R(10).Name_(Tr._("찾는 범위 바꾸기: 이 폴더만 / 하위 폴더까지")); scope.VerticalAlignment = VerticalAlignment.Center; scope.HorizontalAlignment = HorizontalAlignment.Left; scope.Visibility = Visibility.Collapsed;
            var first = T.Cols("auto auto auto *", n, pill.At(10, 0, 0, 0), found.At(10, 0, 4, 0), scope.At(4, 0, 4, 0)); for (int i = 0; i < 6; i++) ColumnDefinitions.Add(new ColumnDefinition()); Put(first, 1); if (hunt) { Put(at, 2); Put(Acts, 2); Acts.Visibility = Visibility.Collapsed; } Put(t, 3); Put(s, 4); SizeChanged += (o, e) => Fit();
            if (!hunt) Children.Add(new Border { BorderBrush = T.B("#ebebe5"), BorderThickness = new Thickness(0, 0, 0, 1), IsHitTestVisible = false }.Span(6));
        }
        void Put(UIElement e, int c) { SetColumn(e, c); Children.Add(e); }
        /// 자세히 보기가 아니면 표처럼 열을 펼치지 않고 오른쪽에 정렬 단추만 모은다(agy 피드백: 아이콘 위에 열 제목이 떠 어색함)
        bool table = true; public bool Table { get { return table; } set { if (table == value) return; table = value; Fit(); } }
        void Fit() { if (!table) { double[] u = { 8, 0, 0, 0, 0 }; for (int i = 0; i < 5; i++) ColumnDefinitions[i].Width = new GridLength(u[i]); ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star); ColumnDefinitions[3].Width = ColumnDefinitions[4].Width = GridLength.Auto; ColumnDefinitions[5].Width = new GridLength(0); t.Visibility = s.Visibility = Visibility.Visible; t.Margin = new Thickness(0, 0, 14, 0); s.Margin = new Thickness(0, 0, 10, 0); return; } t.Margin = s.Margin = new Thickness(0); ColumnDefinitions[5].Width = new GridLength(1, GridUnitType.Star); var l = FileList.Columns(ActualWidth, hunt); double[] w = { 8, l.Name, l.At, l.Date, l.Size, 0 }; for (int i = 0; i < 5; i++) ColumnDefinitions[i].Width = new GridLength(Math.Max(0, w[i])); t.Visibility = l.Date > 0 ? Visibility.Visible : Visibility.Collapsed; s.Visibility = l.Size > 0 ? Visibility.Visible : Visibility.Collapsed; }
        public void Show(string key, bool asc, Brush c, List<Entry> sel, string foundText, bool acts)
        {
            this.key = key; this.asc = asc; picked = sel.Count; Func<string, string, string> w = (k, v) => v + (key == k ? asc ? " ▲" : " ▼" : ""); ((TextBlock)n.Content).Text = w("n", Tr._("이름")); ((TextBlock)t.Content).Text = w("t", Tr._("수정한 날짜")); ((TextBlock)s.Content).Text = w("s", Tr._("크기")); pill.Background = c;
            pill.Visibility = picked > 1 ? Visibility.Visible : Visibility.Collapsed; if (picked > 1) { long z = sel.Where(x => !x.Dir).Sum(x => Math.Max(0, x.Size)); cnt.Text = picked + Tr._("개 선택") + (z > 0 ? " · " + St.Fmt(z) : ""); } found.Text = picked > 1 ? "" : foundText; bool fs_ = !hunt && foundText != "" && picked <= 1; scope.Visibility = fs_ ? Visibility.Visible : Visibility.Collapsed; if (fs_) ((TextBlock)scope.Content).Text = St.O.findSub ? Tr._("하위 폴더까지 ▾") : Tr._("이 폴더만 ▾"); if (hunt) { Acts.Visibility = acts ? Visibility.Visible : Visibility.Collapsed; at.Visibility = acts ? Visibility.Collapsed : Visibility.Visible; }
        }
        public string CountText { get { return pill.Visibility == Visibility.Visible ? cnt.Text : found.Text; } }
    }
    static class Ext { public static E Span<E>(this E e, int n) where E : UIElement { Grid.SetColumnSpan(e, n); return e; } }

    public sealed class PaneView : Border
    {
        public readonly Pane P; public readonly FileList List = new FileList(); public readonly ZipBar ZipB = new ZipBar(); public TextBox Find; public Tap FindX, viewB; /// 칸 찾기 범위(모든 칸 같은 설정)
        public static void FindSub(bool on) { if (St.O.findSub == on) return; St.O.findSub = on; St.Save(); foreach (var x in M.Views) if (x.P.Q != "") x.Reload(true); M.Toast(on ? Tr._("찾기: 하위 폴더까지") : Tr._("찾기: 이 폴더만")); }
        public void ViewLook() { cols.Table = List.View == "det"; string m = List.View; bool rows = m == "det" || m == "cont"; viewB.Content = T.Svg(rows ? T.Rows3 : T.Tiles4, 16, 1.9, T.Sub); viewB.ToolTip = Tr._("보기: ") + Vw.Name(m) + Tr._(" (누르면 바꾸기, Ctrl+휠로도 바뀝니다)"); } public bool Lit { get { return outline.BorderThickness.Left > 2; } } readonly Grid findG; readonly ColHead cols; readonly Grid head, all; readonly Border num, crumb, drop, outline; readonly TextBlock numT, dropT, empty; readonly StackPanel none; readonly Tap back, up, close; readonly DockPanel tabs; readonly DispatcherTimer wait, typing; FileSystemWatcher eye; int turn; Point headAt; bool headDown; List<string> after; public bool Busy, RenameAfter; public int No; public Brush C = T.Ink; bool searching; Border tip; TextBlock tipT, tipNo; System.Windows.Shapes.Path tipI; System.Windows.Shapes.Rectangle caret;
        static MainWindow M { get { return MainWindow.I; } }
        public PaneView(Pane p)
        {
            P = p; Background = T.Paper; CornerRadius = new CornerRadius(8); SnapsToDevicePixels = true; AllowDrop = true; numT = T.Txt("", 17, Brushes.White, true); numT.HorizontalAlignment = HorizontalAlignment.Center; num = new Border { Width = 36, CornerRadius = new CornerRadius(7, 0, 0, 0), Child = numT, Cursor = Cursors.SizeAll }.Tip(Tr._("이 줄을 끌면 칸을 옮길 수 있습니다"));
            back = Tap.Ico(T.Back, Tr._("뒤로"), Back); up = Tap.Ico(T.Up, Tr._("위 폴더로"), Up); close = Tap.Ico(T.X, Tr._("칸 닫기"), () => M.ClosePane(P)); viewB = Tap.Ico(T.Rows3, Tr._("보기"), () => M.ViewMenu(this, viewB)); crumb = new Border { Height = 27, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = T.Line, Background = T.Soft, Cursor = Cursors.IBeam, VerticalAlignment = VerticalAlignment.Center };
            crumb.MouseEnter += (s, e) => { crumb.BorderBrush = C; crumb.Background = T.Paper; }; crumb.MouseLeave += (s, e) => CrumbCalm(); crumb.MouseLeftButtonDown += (s, e) => { e.Handled = true; M.Focus_(this); EditAddr(); };
            Find = T.Input(Tr._("찾기"), 27); Find.Background = T.Soft; Find.BorderBrush = T.Line; Find.FontSize = 13; Find.VerticalAlignment = VerticalAlignment.Center; Find.ToolTip = Tr._("이 폴더와 하위 폴더에서 찾기 (Ctrl F)"); typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; typing.Tick += (s, e) => { typing.Stop(); Reload(true); };
            FindX = Tap.Ico(T.X, Tr._("검색어 지우기 (Esc)"), () => { Find.Text = ""; M.Focus_(this); }, 21, 10); FindX.HorizontalAlignment = HorizontalAlignment.Right; FindX.Margin = new Thickness(0, 0, 3, 0); FindX.Visibility = Visibility.Collapsed; FindX.IsTabStop = false; findG = new Grid { VerticalAlignment = VerticalAlignment.Center }; findG.Children.Add(Find); findG.Children.Add(FindX);
            Find.TextChanged += (s, e) => { P.Q = Find.Text.Trim(); FindLook(); typing.Stop(); typing.Start(); }; Find.GotKeyboardFocus += (s, e) => { M.Focus_(this, false); FindLook(); }; Find.LostKeyboardFocus += (s, e) => FindLook(); Find.PreviewKeyDown += FindKey;
            head = T.Cols("36 auto auto * auto auto auto", num, back.At(8, 0, 0, 0), up.At(2, 0, 0, 0), crumb.At(6, 0, 0, 0), findG.At(6, 0, 0, 0), viewB.At(4, 0, 0, 0), close.At(2, 0, 6, 0)); head.Height = 40; head.Background = T.Clear;
            // 글자 쳐서 이동: 친 글자를 찾기 칸 자리에 검색 칸처럼 보인다
            tipT = T.Txt("", 13.5, T.Ink, true); tipNo = T.Txt(Tr._("없음"), 12, T.Mute); tipI = T.Svg(T.Find, 13, 1.9, T.Ink); caret = new System.Windows.Shapes.Rectangle { Width = 1.6, Height = 16, Margin = new Thickness(1, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tip = new Border { Height = 27, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), Background = T.Paper, Padding = new Thickness(7, 0, 9, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, IsHitTestVisible = false, Margin = new Thickness(6, 0, 0, 0), Child = T.H(6, tipI, T.H(0, tipT, caret), tipNo) }; Grid.SetColumn(tip, 3); Grid.SetColumnSpan(tip, 2); head.Children.Add(tip); head.PreviewMouseLeftButtonDown += (s, e) => { headAt = e.GetPosition(this); headDown = !(Under(e.OriginalSource, crumb) || Under(e.OriginalSource, Find) || Under(e.OriginalSource, back) || Under(e.OriginalSource, up) || Under(e.OriginalSource, close)); if (headDown) M.Focus_(this); };
            head.MouseMove += (s, e) => { if (headDown && e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(this) - headAt).Length > 5) { headDown = false; Opacity = .45; Drag.StartPane(head, P); Opacity = 1; } }; head.MouseRightButtonUp += (s, e) => { e.Handled = true; M.Focus_(this); M.FolderMenu(this); };
            tabs = new DockPanel { Height = 31, Background = T.Soft, LastChildFill = false, Visibility = Visibility.Collapsed }; cols = new ColHead(false, Sort); cols.ScopeFlip = () => M.Pop(cols.scope, Tr._("이 폴더만"), St.O.findSub ? "" : Tr._("지금"), (Action)(() => FindSub(false)), Tr._("하위 폴더까지"), St.O.findSub ? Tr._("지금") : "", (Action)(() => FindSub(true))); empty = T.Txt("", 14, T.Mute); empty.TextWrapping = TextWrapping.Wrap; empty.TextAlignment = TextAlignment.Center; none = T.V(10, empty, Tap.Btn(Tr._("PC 전체에서 찾기"), () => M.HuntFor(P.Q))); none.Children[1].SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center); none.Margin = new Thickness(14, 30, 14, 0); none.VerticalAlignment = VerticalAlignment.Top; none.Visibility = Visibility.Collapsed;
            dropT = new TextBlock { FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16) }; drop = new Border { Child = dropT, IsHitTestVisible = false, Visibility = Visibility.Collapsed, CornerRadius = new CornerRadius(0, 0, 8, 8) };
            var mid = new Grid(); mid.Children.Add(List); mid.Children.Add(none); mid.Children.Add(drop); mid.Children.Add(ZipB); mid.AllowDrop = true; var line = new Border { Height = 1, Background = T.Line, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false }; all = T.Rows("40 auto auto *", head, tabs, cols, mid); all.Children.Add(line); all.Margin = new Thickness(0); outline = new Border { CornerRadius = new CornerRadius(8), IsHitTestVisible = false }; all.Children.Add(outline); Grid.SetRowSpan(outline, 4); Child = all;
            List.View = P.view ?? "det"; ViewLook(); List.ViewWheel = big => M.SetView(this, Vw.Step(P.view, big)); List.Touched = () => M.Focus_(this); List.SelChanged = HeadLook; List.Open = e => M.Open(this, e.Path, e.Dir); List.Menu = q => M.FileMenu(this, List); List.DragOut = r => Drag.StartFiles(List, List.Picked.Select(x => x.Path).ToList(), List, false, r, ZipB); List.Renamed = (e, v) => M.Rename(e.Path, v);
            DragOver += Aim; DragEnter += Aim; DragLeave += (s, e) => ClearAim(); Drop += Dropped; wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; wait.Tick += (s, e) => { wait.Stop(); Reload(false); }; SizeChanged += (s, e) => { Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 8, 8); if (e.WidthChanged) Fit(); };
        }
        static bool Under(object o, DependencyObject root) { for (var d = o as DependencyObject; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d)) if (d == root) return true; return false; }

        /* ---- 모양 ---- */
        public void Look(int no, bool on)
        {
            No = no; C = T.Pane(no); List.C = C; ZipB.C = C; num.Background = C; numT.Text = (no + 1).ToString(); outline.BorderBrush = on ? C : T.Edge2; outline.BorderThickness = new Thickness(on ? 2.5 : 1); drop.Background = T.Alpha(C, .86); close.IsEnabled = St.B.panes.Count > 1; back.IsEnabled = P.Hist.Count > 0; up.IsEnabled = Path.GetDirectoryName(P.At) != null;
            if (!(crumb.Child is TextBox)) Crumb(); if (Find.Text.Trim() != P.Q) { Find.Text = P.Q; typing.Stop(); } FindLook(); Tabs(); HeadLook(); List.Redraw();
        }
        /// 글자 쳐서 이동 중인 글자. "" 이면 감춘다. 맞는 이름이 없으면 회색으로 흐리고 "없음".
        public void TypeTip(string q, bool hit) { if (q == "") { if (tip.Visibility == Visibility.Visible) { tip.Visibility = Visibility.Collapsed; caret.BeginAnimation(OpacityProperty, null); } return; } if (tip.Visibility != Visibility.Visible) caret.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(530)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }); // 깜빡임은 보일 때만 돌린다(계속 돌리면 화면을 쉬지 않고 다시 그린다)
            var c = hit ? C : T.Edge; tipT.Text = q; tipT.Foreground = hit ? T.Ink : T.Mute; tipNo.Visibility = hit ? Visibility.Collapsed : Visibility.Visible; tip.BorderBrush = c; tipI.Stroke = c; caret.Fill = c; tip.MinWidth = Math.Max(90, Find.ActualWidth); tip.MaxWidth = Math.Max(120, ActualWidth - 160); tip.Visibility = Visibility.Visible; }
        public string TipText { get { return tip.Visibility == Visibility.Visible ? tipT.Text : null; } }
        public FrameworkElement NumB { get { return num; } } public FrameworkElement BackB { get { return back; } } public FrameworkElement UpB { get { return up; } } public FrameworkElement CrumbB { get { return crumb; } } public FrameworkElement ListB { get { return List; } }
        void Fit() { double w = ActualWidth; back.Visibility = w <= 290 ? Visibility.Collapsed : Visibility.Visible; FindLook(); if (!(crumb.Child is TextBox)) Crumb(); }
        void FindLook() { bool f = Find.IsKeyboardFocused || P.Q != ""; double w = ActualWidth; Find.Background = f ? T.Paper : T.Soft; Find.BorderBrush = f ? C : T.Line; Find.Width = w <= 340 ? f ? 96 : 50 : w <= 420 ? 92 : 128; bool x = Find.Text != "" && Find.Width >= 90; FindX.Visibility = x ? Visibility.Visible : Visibility.Collapsed; Find.Padding = new Thickness(7, 0, x ? 24 : 5, 0); } // 검색어가 있을 때만 칸 안에 지우기 ×. 바로 옆 칸 닫기 ×와 헷갈리지 않게(agy 피드백)
        void CrumbCalm() { if (crumb.Child is TextBox) return; crumb.BorderBrush = T.Line; crumb.Background = T.Soft; }
        void Crumb()
        {
            CrumbCalm(); string at = P.At; var parts = new List<string>(); for (string p = at; p != null; p = Path.GetDirectoryName(p)) parts.Insert(0, p); var shown = new List<string>(); for (string p = St.Show(at); p != null; p = Path.GetDirectoryName(p)) shown.Insert(0, p); /* 보이는 이름(설명서 사진에서만 다름) */ var d = new DockPanel { Background = T.Clear }; crumb.ToolTip = St.Show(at) + Tr._("\n클릭하면 주소를 고칩니다 (Ctrl+L)"); double w = ActualWidth;
            if (w > 340) { var pen = T.Svg(T.Pen, 13, 1.6, T.Pen2); pen.Margin = new Thickness(4, 0, 7, 0); DockPanel.SetDock(pen, Dock.Right); d.Children.Add(pen); }
            // 지금 폴더 이름이 먼저다. 남는 자리에만 위 폴더들을 적는다.
            var me = T.Txt(St.Name(at), 14, T.Ink, true); me.Margin = new Thickness(5, 0, 4, 1); me.Measure(new Size(9999, 99)); int ups = Math.Min(2, parts.Count - 1); double room = w - 212 - Find.Width - me.DesiredSize.Width - 24 - ups * 14 - (parts.Count > 3 ? 18 : 0), each = ups == 2 ? Math.Max(room - 34, room / 2) : room;
            if (w > 420 && each >= 34) for (int i = 0; i < parts.Count - 1; i++)
                {
                    if (i > 0 && i < parts.Count - 2) continue; string to = parts[i]; int si = i == 0 ? 0 : shown.Count - (parts.Count - i); var b = new Tap(T.Txt(St.Base(si >= 0 && si < shown.Count ? shown[si] : to)), () => { M.Focus_(this); Go(to); }).Look(T.Clear, T.Mute, T.B("#e2e2da"), T.Ink).Pad(4).R(4).Name_(Tr.F("{0} 폴더로 가기", "Go to {0}", St.Base(to))); b.MaxWidth = Math.Min(170, i == 0 && ups == 2 ? Math.Min(34, room / 2) : each); b.Height = 23; b.PreviewMouseLeftButtonDown += (s, e) => { }; d.Children.Add(b.At(i == 0 ? 3 : 0, 0, 0, 0)); d.Children.Add(T.Txt(i == 0 && parts.Count > 3 ? "› … ›" : "›", 13, T.B("#a5a59c")));
                }
            d.Children.Add(me); crumb.Child = d;
        }
        void Tabs()
        {
            tabs.Visibility = St.O.tabs ? Visibility.Visible : Visibility.Collapsed; tabs.Children.Clear(); if (!St.O.tabs) return;
            for (int i = 0; i < P.tabs.Count; i++) { int k = i; bool on = k == P.t; var b = new Tap(T.Txt(St.Name(P.tabs[i]), 13, null, on), () => { M.Focus_(this); if (P.t != k) List.Old = true; P.t = k; P.Q = ""; P.Hist.Clear(); M.Looks(); Reload(true); St.Save(); }).Look(on ? T.Paper : T.Clear, on ? T.Ink : T.Mute, on ? T.Paper : T.Hover).Pad(10).R(5).Name_(Tr._("가운데 단추로 누르면 닫힙니다")); b.Height = 27; b.MaxWidth = 150; b.VerticalAlignment = VerticalAlignment.Bottom; b.MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Middle && P.tabs.Count > 1) { P.tabs.RemoveAt(k); if (P.t >= k && P.t > 0) P.t--; M.Looks(); Reload(true); St.Save(); } }; tabs.Children.Add(b.At(i == 0 ? 6 : 2, 0, 0, 0)); }
            tabs.Children.Add(Tap.Ico(T.Plus, Tr._("탭 추가"), () => { P.tabs.Add(P.At); P.t = P.tabs.Count - 1; List.Old = true; M.Focus_(this); M.Looks(); Reload(true); St.Save(); }, 24, 13).At(3, 2, 0, 0));
        }
        void HeadLook() { cols.Show(P.key, P.asc, C, List.Picked, P.Q != "" ? (Busy ? Tr._("찾는 중 ") : "") + List.Items.Count.ToString("#,0") + Tr._("개") : "", false); }
        public string CountText { get { return cols.CountText; } } public string EmptySay { get { return none.Visibility == Visibility.Visible ? empty.Text : ""; } }
        void Sort(string k) { M.Focus_(this); if (P.key == k) P.asc = !P.asc; else { P.key = k; P.asc = k == "n"; } var L = List.Items.ToList(); L.Sort(Entry.By(P.key, P.asc)); List.Set(L, true); HeadLook(); St.Save(); }

        /* ---- 폴더 이동 ---- */
        public void Go(string to, bool keep = true)
        {
            try { to = Path.GetFullPath(to); Directory.GetFileSystemEntries(to, "?").Any(); } catch (UnauthorizedAccessException) { M.Toast(Tr._("이 폴더를 열 권한이 없습니다: ") + St.Base(to)); return; } catch (Exception) { M.Toast(Tr._("폴더를 열 수 없습니다: ") + to); return; }
            string was = P.At; if (keep && !St.Eq(was, to)) { P.Hist.Add(was); if (P.Hist.Count > 50) P.Hist.RemoveAt(0); } P.At = to; P.Q = ""; if (crumb.Child is TextBox) CloseAddr(); Find.Text = ""; typing.Stop(); List.Sel.Clear(); if (!St.Eq(was, to)) List.Old = true; M.Looks(); M.Used("폴더:" + to); if (Ops.Inside(was, to) && !St.Eq(was, to)) { string k = was; while (!St.Eq(Path.GetDirectoryName(k), to) && Path.GetDirectoryName(k) != null) k = Path.GetDirectoryName(k); after = new List<string> { k }; } Reload(true); St.Save();
        }
        public void Back() { M.Focus_(this); if (P.Hist.Count == 0) return; string to = P.Hist[P.Hist.Count - 1]; P.Hist.RemoveAt(P.Hist.Count - 1); Go(St.Alive(to), false); }
        public void Up() { M.Focus_(this); string d = Path.GetDirectoryName(P.At); if (d != null) Go(d); }
        /// 다 읽은 뒤 고를 것
        public void PickAfter(IEnumerable<string> L) { after = L.ToList(); }

        /* ---- 읽기 ---- */
        public void Soon() { if (!wait.IsEnabled) wait.Start(); }
        public void Reload(bool top)
        {
            string at = P.At, alive = St.Alive(at); bool cut_ = !St.Eq(at, alive) && !St.RootThere(at); /* USB·네트워크가 끊긴 칸은 위 폴더로 바꾸지 않고 주소를 지킨다(codex 검토 6) */ if (!St.Eq(at, alive) && !cut_) { P.At = at = alive; List.Old = true; M.Looks(); } Watch(at); int me = ++turn; string key = P.key, q = P.Q; bool asc = P.asc, hid = St.O.hid; Busy = true; searching = q != ""; List.Bright = q == "" ? "" : new Query(q).Bright;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var L = new List<Entry>(); string err = null; var by = Entry.By(key, asc); if (cut_) err = Tr._("연결이 끊겼습니다: ") + Path.GetPathRoot(at) + Tr._("\n다시 연결한 뒤 새로 고침하세요."); else if (q == "") { try { L = Entry.List(at); } catch (UnauthorizedAccessException) { err = Tr._("이 폴더를 열 권한이 없습니다."); } catch (Exception e) { err = Tr._("폴더를 읽지 못했습니다.\n") + e.Message; } }
                else
                {
                    var Q = new Query(q); DateTime last = DateTime.UtcNow; var st = new Stack<KeyValuePair<string, string>>(); st.Push(new KeyValuePair<string, string>(at, "")); bool first = top; bool sub = St.O.findSub;
                    while (st.Count > 0 && me == turn)
                    {
                        var d = st.Pop(); try { foreach (var i in new DirectoryInfo(d.Key).EnumerateFileSystemInfos()) { var a = i.Attributes; bool h = (a & (FileAttributes.Hidden | FileAttributes.System)) != 0; if (h && !hid) continue; string n = i.Name; if (Q.Ok(n, d.Value)) L.Add(Entry.From(i, d.Value)); if (sub && (a & FileAttributes.Directory) != 0 && (a & FileAttributes.ReparsePoint) == 0) st.Push(new KeyValuePair<string, string>(i.FullName, d.Value == "" ? n : d.Value + "\\" + n)); } } catch { }
                        if ((DateTime.UtcNow - last).TotalMilliseconds > 400) { last = DateTime.UtcNow; var part = L.ToList(); part.Sort(by); bool f = first; first = false; Dispatcher.BeginInvoke(new Action(() => { if (me == turn) Fill(part, f, null); })); }
                    }
                }
                if (me != turn) return; L.Sort(by); Dispatcher.BeginInvoke(new Action(() => { if (me != turn) return; Busy = false; Fill(L, top, err); if (after != null) { var k = after; after = null; List.Pick(k); if (RenameAfter && k.Count == 1) List.Rename(k[0]); } RenameAfter = false; if (M != null) M.Inbox.Prune(); }));
            });
        }
        void Fill(List<Entry> L, bool top, string err)
        {
            List.Set(L, top); HeadLook(); bool show = L.Count == 0 && !Busy; none.Visibility = show ? Visibility.Visible : Visibility.Collapsed; if (show) { empty.Text = err ?? (P.Q != "" ? Tr._("맞는 것이 없습니다") : Tr._("빈 폴더입니다. 파일을 끌어 놓으세요.")); none.Children[1].Visibility = P.Q != "" && err == null ? Visibility.Visible : Visibility.Collapsed; } none.IsHitTestVisible = P.Q != "";
        }
        void Watch(string at)
        {
            if (eye != null && St.Eq(eye.Path, at)) return; Unwatch(); try { eye = new FileSystemWatcher(at) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.Attributes, InternalBufferSize = 32768 }; Action soon = () => Dispatcher.BeginInvoke(new Action(() => { if (!searching) Soon(); })); eye.Created += (s, e) => soon(); eye.Deleted += (s, e) => soon(); eye.Changed += (s, e) => soon(); eye.Renamed += (s, e) => soon(); eye.Error += (s, e) => soon(); eye.EnableRaisingEvents = true; } catch { eye = null; }
        }
        public void Unwatch() { if (eye != null) { try { eye.Dispose(); } catch { } eye = null; } }
        public void Gone() { turn++; wait.Stop(); typing.Stop(); Unwatch(); CloseAddr(); }

        /* ---- 주소와 찾기 ---- */
        Popup sug; StackPanel sugBox; List<string> sugL = new List<string>(); int sugAt = -1;
        public TextBox AddrBox { get { return crumb.Child as TextBox; } }
        public List<string> Suggested { get { return sugL; } }
        public void EditAddr()
        {
            var old = crumb.Child as TextBox; if (old != null) { old.Focus(); return; } var b = T.Input("", 25); b.BorderThickness = new Thickness(0); b.Background = T.Clear; b.Text = P.At; crumb.Child = b; crumb.BorderBrush = C; crumb.Background = T.Paper; findG.Visibility = Visibility.Collapsed; sugBox = new StackPanel();
            sug = new Popup { PlacementTarget = crumb, Placement = PlacementMode.Bottom, StaysOpen = true, AllowsTransparency = true, Child = new Border { Background = T.Paper, CornerRadius = new CornerRadius(9), BorderBrush = T.Edge, BorderThickness = new Thickness(1), Padding = new Thickness(5), Margin = new Thickness(0, 4, 12, 12), Effect = T.Shadow(14, 4, .22), MinWidth = 280, MaxWidth = 560, Child = new ScrollViewer { MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = sugBox, Focusable = false } } };
            b.TextChanged += (s, e) => Suggest(); b.LostKeyboardFocus += (s, e) => { if (crumb.Child == b) CloseAddr(); };
            b.PreviewKeyDown += (s, e) => { if (T.K(e) == Key.Escape) { e.Handled = true; CloseAddr(); M.Focus_(this); } else if (T.K(e) == Key.Down || T.K(e) == Key.Up) { e.Handled = true; if (sugL.Count > 0) { sugAt = (sugAt + (T.K(e) == Key.Down ? 1 : sugAt < 0 ? 0 : -1) + sugL.Count) % sugL.Count; SugLook(); } } else if (T.K(e) == Key.Enter) { e.Handled = true; string v = sugAt >= 0 ? sugL[sugAt] : Environment.ExpandEnvironmentVariables(b.Text.Trim().Trim('"')); if (sugAt < 0 && !Directory.Exists(v) && sugL.Count > 0 && v.IndexOf('\\') < 0) v = sugL[0]; if (File.Exists(v)) { after = new List<string> { v }; v = Path.GetDirectoryName(v); } if (v.EndsWith(":")) v += "\\"; if (!Directory.Exists(v)) { M.Toast(Tr._("폴더를 찾을 수 없습니다: ") + v); return; } M.Focus_(this); Go(v); CloseAddr(); } };
            b.Focus(); b.SelectAll(); Suggest(); sug.IsOpen = IsVisible;
        }
        public void CloseAddr() { if (!(crumb.Child is TextBox)) return; if (sug != null) sug.IsOpen = false; sug = null; crumb.Child = null; findG.Visibility = Visibility.Visible; Crumb(); }
        void Suggest()
        {
            var b = crumb.Child as TextBox; if (b == null) return; sugAt = -1; sugL = Places(b.Text.Trim().Trim('"'), P.At); sugBox.Children.Clear();
            foreach (var p in sugL) { string to = p; var i = Dialogs.Pict(p); var g = T.Cols("auto auto *", i, T.Txt(St.Name(p), 14, null, true).At(9, 0, 16, 0), T.Txt(Path.GetDirectoryName(p) ?? "", 12, T.Mute)); ((TextBlock)g.Children[2]).HorizontalAlignment = HorizontalAlignment.Right; var t = new Tap(g, () => { M.Focus_(this); Go(to); CloseAddr(); }).Look(T.Clear, T.Ink, T.Hover).Size(double.NaN, 34).Pad(10).Wide(); sugBox.Children.Add(t); } if (sug != null) sug.Child.Visibility = sugL.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        void SugLook() { for (int i = 0; i < sugBox.Children.Count; i++) { var t = (Tap)sugBox.Children[i]; t.Look(i == sugAt ? T.Pale : T.Clear, T.Ink, i == sugAt ? T.Pale : T.Hover); if (i == sugAt) t.BringIntoView(); } }
        public static List<string> Known() { return new[] { St.Downloads, St.Desktop, St.Docs, St.Pics }.Concat(DriveInfo.GetDrives().Where(d => { try { return d.IsReady; } catch { return false; } }).Select(d => d.Name)).Where(x => x != null && Directory.Exists(x)).Distinct().ToList(); }
        /// 주소 칸과 폴더 고르기에서 쓰는 추천 폴더
        public static List<string> Places(string q, string at)
        {
            if (q == "" || St.Eq(q, at)) return Known().Where(x => !St.Eq(x, at)).ToList(); var L = new List<string>(); try
            {
                if (q.IndexOf('\\') >= 0 || q.EndsWith(":")) { if (q.EndsWith(":")) q += "\\"; string d = q.EndsWith("\\") ? q : Path.GetDirectoryName(q), n = q.EndsWith("\\") ? "" : Path.GetFileName(q); if (d != null && Directory.Exists(d)) L = new DirectoryInfo(d).EnumerateDirectories().Where(x => x.Name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0 && ((x.Attributes & FileAttributes.Hidden) == 0 || St.O.hid)).OrderBy(x => x.Name.StartsWith(n, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(x => x.Name).Take(40).Select(x => x.FullName).ToList(); }
                else { var roots = St.O.boards.SelectMany(b => b.panes.Select(p => p.At)).Concat(Known()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); var all = new List<string>(roots); foreach (var r in roots) try { all.AddRange(new DirectoryInfo(r).EnumerateDirectories().Where(x => (x.Attributes & FileAttributes.Hidden) == 0).Take(400).Select(x => x.FullName)); } catch { } L = all.Distinct(StringComparer.OrdinalIgnoreCase).Where(x => St.Base(x).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(x => St.Base(x).StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(x => x.Length).Take(30).ToList(); }
            }
            catch { } return L;
        }
        void FindKey(object s, KeyEventArgs e)
        {
            if (T.K(e) == Key.Escape) { e.Handled = true; if (Find.Text != "") Find.Text = ""; else M.Focus_(this); } else if (T.K(e) == Key.Down || T.K(e) == Key.Enter) { e.Handled = true; M.Focus_(this); if (List.Items.Count > 0 && List.Sel.Count == 0) List.Pick(new[] { List.Items[0].Path }); }
        }

        /* ---- 놓기 ---- */
        public string Into(DragEventArgs e) { int i = List.IsMouseOverOrDrag(e) ? List.AtScreen(e) : -1; return i >= 0 && List.Items[i].Dir ? List.Items[i].Path : null; }
        void Aim(object s, DragEventArgs e)
        {
            if (Drag.PaneD != null || Drag.Order != null) return; e.Handled = true; e.Effects = DragDropEffects.None; M.ClearAims(this); List.DragScroll(e); string into = Into(e); if (Drag.Item != null) { e.Effects = DragDropEffects.Copy; if (into != null) SetAim(into, null); else SetAim(null, Tr.F("{0}번 {1}에 파일로 저장", "Save as file in pane {0} ({1})", No + 1, St.Base(P.At))); return; }
            var L = Drag.FilesOf(e); if (L == null) { ClearAim(); return; } if (into != null && !L.Contains(into, StringComparer.OrdinalIgnoreCase)) { e.Effects = Drag.Want(L, into, e); SetAim(into, null); return; }
            bool ctrl = (e.KeyStates & DragDropKeyStates.ControlKey) != 0; if (Same(L) && !ctrl && !Drag.Right) { ClearAim(); return; } var f = Drag.Want(L, P.At, e); e.Effects = f; SetAim(null, (Tr.En ? Drag.Word(f) + " → " + (No + 1) + " " + St.Name(P.At) : (No + 1) + "번 " + (f == DragDropEffects.Move ? St.To(St.Name(P.At)) : St.Name(P.At) + "에") + " " + Drag.Word(f)) + (f == DragDropEffects.Copy ? Tr._("\nShift 누르면 이동") : f == DragDropEffects.Move ? Tr._("\nCtrl 누르면 복사") : ""));
        }
        bool Same(List<string> L) { return L.All(p => St.Eq(Path.GetDirectoryName(p), P.At)); }
        void SetAim(string into, string say) { List.Into = into; List.Redraw(); drop.Visibility = say != null ? Visibility.Visible : Visibility.Collapsed; if (say != null) dropT.Text = say; }
        public void ClearAim() { if (List.Into != null || drop.Visibility == Visibility.Visible) { List.Into = null; drop.Visibility = Visibility.Collapsed; List.Redraw(); } }
        public string DropText { get { return drop.Visibility == Visibility.Visible ? dropT.Text : null; } }
        void Dropped(object s, DragEventArgs e)
        {
            if (Drag.PaneD != null || Drag.Order != null) return; string into = Into(e), to = into ?? P.At; e.Handled = true; ClearAim(); if (Drag.Item != null) { var c = Drag.Item; e.Effects = DragDropEffects.None; M.Later(() => M.SaveItem(c, to)); return; } var L = Drag.FilesOf(e); e.Effects = DragDropEffects.None; if (L == null) return; if (into != null && L.Contains(into, StringComparer.OrdinalIgnoreCase)) to = P.At;
            if (St.Eq(to, P.At) && Same(L) && (e.KeyStates & DragDropKeyStates.ControlKey) == 0 && !Drag.Right) return; Drag.Finish(e, L, to, Drag.Want(L, to, e));
        }
    }
}
