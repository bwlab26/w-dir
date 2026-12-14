// 큰 창: 위쪽 줄, 도구 줄, 칸 배치, 단축키, 파일 일 시키기
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WDir
{
    public sealed class MainWindow : Window
    {
        public static MainWindow I; public bool Testing; public readonly Dialogs Dlg; public readonly TrayBar Tray; public readonly QuickBox Quick = new QuickBox(); public readonly InboxView Inbox; public readonly HuntView Hunt; public readonly PreBox Pre; public Launcher Fx;
        /// 글 칸이 아닐 때 초점을 두는 자리. 창에 바로 두면 윈도우가 마지막 글 칸으로 되돌려 단축키가 안 먹는다.
        /// 보이지 않는 글 칸이라 한글 입력기가 그대로 조합해 준다: 여기에 친 글자로 "글자 쳐서 이동"을 한다.
        readonly TextBox seat = new TextBox { Width = 1, Height = 1, Opacity = 0, BorderThickness = new Thickness(0), IsTabStop = false, IsUndoEnabled = false, FocusVisualStyle = null, IsHitTestVisible = false, AllowDrop = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        /// 글자 치기를 끝낼 때 한글 조합을 마무리하려고 잠깐 초점을 옮기는 곳
        readonly Border seat2 = new Border { Focusable = true, Width = 0, Height = 0, FocusVisualStyle = null };
        readonly Canvas hints = new Canvas { IsHitTestVisible = false, Visibility = Visibility.Collapsed }; DispatcherTimer altT, typeT; bool typeOn, typeEnding; string typeFrom; PaneView tipV; int tipTok;
        readonly Grid root, mid, work; readonly StackPanel boards = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom }; readonly Canvas stage = new Canvas { Background = T.Ground, AllowDrop = true, ClipToBounds = true }; readonly ScrollViewer stageS; readonly Dictionary<int, PaneView> views = new Dictionary<int, PaneView>(); readonly List<Border> grips = new List<Border>(); readonly Border ghost; readonly TextBlock ghostT;
        Border hideK, pcK; Tap hideTap; public readonly TextBox Q; readonly Border findB; readonly Popup eg; readonly Dictionary<string, Tap> lay = new Dictionary<string, Tap>(); readonly Tap bExt, bHid, bCnt, bPre, bSide; readonly System.Windows.Shapes.Ellipse dot; readonly Border toast, side; readonly TextBlock toastT; readonly Tap toastStop; DispatcherTimer toastTimer; Popup pop; bool sideOpen; int boardEdit = -1; public bool HuntOn; System.Windows.Forms.NotifyIcon bell; IntPtr hwnd; int wake; public string LastToast = "";

        public MainWindow()
        {
            I = this; Title = "W-Dir"; FontFamily = T.Font; FontSize = 14; Foreground = T.Ink; Background = T.Ground; MinWidth = 620; MinHeight = 440; Width = 1360; Height = 860; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); Focusable = true; FocusVisualStyle = null; AllowDrop = true;
            // 위쪽: 작업 공간
            Func<object, Action, string, Tap> tb = (c, a, tip) => new Tap(c, a).Look(T.Clear, Brushes.White, T.Dark2).Size(double.NaN, 30).Pad(10).Name_(tip); KeyMap.Init(this); hideK = T.Kbd(""); hideTap = tb(T.H(7, T.Txt(Tr._("숨기기"), 14, Brushes.White), hideK), HideMe, ""); var right = T.H(2, hideTap, tb(Tr._("단축키"), () => Dlg.Keys(), Tr._("단축키 보기 (F1)")), tb(Tr._("설정"), () => Dlg.Settings(), Tr._("설정"))); right.Margin = new Thickness(10, 0, 0, 6); right.VerticalAlignment = VerticalAlignment.Bottom;
            var logo = T.Txt("W-Dir", 17, Brushes.White, true); logo.ToolTip = "W-Dir " + Ver.Num; logo.Margin = new Thickness(4, 0, 14, 9); logo.VerticalAlignment = VerticalAlignment.Bottom; var top = new Border { Background = T.Ink, Height = 44, Padding = new Thickness(12, 0, 8, 0), Child = T.Cols("auto * auto", logo, new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = boards, Focusable = false }, right) };
            // 도구 줄
            Q = T.Input(Tr._("PC 전체에서 파일 찾기"), 32); Q.BorderThickness = new Thickness(0); Q.Background = T.Clear; var pc = new Border { Width = 32, Background = T.Ink, CornerRadius = new CornerRadius(6, 0, 0, 6), Child = new TextBlock { Text = "PC", Foreground = Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var pcKey = pcK = T.Kbd(""); findB = new Border { Height = 34, Background = T.Soft, BorderBrush = T.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), MinWidth = 170, MaxWidth = 460, Cursor = Cursors.IBeam, Child = T.Cols("auto auto * auto", pc, T.Svg(T.Find, 16, 1.8, T.Ink).At(9, 0, 0, 0), Q, pcKey.At(4, 0, 8, 0)) }; findB.MouseLeftButtonDown += (s, e) => Q.Focus();
            Func<string, string, string, Tap> seg = (k, t, d) => { var b = new Tap(T.H(6, T.Svg(d, 16, 1.6, T.Ink), T.Txt(t)), () => Layout(k)).Size(double.NaN, 32).Pad(11).R(0).Name_(t); lay[k] = b; return b; }; var laySeg = Seg(seg("grid", Tr._("바둑판"), T.Grid4), seg("strip", Tr._("가로 줄"), T.Strip)); bExt = new Tap(Tr._("확장자"), () => Flip("ext")).Size(double.NaN, 32).Pad(11).R(0).Name_(Tr._("확장자 보기 (Ctrl+Shift+H)")); bHid = new Tap(Tr._("숨김 파일"), () => Flip("hid")).Size(double.NaN, 32).Pad(11).R(0).Name_(Tr._("숨김 파일 보기 (Ctrl+H)")); var showSeg = Seg(bExt, bHid);
            var add = Tap.Btn(T.H(7, T.Svg(T.Plus, 15, 2, T.Ink), T.Txt(Tr._("칸 추가"))), () => AddPane(null)).Name_(Tr._("폴더를 여기로 끌어 놓아도 새 칸으로 열립니다")); add.AllowDrop = true; DragEventHandler ao = (s, e) => { var L = Drag.FilesOf(e); bool ok = L != null && Directory.Exists(L[0]); e.Handled = true; ClearAims(); e.Effects = !ok ? DragDropEffects.None : (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : e.AllowedEffects; add.Background = ok ? T.Yellow : T.Paper; }; add.DragOver += ao; add.DragEnter += ao; add.DragLeave += (s, e) => add.Background = T.Paper; add.Drop += (s, e) => { add.Background = T.Paper; var L = Drag.FilesOf(e); e.Handled = true; e.Effects = DragDropEffects.None; if (L != null && Directory.Exists(L[0])) { string d = L[0]; Later(() => AddPane(d)); } };
            bCnt = Tap.Btn(Tr._("4칸"), () => Pop(bCnt, Enumerable.Range(1, 9).SelectMany(n => new object[] { n + Tr._("칸"), n == St.B.panes.Count ? Tr._("지금") : "", (Action)(() => Count(n)) }).ToArray())).Name_(Tr._("칸 개수 선택")); dot = new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Fill = T.Green, Stroke = Brushes.White, StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -4, -4, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed }; bPre = Tap.Btn(Tr._("프리셋 ▾"), () => Pre.Toggle()); var preG = new Grid(); preG.Children.Add(bPre); preG.Children.Add(dot); Pre = new PreBox(preG); bSide = Tap.Btn(Tr._("메뉴"), () => { sideOpen = !sideOpen; SideShape(); });
            var findG = new Grid { MinWidth = 170 }; findG.Children.Add(findB); findB.HorizontalAlignment = HorizontalAlignment.Left; findG.SizeChanged += (s, e) => findB.Width = Math.Min(460, findG.ActualWidth);
            var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var x in new FrameworkElement[] { laySeg, showSeg, add, bCnt, preG }) wrap.Children.Add(x.At(10, 4, 0, 4)); var bar = new Border { Background = T.Paper, BorderBrush = T.Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(12, 4, 12, 4), Child = T.Cols("auto * auto", bSide.At(0, 0, 8, 0), findG, wrap) }; SizeChanged += (s, e) => { pcKey.Visibility = ActualWidth < 1180 || KeyMap.Of("hunt") == "" ? Visibility.Collapsed : Visibility.Visible; wrap.MaxWidth = Math.Max(300, ActualWidth - 260); ((TextBlock)((StackPanel)lay["grid"].Content).Children[1]).Visibility = ((TextBlock)((StackPanel)lay["strip"].Content).Children[1]).Visibility = ActualWidth < 1120 ? Visibility.Collapsed : Visibility.Visible; SideShape(); };
            // 검색 예시
            var ex = new StackPanel { Margin = new Thickness(8, 8, 8, 8) }; ex.Children.Add(T.Txt(Tr._("검색 예시"), 12.5, T.Mute, true).At(10, 0, 0, 4)); var EG = new[] { Tr._("회의록"), Tr._("이름에 회의록이 든 파일"), Tr._("정산 11월"), Tr._("두 낱말이 모두 든 파일"), "*.pdf", Tr._("PDF 파일 전부"), "test*.hwp", Tr._("test로 시작하는 한글 파일"), Tr._("정산표 -(백업 양식)"), Tr._("정산표를 찾되 백업, 양식이 든 것은 제외") }; for (int i = 0; i < EG.Length; i += 2) { string q = EG[i]; ex.Children.Add(new Tap(T.Cols("160 *", T.Txt(q, 14, null, true), T.Txt(EG[i + 1], 13, T.Mute)), () => { Q.Text = q; Q.Focus(); Q.CaretIndex = q.Length; }).Look(T.Clear, T.Ink, T.Hover).Size(double.NaN, 34).Pad(10).Wide()); }
            eg = new Popup { PlacementTarget = findB, Placement = PlacementMode.Bottom, StaysOpen = true, AllowsTransparency = true, Child = new Border { Background = T.Paper, CornerRadius = new CornerRadius(9), BorderBrush = T.Edge, BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 14, 14), Effect = T.Shadow(14, 4, .22), Width = 470, Child = ex } }; Q.GotKeyboardFocus += (s, e) => { findB.BorderBrush = T.Ink; findB.Background = T.Paper; Example(); }; Q.LostKeyboardFocus += (s, e) => { findB.BorderBrush = T.Line; findB.Background = T.Soft; eg.IsOpen = false; }; Q.TextChanged += (s, e) => { Example(); Hunt.Ask(Q.Text); }; Q.PreviewMouseLeftButtonUp += (s, e) => Example();
            Q.PreviewKeyDown += (s, e) => { if (T.K(e) == Key.Escape) { e.Handled = true; if (eg.IsOpen && Q.Text == "") { eg.IsOpen = false; Refocus(); } else EndHunt(); } else if ((T.K(e) == Key.Down || T.K(e) == Key.Enter) && Hunt.List.Items.Count > 0) { e.Handled = true; FocusHunt(); if (Hunt.List.Sel.Count == 0) Hunt.List.Pick(new[] { Hunt.List.Items[0].Path }); } };
            // 가운데
            Inbox = new InboxView(); Hunt = new HuntView(); Tray = new TrayBar(); side = new Border { Background = T.Soft, BorderBrush = T.Line, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(8, 10, 8, 8), Width = 228, HorizontalAlignment = HorizontalAlignment.Left }; var qs = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Quick, Focusable = false, Margin = new Thickness(0, 0, 0, 8) }; side.SizeChanged += (s, e) => qs.MaxHeight = Math.Max(110, side.ActualHeight * .6); side.Child = T.Rows("auto *", qs, Inbox); Panel.SetZIndex(side, 7);
            stageS = new ScrollViewer { Content = stage, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false }; ghostT = T.Txt("", 18, Brushes.White, true); ghostT.HorizontalAlignment = HorizontalAlignment.Center; ghost = new Border { Background = T.Alpha(T.Ink, .82), CornerRadius = new CornerRadius(8), Child = ghostT, IsHitTestVisible = false, Visibility = Visibility.Collapsed }; Panel.SetZIndex(ghost, 6); stage.Children.Add(ghost); stageS.SizeChanged += (s, e) => Place(); stage.DragOver += StageOver; stage.DragEnter += StageOver; stage.DragLeave += (s, e) => ghost.Visibility = Visibility.Collapsed; stage.Drop += StageDrop;
            work = T.Rows("auto *", Hunt, stageS); work.Background = T.Ground; mid = T.Cols("228 *", side, work); toastT = T.Txt("", 14, Brushes.White, true); toastStop = new Tap(T.Txt(Tr._("중지"), 13, null, true), null).Look(T.Red, Brushes.White, T.Danger).Size(double.NaN, 26).Pad(10); toast = new Border { Background = T.Ink, CornerRadius = new CornerRadius(8), Padding = new Thickness(18, 9, 18, 10), Child = T.H(12, toastT, toastStop), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(20, 0, 20, 96), Visibility = Visibility.Collapsed, MaxWidth = 900 }; Panel.SetZIndex(toast, 45);
            root = T.Rows("auto auto * auto", top, bar, mid, Tray); root.Children.Add(toast); root.Children.Add(seat); root.Children.Add(seat2); InputMethod.SetIsInputMethodEnabled(seat2, false); Grid.SetRowSpan(toast, 4); Panel.SetZIndex(hints, 60); Grid.SetRowSpan(hints, 4); root.Children.Add(hints); seat.TextChanged += (s, e) => Typed(); typeT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) }; typeT.Tick += (s, e) => EndType(true); Content = root; Dlg = new Dialogs(root); PreviewKeyDown += Keys_; PreviewKeyUp += (s, e) => { var k = e.Key == Key.System ? e.SystemKey : e.Key; if ((k == Key.LeftAlt || k == Key.RightAlt) && HintsOn) { HideHints(); e.Handled = true; } }; Deactivated += (s, e) => { HideHints(); EndType(); }; Closing += Bye; DragOver += (s, e) => { if (!e.Handled) { e.Effects = DragDropEffects.None; e.Handled = true; ClearAims(); } }; DragLeave += (s, e) => { }; Activated += (s, e) => { foreach (var v in views.Values) if (v.P.Q == "") v.Soon(); Inbox.Prune(); }; PreviewMouseDown += (s, e) => { noTap(); HideHints(); EndType(); Away(e.OriginalSource as DependencyObject); };
            if (St.O.apps == null) Defaults();
        }
        static Border Seg(params Tap[] t) { var p = new StackPanel { Orientation = Orientation.Horizontal }; for (int i = 0; i < t.Length; i++) { if (i > 0) p.Children.Add(new Border { Width = 1, Background = T.Line }); t[i].Round = new CornerRadius(i == 0 ? 6 : 0, i == t.Length - 1 ? 6 : 0, i == t.Length - 1 ? 6 : 0, i == 0 ? 6 : 0); p.Children.Add(t[i]); } return new Border { Child = p, BorderBrush = T.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Background = T.Paper }; }
        void Defaults() { St.O.apps = new List<App_>(); Sh.WithInstalled(L => { if (St.O.apps.Count > 0) return; foreach (var k in new[] { "Microsoft.WindowsNotepad_", "Microsoft.WindowsCalculator_", "Microsoft.Paint_", "Microsoft.ScreenSketch_" }) { var a = L.FirstOrDefault(x => x.id.StartsWith(k)); if (a != null) St.O.apps.Add(new App_ { n = a.n, id = a.id }); } Quick.Refresh(); St.Save(); }); }
        public void Begin() { KeyLabels(); if (St.O.win != null && St.O.win.Length == 4 && !Testing) { var w = St.O.win; if (w[0] + w[2] > SystemParameters.VirtualScreenLeft + 80 && w[0] < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80 && w[1] >= SystemParameters.VirtualScreenTop - 10 && w[1] < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 60) { WindowStartupLocation = WindowStartupLocation.Manual; Left = w[0]; Top = w[1]; Width = w[2]; Height = w[3]; } if (St.O.max) WindowState = WindowState.Maximized; } Boards(); Looks(); Quick.Refresh(); Inbox.Watch(); Inbox.Refresh(); if (St.BadFile != null) Toast(Tr._("설정 파일이 깨져 새로 시작합니다. 예전 것은 데이터 폴더에 남겨 두었습니다.")); }

        /* ---- 작업 공간과 도구 줄 ---- */
        public void Boards()
        {
            boards.Children.Clear(); for (int i = 0; i < St.O.boards.Count; i++)
            {
                int k = i; var b = St.O.boards[i]; bool on = i == St.O.bi; if (boardEdit == i) { var t = T.Input("", 28); t.Width = 176; t.Text = b.name; bool end = false; Action<bool> fin = ok => { if (end) return; end = true; boardEdit = -1; if (ok && t.Text.Trim() != "") b.name = t.Text.Trim(); St.Save(); Boards(); Refocus(); }; t.KeyDown += (s, e) => { if (T.K(e) == Key.Enter || T.K(e) == Key.Escape) { e.Handled = true; fin(T.K(e) == Key.Enter); } }; t.LostKeyboardFocus += (s, e) => fin(true); t.Loaded += (s, e) => { t.Focus(); t.SelectAll(); }; boards.Children.Add(T.Enter(t).At(3, 0, 3, 4)); continue; }
                var x = new Tap(T.H(8, T.Txt(b.name, 14, null, on), T.Txt(b.panes.Count + Tr._("칸"), 12)), () => GoBoard(k)).Look(on ? T.Paper : T.Clear, on ? T.Ink : T.B("#cfcfc8"), on ? T.Paper : T.Dark2).Size(double.NaN, 36).Pad(14).Name_(Tr._("두 번 누르면 이름을 바꿉니다")); x.Round = new CornerRadius(7, 7, 0, 0); x.MouseDoubleClick += (s, e) => { boardEdit = k; Boards(); }; x.MouseRightButtonUp += (s, e) => { e.Handled = true; Pop(null, Tr._("이름 바꾸기"), "", (Action)(() => { boardEdit = k; Boards(); }), Tr._("작업 공간 삭제"), St.O.boards.Count > 1 ? "" : Tr._("하나는 있어야 합니다"), (Action)(() => DelBoard(k))); }; boards.Children.Add(x.At(i == 0 ? 0 : 3, 0, 0, 0));
            }
            var plus = new Tap(Tr._("＋ 작업 공간"), () => NewBoard()).Look(T.Clear, T.B("#cfcfc8"), T.Dark2).Size(double.NaN, 36).Pad(14).Name_(Tr._("지금 열린 칸 그대로 새 작업 공간 만들기")); plus.Round = new CornerRadius(7, 7, 0, 0); boards.Children.Add(plus.At(3, 0, 0, 0));
        }
        public void GoBoard(int i) { if (i < 0 || i >= St.O.boards.Count) return; if (i != St.O.bi) { St.O.bi = i; Inbox.Clear(); Boards(); Looks(); Inbox.Refresh(); St.Save(); } Refocus(); }
        public void EditBoard(int i) { boardEdit = i; Boards(); } // 시험용
        public void NewBoard() { var c = St.Copy(St.B); foreach (var p in c.panes) { int old = p.id; p.id = St.Id(); int nu = p.id; if (c.tree != null) c.tree = c.tree.Map(x => x == old ? -nu : x); } if (c.tree != null) c.tree = c.tree.Map(x => Math.Abs(x)); c.pn = null; int n = 2; while (St.O.boards.Any(b => b.name == Tr._("작업 공간 ") + n)) n++; c.name = Tr._("작업 공간 ") + n; St.O.boards.Add(c); St.O.bi = St.O.boards.Count - 1; boardEdit = St.O.bi; Boards(); Looks(); St.Save(); }
        void DelBoard(int i) { if (St.O.boards.Count < 2) return; var b = St.O.boards[i]; int bi = St.O.bi; Ops.Remember(new Step { Say = Tr._("작업 공간을 되돌렸습니다: ") + b.name, OnUi = () => { St.O.boards.Insert(Math.Min(i, St.O.boards.Count), b); St.O.bi = bi; Boards(); Looks(); St.Save(); } }); St.O.boards.RemoveAt(i); if (St.O.bi >= i && St.O.bi > 0) St.O.bi--; Boards(); Looks(); St.Save(); Toast(Tr._("작업 공간을 삭제했습니다: ") + b.name + Tr._(". Ctrl+Z로 되돌릴 수 있습니다.")); }
        public void Layout(string k) { var B = St.B; if (k == "grid" && St.O.lay == "grid") { B.tree = B.Tree().Level(); Toast(Tr._("칸 크기를 처음대로 돌렸습니다.")); } St.O.lay = k; Looks(); St.Save(); }
        public void Flip(string k) { if (k == "ext") { St.O.ext = !St.O.ext; Toast(St.O.ext ? Tr._("확장자를 보입니다.") : Tr._("확장자를 숨깁니다.")); } else { St.O.hid = !St.O.hid; Toast(St.O.hid ? Tr._("숨김 파일을 보입니다.") : Tr._("숨김 파일을 감춥니다.")); } Looks(); foreach (var v in views.Values) if (k == "hid") v.Reload(false); else v.List.Redraw(); Inbox.Refresh(); if (Hunt.Q != "") { if (k == "hid") Hunt.Run(false); else Hunt.List.Redraw(); } St.Save(); }
        void SideShape() { bool n = ActualWidth < 880; bSide.Visibility = n ? Visibility.Visible : Visibility.Collapsed; mid.ColumnDefinitions[0].Width = new GridLength(n ? 0 : 228); Grid.SetColumnSpan(side, n ? 2 : 1); side.Visibility = !n || sideOpen ? Visibility.Visible : Visibility.Collapsed; side.Effect = n ? T.Shadow(20, 2, .25) : null; }
        void Example() { eg.IsOpen = Q.IsKeyboardFocused && Q.Text == "" && IsVisible; } public bool ExampleOpen { get { return eg.IsOpen; } }

        /* ---- 칸 ---- */
        public PaneView Active { get { return views[St.B.A.id]; } }
        public PaneView View(int i) { return views[St.B.panes[i].id]; }
        public IEnumerable<PaneView> Views { get { return St.B.panes.Select(p => views[p.id]); } }
        /// 상태에 맞춰 칸들을 만들고 빼고 다시 그린다
        public void Looks()
        {
            if (St.O.lay != "strip") St.O.lay = "grid"; // 예전 "선택 칸 크게"는 바둑판으로
            var B = St.B; foreach (var id in views.Keys.ToList()) if (!B.panes.Any(p => p.id == id && views[id].P == p)) { views[id].Gone(); stage.Children.Remove(views[id]); views.Remove(id); } var fresh = new List<PaneView>(); foreach (var p in B.panes) if (!views.ContainsKey(p.id)) { var v = new PaneView(p); views[p.id] = v; stage.Children.Add(v); fresh.Add(v); }
            for (int i = 0; i < B.panes.Count; i++) views[B.panes[i].id].Look(i, i == B.on && !HuntOn && (Inbox == null || Inbox.Sel.Count == 0)); foreach (var l in lay) { bool on = l.Key == St.O.lay; l.Value.Look(on ? T.Ink : T.Paper, on ? Brushes.White : T.Ink, on ? T.Ink : T.Hover); } lay["grid"].ToolTip = St.O.lay == "grid" ? Tr._("한 번 더 누르면 칸 크기를 처음대로 돌립니다") : Tr._("바둑판"); bExt.Look(St.O.ext ? T.Ink : T.Paper, St.O.ext ? Brushes.White : T.Ink, St.O.ext ? T.Ink : T.Hover); bHid.Look(St.O.hid ? T.Ink : T.Paper, St.O.hid ? Brushes.White : T.Ink, St.O.hid ? T.Ink : T.Hover);
            ((TextBlock)bCnt.Content).Text = B.panes.Count + Tr._("칸"); PreDot(); Place(); foreach (var v in fresh) v.Reload(true);
        }
        public void PreDot() { var v = St.O.pres.FirstOrDefault(x => x.name == St.B.pn); bool ch = v != null && !SamePre(v); dot.Visibility = ch ? Visibility.Visible : Visibility.Collapsed; bPre.ToolTip = v == null ? Tr._("지금 열어 둔 폴더와 배치를 이름 붙여 저장하고 다시 불러옵니다") : v.name + (ch ? Tr._(" — 바뀐 내용이 있습니다. Ctrl+S로 업데이트합니다") : Tr._(" 사용 중")); }
        public bool DotOn { get { return dot.Visibility == Visibility.Visible; } }
        void Place()
        {
            double W = stageS.ActualWidth, H = stageS.ActualHeight; if (W < 10 || H < 10) return; foreach (var g in grips) stage.Children.Remove(g); grips.Clear(); var B = St.B; stageS.HorizontalScrollBarVisibility = St.Strip ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            if (St.Strip) { double w = Math.Min(430, W * .86), x = 8, h = H - 16 - (B.panes.Count * (w + 8) + 8 > W ? 9 : 0); foreach (var p in B.panes) { Set(views[p.id], x, 8, w, h); x += w + 8; } stage.Width = Math.Max(W, x); stage.Height = h + 16; return; }
            stage.Width = W; stage.Height = H; var G = new List<Nd.Grip>(); var R = B.Rects(0, G); double iw = W - 8, ih = H - 8; foreach (var p in B.panes) { var r = R[p.id]; double x = Math.Round(4 + r.X * iw + 4), y = Math.Round(4 + r.Y * ih + 4); Set(views[p.id], x, y, Math.Round(4 + (r.X + r.Width) * iw - 4) - x, Math.Round(4 + (r.Y + r.Height) * ih - 4) - y); } if (St.O.lay != "grid") return;
            foreach (var g0 in G)
            {
                var g = g0; bool x = g.T.d == "x"; var b = new Border { Background = T.Clear, Cursor = x ? Cursors.SizeWE : Cursors.SizeNS, Width = x ? 10 : Math.Max(1, g.R.Width * iw), Height = x ? Math.Max(1, g.R.Height * ih) : 10 }; Canvas.SetLeft(b, 4 + g.R.X * iw - (x ? 5 : 0)); Canvas.SetTop(b, 4 + g.R.Y * ih - (x ? 0 : 5)); Panel.SetZIndex(b, 3); stage.Children.Add(b); grips.Add(b); b.MouseEnter += (s, e) => b.Background = T.Alpha(T.Ink, .28); b.MouseLeave += (s, e) => b.Background = T.Clear;
                b.MouseLeftButtonDown += (s, e) => { e.Handled = true; double sum = g.T.w.Sum(), a0 = g.T.w[g.I - 1], b0 = g.T.w[g.I], px = g.Span * (x ? iw : ih); var st = e.GetPosition(stage); Mouse.Capture(stage); MouseEventHandler mv = null; MouseButtonEventHandler up = null; mv = (o, m) => { var p = m.GetPosition(stage); double d = (x ? p.X - st.X : p.Y - st.Y) / px * sum, min = Math.Min((a0 + b0) * .45, 120 / px * sum); d = Math.Max(min - a0, Math.Min(b0 - min, d)); g.T.w[g.I - 1] = a0 + d; g.T.w[g.I] = b0 - d; Place(); }; up = (o, m) => { stage.MouseMove -= mv; stage.MouseLeftButtonUp -= up; stage.ReleaseMouseCapture(); PreDot(); St.Save(); }; stage.MouseMove += mv; stage.MouseLeftButtonUp += up; };
            }
        }
        static void Set(FrameworkElement e, double x, double y, double w, double h) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); e.Width = Math.Max(40, w); e.Height = Math.Max(40, h); }
        public void Focus_(PaneView v, bool keys = true) { EndType(); var B = St.B; int i = B.panes.IndexOf(v.P); if (i < 0) return; bool ch = B.on != i || HuntOn || Inbox.Sel.Count > 0; HuntOn = false; B.on = i; Inbox.Clear(); Hunt.List.Clear(); Hunt.Hot(false); if (keys) Refocus(); if (ch) { foreach (var x in Views) if (x != v) x.List.Clear(); for (int j = 0; j < B.panes.Count; j++) views[B.panes[j].id].Look(j, j == i); if (St.O.lay == "focus") Place(); } }
        public void FocusHunt() { EndType(); HuntOn = true; Inbox.Clear(); foreach (var v in Views) v.List.Clear(); Hunt.Hot(true); for (int j = 0; j < St.B.panes.Count; j++) View(j).Look(j, false); Refocus(); }
        public void InboxTook() { foreach (var v in Views) v.List.Clear(); Hunt.List.Clear(); Refocus(); InboxLook(); }
        /// 왼쪽 새 파일·최근 문서를 고르면 칸 테두리를 낮춰 키보드가 왼쪽을 향함을 보인다(agy 피드백)
        public void InboxLook() { var B = St.B; if (Inbox == null) return; bool inb = Inbox.Sel.Count > 0; Hunt.Hot(HuntOn && !inb); for (int j = 0; j < B.panes.Count; j++) { PaneView v; if (views.TryGetValue(B.panes[j].id, out v)) v.Look(j, j == B.on && !HuntOn && !inb); } }
        /// 글 칸에 있다가 그 밖의 빈 곳을 누르면 글 칸에서 빠져나온다. 검색 예시·주소 추천도 같이 닫힌다.
        void Away(DependencyObject o)
        {
            var tb = Keyboard.FocusedElement as TextBox; if (tb == null || tb == seat || o == null || Dlg.Open || Window.GetWindow(tb) != this) return;
            DependencyObject box = tb == Q ? (DependencyObject)findB : (tb.Parent as Border) ?? (DependencyObject)tb;
            for (var x = o; x != null; x = x is Visual ? VisualTreeHelper.GetParent(x) ?? LogicalTreeHelper.GetParent(x) : x is ContentElement ? ContentOperations.GetParent((ContentElement)x) ?? LogicalTreeHelper.GetParent(x) : LogicalTreeHelper.GetParent(x)) { if (x == box || x is Popup) return; }
            Keyboard.Focus(seat);
        }
        public void Refocus() { if (!seat.IsKeyboardFocused && IsVisible) Keyboard.Focus(seat); }
        public void AddPane(string path) { var B = St.B; if (B.panes.Count >= 9 && !St.Strip) { Toast(Tr._("한 화면에는 9칸까지입니다. 가로 줄 배치에서는 더 열 수 있습니다.")); return; } var p = Pane.New(path ?? B.A.At); if (B.own && !St.Strip) { var R = B.Rects(); var a = B.panes.OrderByDescending(x => R[x.id].Width * R[x.id].Height).First(); B.tree = Nd.Dock(B.Tree(), a.id, p.id, R[a.id].Width * stageS.ActualWidth >= R[a.id].Height * stageS.ActualHeight ? "right" : "bottom"); B.panes.Add(p); B.Renum(p.id); } else { B.panes.Add(p); B.tree = null; B.on = B.panes.Count - 1; } HuntOn = false; Boards(); Looks(); Inbox.Refresh(); if (St.Strip) stageS.ScrollToRightEnd(); St.Save(); Refocus(); }
        void UndoBoard(string say) { var was = St.Copy(St.B); int bi = St.O.bi; Ops.Remember(new Step { Say = say, OnUi = () => { St.O.boards[Math.Min(bi, St.O.boards.Count - 1)] = was; HuntOn = false; Boards(); Looks(); Inbox.Refresh(); St.Save(); Refocus(); } }); }
        public void ClosePane(Pane p) { var B = St.B; if (B.panes.Count < 2) return; UndoBoard(Tr._("닫은 칸을 되살렸습니다.")); Toast(Tr._("칸을 닫았습니다. 되돌리려면 Ctrl+Z")); int i = B.panes.IndexOf(p); var keep = B.on == i ? B.panes[i + 1 < B.panes.Count ? i + 1 : i - 1] : B.A; B.Tree(); B.panes.RemoveAt(i); B.tree = B.own ? B.tree.Cut(p.id) : null; B.on = B.panes.IndexOf(keep); if (B.own && !St.Strip) B.Renum(keep.id); Boards(); Looks(); Inbox.Refresh(); St.Save(); Refocus(); }
        public void Count(int n) { var B = St.B; if (B.panes.Count == n && !B.own) return; UndoBoard(Tr._("칸 개수를 되돌렸습니다.")); while (B.panes.Count > n) B.panes.RemoveAt(B.panes.Count - 1); var more = PaneView.Known().Where(x => x.Length > 3).Concat(PaneView.Known()).ToList(); while (B.panes.Count < n) B.panes.Add(Pane.New(more.FirstOrDefault(x => !B.panes.Any(p => St.Eq(p.At, x))) ?? B.A.At)); B.tree = null; B.own = false; B.on = Math.Min(B.on, n - 1); Boards(); Looks(); Inbox.Refresh(); St.Save(); }
        public void MovePane(Pane p, Pane to, string where)
        {
            if (p == to) return; var B = St.B; var P = B.panes; if (St.Strip) { if (where == "mid") { int i = P.IndexOf(p), j = P.IndexOf(to); P[i] = to; P[j] = p; } else { P.Remove(p); P.Insert(P.IndexOf(to) + (where == "right" ? 1 : 0), p); } B.tree = null; B.own = false; B.on = P.IndexOf(p); } else { var t = B.Tree(); B.tree = where == "mid" ? t.Map(x => x == p.id ? to.id : x == to.id ? p.id : x) : Nd.Dock(t.Cut(p.id), to.id, p.id, where); B.own = true; B.Renum(p.id); } HuntOn = false; Looks(); Inbox.Refresh(); St.Save();
        }
        public Pane Beside(string dir)
        {
            var B = St.B; var a = B.A; if (St.Strip) { int j = B.on + (dir == "left" ? -1 : dir == "right" ? 1 : 0); return j == B.on || j < 0 || j >= B.panes.Count ? null : B.panes[j]; } var R = B.Rects(); var m = R[a.id]; bool h = dir == "left" || dir == "right"; int s = dir == "left" || dir == "up" ? -1 : 1; Func<Rect, double> u = r => h ? r.X : r.Y, v = r => h ? r.Y : r.X, U = r => h ? r.Width : r.Height, V = r => h ? r.Height : r.Width; Pane best = null; double bd = 9; foreach (var p in B.panes) { var r = R[p.id]; double gap = s > 0 ? u(r) - (u(m) + U(m)) : u(m) - (u(r) + U(r)); if (p == a || gap < -.001 || Math.Min(v(r) + V(r), v(m) + V(m)) - Math.Max(v(r), v(m)) < .001) continue; double d = gap * 10 + Math.Abs(v(r) - v(m)); if (d < bd) { bd = d; best = p; } } return best;
        }
        KeyValuePair<PaneView, string> StageAt(DragEventArgs e)
        {
            foreach (var v in Views) { var p = e.GetPosition(v); double x = p.X / v.ActualWidth, y = p.Y / v.ActualHeight; if (x < 0 || y < 0 || x > 1 || y > 1) continue; if (v.P == Drag.PaneD) break; var d = new Dictionary<string, double> { { "left", x }, { "right", 1 - x } }; if (!St.Strip) { d["top"] = y; d["bottom"] = 1 - y; } var k = d.OrderBy(q => q.Value).First(); return new KeyValuePair<PaneView, string>(v, k.Value < .3 ? k.Key : "mid"); } return new KeyValuePair<PaneView, string>(null, null);
        }
        void StageOver(object s, DragEventArgs e)
        {
            if (e.Handled || Drag.PaneD == null) return; e.Handled = true; var t = StageAt(e); e.Effects = t.Key == null ? DragDropEffects.None : DragDropEffects.Move; ghost.Visibility = t.Key == null ? Visibility.Collapsed : Visibility.Visible; if (t.Key == null) return; var v = t.Key; string k = t.Value; double w = v.ActualWidth, h = v.ActualHeight, x = Canvas.GetLeft(v), y = Canvas.GetTop(v); ghostT.Text = k == "mid" ? Tr._("서로 자리 바꾸기") : (k == "left" ? Tr.F("왼쪽에 놓기", "Place on the left") : k == "right" ? Tr.F("오른쪽에 놓기", "Place on the right") : k == "top" ? Tr.F("위에 놓기", "Place on top") : Tr.F("아래에 놓기", "Place at the bottom")); if (k == "right") x += w / 2; if (k == "bottom") y += h / 2; if (k == "left" || k == "right") w /= 2; if (k == "top" || k == "bottom") h /= 2; Set(ghost, x, y, w, h);
        }
        void StageDrop(object s, DragEventArgs e) { if (Drag.PaneD == null) return; e.Handled = true; ghost.Visibility = Visibility.Collapsed; var t = StageAt(e); var p = Drag.PaneD; if (t.Key != null) Later(() => MovePane(p, t.Key.P, t.Value)); }
        public void ClearAims(PaneView but = null) { foreach (var v in views.Values) if (v != but) v.ClearAim(); }
        /// 끌기가 끝난 뒤 정리
        public void DragOver_() { ClearAims(); ghost.Visibility = Visibility.Collapsed; foreach (var v in views.Values) v.ZipB.Hide(); Hunt.HideZip(); Inbox.HideZips(); }

        /* ---- PC 전체 검색 ---- */
        public void HuntFor(string q) { Q.Text = q; Q.Focus(); Q.CaretIndex = q.Length; }
        public void HuntShape() { bool on = Hunt.Q != ""; Hunt.Visibility = on ? Visibility.Visible : Visibility.Collapsed; work.RowDefinitions[0].Height = on ? new GridLength(42, GridUnitType.Star) : GridLength.Auto; work.RowDefinitions[0].MinHeight = on ? 170 : 0; work.RowDefinitions[1].Height = new GridLength(on ? 58 : 1, GridUnitType.Star); if (!on) { HuntOn = false; Hunt.Hot(false); Looks(); } }
        public void EndHunt() { Q.Text = ""; HuntOn = false; Looks(); Refocus(); }

        /* ---- 파일 일 ---- */
        public List<string> Picked() { return Inbox.Sel.Count > 0 ? Inbox.Sel.ToList() : HuntOn ? Hunt.List.Picked.Select(x => x.Path).ToList() : Active.List.Picked.Select(x => x.Path).ToList(); }
        public void Reload(params string[] dirs) { foreach (var v in Views) if (dirs.Length == 0 || v.P.Q != "" || dirs.Any(d => St.Eq(d, v.P.At))) v.Reload(false); Inbox.Prune(); }
        void Done_(Done r, Exception x, string say) { if (x != null) Toast(x.Message); else if (r.Error != null) Toast(r.Moved.Count > 0 ? say + " " + r.Error : r.Error); else Toast(say); }
        public void Put(List<string> L, string to, DragDropEffects how, Action then = null)
        {
            if (L.Count == 0 || to == null) return; if (how == DragDropEffects.Link) { var made = new List<string>(); Ops.Run(() => { try { foreach (var p in L) { string k = Sh.Shortcut(p, to); Ops.Own(k); made.Add(k); } } finally { if (made.Count > 0) Ops.Remember(new Step { Say = Tr._("바로 가기를 되돌렸습니다."), Undo = () => Ops.Must(Ops.Trash(made, false)) }); } }, x => Later(() => { if (made.Count > 0) { FileList.Fresh = new HashSet<string>(made, StringComparer.OrdinalIgnoreCase); Reload(to); } Toast(x != null ? Tr._("바로 가기를 만들지 못했습니다: ") + x.Message : Tr._("바로 가기를 만들었습니다: ") + St.Name(to)); })); return; }
            if (!Directory.Exists(to)) { Toast(Tr._("그 폴더에 갈 수 없습니다. 연결이 끊겼거나 없어졌습니다: ") + to); return; } bool mv = how == DragDropEffects.Move; Done r = null; Ops.Run(() => r = Ops.Put(L, to, mv, true), x => Later(() => { if (x == null) { FileList.Fresh = new HashSet<string>(r.Made, StringComparer.OrdinalIgnoreCase); if (mv) foreach (var m in r.Moved) { FileList.CutSet.Remove(m.Key); Hunt.Moved(m.Key, m.Value); } } Reload(); if (then != null) then(); Done_(r, x, (mv ? Tr.F("{0}개를 {1} 이동했습니다. Ctrl+Z로 되돌릴 수 있습니다.", "Moved {0} item(s) to {1}. Press Ctrl+Z to undo.", r == null ? 0 : r.Moved.Count, Tr.En ? St.Name(to) : St.To(St.Name(to))) : Tr.F("{0}개를 {1}에 복사했습니다. Ctrl+Z로 되돌릴 수 있습니다.", "Copied {0} item(s) to {1}. Press Ctrl+Z to undo.", r == null ? 0 : r.Moved.Count, St.Name(to)))); }));
        }
        public void Trash() { Trash(Picked()); }
        public void Trash(List<string> L) { if (L.Count == 0) return; Done r = null; Ops.Run(() => r = Ops.Trash(L, true), x => Later(() => { foreach (var p in L) if (!Ops.There(p)) Hunt.Moved(p, null); Reload(); Inbox.RecentChanged(); Done_(r, x, (r == null ? 0 : r.Moved.Count) + Tr._("개를 휴지통으로 보냈습니다. Ctrl+Z로 되돌릴 수 있습니다.")); })); }
        public void Rename(string p, string v) { string to = null; var had = Views.Where(w => w.List.Sel.Contains(p)).ToList(); Ops.Run(() => to = Ops.Rename(p, v), x => Later(() => { if (x != null) { Toast(x is IOException || x is UnauthorizedAccessException ? x.Message.Trim() : Tr._("이름을 바꾸지 못했습니다: ") + x.Message); Reload(); return; } Hunt.Moved(p, to); if (Inbox.RecentOn) { RecentDocs.Moved(p, to); RecentDocs.Note(to); } foreach (var i in Inbox.Items) if (St.Eq(i.p, p)) i.p = to; if (Inbox.Sel.Remove(p)) Inbox.Sel.Add(to); Inbox.RecentChanged(); Inbox.Refresh(); foreach (var w in Views) if (w.List.Sel.Contains(p) || had.Contains(w)) w.PickAfter(new[] { to }); Reload(); St.Save(); })); }
        public void StartRename() { if (Inbox.Sel.Count > 0) { Inbox.Rename(); return; } var l = HuntOn ? Hunt.List : Active.List; if (l.Sel.Count > 0) l.Rename(l.Cur != null && l.Sel.Contains(l.Cur) ? l.Cur : l.Sel.First()); }
        public void Undo()
        {
            // 앞의 파일 일이 끝난 다음에 무엇을 되돌릴지 정한다. 먼저 정하면 일하는 중에 누른 Ctrl+Z 가 그 전 일을 되돌린다.
            Step s = null; Ops.Run(() => { lock (Ops.Past) { if (Ops.Past.Count == 0) return; s = Ops.Past[Ops.Past.Count - 1]; Ops.Past.RemoveAt(Ops.Past.Count - 1); } if (s.Undo != null) s.Undo(); }, x => Later(() => { if (s == null) { Toast(Tr._("되돌릴 것이 없습니다.")); return; } if (x == null && s.OnUi != null) s.OnUi(); Reload(); if (Hunt.Q != "") After(250, () => Hunt.Run(false)); Toast(x == null ? s.Say : Tr._("되돌리지 못했습니다: ") + x.Message); }));
        }
        public void Copy(bool cut) { Copy(cut, Picked()); }
        public void Copy(bool cut, List<string> L) { if (L.Count == 0) return; try { var d = Drag.FileData(L); d.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(cut ? 2 : 5))); Tray.Put(d); Tray.Now = null; Tray.Refresh(); FileList.CutSet = cut ? new HashSet<string>(L, StringComparer.OrdinalIgnoreCase) : new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var v in Views) v.List.Redraw(); Hunt.List.Redraw(); Inbox.Refresh(); Toast((L.Count == 1 ? St.Base(L[0]) : L.Count + Tr._("개")) + (cut ? Tr._(" 잘라냄") : Tr._(" 복사함")) + Tr._(". 붙일 칸을 고르고 Ctrl+V")); } catch (Exception e) { Toast(Tr._("클립보드에 넣지 못했습니다: ") + e.Message); } }
        public void Paste()
        {
            try
            {
                string to = St.B.A.At; List<string> L = null; bool cut = false; TrayBar.Hold(() => { L = null; var d = Clipboard.GetDataObject(); if (d == null || !d.GetDataPresent(DataFormats.FileDrop)) return; L = (d.GetData(DataFormats.FileDrop) as string[] ?? new string[0]).ToList(); var m = d.GetDataPresent("Preferred DropEffect") ? d.GetData("Preferred DropEffect") as MemoryStream : null; cut = m != null && m.Length >= 4 && (BitConverter.ToInt32(m.ToArray(), 0) & 2) != 0; });
                if (L != null) { var src = L; Put(L, to, cut ? DragDropEffects.Move : DragDropEffects.Copy, cut ? (Action)(() => { if (src.All(x => !Ops.There(x))) { TrayBar.Hold(Clipboard.Clear); FileList.CutSet.Clear(); } }) : null); return; } /* 이동이 끝나기 전에 비우면 실패했을 때 다시 붙일 수 없다(codex 검토 12) */
                if (Tray.Now == null) Tray.Heard(); if (Tray.Now != null) SaveItem(Tray.Now, to); else Toast(Tr._("붙여넣을 것이 없습니다."));
            }
            catch (Exception e) { Toast(Tr._("붙여넣지 못했습니다: ") + e.Message); }
        }
        public void SaveItem(Clip c, string to)
        {
            string made = null; Ops.Run(() => { if (c.Image) { made = Path.Combine(to, Ops.Free(to, St.Base(c.File))); Ops.Own(made); File.Copy(c.File, made); } else made = Ops.WriteText(to, Tr._("글_") + DateTime.Now.ToString("MMdd_HHmmss") + ".txt", c.Text); Ops.Made(made, Tr._("저장한 파일을 되돌렸습니다.")); }, x => Later(() => { if (x != null) { Toast(Tr._("저장하지 못했습니다: ") + x.Message); return; } FileList.Fresh = new HashSet<string>(new[] { made }, StringComparer.OrdinalIgnoreCase); bool here = Show_(to, made, false); Reload(to); Toast(Tr._("저장했습니다: ") + St.Base(made) + (here ? Tr._(". F2로 이름을 바꿀 수 있습니다.") : "")); }));
        }
        /// 그 폴더가 열린 칸이 있으면 골라 둔다
        bool Show_(string dir, string p, bool rename) { var v = St.Eq(St.B.A.At, dir) ? Active : Views.FirstOrDefault(x => St.Eq(x.P.At, dir)); if (v == null || v.P.Q != "" && !rename) return false; if (v.P.Q != "") { v.P.Q = ""; v.Find.Text = ""; } Focus_(v); v.PickAfter(new[] { p }); v.RenameAfter = rename; return true; }
        public void NewFolder() { var v = Active; string p = null; Ops.Run(() => p = Ops.NewFolder(v.P.At), x => Later(() => { if (x != null) { Toast(Tr._("폴더를 만들지 못했습니다: ") + x.Message); return; } Show_(v.P.At, p, true); Reload(v.P.At); })); }
        public void ZipGo(List<string> L)
        {
            L = L.Where(Ops.There).ToList(); if (L.Count == 0) return; bool un = L.All(Zip.Is); var made = new List<string>(); var j = new Job { Say = un ? Tr._("압축 푸는 중") : Tr._("압축하는 중") }; bool end = false; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; t.Tick += (s, e) => { if (end) t.Stop(); else Busy_(j); }; t.Start(); string skip = null;
            Ops.Run(() => { try { if (!un) { made.Add(Zip.Pack(L, j)); return; } foreach (var p in L) try { made.Add(Zip.Unpack(p, j)); } catch (OperationCanceledException) { throw; } catch (Exception e) { skip = L.Count == 1 ? e.Message : St.Base(p) + ": " + e.Message; } } finally { if (made.Count > 0) Ops.Remember(new Step { Say = un ? Tr._("압축 풀기를 되돌렸습니다.") : Tr._("압축을 되돌렸습니다."), Undo = () => Ops.Must(Ops.Trash(made, false)) }); } }, x => Later(() => /* 되돌리기 기록은 일하는 쪽에서 바로 적는다. 화면 쪽에서 늦게 적으면 그 사이 누른 Ctrl+Z가 그 전 일을 되돌린다(codex 검토 8) */
            {
                end = true; t.Stop(); string to = Path.GetDirectoryName(L[0]); if (made.Count > 0) { FileList.Fresh = new HashSet<string>(made, StringComparer.OrdinalIgnoreCase); Show_(to, made[0], !un); } Reload(to); if (x is OperationCanceledException) Toast(Tr._("중지했습니다.")); else if (x != null) Toast((un ? Tr._("압축을 풀지 못했습니다: ") : Tr._("압축하지 못했습니다: ")) + x.Message); else if (skip != null) Toast(skip); else Toast(un ? (made.Count == 1 ? Tr.F("'{0}' 폴더 안에 풀었습니다.", "Extracted into folder '{0}'.", St.Base(made[0])) : made.Count + Tr._("개를 각각의 폴더 안에 풀었습니다.")) : Tr._("압축했습니다: ") + St.Base(made[0]));
            }));
        }
        public void Open(PaneView v, string p, bool dir)
        {
            if (dir) { Focus_(v); v.Go(p); return; } if (!File.Exists(p)) { Toast(Tr._("파일을 찾을 수 없습니다: ") + St.Base(p)); Reload(); return; } if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { try { string t = Com.Get(Com.Call(Com.New("WScript.Shell"), "CreateShortcut", p), "TargetPath") as string; if (!string.IsNullOrEmpty(t) && Directory.Exists(t)) { v.Go(t); return; } } catch { } } if (Scripts.Is(p)) { Quick.Put(p); return; } Used("파일:" + p); Try(() => Sh.Open(p));
        }
        public void StartApp(App_ a, List<string> files) { Try(() => Sh.Start(a, files)); Used("프로그램:" + (a.id ?? a.p)); }
        public void Try(Action a) { try { a(); } catch (Win32Exception e) { if (e.NativeErrorCode != 1223) Toast(Tr._("열지 못했습니다: ") + e.Message); } catch (Exception e) { Toast(e.Message); } }
        public void Used(string id) { var u = St.O.use; u[id] = DateTime.Now.Ticks; if (u.Count > 60) foreach (var k in u.OrderBy(x => x.Value).Take(u.Count - 50).Select(x => x.Key).ToList()) u.Remove(k); }
        /// PC 전체 찾기 결과에서: 쓰던 칸은 그대로 두고 새 칸에 그 폴더를 열어 파일을 고른다
        public void RevealNew(string p) { int n = St.B.panes.Count; Inbox.Clear(); AddPane(Path.GetDirectoryName(p)); if (St.B.panes.Count == n) return; var np = St.B.panes[St.B.panes.Count - 1]; var w = Views.FirstOrDefault(x => x.P == np); if (w != null) w.PickAfter(new[] { p }); }
        public void RevealHere(string p) { Reveal_(); Inbox.Clear(); HuntOn = false; var v = Active; v.PickAfter(new[] { p }); v.Go(Path.GetDirectoryName(p)); } // 칸 안 찾기 결과는 그 칸에서
        public void Reveal(string p) { Reveal_(); HuntOn = false; RevealNew(p); } // 바깥 목록(PC 찾기 결과·새 파일·최근 문서·실행 창)에서 여는 폴더는 모두 새 칸으로(2026-12-14 사용자)
        public void OpenOut(string p, bool dir) { if (!dir) { Open(Active, p, false); return; } Reveal_(); Inbox.Clear(); int n = St.B.panes.Count; AddPane(p); if (St.B.panes.Count > n) { var w = Views.FirstOrDefault(x => x.P == St.B.panes[St.B.panes.Count - 1]); if (w != null) Focus_(w); } }

        /* ---- 우클릭 메뉴 ---- */
        public void Pop(FrameworkElement at, params object[] L)
        {
            if (pop != null) pop.IsOpen = false; var v = new StackPanel(); var p = pop = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = at == null ? PlacementMode.MousePoint : PlacementMode.Bottom, PlacementTarget = at ?? this, Child = new Border { Background = T.Paper, CornerRadius = new CornerRadius(9), BorderBrush = T.Edge, BorderThickness = new Thickness(1), Padding = new Thickness(5), Margin = new Thickness(0, at == null ? 0 : 4, 14, 14), Effect = T.Shadow(14, 4, .22), MinWidth = 196, Child = v } };
            for (int i = 0; i < L.Length;) { if (L[i] == null) { v.Children.Add(new Border { Height = 1, Background = T.Line, Margin = new Thickness(0, 4, 0, 4) }); i++; continue; } string t = (string)L[i], h = (string)L[i + 1]; var a = (Action)L[i + 2]; i += 3; if (t == "") continue; var hint = T.Txt(h, 12); hint.Opacity = .6; v.Children.Add(new Tap(T.Cols("* auto", T.Txt(t), hint.At(22, 0, 0, 0)), () => { p.IsOpen = false; a(); }).Look(T.Clear, T.Ink, T.Ink, Brushes.White).Size(double.NaN, 34).Pad(10).Wide()); } p.IsOpen = true;
        }
        public Popup Popped { get { return pop; } }
        public void FileMenu(PaneView v, FileList l)
        {
            var L = l.Picked; var P = L.Select(x => x.Path).ToList(); string here = v != null ? v.P.At : null; var M = new List<object>(); Action<string, string, Action> add = (t, h, a) => { M.Add(t); M.Add(h); M.Add(a); };
            if (P.Count == 0) { if (v != null) { add(Tr._("붙여넣기"), KeyMap.ShowId("paste"), Paste); add(Tr._("새 폴더"), KeyMap.ShowId("newdir"), NewFolder); add(Tr._("새로 고침"), KeyMap.ShowId("reload"), () => v.Reload(false)); add(Tr._("보기: ") + Vw.Name(v.P.view), "›", () => ViewMenu(v)); M.Add(null); add(Tr._("경로로 복사"), "", () => CopyText(here)); add(Tr._("윈도우 탐색기로 열기"), "", () => Try(() => Process.Start("explorer.exe", "\"" + here + "\""))); Win.POINT c; Win.GetCursorPos(out c); add(Tr._("윈도우 메뉴 더 보기"), "", () => BackMenu(v, c)); Pop(null, M.ToArray()); } return; }
            { string o1 = P.Count == 1 ? P[0] : null; bool dir1 = o1 != null && L[0].Dir; var top = new List<KeyValuePair<string, Action>>(); Action<string, Action> t = (s_, a_) => top.Add(new KeyValuePair<string, Action>(s_, a_));
              if (o1 != null) { if (dir1 && v != null) t(Tr._("새 칸에서 열기"), () => AddPane(o1)); if (v == null) t(Tr._("파일 위치 열기"), () => RevealNew(o1)); else if (v.P.Q != "") t(Tr._("파일 위치 열기"), () => RevealHere(o1)); if (Scripts.Is(o1)) t(Tr._("빠른 실행에 추가"), () => Quick.AddScr(o1)); if (QuickBox.IsApp(o1)) t(Tr._("빠른 실행에 추가"), () => Quick.AddApp(new App_ { n = Path.GetFileNameWithoutExtension(o1), p = o1 })); }
              if (ShellMenu(P, top, verb => Mine(verb, P, dir1, () => l.Rename(o1), p_ => { if (v == null) OpenOut(p_, true); else Open(v, p_, true); }))) return; } // 윈도우 탐색기 메뉴(2026-12-14 사용자). 폴더가 서로 다르면 아래 W-Dir 메뉴
            string one = P.Count == 1 ? P[0] : null; if (one != null) { add(Tr._("열기"), "Enter", () => { if (v == null) OpenOut(one, L[0].Dir); else Open(v, one, L[0].Dir); }); add(Tr._("미리 보기"), KeyMap.ShowId("look"), () => Dlg.Look(one)); if (L[0].Dir) add(Tr._("새 칸에서 열기"), "", () => AddPane(one)); if (v == null) add(Tr._("파일 위치 열기"), "", () => RevealNew(one)); else if (v.P.Q != "") add(Tr._("파일 위치 열기"), "", () => RevealHere(one)); if (Scripts.Is(one)) { add(Tr._("빠른 실행에 추가"), "", () => Quick.AddScr(one)); add(Tr._("콘솔 창에서 실행"), "", () => Try(() => Scripts.InConsole(one, ""))); } if (QuickBox.IsApp(one)) add(Tr._("빠른 실행에 추가"), "", () => Quick.AddApp(new App_ { n = Path.GetFileNameWithoutExtension(one), p = one })); M.Add(null); }
            add(Tr._("복사"), KeyMap.ShowId("copy"), () => Copy(false)); add(Tr._("잘라내기"), KeyMap.ShowId("cut"), () => Copy(true)); if (v != null) add(Tr._("붙여넣기"), KeyMap.ShowId("paste"), Paste); if (one != null) add(Tr._("이름 바꾸기"), KeyMap.ShowId("rename"), () => l.Rename(one)); add(Tr._("삭제"), KeyMap.ShowId("trash"), Trash); M.Add(null); bool same = P.All(p => St.Eq(Path.GetDirectoryName(p), Path.GetDirectoryName(P[0]))); if (P.All(Zip.Is)) add(Tr._("압축 풀기"), "", () => ZipGo(P)); else if (same) add(Tr._("압축하기"), "", () => ZipGo(P)); add(Tr._("경로로 복사"), "", () => CopyText(string.Join("\r\n", P))); if (same) { Win.POINT c; Win.GetCursorPos(out c); add(Tr._("윈도우 메뉴 더 보기"), "", () => Sh.Menu(hwnd, P, c.X, c.Y)); } Pop(null, M.ToArray());
        }
        /// 윈도우 메뉴에서 고른 것 중 W-Dir가 대신 하는 것: 삭제(되돌리기 되게), 이름 바꾸기(칸 안에서), 복사·잘라내기(흐리게 보이기), 폴더 열기(칸 안에서)
        bool Mine(string verb, List<string> P, bool dir, Action rename, Action<string> openDir)
        {
            string one = P.Count == 1 ? P[0] : null; /* 누른 때가 아니라 메뉴를 연 때 고른 것(codex 검토 13) */
            switch ((verb ?? "").ToLowerInvariant()) { case "delete": Trash(P); return true; case "copy": Copy(false, P); return true; case "cut": Copy(true, P); return true; case "rename": if (one == null) return false; rename(); return true; case "open": if (one == null || !dir) return false; openDir(one); return true; }
            return false;
        }
        /// 빈 곳의 윈도우 메뉴: 그 폴더 자체가 아니라 폴더 배경의 메뉴(새로 만들기, 붙여넣기 등). 예전엔 폴더 자체 메뉴라 삭제하면 폴더째 지워졌다(codex 검토 4)
        internal void BackMenu(PaneView v, Win.POINT c)
        {
            Focus_(v); Func<string, bool> mine = verb => { switch ((verb ?? "").ToLowerInvariant()) { case "paste": Paste(); return true; case "newfolder": NewFolder(); return true; case "refresh": v.Reload(false); return true; } return false; };
            if (Testing) { var L = new List<string>(); Sh.Back(hwnd, v.P.At, c.X, c.Y, mine, L); LastMenu = L; LastMine = mine; LastTop = null; return; } if (!Sh.Back(hwnd, v.P.At, c.X, c.Y, mine)) Toast(Tr._("이 폴더의 윈도우 메뉴를 열 수 없습니다."));
        }
        public List<string> LastMenu; public Func<string, bool> LastMine; public List<KeyValuePair<string, Action>> LastTop;
        /// 시험에서는 띄우지 않고 항목만 적는다
        bool ShellMenu(IList<string> P, List<KeyValuePair<string, Action>> top, Func<string, bool> mine) { Win.POINT c; Win.GetCursorPos(out c); if (Testing) { var L = new List<string>(); bool ok = Sh.Menu(hwnd, P, c.X, c.Y, top, mine, L); LastMenu = L; LastMine = mine; LastTop = top; return ok; } return Sh.Menu(hwnd, P, c.X, c.Y, top, mine); }
        public void InMenu() { var P = Inbox.Sel.ToList(); if (P.Count == 0) return;
            { string o1 = P.Count == 1 ? P[0] : null; bool dir1 = o1 != null && Directory.Exists(o1); var top = new List<KeyValuePair<string, Action>>(); if (o1 != null) top.Add(new KeyValuePair<string, Action>(Tr._("파일 위치 열기"), () => Reveal(o1))); top.Add(new KeyValuePair<string, Action>(Inbox.RecentOn ? Tr._("최근 문서에서 빼기") : Tr._("목록에서 빼기"), () => Inbox.Off(P)));
              if (ShellMenu(P, top, verb => Mine(verb, P, dir1, () => Inbox.Rename(), p_ => OpenOut(p_, true)))) return; }
            string one = P.Count == 1 ? P[0] : null; var M = new List<object>(); Action<string, string, Action> add = (t, h, a) => { M.Add(t); M.Add(h); M.Add(a); }; if (one != null) { add(Tr._("열기"), "", () => OpenOut(one, Directory.Exists(one))); add(Tr._("미리 보기"), KeyMap.ShowId("look"), () => Dlg.Look(one)); add(Tr._("파일 위치 열기"), "", () => Reveal(one)); if (Inbox.RecentOn) add(Tr._("경로로 복사"), "", () => CopyText(one)); M.Add(null); } add(Tr._("복사"), KeyMap.ShowId("copy"), () => Copy(false)); add(Tr._("잘라내기"), KeyMap.ShowId("cut"), () => Copy(true)); if (one != null) add(Tr._("이름 바꾸기"), KeyMap.ShowId("rename"), () => Inbox.Rename()); add(Tr._("삭제"), KeyMap.ShowId("trash"), Trash); add(P.All(Zip.Is) ? Tr._("압축 풀기") : Tr._("압축하기"), "", () => ZipGo(P)); M.Add(null); add(Inbox.RecentOn ? Tr._("최근 문서에서 빼기") : Tr._("목록에서만 빼기"), "", () => Inbox.Off(P)); Pop(null, M.ToArray()); }
        public void FolderMenu(PaneView v) { string at = v.P.At; Pop(null, Tr._("새 폴더"), KeyMap.ShowId("newdir"), (Action)NewFolder, Tr._("붙여넣기"), KeyMap.ShowId("paste"), (Action)Paste, Tr._("주소 고치기"), KeyMap.ShowId("addr"), (Action)v.EditAddr, Tr._("보기: ") + Vw.Name(v.P.view), "›", (Action)(() => ViewMenu(v)), null, Tr._("경로로 복사"), "", (Action)(() => CopyText(at)), Tr._("윈도우 탐색기로 열기"), "", (Action)(() => Try(() => Process.Start("explorer.exe", "\"" + at + "\""))), St.B.panes.Count > 1 ? Tr._("칸 닫기") : "", "", (Action)(() => ClosePane(v.P))); }
        void CopyText(string s) { Try(() => { Tray.Put(new DataObject(DataFormats.UnicodeText, s)); Toast(Tr._("경로를 복사했습니다.")); }); }

        /* ---- 프리셋 ---- */
        Preset Pack(string n) { var B = St.B; var ids = B.panes.Select(p => p.id).ToList(); return new Preset { name = n, lay = St.O.lay, own = B.own, ext = St.O.ext, hid = St.O.hid, on = B.on, tree = B.Tree().Map(x => ids.IndexOf(x)), panes = B.panes.Select(p => new PrePane { tabs = p.tabs.ToList(), t = p.t, key = p.key, view = p.view, asc = p.asc }).ToList() }; }
        public bool SamePre(Preset v) { var a = St.Copy(v); var b = Pack(v.name); a.on = b.on = 0; return St.Json(a) == St.Json(b); }
        void UndoPre(string say) { var was = St.Copy(St.O.pres); var B = St.B; string pn = B.pn; Ops.Remember(new Step { Say = say, OnUi = () => { St.O.pres = was; B.pn = pn; PreDot(); St.Save(); } }); }
        public void SavePre(string n, int i) { if (string.IsNullOrEmpty(n)) { Toast(Tr._("프리셋 이름을 적어 주세요.")); return; } if (i < 0) i = St.O.pres.FindIndex(x => x.name == n); UndoPre(Tr._("프리셋을 되돌렸습니다.")); var v = Pack(n); if (i >= 0) St.O.pres[i] = v; else St.O.pres.Add(v); St.B.pn = n; PreDot(); St.Save(); Toast((i >= 0 ? Tr._("프리셋을 업데이트했습니다: ") : Tr._("프리셋을 저장했습니다: ")) + n); }
        public void DelPre(int i) { string n = St.O.pres[i].name; UndoPre(Tr._("프리셋을 되돌렸습니다.")); St.O.pres.RemoveAt(i); foreach (var b in St.O.boards) if (b.pn == n) b.pn = null; PreDot(); St.Save(); Toast(Tr._("프리셋을 지웠습니다: ") + n + Tr._(". Ctrl+Z로 되돌릴 수 있습니다.")); }
        public void LoadPre(int i)
        {
            if (i < 0 || i >= St.O.pres.Count) { Toast(Tr.F("{0}번 프리셋이 없습니다.", "There is no preset {0}.", i + 1)); return; } var v = St.Copy(St.O.pres[i]); var was = St.Copy(St.B); int bi = St.O.bi; string l = St.O.lay; bool ex = St.O.ext, hi = St.O.hid; Ops.Remember(new Step { Say = Tr._("프리셋을 불러오기 전으로 되돌렸습니다."), OnUi = () => { St.O.boards[Math.Min(bi, St.O.boards.Count - 1)] = was; St.O.lay = l; St.O.ext = ex; St.O.hid = hi; Boards(); Looks(); Inbox.Refresh(); St.Save(); } });
            int lost = 0; var B = new Board { name = St.B.name, own = v.own, on = v.on, pn = v.name }; foreach (var p in v.panes) { var q = new Pane { id = St.Id(), t = p.t, key = p.key, view = p.view ?? "det", asc = p.asc, tabs = p.tabs.Select(x => { if (Directory.Exists(x)) return x; lost++; return St.Alive(x); }).ToList() }; B.panes.Add(q); } if (v.tree != null) B.tree = v.tree.Map(x => B.panes[x].id); St.O.boards[St.O.bi] = B; St.O.lay = v.lay; St.O.ext = v.ext; St.O.hid = v.hid; HuntOn = false; Inbox.Clear(); Boards(); Looks(); Inbox.Refresh(); St.Save(); Toast(Tr._("불러왔습니다: ") + v.name + (lost > 0 ? Tr._(". 없어진 폴더 ") + lost + Tr._("개는 위 폴더를 열었습니다.") : "")); Refocus();
        }
        public void SyncPre() { int i = St.O.pres.FindIndex(x => x.name == St.B.pn); if (i < 0) { Pre.Toggle(); return; } if (SamePre(St.O.pres[i])) Toast(Tr._("바뀐 내용이 없습니다: ") + St.O.pres[i].name); else SavePre(St.O.pres[i].name, i); }

        /* ---- 알림 ---- */
        public void Toast(string s) { LastToast = s; toastT.Text = s; toastStop.Visibility = Visibility.Collapsed; toast.Visibility = Visibility.Visible; if (toastTimer != null) toastTimer.Stop(); toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(2.6, Math.Min(7, s.Length * .07))) }; toastTimer.Tick += (o, e) => HideToast(); toastTimer.Start(); if (!IsVisible && bell != null && !Testing) Balloon("W-Dir", s); }
        Job busy; void Busy_(Job j) { if (toastTimer != null) toastTimer.Stop(); if (busy != j) { busy = j; toastStop.Click += (s, e) => { if (busy != null) busy.Stop = true; }; } toastT.Text = j.Say + (j.Total > 0 ? " " + Math.Min(100, j.Done * 100 / j.Total) + "%" : ""); toastStop.Visibility = Visibility.Visible; toast.Visibility = Visibility.Visible; }
        public void HideToast() { if (toastTimer != null) toastTimer.Stop(); toast.Visibility = Visibility.Collapsed; }
        public void Balloon(string t, string s) { if (bell != null) try { bell.ShowBalloonTip(3000, t, string.IsNullOrEmpty(s) ? " " : s, System.Windows.Forms.ToolTipIcon.None); } catch { } }
        public void Later(Action a) { Dispatcher.BeginInvoke(a, DispatcherPriority.Background); }
        public void After(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); }

        /* ---- 단축키 ---- */
        void Keys_(object s, KeyEventArgs e)
        {
            var k = e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key == Key.System ? e.SystemKey : e.Key; var m = Keyboard.Modifiers; if ((k == Key.LeftAlt || k == Key.RightAlt) && !e.IsRepeat) AltDown(); e.Handled = Press(k, (m & ModifierKeys.Control) != 0, (m & ModifierKeys.Shift) != 0, (m & ModifierKeys.Alt) != 0);
        }
        /// 키 하나. 처리했으면 참. 시험에서도 부른다.
        public bool Press(Key k, bool c, bool sh, bool alt)
        {
            var fe = Keyboard.FocusedElement; bool text = fe is TextBox && fe != seat; if (Dlg.Open) { if (Dlg.Catch(k, c, sh, alt)) return true; if (k == Key.Escape || k == Key.Space && !text && Dlg.Kind == "look") { Dlg.Shut(); return true; } if (k == Key.Enter && Dlg.Kind == "view" && !c) { Tray.Again(Dlg.ViewC); Dlg.Shut(); return true; } return false; } int d = k >= Key.D1 && k <= Key.D9 ? k - Key.D1 : k >= Key.NumPad1 && k <= Key.NumPad9 ? k - Key.NumPad1 : -1;
            if (k != Key.LeftAlt && k != Key.RightAlt) HideHints(); if (typeOn && !KeyMap.Lone(k)) { if (k == Key.Escape && !c && !alt) { EndType(); return true; } if (!c && !alt && fe == seat && (k == Key.Back || k == Key.Space || k >= Key.A && k <= Key.Z || k >= Key.D0 && k <= Key.D9 || k >= Key.NumPad0 && k <= Key.NumPad9 || k >= Key.Oem1 && k <= Key.Oem102)) return false; EndType(); }
            if (alt && !c && d >= 0) { LoadPre(d); return true; }
            if (!KeyMap.Lone(k)) { var cmd = KeyMap.Find(KeyMap.Gesture(k, c, sh, alt)); if (cmd != null && cmd.Id != "hide" && (cmd.InText || !text)) { cmd.Run(); return true; } }
            if (c && !sh && !alt && d >= 0) { if (d < St.B.panes.Count) Focus_(View(d)); else Toast(Tr.F("{0}번 칸이 없습니다.", "There is no pane {0}.", d + 1)); return true; } // Ctrl+숫자: 그 칸 고르기(2026-12-14 사용자)
            if (text) return false; if (alt) return false;
            if (k == Key.Tab && !c) { int n = St.B.panes.Count, at = HuntOn || Inbox.Sel.Count > 0 ? (sh ? St.B.on + 1 : St.B.on - 1) : St.B.on; Focus_(View(((at + (sh ? -1 : 1)) % n + n) % n)); return true; } // Tab·Shift+Tab: 다음·앞 칸. 왼쪽 목록이나 PC 찾기에서는 쓰던 칸으로
            string dir = k == Key.Left ? "left" : k == Key.Right ? "right" : k == Key.Up ? "up" : k == Key.Down ? "down" : null; if (c) return false; // Ctrl+방향키(옆 칸·칸 맞바꾸기)는 충돌이 심하다고 뺌(2026-12-14 사용자)
            var l = HuntOn ? Hunt.List : Active.List; // 숫자 키로 파일 보내기는 뺐다(2026-12-14 사용자: 이름 치다 갑자기 복사·이동됨). 숫자는 글자 쳐서 이동에 들어간다
            switch (k)
            {
                case Key.Enter: var E = Picked(); if (E.Count == 1) { if (Inbox.Sel.Count > 0 || HuntOn) OpenOut(E[0], Directory.Exists(E[0])); else Open(Active, E[0], Directory.Exists(E[0])); } else foreach (var p in E.Where(File.Exists).Take(15)) { var q = p; Try(() => Sh.Open(q)); } return true;
                case Key.Escape: if (pop != null && pop.IsOpen) pop.IsOpen = false; else if (HuntOn || Hunt.Q != "") EndHunt(); else if (Inbox.Sel.Count > 0) Inbox.Clear(); else Active.List.Clear(); return true;
            }
            if (Inbox.Sel.Count > 0 && sh && (dir == "up" || dir == "down")) { Inbox.Grow(dir == "up" ? -1 : 1); return true; } if (Inbox.Sel.Count > 0 && dir != null && Inbox.RecentOn) { if (dir == "up" || dir == "down") Inbox.RStep(dir == "up" ? -1 : 1); return true; } if (Inbox.Sel.Count > 0 && dir != null) { var S = Inbox.Seen; int at = S.FindIndex(x => Inbox.Sel.Contains(x.p)); if (S.Count > 0) Inbox.Pick(new[] { S[Math.Max(0, Math.Min(S.Count - 1, at + (dir == "up" ? -1 : dir == "down" ? 1 : 0)))].p }); return true; } return l.Key(k, sh);
        }
        /* ---- 글자 쳐서 이동 ---- */
        public bool TypeOn { get { return typeOn; } }
        /// 시험용: 보이지 않는 글 칸에 글자를 넣는다(입력기를 거친 것과 같다)
        public void TypeText(string s) { Keyboard.Focus(seat); fake = true; try { seat.Text = s; seat.CaretIndex = s.Length; } finally { fake = false; } }
        /// 시험 중에는 이 PC에서 누른 진짜 키가 시험 창에 들어와도 글자 쳐서 이동이 되지 않게 한다(실제 키 시험만 연다)
        public bool RealKeys = true; bool fake;
        void Typed()
        {
            if (typeEnding) return; if (!RealKeys && !fake && seat.Text != "") { typeEnding = true; seat.Clear(); typeEnding = false; return; } string q = seat.Text; if (q == "") { EndType(); return; } if (Dlg.Open) return; typeT.Stop(); typeT.Start();
            var l = HuntOn ? Hunt.List : Active.List; if (!typeOn) { typeOn = true; typeFrom = l.Cur != null && l.Sel.Contains(l.Cur) ? l.Cur : null; if (Inbox.Sel.Count > 0) Inbox.Clear(); }
            var hit = TypeTo.Find(l.Items, typeFrom, q); if (hit != null && !(l.Sel.Count == 1 && l.Sel.Contains(hit))) l.Pick(new[] { hit }); else if (hit != null) l.ScrollTo(hit);
            tipTok++; var v = HuntOn ? null : Active; if (tipV != null && tipV != v) tipV.TypeTip("", true); tipV = v; if (v != null) v.TypeTip(q, hit != null);
        }
        /// 글자 치기를 끝낸다. 한글 조합 중이면 마무리하고 비운다. 시간이 다 돼 끝날 때는 친 글자를 잠깐 더 보여 준다.
        public void EndType(bool linger = false)
        {
            if (typeT != null) typeT.Stop(); if (!typeOn && seat.Text == "") return; typeOn = false; typeFrom = null; typeEnding = true;
            try { if (seat.Text != "") { bool f = seat.IsKeyboardFocused; if (f) Keyboard.Focus(seat2); seat.Clear(); if (f) Keyboard.Focus(seat); } } finally { typeEnding = false; }
            var v = tipV; tipV = null; if (v == null) return; if (!linger) { v.TypeTip("", true); return; } int t = ++tipTok; After(500, () => { if (t == tipTok) v.TypeTip("", true); });
        }

        /* ---- 왼쪽 아래: 새 파일·최근 문서 ---- */
        /// Alt+N, Alt+R: 그 목록으로 바꾸고 누를 때마다 다음 것을 고른다
        public void ShowSide(string k) { EndType(); if (St.O.side != k) Inbox.Side(k); if (ActualWidth < 880 && !sideOpen) { sideOpen = true; SideShape(); } if (k == "recent") Inbox.RNext(); else NextInbox(); }

        /* ---- Alt 를 누르고 있으면 단축키 안내 ---- */
        public bool HintsOn { get { return hints.Visibility == Visibility.Visible; } }
        public List<string> HintTexts { get { return hints.Children.OfType<Border>().Select(b => string.Join(" ", Words(b))).ToList(); } }
        static IEnumerable<string> Words(DependencyObject o) { var t = o as TextBlock; if (t != null) { yield return t.Text; yield break; } int n = VisualTreeHelper.GetChildrenCount(o); for (int i = 0; i < n; i++) foreach (var w in Words(VisualTreeHelper.GetChild(o, i))) yield return w; }
        void AltDown() { if (altT == null) { altT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }; altT.Tick += (s, e) => { altT.Stop(); if (Keyboard.IsKeyDown(Key.LeftAlt) || Keyboard.IsKeyDown(Key.RightAlt)) ShowHints(); }; } altT.Stop(); altT.Start(); }
        public void HideHints() { if (altT != null) altT.Stop(); if (hints.Visibility == Visibility.Collapsed) return; hints.Visibility = Visibility.Collapsed; hints.Children.Clear(); }
        static Border Chip(string s) { return new Border { Background = T.Ink, CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 2, 7, 3), Effect = T.Shadow(8, 2, .3), Child = T.Txt(s, 12.5, Brushes.White, true) }; }
        public void ShowHints()
        {
            hints.Children.Clear(); if (Dlg.Open || !IsVisible) return; double W = root.ActualWidth, H = root.ActualHeight;
            Action<FrameworkElement, Border, string> put = (el, b, pos) =>
            {
                if (el == null || !el.IsVisible || el.ActualWidth < 1) return; Point p; try { p = el.TranslatePoint(new Point(0, 0), root); } catch { return; } b.Measure(new Size(2000, 400)); double w = b.DesiredSize.Width, h = b.DesiredSize.Height, x = p.X + el.ActualWidth / 2 - w / 2, y = p.Y + el.ActualHeight / 2 - h / 2;
                if (pos == "below") y = p.Y + el.ActualHeight - 3; else if (pos == "in") { x = p.X + 10; y = p.Y + 8; }
                if (pos == "left") { x = p.X; y = p.Y + el.ActualHeight - 3; } x = Math.Max(2, Math.Min(W - w - 2, x)); y = Math.Max(2, Math.Min(H - h - 2, y)); for (int n = 0; n < 6; n++) { var me = new Rect(x, y, w, h); if (!hints.Children.OfType<Border>().Any(o => new Rect(Canvas.GetLeft(o), Canvas.GetTop(o), o.DesiredSize.Width, o.DesiredSize.Height).IntersectsWith(me))) break; y += h + 2; } Canvas.SetLeft(b, x); Canvas.SetTop(b, y); hints.Children.Add(b);
            };
            Action<FrameworkElement, string, string> key = (el, id, pos) => { string t = id.Contains("+") || id.Contains("~") ? id : KeyMap.ShowId(id).Replace(" ", "+"); if (t != "") put(el, Chip(t), pos); };
            for (int i = 0; i < St.B.panes.Count; i++) { var v = View(i); var big = T.Txt((i + 1).ToString(), 34, Brushes.White, true); big.HorizontalAlignment = HorizontalAlignment.Center; var sub = T.Txt("Ctrl+" + (i + 1) + Tr._(": 이 칸 고르기"), 12, Brushes.White); sub.HorizontalAlignment = HorizontalAlignment.Center; var col = T.V(0, big, sub); if (i == St.B.on && !HuntOn) { var nx = T.Txt(Tr._("Tab: 다음 칸"), 12, Brushes.White); nx.HorizontalAlignment = HorizontalAlignment.Center; col.Children.Add(nx); } put(v, new Border { Background = T.Alpha(T.Pane(i), .92), CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 4, 16, 9), Effect = T.Shadow(14, 3, .3), Child = col }, "center"); }
            if (!HuntOn) { var a = Active; string bk = KeyMap.ShowId("back").Replace(" ", "+"), upk = KeyMap.ShowId("up").Replace(" ", "+"); var nav = string.Join(" · ", new[] { bk == "" ? "" : bk + Tr._(" 뒤로"), upk == "" ? "" : upk + Tr._(" 위로") }.Where(x => x != "")); if (nav != "") put(a.BackB.IsVisible ? a.BackB : a.UpB, Chip(nav), "left"); key(a.CrumbB, "addr", "below"); key(a.Find, "find", "below"); put(a.ListB, Chip(Tr._("글자 입력: 그 이름으로 이동")), "in"); }
            key(findB, "hunt", "below"); key(Inbox.TabNew, "inbox", "below"); key(Inbox.TabRecent, "recent", "below"); key(bPre, "Alt+1~9", "below"); key(bExt, "ext", "below"); key(bHid, "hid", "below");
            hints.Visibility = Visibility.Visible;
        }

        public void NextInbox() { var I0 = Inbox.Seen; if (I0.Count == 0) Toast(Tr._("새 파일이 없습니다.")); else { int at = I0.FindIndex(x => Inbox.Sel.Contains(x.p)); Inbox.Pick(new[] { I0[at < 0 ? 0 : (at + 1) % I0.Count].p }); } }
        public void LookPicked() { var l = HuntOn ? Hunt.List : Active.List; var L = Picked(); if (L.Count > 0) Dlg.Look(L.Count == 1 || l.Cur == null || !L.Contains(l.Cur) ? L[0] : l.Cur); }
        public void Reload5() { Reload(); if (Hunt.Q != "") Hunt.Run(false); }
        /// 칸의 보기 방식 바꾸기
        public void SetView(PaneView v, string mode) { if (v == null || Array.IndexOf(Vw.All, mode) < 0) return; bool ch = v.P.view != mode; v.P.view = mode; v.List.View = mode; v.ViewLook(); if (ch) { St.Save(); Toast(Tr._("보기: ") + Vw.Name(mode)); } }
        public void ViewMenu(PaneView v, FrameworkElement at = null) { Pop(at, Vw.All.SelectMany(m => new object[] { Vw.Name(m), v.P.view == m ? Tr._("지금") : KeyMap.ShowId("view." + m), (Action)(() => SetView(v, m)) }).ToArray()); }
        /// 단축키가 바뀌면 화면에 적힌 키 글자와 전역 키를 맞춘다
        public void KeyLabels()
        {
            Action<Border, string> put = (b, id) => { if (b == null) return; string t = KeyMap.ShowId(id); ((TextBlock)b.Child).Text = t; b.Tag = t == "" ? Tr._("없음") : null; b.Visibility = t == "" ? Visibility.Collapsed : Visibility.Visible; };
            put(hideK, "hide"); put(pcK, "hunt"); if (ActualWidth > 0 && ActualWidth < 1180) pcK.Visibility = Visibility.Collapsed;
            Func<string, string> par = id => { string t = KeyMap.ShowId(id); return t == "" ? "" : " (" + t.Replace(" ", "+") + ")"; }; bExt.Name_(Tr._("확장자 보기") + par("ext")); bHid.Name_(Tr._("숨김 파일 보기") + par("hid")); if (hideTap != null) hideTap.Name_(Tr._("다른 프로그램을 쓰는 중에도 ") + (KeyMap.ShowId("hide") == "" ? Tr._("이 단추로") : Tr._("같은 키로")) + Tr._(" 불러옵니다"));
        }
        public void UnHide() { if (hwnd != IntPtr.Zero && !Testing) Win.UnregisterHotKey(hwnd, 1); }
        public void RegHide()
        {
            if (hwnd == IntPtr.Zero || Testing) return; Win.UnregisterHotKey(hwnd, 1); uint mod, vk; string g = KeyMap.Of("hide"); if (!KeyMap.Hot(g, out mod, out vk)) return;
            if (!Win.RegisterHotKey(hwnd, 1, 0x4000 | mod, vk)) After(1200, () => Toast(KeyMap.Show(g).Replace(" ", "+") + Tr._(" 는 다른 프로그램이 쓰고 있어 숨기기 단축키로 쓸 수 없습니다. 단축키 창(F1)에서 바꿀 수 있습니다.")));
        }

        /* ---- 숨기기와 전역 키 ---- */
        public void HideMe() { Fx_().Shut(); Tray.CloseBig(); Hide(); if (bell != null && !told) { told = true; Balloon(Tr._("W-Dir를 숨겼습니다."), KeyMap.ShowId("hide") == "" ? Tr._("이 아이콘을 누르면 다시 나타납니다.") : Tr.F("{0} 를 누르거나 이 아이콘을 누르면 다시 나타납니다.", "Press {0} or click this icon to bring it back.", KeyMap.ShowId("hide").Replace(" ", "+"))); } }
        bool told; public void Reveal_() { if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; if (Testing) return; Activate(); Win.SetForegroundWindow(hwnd); Refocus(); }
        void Toggle() { if (IsVisible && WindowState != WindowState.Minimized && Win.GetForegroundWindow() == hwnd) HideMe(); else Reveal_(); }
        Launcher Fx_() { if (Fx == null) Fx = new Launcher(); return Fx; }
        public void Launch() { Fx_().Open(); }
        DateTime tapDown, tapUp; bool other; void noTap() { tapUp = DateTime.MinValue; other = true; }
        /// Ctrl 만 짧게 두 번. 사이에 다른 키나 마우스를 쓰면 아니다.
        public bool CtrlTap(int vk, bool up, DateTime now)
        {
            if (vk != 0x11 && vk != 0xa2 && vk != 0xa3) { if (!up) { tapUp = DateTime.MinValue; other = true; } return false; } if (!up) { if (tapDown == DateTime.MinValue) { tapDown = now; other = false; } return false; } bool shortTap = !other && tapDown != DateTime.MinValue && (now - tapDown).TotalMilliseconds < 300; tapDown = DateTime.MinValue; if (!shortTap) { tapUp = DateTime.MinValue; return false; } if ((now - tapUp).TotalMilliseconds < 420) { tapUp = DateTime.MinValue; return true; } tapUp = now; return false;
        }
        [StructLayout(LayoutKind.Sequential)] struct RID { public ushort page, use; public uint flags; public IntPtr w; }
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RID[] r, uint n, uint cb); [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, byte[] b, ref uint n, uint head);
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); hwnd = new WindowInteropHelper(this).Handle; Ops.Owner = hwnd; var src = HwndSource.FromHwnd(hwnd); src.AddHook(Proc); T.Dpi = src.CompositionTarget.TransformToDevice.M11; if (Testing) return; wake = Win.RegisterWindowMessage(App.WakeName); Win.AddClipboardFormatListener(hwnd); RegHide(); RegisterRawInputDevices(new[] { new RID { page = 1, use = 6, flags = 0x100, w = hwnd } }, 1, (uint)Marshal.SizeOf(typeof(RID)));
            bell = new System.Windows.Forms.NotifyIcon { Text = "W-Dir", Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location), Visible = true }; bell.MouseClick += (s, a) => { if (a.Button == System.Windows.Forms.MouseButtons.Left) Toggle(); }; var cm = new System.Windows.Forms.ContextMenuStrip(); cm.Items.Add(Tr._("W-Dir 열기"), null, (s, a) => Reveal_()); cm.Items.Add(Tr._("빠른 실행"), null, (s, a) => Launch()); cm.Items.Add(Tr._("종료"), null, (s, a) => Quit()); bell.ContextMenuStrip = cm; Application.Current.SessionEnding += (s, a) => quitting = true; After(900, () => Fx_().Warm());
        }
        protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); T.Dpi = b.DpiScaleX; foreach (var v in views.Values) v.List.Redraw(); }
        IntPtr Proc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done)
        {
            if (msg == 0x31d) { After(30, () => Tray.Heard()); done = true; } else if (msg == 0x312) { Toggle(); done = true; } else if (msg == 0xff) { uint n = 64; var b = new byte[64]; if (GetRawInputData(l, 0x10000003, b, ref n, 24) >= 40 && BitConverter.ToInt32(b, 0) == 1) { int vk = BitConverter.ToUInt16(b, 30); bool up = (BitConverter.ToUInt16(b, 26) & 1) != 0; if (((Win.GetAsyncKeyState(1) | Win.GetAsyncKeyState(2)) & 0x8001) != 0) noTap(); if (CtrlTap(vk, up, DateTime.Now)) Later(Launch); } } else if (msg == wake && wake != 0) { Reveal_(); done = true; } return IntPtr.Zero;
        }
        bool quitting, toldClose; public bool TrayClose; // TrayClose: 시험에서 시계 옆 아이콘이 있는 것처럼
        /// 정말 끄기: 시계 옆 아이콘 우클릭 "종료", 윈도우 끄기
        public void Quit() { quitting = true; Close(); }
        /// 언어를 바꾼 뒤: 새로 띄우고 이것은 끝낸다
        public void Restart() { St.Save(); if (Testing) return; try { System.Diagnostics.Process.Start(System.Reflection.Assembly.GetExecutingAssembly().Location, "--after " + System.Diagnostics.Process.GetCurrentProcess().Id); } catch (Exception e) { Toast(e.Message); return; } Quit(); }
        void Bye(object s, CancelEventArgs e)
        {
            // 창의 × 나 작업 표시줄 "창 닫기"는 끄지 않고 숨긴다. 모니터링·클립보드·전역 키가 계속 돈다.
            if (!quitting && (bell != null || TrayClose)) { e.Cancel = true; var r0 = RestoreBounds; if (!r0.IsEmpty && !Testing) St.O.win = new[] { r0.Left, r0.Top, r0.Width, r0.Height }; St.O.max = WindowState == WindowState.Maximized; Inbox.Mark(); St.Save(); bool first = !toldClose; toldClose = told = true; HideMe(); if (first && bell != null) Balloon(Tr._("W-Dir는 시계 옆에서 계속 실행 중입니다."), Tr._("아이콘을 누르면 다시 열립니다. 끄려면 아이콘을 우클릭해 종료를 누르세요.")); return; }
            var r = RestoreBounds; if (!r.IsEmpty && !Testing) St.O.win = new[] { r.Left, r.Top, r.Width, r.Height }; St.O.max = WindowState == WindowState.Maximized; Inbox.Mark(); St.Save(); foreach (var x in Quick.Runs) x.Stop(); IndexClient.I.Stop(); if (hwnd != IntPtr.Zero && !Testing) { Win.RemoveClipboardFormatListener(hwnd); Win.UnregisterHotKey(hwnd, 1); } if (bell != null) bell.Dispose(); foreach (var v in views.Values) v.Gone(); if (Fx != null) Fx.Close();
        }
    }
}
