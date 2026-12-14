// PC 전체 검색 결과. 칸들 위에 펼쳐지고, 여기서 바로 이름을 바꾸거나 지우거나 끌어 옮긴다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WDir
{
    public sealed class HuntView : Border
    {
        public const int Max = 20000; public readonly FileList List = new FileList { Hunt = true, C = T.Ink }; readonly ColHead cols; readonly ZipBar zip = new ZipBar(); readonly StackPanel off; readonly TextBlock offT, offS; readonly Tap turnOn; public string Q = "", Key = "n"; public bool Asc = true, Busy; public int Total; int turn; readonly DispatcherTimer wait; static MainWindow M { get { return MainWindow.I; } }
        public HuntView()
        {
            Background = T.Paper; CornerRadius = new CornerRadius(8); BorderThickness = new Thickness(1); BorderBrush = T.Edge2; Margin = new Thickness(8, 8, 8, 0); Visibility = Visibility.Collapsed; cols = new ColHead(true, Sort); Func<string, string, Action, Tap> act = (t, tip, a) => new Tap(T.Txt(t, 13, null, true), a).Look(T.Ink, Brushes.White, T.Dark2).Size(double.NaN, 26).Pad(9).Name_(tip);
            cols.Acts.Children.Add(act(Tr._("이름 변경"), "F2", () => M.StartRename())); cols.Acts.Children.Add(act(Tr._("복사"), Tr._("Ctrl+C. 칸을 고르고 Ctrl+V로 붙여넣기"), () => M.Copy(false)).At(4, 0, 0, 0)); cols.Acts.Children.Add(act(Tr._("삭제"), Tr._("Delete. 휴지통으로 갑니다"), () => M.Trash()).At(4, 0, 0, 0));
            var shut = Tap.Ico(T.X, Tr._("검색 닫기 (Esc)"), () => M.EndHunt()); shut.HorizontalAlignment = HorizontalAlignment.Right; shut.Margin = new Thickness(0, 3, 5, 3); var top = new Grid(); top.Children.Add(cols); top.Children.Add(shut);
            offT = T.Txt("", 15, T.Ink, true); offS = T.Txt("", 13, T.Mute); offS.TextWrapping = TextWrapping.Wrap; offS.TextAlignment = TextAlignment.Center; offT.TextAlignment = TextAlignment.Center; offT.TextWrapping = TextWrapping.Wrap; turnOn = Tap.Dark(Tr._("PC 전체 검색 켜기"), () => IndexClient.I.Install()); turnOn.HorizontalAlignment = HorizontalAlignment.Center; off = T.V(9, offT, offS, turnOn); off.VerticalAlignment = VerticalAlignment.Center; off.HorizontalAlignment = HorizontalAlignment.Center; off.MaxWidth = 560; off.Margin = new Thickness(16);
            var mid = new Grid(); mid.Children.Add(List); mid.Children.Add(off); mid.Children.Add(zip); Child = T.Rows("auto *", top, mid); List.Touched = () => M.FocusHunt(); List.SelChanged = Look; List.Open = e => M.OpenOut(e.Path, e.Dir); List.Menu = p => M.FileMenu(null, List); List.DragOut = r => Drag.StartFiles(List, List.Picked.Select(x => x.Path).ToList(), List, false, r, zip); List.Renamed = (e, v) => M.Rename(e.Path, v); wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; wait.Tick += (s, e) => { wait.Stop(); Run(true); };
            IndexClient.I.Changed += () => Dispatcher.BeginInvoke(new Action(Changed)); AllowDrop = true; DragOver += (s, e) => { e.Effects = DragDropEffects.None; e.Handled = true; M.ClearAims(); }; SizeChanged += (s, e) => Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 8, 8);
        }
        bool was; void Changed() { bool now = IndexClient.I.State == "on" && IndexClient.I.Ready; if (Q != "" && now && !was) Run(true); was = now; Look();
            // 결과를 보는 동안 디스크가 바뀌면 다시 찾는다. 오래 걸리는 말은 그만큼 뜸하게.
            if (!now || Q == "" || Busy || wait.IsEnabled || IndexClient.I.Stamp == stamp || (DateTime.Now - ranAt).TotalMilliseconds < Math.Max(900, took * 15) || List.Renaming || Mouse.LeftButton == MouseButtonState.Pressed || !M.IsVisible || M.WindowState == WindowState.Minimized) return; Run(false);
        }
        readonly List<Entry> stay = new List<Entry>();   // 이름을 바꿔 찾는 말과 안 맞게 된 것. 다시 찾기 전까지 남긴다.
        long stamp; DateTime ranAt; double took;
        public void Hot(bool on) { BorderBrush = on ? T.Ink : T.Edge2; BorderThickness = new Thickness(on ? 2.5 : 1); }
        public void Ask(string q) { Q = q.Trim(); List.Bright = Q == "" ? "" : new Query(Q).Bright; if (Q == "") { turn++; wait.Stop(); List.Set(new List<Entry>(), true); List.Sel.Clear(); Total = 0; } else { wait.Stop(); wait.Start(); } M.HuntShape(); Look(); }
        public void Run(bool top)
        {
            var X = IndexClient.I; if (X.State != "on" || Q == "") { Busy = false; Look(); return; } int me = ++turn; string q = Q, k = Key; bool a = Asc, h = St.O.hid; Busy = true; stamp = X.Stamp; var t0 = DateTime.Now; Look();
            ThreadPool.QueueUserWorkItem(_ => { int total = 0; List<Entry> L = null; try { if (me == turn) L = X.Find(q, h, k, a, Max, out total); } catch { } Dispatcher.BeginInvoke(new Action(() => { if (me != turn) return; Busy = false; ranAt = DateTime.Now; took = (ranAt - t0).TotalMilliseconds; if (L != null) { if (top) stay.Clear(); var add = stay.Where(x => Ops.There(x.Path) && !L.Any(y => y.Path == x.Path)).ToList(); if (add.Count > 0) { L.AddRange(add); L.Sort(Entry.By(k, a)); total += add.Count; } bool same = !top && Total == total && List.Items.Count == L.Count; for (int i = 0; same && i < L.Count; i++) { var x = L[i]; var y = List.Items[i]; same = x.Path == y.Path && x.Size == y.Size && x.Time == y.Time; } if (!same) { Total = total; List.Set(L, top); } } Look(); })); });
        }
        void Sort(string k) { if (Key == k) Asc = !Asc; else { Key = k; Asc = k == "n"; } M.FocusHunt(); Run(true); }
        public void Look()
        {
            var X = IndexClient.I; var sel = List.Picked; string f = X.State != "on" || Q == "" ? "" : Total > List.Items.Count ? Tr.F("{0}개 중 {1}개", "{1} of {0} items", Total.ToString("#,0"), List.Items.Count.ToString("#,0")) : List.Items.Count.ToString("#,0") + Tr._("개"); cols.Show(Key, Asc, T.Ink, sel, f, false); /* 고르면 뜨던 이름 변경·복사·삭제 단추는 뺐다(2026-12-14 사용자) */ cols.Acts.Children[0].Visibility = sel.Count == 1 ? Visibility.Visible : Visibility.Collapsed; bool show = true, btn = false; string t = "", s = "";
            if (X.State == "off") { t = Tr._("PC 전체 검색을 켜 주세요."); s = (X.Note != "" ? X.Note + "\n" : "") + Tr._("누르면 윈도우가 관리자 허용을 묻습니다. 처음 한 번만 허용하면 됩니다.\n파일 이름을 읽는 검색 서비스가 설치되고, W-Dir를 쓰는 동안만 실행됩니다."); btn = true; } else if (X.State == "ask") { t = Tr._("윈도우의 허용을 기다리는 중입니다."); } else if (X.State == "wait") { t = Tr._("검색을 켜는 중입니다."); } else if (!X.Ready && List.Items.Count == 0) { t = Tr._("파일 이름 목록을 만드는 중입니다."); s = X.Files > 0 ? X.Files.ToString("#,0") + Tr._("개 읽음") : Tr._("보통 몇 초면 끝납니다."); } else if (List.Items.Count == 0 && !Busy) { t = Tr._("맞는 것이 없습니다"); s = (St.O.hid ? "" : Tr._("숨김 파일과 숨김 폴더 안은 빼고 찾았습니다.")) + (X.Skip != "" ? "\n" + Tr.F("{0} 드라이브는 NTFS가 아니어서 목록에 없습니다.", "Not listed (not NTFS): {0}", X.Skip) : "") + (X.Note != "" ? "\n" + X.Note : ""); s = s.Trim(); } else show = false;
            off.Visibility = show ? Visibility.Visible : Visibility.Collapsed; off.IsHitTestVisible = btn; offT.Text = t; offS.Text = s; offS.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; turnOn.Visibility = btn ? Visibility.Visible : Visibility.Collapsed;
        }
        /// 결과에서 이름을 바꾸거나 지운 것을 바로 반영한다(다시 찾기 전까지 남겨 둔다)
        public void Moved(string from, string to)
        {
            if (Q == "") return; var L = List.Items.ToList(); int i = List.Index(from); if (i < 0) return; bool sel = List.Sel.Remove(L[i].Path); if (to == null) L.RemoveAt(i); else { var e = L[i]; L[i] = new Entry { Name = System.IO.Path.GetFileName(to), Path = to, Rel = System.IO.Path.GetDirectoryName(to), Dir = e.Dir, Hidden = e.Hidden, Size = e.Size, Time = e.Time }; } stay.RemoveAll(x => x.Path == from); if (to != null) stay.Add(L[i]); if (to == null && Total > 0) Total--; if (to != null && sel) List.Sel.Add(to); List.Set(L, false); Look();
        }
        public void HideZip() { zip.Hide(); }
    }
}
