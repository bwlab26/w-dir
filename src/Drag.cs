// 끌어 놓기. 윈도우 탐색기·다른 프로그램과 서로 주고받고, 규칙도 윈도우와 같다(같은 드라이브 이동, 다른 드라이브 복사, Ctrl 복사, Shift 이동, Alt 바로 가기).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace WDir
{
    public static class Drag
    {
        public static List<string> Files; public static FileList From; public static bool FromInbox, Right; public static Clip Item; public static Pane PaneD; public static string Order; public static int OrderAt = -1;
        public static bool Own { get { return Files != null || Item != null || PaneD != null || Order != null; } }
        static IDataObject seen; static List<string> seenFiles;

        static void Go(UIElement src, DataObject d, DragDropEffects fx)
        {
            QueryContinueDragEventHandler q = (s, e) => { if (e.EscapePressed) e.Action = DragAction.Cancel; else if ((e.KeyStates & (DragDropKeyStates.LeftMouseButton | DragDropKeyStates.RightMouseButton)) == 0) e.Action = DragAction.Drop; else e.Action = DragAction.Continue; e.Handled = true; };
            src.QueryContinueDrag += q; MainWindow.I.HideToast(); try { DragDrop.DoDragDrop(src, d, fx); } catch (Exception x) { MainWindow.I.Toast(Tr._("끌어 놓지 못했습니다: ") + x.Message); } finally { src.QueryContinueDrag -= q; Files = null; From = null; FromInbox = Right = false; Item = null; PaneD = null; Order = null; OrderAt = -1; MainWindow.I.DragOver_(); }
        }
        public static DataObject FileData(IList<string> L) { var d = new DataObject(); var c = new System.Collections.Specialized.StringCollection(); c.AddRange(L.ToArray()); d.SetFileDropList(c); return d; }
        public static void StartFiles(UIElement src, List<string> L, FileList from, bool inbox, bool right, ZipBar zip)
        {
            L = L.Where(Ops.There).ToList(); if (L.Count == 0) return; Files = L; From = from; FromInbox = inbox; Right = right; if (zip != null && L.All(p => St.Eq(System.IO.Path.GetDirectoryName(p), System.IO.Path.GetDirectoryName(L[0])))) zip.Show(L); Go(src, FileData(L), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
        }
        public static void StartItem(UIElement src, Clip c) { Item = c; var d = c.Image ? FileData(new[] { c.File }) : new DataObject(DataFormats.UnicodeText, c.Text); Go(src, d, DragDropEffects.Copy); }
        public static void StartPane(UIElement src, Pane p) { PaneD = p; Go(src, new DataObject("W-Dir 칸", p.id.ToString()), DragDropEffects.Move); }
        public static void StartOrder(UIElement src, string kind, int at) { Order = kind; OrderAt = at; Go(src, new DataObject("W-Dir 순서", at.ToString()), DragDropEffects.Move); }

        /// 끌고 온 파일들. 밖에서 온 것도 같은 모양으로 준다.
        public static List<string> FilesOf(DragEventArgs e)
        {
            if (Files != null) return Files; if (Item != null || PaneD != null || Order != null) return null; if (e.Data == seen) return seenFiles; seen = e.Data; seenFiles = null; try { if (e.Data.GetDataPresent(DataFormats.FileDrop)) seenFiles = (e.Data.GetData(DataFormats.FileDrop) as string[] ?? new string[0]).ToList(); } catch { } if (seenFiles != null && seenFiles.Count == 0) seenFiles = null; return seenFiles;
        }
        public static DragDropEffects Want(IList<string> L, string to, DragEventArgs e)
        {
            bool c = (e.KeyStates & DragDropKeyStates.ControlKey) != 0, s = (e.KeyStates & DragDropKeyStates.ShiftKey) != 0, a = (e.KeyStates & DragDropKeyStates.AltKey) != 0;
            var w = a || c && s ? DragDropEffects.Link : c ? DragDropEffects.Copy : s ? DragDropEffects.Move : Ops.SameDrive(L[0], to) ? DragDropEffects.Move : DragDropEffects.Copy; if ((e.AllowedEffects & w) == 0) w = (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : e.AllowedEffects; return w;
        }
        public static string Word(DragDropEffects f) { return f == DragDropEffects.Link ? Tr._("바로 가기 만들기") : f == DragDropEffects.Copy ? Tr._("복사") : Tr._("이동"); }
        /// 놓은 뒤 할 일. 옮기기를 우리가 직접 하므로 보낸 쪽에는 "이동"이라고 알리지 않는다(알리면 보낸 쪽이 원본을 지울 수 있다).
        public static void Finish(DragEventArgs e, List<string> L, string to, DragDropEffects how)
        {
            e.Effects = how == DragDropEffects.Copy ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; bool right = Right || Files == null && (Keyboard.PrimaryDevice != null && e.KeyStates.HasFlag(DragDropKeyStates.RightMouseButton)); var M = MainWindow.I; L = L.ToList();
            if (!right) { M.Later(() => M.Put(L, to, how)); return; }
            M.Later(() => M.Pop(null, Tr._("여기에 복사"), "", (Action)(() => M.Put(L, to, DragDropEffects.Copy)), Tr._("여기로 이동"), "", (Action)(() => M.Put(L, to, DragDropEffects.Move)), Tr._("여기에 바로 가기 만들기"), "", (Action)(() => M.Put(L, to, DragDropEffects.Link)), null, Tr._("취소"), "", (Action)(() => { })));
        }
    }

    /// 드래그하는 동안 그 칸 하단에 생기는 압축 자리
    public sealed class ZipBar : Border
    {
        List<string> L; bool un, guard; Point from; readonly TextBlock a, b; readonly System.Windows.Shapes.Path ico; public Brush C = T.Zip; readonly Border dash;
        public ZipBar()
        {
            a = T.Txt("", 14.5, T.Ink, true); b = T.Txt("", 13, T.Ink); ico = T.Svg(T.Box, 24, 1.6, T.Zip); var t = T.V(1, a, b); t.VerticalAlignment = VerticalAlignment.Center; var g = T.Cols("auto *", ico, t.At(11, 0, 0, 0)); g.HorizontalAlignment = HorizontalAlignment.Center; g.Margin = new Thickness(14, 0, 14, 0);
            dash = new Border { CornerRadius = new CornerRadius(8), Child = g }; var r = new System.Windows.Shapes.Rectangle { RadiusX = 7, RadiusY = 7, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 3, 2 }, IsHitTestVisible = false }; edge = r; var all = new Grid(); all.Children.Add(dash); all.Children.Add(r); Child = all;
            Margin = new Thickness(6, 0, 6, 6); VerticalAlignment = VerticalAlignment.Bottom; AllowDrop = true; Visibility = Visibility.Collapsed; Panel.SetZIndex(this, 5); DragOver += Over; DragEnter += Over; DragLeave += (s, e) => Paint(false); Drop += Done;
        }
        readonly System.Windows.Shapes.Rectangle edge;
        public void Show(List<string> files)
        {
            L = files; un = L.All(Zip.Is); var host = Parent as FrameworkElement; Height = Math.Min(62, Math.Max(30, (host == null ? 160 : host.ActualHeight) * .38)); a.Text = un ? Tr._("여기에 놓으면 압축 풀기") : Tr._("여기에 놓으면 압축");
            try { b.Text = un ? (L.Count == 1 ? Tr.F("'{0}' 폴더 안에", "Into folder '{0}'", Ops.Free(System.IO.Path.GetDirectoryName(L[0]), Zip.Bare(St.Base(L[0])))) : L.Count + Tr._("개를 각각의 폴더 안에")) : Zip.NameFor(L); } catch { b.Text = ""; } b.Visibility = Height < 46 ? Visibility.Collapsed : Visibility.Visible; Paint(false); Visibility = Visibility.Visible; UpdateLayout(); from = Mouse.GetPosition(this); guard = from.X >= 0 && from.Y >= 0 && from.X <= ActualWidth && from.Y <= ActualHeight;
        }
        public void Hide() { if (Visibility == Visibility.Visible) Visibility = Visibility.Collapsed; L = null; }
        void Paint(bool on) { dash.Background = on ? C : T.Mix(C, .17); edge.Stroke = on ? T.Clear : C; a.Foreground = b.Foreground = on ? Brushes.White : T.Ink; ico.Stroke = on ? Brushes.White : C; }
        /// 맨 아래 파일을 살짝 끌었다 놓는 실수로 압축되지 않게 한다
        bool Ok(DragEventArgs e) { if (guard) { var p = e.GetPosition(this); if (Math.Abs(p.X - from.X) + Math.Abs(p.Y - from.Y) > 36) guard = false; } return !guard && L != null; }
        void Over(object s, DragEventArgs e) { bool k = Ok(e); Paint(k); e.Effects = k ? (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : e.AllowedEffects : DragDropEffects.None; e.Handled = true; MainWindow.I.ClearAims(); }
        void Done(object s, DragEventArgs e) { e.Handled = true; e.Effects = DragDropEffects.None; if (!Ok(e)) return; var x = L; MainWindow.I.Later(() => MainWindow.I.ZipGo(x)); }
    }
}
