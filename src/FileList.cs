// 파일 목록. 보이는 줄만 직접 그려 수만 개도 멈추지 않는다. 칸과 PC 전체 결과가 같이 쓴다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WDir
{
    /// 보기 방식. 탐색기와 같은 이름과 순서(Ctrl+Shift+1~8, 5번 "목록"은 작은 아이콘과 거의 같아 뺐다)
    public static class Vw
    {
        public static readonly string[] All = { "xl", "lg", "md", "sm", "det", "tile", "cont" };
        public static string Name(string v) { switch (v) { case "xl": return Tr._("아주 큰 아이콘"); case "lg": return Tr._("큰 아이콘"); case "md": return Tr._("보통 아이콘"); case "sm": return Tr._("작은 아이콘"); case "tile": return Tr._("타일"); case "cont": return Tr._("내용"); default: return Tr._("자세히"); } }
        /// Ctrl+휠: 자세히 → 작은 → 보통 → 큰 → 아주 큰
        public static string Step(string v, bool bigger) { var L = new[] { "det", "sm", "md", "lg", "xl" }; int i = Array.IndexOf(L, v); if (i < 0) i = 0; return L[Math.Max(0, Math.Min(L.Length - 1, i + (bigger ? 1 : -1)))]; }
    }

    public sealed class FileList : Grid
    {
        public List<Entry> Items = new List<Entry>(); public readonly HashSet<string> Sel = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public string Anchor, Cur, Into; public Brush C = T.Ink; public bool Hunt; public string Bright = "";
        public static HashSet<string> Fresh = new HashSet<string>(StringComparer.OrdinalIgnoreCase), CutSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public static double RowH = 32;
        public Action Touched, SelChanged, EmptyClick; public Action<Entry> Open; public Action<Point> Menu; public Action<bool> DragOut; public Action<Entry, string> Renamed; public Action<bool> ViewWheel;
        readonly Draw body; readonly ScrollBar bar; readonly DispatcherTimer auto; double off; int hover = -1; Entry ren; TextBox box; Point down; int downAt = -1; bool onName, maybe, banding, rightDown; Point band0; HashSet<string> bandKeep; Rect band; string tip;
        string view = "det"; double cw, ch = RowH; int cols = 1; const double Pad = 6; volatile HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        sealed class Draw : FrameworkElement { public FileList L; protected override void OnRender(DrawingContext dc) { L.Render(dc); } protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); } }
        public FileList()
        {
            ClipToBounds = true; body = new Draw { L = this, SnapsToDevicePixels = true }; bar = new ScrollBar { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Right, SmallChange = RowH, Focusable = false }; Children.Add(body); Children.Add(bar);
            bar.ValueChanged += (s, e) => { off = bar.Value; EndRename(true); body.InvalidateVisual(); }; SizeChanged += (s, e) => Fit(); auto = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) }; auto.Tick += (s, e) => AutoScroll(); ToolTipService.SetInitialShowDelay(body, 700);
            body.MouseLeftButtonDown += Down; body.MouseRightButtonDown += RDown; body.MouseMove += MoveM; body.MouseLeftButtonUp += UpM; body.MouseRightButtonUp += RUp; body.MouseLeave += (s, e) => { hover = -1; body.InvalidateVisual(); }; body.LostMouseCapture += (s, e) => EndBand();
            MouseWheel += (s, e) => { e.Handled = true; if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) { if (ViewWheel != null && !Hunt) ViewWheel(e.Delta > 0); return; } double step = Math.Min(Math.Max(RowH * Math.Max(1, SystemParameters.WheelScrollLines), ch), Math.Max(RowH, ActualHeight * .6)); bar.Value = Clamp(bar.Value - e.Delta / 120.0 * step); };
        }
        double Clamp(double v) { return Math.Max(0, Math.Min(bar.Maximum, v)); }
        /* ---- 보기 방식과 칸 자리 ---- */
        public string View { get { return view; } set { if (value == view) return; view = Array.IndexOf(Vw.All, value) < 0 ? "det" : value; EndRename(true); Fit(); if (Cur != null) ScrollTo(Cur); } }
        public int Cols { get { return cols; } }
        bool Rowish { get { return view == "det" || view == "cont"; } }
        /// 그림 크기
        double Ic { get { switch (view) { case "xl": return 256; case "lg": return 96; case "md": return 48; case "tile": return 48; case "cont": return 40; default: return 16; } } }
        void Geo()
        {
            double w = Math.Max(40, ActualWidth - 18 - Pad);
            switch (view) { case "sm": cw = 230; ch = 28; break; case "md": cw = 104; ch = 108; break; case "lg": cw = 142; ch = 158; break; case "xl": cw = 264; ch = 306; break; case "tile": cw = 268; ch = 70; break; case "cont": cw = ActualWidth; ch = 62; break; default: cw = ActualWidth; ch = RowH; break; }
            if (Rowish) cols = 1; else { cols = Math.Max(1, (int)(w / cw)); if (cols == 1) cw = w; else if (view == "md" || view == "lg" || view == "xl") cw = Math.Min(cw * 1.35, w / cols); } // 아이콘은 남는 폭을 고르게 나눈다
        }
        int Rows { get { return (Items.Count + cols - 1) / cols; } } double Full { get { return Rows * ch + 14 + (Hunt ? 0 : 44); } } /* 끝에 빈 줄: 칸이 꽉 차도 빈자리 우클릭(새 폴더·붙여넣기)이 되게 (2026-12-14 사용자) */
        /// i 번 칸의 자리(목록 맨 위 기준, 굴린 만큼은 빼지 않음)
        Rect Cell(int i) { return Rowish ? new Rect(0, 3 + i * ch, ActualWidth, ch) : new Rect(Pad + i % cols * cw, 3 + i / cols * ch, cw, ch); }
        void Fit() { Geo(); double full = Full, h = Math.Max(0, ActualHeight); bar.SmallChange = ch; bar.Maximum = Math.Max(0, full - h); bar.ViewportSize = h; bar.LargeChange = Math.Max(ch, h - ch); bar.Visibility = bar.Maximum > 0 ? Visibility.Visible : Visibility.Collapsed; if (bar.Value > bar.Maximum) bar.Value = bar.Maximum; body.InvalidateVisual(); }
        public void Set(List<Entry> L, bool top)
        {
            Old = false; string re = ren == null ? null : ren.Path; Items = L; if (Sel.Count > 0) { var have = new HashSet<string>(L.Select(x => x.Path), StringComparer.OrdinalIgnoreCase); if (Sel.RemoveWhere(x => !have.Contains(x)) > 0 && SelChanged != null) SelChanged(); }
            if (top) bar.Value = 0; hover = -1; Fit(); if (re != null) { var e = L.FirstOrDefault(x => x.Path == re); if (e == null) EndRename(false); else { ren = e; PlaceRename(); } }
        }
        public void Redraw() { body.InvalidateVisual(); }
        public int Index(string p) { return p == null ? -1 : Items.FindIndex(x => string.Equals(x.Path, p, StringComparison.OrdinalIgnoreCase)); }
        public List<Entry> Picked { get { return old ? new List<Entry>() : Items.Where(x => Sel.Contains(x.Path)).ToList(); } }
        /// 폴더나 탭을 바꾼 뒤 새 목록이 오기 전: 보이는 것은 옛 폴더라 고르거나 지우지 못하게(codex 검토 7)
        bool old; public bool Old { get { return old; } set { old = value; IsHitTestVisible = !value; if (value) Sel.Clear(); } }
        public void ScrollTo(string p) { int i = Index(p); if (i < 0) return; UpdateLayout(); Fit(); double y = i / cols * ch + 3; if (y < bar.Value) bar.Value = Clamp(y - 3); else if (y + ch > bar.Value + ActualHeight) bar.Value = Clamp(y + ch - ActualHeight + 4); }

        /* ---- 칸 너비 ---- */
        public struct Lay { public double Name, At, AtX, Date, DateX, Size, SizeX; }
        public static Lay Columns(double w, bool hunt)
        {
            var l = new Lay(); double x0 = 8, right = hunt ? 38 : 10, full = Math.Max(20, w - x0 - right);
            if (hunt) { if (w <= 560) { l.At = Math.Min(full * 0.42, 240); l.Name = full - l.At; l.AtX = x0 + l.Name; return l; } double r = full - 92 - 66; l.Name = r * 1.15 / 2.15; l.At = r - l.Name; l.AtX = x0 + l.Name; l.DateX = l.AtX + l.At; l.Date = 92; l.SizeX = l.DateX + 92; l.Size = 66; return l; }
            l.Size = w <= 230 ? 0 : 66; l.Date = w <= 370 ? 0 : 92; l.Name = full - l.Size - l.Date; l.DateX = x0 + l.Name; l.SizeX = l.DateX + l.Date; return l;
        }
        void Render(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; dc.DrawRectangle(T.Paper, null, new Rect(0, 0, w, h)); if (w < 30) return; var self = new Action(() => body.InvalidateVisual());
            if (!Rowish || view == "cont") { int r0 = Math.Max(0, (int)((off - 3) / ch)), r1 = (int)((off + h) / ch) + 1; var now = new HashSet<string>(StringComparer.OrdinalIgnoreCase); for (int i = r0 * cols; i < Math.Min(Items.Count, r1 * cols); i++) { now.Add(Items[i].Path); Card(dc, i, self); } seen = now; }
            else
            {
            var l = Columns(w, Hunt); int a = Math.Max(0, (int)((off - 3) / RowH)), b = Math.Min(Items.Count, (int)((off + h) / RowH) + 1);
            for (int i = a; i < b; i++)
            {
                var e = Items[i]; double y = 3 + i * RowH - off; bool sel = Sel.Contains(e.Path), into = Into != null && string.Equals(Into, e.Path, StringComparison.OrdinalIgnoreCase), dim = e.Hidden || CutSet.Contains(e.Path); var back = into ? C : sel ? T.Mix(C, .17) : i == hover && !banding ? T.RowHover : null; if (back != null) dc.DrawRectangle(back, null, new Rect(0, y, w, RowH));
                if (dim) dc.PushOpacity(.5); var ic = Icons.Of(e.Path, e.Dir, self); if (ic != null) dc.DrawImage(ic, new Rect(9, Math.Round(y + (RowH - 16) / 2), 16, 16)); var ink = into ? Brushes.White : T.Ink; var mute = into ? Brushes.White : T.Mute;
                if (e != ren)
                {
                    string n = e.Show(); var t = T.Ft(n, 14, ink, Fresh.Contains(e.Path), l.Name - 26 - 6); var p = new Point(32, Math.Round(y + (RowH - t.Height) / 2)); int at = Bright == "" ? -1 : CultureInfo.CurrentCulture.CompareInfo.IndexOf(n, Bright, CompareOptions.IgnoreCase);
                    if (at >= 0 && !into) { var g = t.BuildHighlightGeometry(p, at, Math.Min(Bright.Length, n.Length - at)); if (g != null) dc.DrawGeometry(T.Yellow, null, g); } dc.DrawText(t, p);
                    if (!Hunt && e.Rel != "") { double x = p.X + t.Width + 8, m = 8 + l.Name - x - 6; if (m > 24) { var r = T.Ft(e.Rel, 12, mute, false, m); dc.DrawText(r, new Point(x, Math.Round(y + (RowH - r.Height) / 2) + 1)); } }
                }
                if (Hunt && l.At > 30) { var r = T.Ft(St.Show(e.Rel), 13, mute, false, l.At - 12); dc.DrawText(r, new Point(l.AtX, Math.Round(y + (RowH - r.Height) / 2))); }
                if (l.Date > 0 && e.Time.Year > 1) { var r = T.Ft(e.Time.ToString("yy.MM.dd"), 12.5, mute, false, l.Date); dc.DrawText(r, new Point(l.DateX, Math.Round(y + (RowH - r.Height) / 2))); }
                if (l.Size > 0 && !e.Dir) { var r = T.Ft(St.Fmt(e.Size), 12.5, mute, false, -1); dc.DrawText(r, new Point(l.SizeX + l.Size - r.Width, Math.Round(y + (RowH - r.Height) / 2))); }
                if (dim) dc.Pop();
            }
            }
            if (banding && band.Width + band.Height > 4) dc.DrawRectangle(T.Alpha(C, .16), new Pen(C, 1.5), new Rect(band.X, band.Y - off, band.Width, band.Height));
        }
        /// 자세히 말고 다른 보기의 한 칸
        void Card(DrawingContext dc, int i, Action self)
        {
            var e = Items[i]; var r = Cell(i); r.Y -= off; bool sel = Sel.Contains(e.Path), into = Into != null && string.Equals(Into, e.Path, StringComparison.OrdinalIgnoreCase), dim = e.Hidden || CutSet.Contains(e.Path); var back = into ? C : sel ? T.Mix(C, .17) : i == hover && !banding ? T.RowHover : null;
            if (back != null) { if (Rowish) dc.DrawRectangle(back, null, r); else dc.DrawRoundedRectangle(back, sel && !into ? new Pen(T.Mix(C, .45), 1) : null, new Rect(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), 6, 6); }
            if (view == "cont" && i > 0) dc.DrawRectangle(T.B("#efefe9"), null, new Rect(12, r.Y, r.Width - 24, 1));
            if (dim) dc.PushOpacity(.5); var ink = into ? Brushes.White : T.Ink; var mute = into ? Brushes.White : T.Mute; double s = Ic; string n = e.Show(); bool bold = Fresh.Contains(e.Path);
            Rect box; if (view == "sm") box = new Rect(r.X + 7, r.Y + (r.Height - 16) / 2, 16, 16); else if (view == "tile" || view == "cont") box = new Rect(r.X + 10, r.Y + (r.Height - s) / 2, s, s); else box = new Rect(r.X + (r.Width - s) / 2, r.Y + 7, s, s);
            ImageSource img = null; bool has = false; if (s > 16) img = Icons.Thumb(e.Path, e.Time, (int)Math.Round(s * T.Dpi), p => seen.Contains(p), self, out has); if (img == null) { has = false; img = Icons.Of(e.Path, e.Dir, self); }
            if (img != null) { double k = Math.Min(box.Width / img.Width, box.Height / img.Height); if (!has && s > 16) k = Math.Min(k, s / 1.6 / Math.Max(1, img.Width)); double iw = img.Width * k, ih = img.Height * k; var at = new Rect(Math.Round(box.X + (box.Width - iw) / 2), Math.Round(box.Bottom - ih - (view == "md" || view == "lg" || view == "xl" ? 0 : (box.Height - ih) / 2)), iw, ih); if (has && s >= 96 && !e.Dir && img.Width > 0 && Math.Abs(img.Width - img.Height) > 2) dc.DrawRectangle(null, new Pen(T.B("#d8d8d0"), 1), at); dc.DrawImage(img, at); }
            if (e != ren)
            {
                FormattedText t; Point p;
                if (view == "md" || view == "lg" || view == "xl") { t = T.Ft(n, view == "xl" ? 14 : 13, ink, bold, -1); t.MaxTextWidth = Math.Max(1, r.Width - 10); t.MaxLineCount = 2; t.Trimming = TextTrimming.CharacterEllipsis; t.TextAlignment = TextAlignment.Center; p = new Point(r.X + 5, box.Bottom + 5); }
                else if (view == "sm") { t = T.Ft(n, 13.5, ink, bold, r.Width - 34); p = new Point(r.X + 29, Math.Round(r.Y + (r.Height - t.Height) / 2)); }
                else { double x = box.Right + 12, right = view == "cont" && r.Width > 520 ? 190 : 0; t = T.Ft(n, 14, ink, bold, r.Right - x - 10 - right); p = new Point(x, Math.Round(r.Y + (view == "tile" ? 8 : 11))); }
                Light(dc, t, p, n, into); dc.DrawText(t, p);
                if (view == "tile" || view == "cont")
                {
                    double x = p.X, y = p.Y + t.Height + 3, right = view == "cont" && r.Width > 520 ? 190 : 0, m = r.Right - x - 10 - right; string kind = Icons.Type(e.Path, e.Dir); if (e.Rel != "") kind = view == "cont" ? kind + " · " + e.Rel : kind;
                    var k1 = T.Ft(kind, 12.5, mute, false, m); dc.DrawText(k1, new Point(x, y));
                    if (view == "tile" && !e.Dir && e.Size >= 0) dc.DrawText(T.Ft(St.Fmt(e.Size), 12.5, mute, false, m), new Point(x, y + k1.Height + 1));
                    if (right > 0) { double rx = r.Right - right; if (e.Time.Year > 1) dc.DrawText(T.Ft(Tr._("수정한 날짜: ") + e.Time.ToString("yy.MM.dd HH:mm"), 12.5, mute, false, right - 12), new Point(rx, p.Y + 1)); if (!e.Dir && e.Size >= 0) dc.DrawText(T.Ft(Tr._("크기: ") + St.Fmt(e.Size), 12.5, mute, false, right - 12), new Point(rx, y)); }
                }
            }
            if (dim) dc.Pop();
        }
        void Light(DrawingContext dc, FormattedText t, Point p, string n, bool into) { int at = Bright == "" ? -1 : CultureInfo.CurrentCulture.CompareInfo.IndexOf(n, Bright, CompareOptions.IgnoreCase); if (at >= 0 && !into) { var g = t.BuildHighlightGeometry(p, at, Math.Min(Bright.Length, n.Length - at)); if (g != null) dc.DrawGeometry(T.Yellow, null, g); } }
        /// 이름 칸 자리(이름 바꾸기 상자)
        Rect NameAt(int i) { var r = Cell(i); r.Y -= off; if (view == "md" || view == "lg" || view == "xl") return new Rect(r.X + 3, r.Y + 7 + Ic + 3, r.Width - 6, 26); if (view == "sm") return new Rect(r.X + 26, r.Y + (r.Height - 26) / 2, r.Width - 30, 26); double x = r.X + 10 + Ic + 9; return new Rect(x, r.Y + (view == "tile" ? 5 : 8), Math.Max(80, Math.Min(r.Right - x - 8, 420)), 26); }

        /* ---- 마우스 ---- */
        public int At(Point p) { int r = (int)Math.Floor((p.Y + off - 3) / ch); if (r < 0) return -1; if (Rowish) return r < Items.Count ? r : -1; double c = Math.Floor((p.X - Pad) / cw); if (c < 0 || c >= cols) return -1; int i = r * cols + (int)c; return i < Items.Count ? i : -1; }
        public int AtScreen(DragEventArgs e) { return At(e.GetPosition(body)); }
        public bool IsMouseOverOrDrag(DragEventArgs e) { var p = e.GetPosition(body); return p.X >= 0 && p.Y >= 0 && p.X <= ActualWidth && p.Y <= ActualHeight; }
        public Point Local(MouseEventArgs e) { return e.GetPosition(body); }
        bool OnText(int i, Point p) { if (i < 0) return false; if (view == "cont") return p.X < NameAt(i).Right; if (!Rowish) { var r = Cell(i); r.Y -= off; r.Inflate(-3, -3); return r.Contains(p); } var l = Columns(ActualWidth, Hunt); return p.X < 32 + Math.Min(l.Name - 32, T.Ft(Items[i].Show(), 14, T.Ink, false, -1).Width) + 8; }
        void Down(object s, MouseButtonEventArgs e)
        {
            if (Touched != null) Touched(); EndRename(true); var p = e.GetPosition(body); int i = At(p); e.Handled = true; bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            if (e.ClickCount == 2 && i >= 0 && !ctrl && !shift) { downAt = -1; maybe = false; body.ReleaseMouseCapture(); if (Open != null) Open(Items[i]); return; }
            down = p; downAt = i; onName = OnText(i, p); maybe = false; rightDown = false; band0 = new Point(p.X, p.Y + off); bandKeep = ctrl || shift ? new HashSet<string>(Sel, Sel.Comparer) : new HashSet<string>(Sel.Comparer);
            if (i >= 0) { string k = Items[i].Path; if (shift) Range(k, ctrl); else if (ctrl) { if (!Sel.Remove(k)) Sel.Add(k); Anchor = Cur = k; } else if (Sel.Contains(k) && onName) maybe = true; else { Sel.Clear(); Sel.Add(k); Anchor = Cur = k; } if (!onName && !ctrl && !shift) bandKeep.Clear(); }
            else if (!ctrl && !shift) { Sel.Clear(); if (EmptyClick != null) EmptyClick(); } body.CaptureMouse(); Changed();
        }
        void RDown(object s, MouseButtonEventArgs e) { if (Touched != null) Touched(); EndRename(true); var p = e.GetPosition(body); int i = At(p); down = p; downAt = i; onName = OnText(i, p); rightDown = true; if (i < 0) Sel.Clear(); else if (!Sel.Contains(Items[i].Path)) { Sel.Clear(); Sel.Add(Items[i].Path); Anchor = Cur = Items[i].Path; } Changed(); e.Handled = true; }
        void RUp(object s, MouseButtonEventArgs e) { if (!rightDown) return; rightDown = false; e.Handled = true; if (Menu != null) Menu(body.PointToScreen(e.GetPosition(body))); }
        void MoveM(object s, MouseEventArgs e)
        {
            var p = e.GetPosition(body); bool L = e.LeftButton == MouseButtonState.Pressed && body.IsMouseCaptured, R = rightDown && e.RightButton == MouseButtonState.Pressed; if (banding) { Band(p); return; }
            if ((L || R) && (Math.Abs(p.X - down.X) > 4 || Math.Abs(p.Y - down.Y) > 4)) { if (downAt >= 0 && onName && Sel.Contains(Items[downAt].Path)) { maybe = false; rightDown = false; downAt = -1; body.ReleaseMouseCapture(); if (DragOut != null) DragOut(R); return; } if (L && !(downAt >= 0 && onName)) { banding = true; auto.Start(); Band(p); } return; }
            int i = At(p); if (i != hover) { hover = i; string t = i < 0 ? null : Items[i].Name; if (t != tip) { tip = t; body.ToolTip = null; if (t != null && view != "det") { var x = Items[i]; body.ToolTip = x.Name + (x.Dir || x.Size < 0 ? "" : Tr._("\n크기: ") + St.Fmt(x.Size)) + (x.Time.Year > 1 ? Tr._("\n수정한 날짜: ") + x.Time.ToString("yyyy-MM-dd HH:mm") : ""); } else if (t != null && T.Ft(Items[i].Show(), 14, T.Ink, false, -1).Width > Columns(ActualWidth, Hunt).Name - 32) body.ToolTip = Hunt ? Items[i].Path : t; } body.InvalidateVisual(); }
        }
        void UpM(object s, MouseButtonEventArgs e) { if (maybe && downAt >= 0 && downAt < Items.Count) { string k = Items[downAt].Path; Sel.Clear(); Sel.Add(k); Anchor = Cur = k; Changed(); } maybe = false; downAt = -1; EndBand(); body.ReleaseMouseCapture(); }
        void EndBand() { if (!banding) return; banding = false; auto.Stop(); body.InvalidateVisual(); }
        void Band(Point p)
        {
            double y = Math.Max(0, Math.Min(p.Y + off, Math.Max(Full, ActualHeight))), x = Math.Max(0, Math.Min(ActualWidth, p.X)); band = new Rect(new Point(band0.X, band0.Y), new Point(x, y)); Sel.Clear(); foreach (var k in bandKeep) Sel.Add(k);
            if (!Rowish) { int r0 = Math.Max(0, (int)Math.Floor((band.Top - 3) / ch)), r1 = (int)Math.Floor((band.Bottom - 3) / ch), c0 = Math.Max(0, (int)Math.Floor((band.Left - Pad) / cw)), c1 = Math.Min(cols - 1, (int)Math.Floor((band.Right - Pad) / cw)); string first = null; for (int r = r0; r <= r1; r++) for (int c = c0; c <= c1; c++) { int i = r * cols + c; if (i >= Items.Count) continue; var cell = Cell(i); cell.Inflate(-3, -3); if (!cell.IntersectsWith(band)) continue; Sel.Add(Items[i].Path); if (first == null) first = Items[i].Path; } if (first != null) Anchor = Cur = first; Changed(); return; }
            int a = Math.Max(0, (int)Math.Floor((band.Top - 3) / ch)), b = Math.Min(Items.Count - 1, (int)Math.Floor((band.Bottom - 3) / ch)); if (band.Height > 2 || band.Width > 2) for (int i = a; i <= b; i++) Sel.Add(Items[i].Path); if (a <= b && a < Items.Count) Anchor = Cur = Items[a].Path; Changed();
        }
        void AutoScroll() { if (!banding) return; var p = Mouse.GetPosition(body); double d = p.Y < 12 ? p.Y - 12 : p.Y > ActualHeight - 12 ? p.Y - ActualHeight + 12 : 0; if (d != 0) { bar.Value = Clamp(bar.Value + Math.Max(-40, Math.Min(40, d))); Band(p); } }
        /// 파일을 끄는 동안 위아래 끝에 대면 넘어간다
        public void DragScroll(DragEventArgs e) { double y = e.GetPosition(body).Y; if (y < 18) bar.Value = Clamp(bar.Value - 8); else if (y > ActualHeight - 18) bar.Value = Clamp(bar.Value + 8); }
        void Changed() { body.InvalidateVisual(); if (SelChanged != null) SelChanged(); }

        /* ---- 선택과 자판 ---- */
        void Range(string to, bool keep) { int a = Index(Anchor), b = Index(to); if (a < 0) { a = b; Anchor = to; } if (!keep) Sel.Clear(); for (int i = Math.Min(a, b); i <= Math.Max(a, b) && i >= 0; i++) Sel.Add(Items[i].Path); Cur = to; }
        public void Pick(IEnumerable<string> L) { Sel.Clear(); foreach (var p in L) if (Index(p) >= 0) { Sel.Add(p); if (Sel.Count == 1) Anchor = Cur = p; } Changed(); if (Sel.Count > 0) ScrollTo(Cur); }
        public void All() { foreach (var e in Items) Sel.Add(e.Path); Changed(); }
        public void Clear() { if (Sel.Count == 0) return; Sel.Clear(); Changed(); }
        public bool Key(Key k, bool shift)
        {
            if (Items.Count == 0) return false; int page = Math.Max(1, (int)(ActualHeight / ch) - (Rowish ? 1 : 0)) * cols, i = Index(Cur), n = Items.Count - 1, to;
            switch (k) { case System.Windows.Input.Key.Down: to = i < 0 ? 0 : i + cols; break; case System.Windows.Input.Key.Up: to = i < 0 ? 0 : i - cols; break; case System.Windows.Input.Key.Right: if (Rowish) return false; to = i < 0 ? 0 : i + 1; break; case System.Windows.Input.Key.Left: if (Rowish) return false; to = i < 0 ? 0 : i - 1; break; case System.Windows.Input.Key.PageDown: to = i + page; break; case System.Windows.Input.Key.PageUp: to = i - page; break; case System.Windows.Input.Key.Home: to = 0; break; case System.Windows.Input.Key.End: to = n; break; default: return false; }
            to = Math.Max(0, Math.Min(n, to)); string p = Items[to].Path; if (shift) Range(p, false); else { Sel.Clear(); Sel.Add(p); Anchor = Cur = p; } Changed(); ScrollTo(p); return true;
        }

        /* ---- 이름 바꾸기 ---- */
        public bool Renaming { get { return ren != null; } }
        public TextBox RenameBox { get { return box; } }
        public void Rename(string p)
        {
            EndRename(true); int i = Index(p); if (i < 0) return; ScrollTo(p); ren = Items[i]; string n = ren.Show(); box = T.Input("", Math.Min(26, RowH)); box.Text = n; box.BorderBrush = T.Ink; box.HorizontalAlignment = HorizontalAlignment.Left; box.VerticalAlignment = VerticalAlignment.Top; box.Padding = new Thickness(3, 0, 2, 0);
            Children.Add(box); PlaceRename(); box.Focus(); int x = ren.Dir || !St.O.ext ? -1 : n.LastIndexOf('.'); if (x > 0) box.Select(0, x); else box.SelectAll(); body.InvalidateVisual();
            box.KeyDown += (s, e) => { if (T.K(e) == System.Windows.Input.Key.Enter) { e.Handled = true; EndRename(true); } else if (T.K(e) == System.Windows.Input.Key.Escape) { e.Handled = true; EndRename(false); } }; box.LostKeyboardFocus += (s, e) => EndRename(true);
        }
        void PlaceRename() { int i = Items.IndexOf(ren); if (i < 0 || box == null) return; if (view != "det") { var r = NameAt(i); box.Margin = new Thickness(Math.Round(r.X), Math.Round(r.Y), 0, 0); box.Width = Math.Max(60, r.Width); return; } box.Margin = new Thickness(28, Math.Round(3 + i * RowH - off + (RowH - box.Height) / 2), 0, 0); box.Width = Math.Max(60, Columns(ActualWidth, Hunt).Name - 24); }
        bool ending; public void EndRename(bool ok)
        {
            if (ren == null || ending) return; ending = true; var e = ren; bool had = box.IsKeyboardFocused; string v = box.Text.Trim(); ren = null; Children.Remove(box); box = null; ending = false; body.InvalidateVisual(); if (had && Touched != null) Touched(); if (!ok || v == "" || v == e.Show()) return;
            if (!St.O.ext && !e.Dir) v += e.Name.Substring(e.Show().Length); if (Renamed != null) Renamed(e, v);
        }
    }
}
