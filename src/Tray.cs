// 아래쪽 클립보드 줄. 이미지는 임시 폴더에 파일로, 글은 메모리에만 둔다(끄면 사라진다).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WDir
{
    public sealed class Clip
    {
        public int Id = St.Id(); public string Text, File, Sign; public ImageSource Thumb; public int W, H; public DateTime At = DateTime.Now; public bool Image { get { return File != null; } }
        public static string Same(string t) { return Regex.Replace(t.Replace("\r\n", "\n").Replace('\r', '\n'), @"[ \t]+(?=\n|$)", "").TrimEnd(); }
    }

    public sealed class TrayBar : Border
    {
        public const string Mark = "W-Dir 표시"; public readonly List<Clip> Clips = new List<Clip>(); readonly Grid root; readonly StackPanel seqBox = T.H(0), imgBox = T.H(0), txtBox = T.H(0); readonly ScrollViewer seqS, imgS, txtS; readonly Grid split; readonly Dictionary<string, Tap> how = new Dictionary<string, Tap>(); readonly Tap clear; readonly Border segB; public int Cards { get { return St.O.clips == "split" ? imgBox.Children.Count + txtBox.Children.Count : seqBox.Children.Count; } } public bool SplitOn { get { return split.Visibility == Visibility.Visible; } } readonly Popup big; readonly Border bigIn; uint mySeq; public Clip Now, Done; DispatcherTimer doneT; static MainWindow M { get { return MainWindow.I; } }
        static readonly string[][] HOW = { new[] { "seq", Tr._("전체"), Tr._("들어온 순서대로 섞어서, 가장 최근 것이 맨 왼쪽") }, new[] { "img", Tr._("이미지"), Tr._("이미지만 보기") }, new[] { "txt", Tr._("글"), Tr._("글만 보기") }, new[] { "split", Tr._("나눔"), Tr._("왼쪽은 이미지, 오른쪽은 글. 가운데 선을 끌면 폭이 바뀝니다") } };
        public TrayBar()
        {
            Background = T.TrayBg; BorderBrush = T.Edge2; BorderThickness = new Thickness(0, 1, 0, 0); Padding = new Thickness(12, 5, 12, 5); Height = 76; clear = new Tap(T.Txt(Tr._("모두 비우기"), 13), () => Wipe(Shown())).Look(T.Clear, T.Sub, T.Danger, Brushes.White).Size(double.NaN, 24).Pad(8).R(5).Name_(Tr._("지금 보이는 것을 모두 지웁니다. Ctrl+Z로 되돌릴 수 있습니다"));
            var seg = new UniformGrid { Rows = 1 }; foreach (var h in HOW) { string k = h[0]; var b = new Tap(T.Txt(h[1], 13), () => { St.O.clips = k; St.Save(); Refresh(); }).Size(double.NaN, 27).R(5).Name_(h[2]); how[k] = b; seg.Children.Add(b); }
            var ctl = T.V(5, T.Cols("* auto", T.Txt(Tr._("클립보드"), 14, null, true), clear), segB = new Border { Child = seg, Background = T.Paper, CornerRadius = new CornerRadius(6), BorderBrush = T.Edge2, BorderThickness = new Thickness(1) }); ctl.Width = 236; ctl.VerticalAlignment = VerticalAlignment.Center;
            Func<StackPanel, ScrollViewer> sc = p => { var s = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = p, Focusable = false }; s.PreviewMouseWheel += (o, e) => { s.ScrollToHorizontalOffset(s.HorizontalOffset - e.Delta * .7); e.Handled = true; }; return s; }; seqS = sc(seqBox); imgS = sc(imgBox); txtS = sc(txtBox);
            var cut = new Border { Width = 15, Background = T.Clear, Cursor = Cursors.SizeWE, Child = new Border { Width = 3, CornerRadius = new CornerRadius(2), Background = T.Edge }, ToolTip = Tr._("끌어서 폭 바꾸기") }; split = T.Cols("55* auto 45*", imgS, cut, txtS); cut.MouseLeftButtonDown += (s, e) => cut.CaptureMouse(); cut.MouseMove += (s, e) => { if (cut.IsMouseCaptured) { St.O.cut = Math.Round(Math.Max(12, Math.Min(88, e.GetPosition(split).X / split.ActualWidth * 100))); Cut(); } }; cut.MouseLeftButtonUp += (s, e) => { cut.ReleaseMouseCapture(); St.Save(); };
            root = T.Cols("auto *", ctl, null); root.Children.Add(seqS.At(13, 0, 0, 0)); root.Children.Add(split.At(13, 0, 0, 0)); Grid.SetColumn(seqS, 1); Grid.SetColumn(split, 1); Child = root;
            bigIn = new Border { Background = T.Paper, CornerRadius = new CornerRadius(10), BorderBrush = T.Ink, BorderThickness = new Thickness(2), Margin = new Thickness(16), Effect = T.Shadow(18, 6, .28) }; big = new Popup { AllowsTransparency = true, Placement = PlacementMode.Top, Child = bigIn, IsHitTestVisible = false, StaysOpen = true, PopupAnimation = PopupAnimation.None }; Refresh();
        }
        void Cut() { split.ColumnDefinitions[0].Width = new GridLength(St.O.cut, GridUnitType.Star); split.ColumnDefinitions[2].Width = new GridLength(100 - St.O.cut, GridUnitType.Star); }
        public List<Clip> Shown() { string k = St.O.clips; return k == "img" ? Clips.Where(c => c.Image).ToList() : k == "txt" ? Clips.Where(c => !c.Image).ToList() : Clips.ToList(); }

        public void Refresh()
        {
            big.IsOpen = false; string k = St.O.clips; int ni = Clips.Count(c => c.Image), nt = Clips.Count - ni; foreach (var h in HOW) { bool on = h[0] == k; string n = h[0] == "seq" ? " " + Clips.Count : h[0] == "img" ? " " + ni : h[0] == "txt" ? " " + nt : ""; var t = (TextBlock)how[h[0]].Content; t.Text = h[1] + n; t.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; how[h[0]].Look(on ? T.Ink : T.Clear, on ? Brushes.White : T.Sub, on ? T.Ink : T.Hover); }
            ((TextBlock)clear.Content).Text = k == "img" ? Tr._("이미지 비우기") : k == "txt" ? Tr._("글 비우기") : Tr._("모두 비우기"); clear.IsEnabled = Shown().Count > 0; bool none = Clips.Count == 0; Height = none ? 36 : 76; segB.Visibility = clear.Visibility = none ? Visibility.Collapsed : Visibility.Visible; /* 비어 있으면 한 줄로 얇게(agy 피드백: 빈 줄이 늘 76px) */ seqS.Visibility = k == "split" ? Visibility.Collapsed : Visibility.Visible; split.Visibility = k == "split" ? Visibility.Visible : Visibility.Collapsed; Cut(); seqBox.Children.Clear(); imgBox.Children.Clear(); txtBox.Children.Clear();
            if (k == "split") { Fill(imgBox, Clips.Where(c => c.Image), Tr._("복사한 이미지가 없습니다")); Fill(txtBox, Clips.Where(c => !c.Image), Tr._("복사한 글이 없습니다")); } else Fill(seqBox, Shown(), k == "img" ? Tr._("복사한 이미지가 없습니다") : k == "txt" ? Tr._("복사한 글이 없습니다") : Tr._("이미지나 글을 복사하면 여기에 쌓입니다."));
        }
        void Fill(StackPanel p, IEnumerable<Clip> L, string none) { foreach (var c in L) p.Children.Add(Card(c)); if (p.Children.Count == 0) p.Children.Add(T.Txt(none, 13, T.Mute).At(3, 0, 0, 0)); }
        FrameworkElement Card(Clip c)
        {
            var b = new Border { Height = 54, Background = T.Paper, CornerRadius = new CornerRadius(6), BorderBrush = c == Now ? T.Amber : T.Edge2, BorderThickness = new Thickness(c == Now ? 2.5 : 1), Margin = new Thickness(0, 2, 7, 2), Cursor = Cursors.Hand, Tag = c, SnapsToDevicePixels = true }; var g = new Grid(); b.Child = g;
            if (c.Image) g.Children.Add(new Image { Source = c.Thumb, Width = 82, Stretch = Stretch.UniformToFill, VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true }); else g.Children.Add(new TextBlock { Text = Regex.Replace(c.Text.Length > 200 ? c.Text.Substring(0, 200) : c.Text, @"\s*\n\s*", "\n").Trim(), Width = 168, FontSize = 13, LineHeight = 20, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, MaxHeight = 40, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, Padding = new Thickness(9, 0, 24, 0), VerticalAlignment = VerticalAlignment.Center });
            g.ClipToBounds = true; var say = new Border { Background = c == Done ? T.B("#1d7a45") : T.Ink, CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 1, 8, 3), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 3, 3), Child = new TextBlock { Text = c == Done ? Tr._("복사됨") : Tr._("복사"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }, Visibility = c == Done ? Visibility.Visible : Visibility.Hidden, IsHitTestVisible = false };
            var x = new Tap(T.Svg(T.X, 12, 2, T.Sub), () => Wipe(new List<Clip> { c })).Look(T.B("#ebffffff"), T.Sub, T.Danger, Brushes.White).Edge(T.Edge2, T.Danger).Size(20, 20).R(5).Name_(Tr._("삭제")); x.ToolTip = null; /* 화면 맨 아래라 툴팁이 마우스 위에 겹쳐 떠서 미리 보기가 꺼졌다 켜졌다 했다(2026-12-14 사용자) */ x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new Thickness(0, 3, 3, 0); g.Children.Add(say); g.Children.Add(x); Point at = new Point(); bool down = false;
            b.MouseEnter += (s, e) => { if (c != Now) b.BorderBrush = T.Ink; say.Visibility = Visibility.Visible; if (big.IsOpen && big.PlacementTarget == b) return; if (e.LeftButton != MouseButtonState.Pressed && M != null && !Drag.Own) Show(c, b); }; b.MouseLeave += (s, e) => { if (c != Now) b.BorderBrush = T.Edge2; if (c != Done) say.Visibility = Visibility.Hidden; if (M == null) { big.IsOpen = false; return; } M.After(70, () => { if (!b.IsMouseOver && big.PlacementTarget == b) big.IsOpen = false; }); }; /* 잠깐 뒤에도 밖이면 닫는다: 다른 창이 잠깐 겹쳐도 떨지 않게 */
            b.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { down = false; big.IsOpen = false; M.Dlg.View(c); } else { down = true; at = e.GetPosition(b); } e.Handled = true; }; b.MouseMove += (s, e) => { if (down && e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(b) - at).Length > 5) { down = false; big.IsOpen = false; Drag.StartItem(b, c); } }; b.MouseLeftButtonUp += (s, e) => { if (down) { down = false; Again(c); } };
            b.MouseRightButtonUp += (s, e) => { e.Handled = true; big.IsOpen = false; var L = new List<object> { Tr._("복사"), "", (Action)(() => Again(c)), Tr._("크게 보기"), Tr._("두 번 클릭"), (Action)(() => M.Dlg.View(c)), M.Active.List.Sel.Count >= 0 ? Tr.F("{0}에 파일로 저장", "Save as file in {0}", St.Base(St.B.A.At)) : "", "", (Action)(() => M.SaveItem(c, St.B.A.At)), null }; if (c.Image) L.AddRange(new object[] { Tr._("임시 폴더 열기"), "", (Action)(() => M.Active.Go(St.Tmp)) }); L.AddRange(new object[] { Tr._("삭제"), "", (Action)(() => Wipe(new List<Clip> { c })) }); M.Pop(null, L.ToArray()); }; return b;
        }
        void Show(Clip c, FrameworkElement at)
        {
            var sc = SystemParameters.WorkArea; UIElement main; if (c.Image) { try { double k = Math.Min(1, Math.Min(560.0 / c.W, sc.Height * .45 / c.H)); main = new Image { Source = Load(c.File, (int)(Math.Min(c.W, 1120))), Width = Math.Max(120, c.W * k), Height = c.H * k * (c.W * k < 120 ? 1 : 1), Stretch = Stretch.Uniform }; } catch { return; } } else main = new TextBlock { Text = c.Text.Length > 900 ? c.Text.Substring(0, 900) + " …" : c.Text.Trim(), FontSize = 20, LineHeight = 31, TextWrapping = TextWrapping.Wrap, MaxWidth = 560, MaxHeight = sc.Height * .42, Foreground = T.Ink };
            var tip = new TextBlock { FontSize = 13, Foreground = T.Mute, Margin = new Thickness(0, 10, 0, 0) }; tip.Inlines.Add(new System.Windows.Documents.Bold(new System.Windows.Documents.Run(Tr._("클릭 "))) { Foreground = T.Ink }); tip.Inlines.Add(Tr._("복사    ")); tip.Inlines.Add(new System.Windows.Documents.Bold(new System.Windows.Documents.Run(Tr._("드래그 "))) { Foreground = T.Ink }); tip.Inlines.Add(Tr._("폴더에 파일로 저장")); bigIn.Child = T.V(0, main, tip); bigIn.Padding = c.Image ? new Thickness(8, 8, 8, 7) : new Thickness(20, 14, 20, 13); big.PlacementTarget = at; big.IsOpen = M.IsActive || M.Testing;
        }
        public static BitmapSource Load(string f, int w) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.UriSource = new Uri(f); if (w > 0) b.DecodePixelWidth = w; b.EndInit(); b.Freeze(); return b; }

        /* ---- 들어오는 것 ---- */
        /// 클립보드가 바뀌었다는 윈도우의 알림
        public void Heard() { if (Win.GetClipboardSequenceNumber() == mySeq) return; Read(0); }
        void Read(int tries)
        {
            try
            {
                var d = Clipboard.GetDataObject(); if (d == null) return; if (d.GetDataPresent(Mark)) return; if (d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore") || Zero(d, "CanIncludeInClipboardHistory")) return; Now = null;
                if (d.GetDataPresent(DataFormats.FileDrop)) { Refresh(); return; } if (d.GetDataPresent(DataFormats.UnicodeText)) { string t = d.GetData(DataFormats.UnicodeText) as string; if (!string.IsNullOrWhiteSpace(t)) { TakeText(t); return; } } var b = Picture(d); if (b != null) TakeImage(b); else Refresh();
            }
            catch (COMException) { if (tries < 8) M.After(60 + tries * 40, () => Read(tries + 1)); } catch (Exception) { }
        }
        static bool Zero(IDataObject d, string f) { try { if (!d.GetDataPresent(f)) return false; var m = d.GetData(f) as MemoryStream; return m != null && m.Length >= 4 && m.ToArray().Take(4).All(x => x == 0); } catch { return false; } }
        static BitmapSource Picture(IDataObject d)
        {
            foreach (var f in new[] { "PNG", "image/png" }) try { var m = d.GetDataPresent(f) ? d.GetData(f) as MemoryStream : null; if (m != null && m.Length > 60) return Solid(BitmapFrame.Create(m, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad)); } catch { }
            if (!d.GetDataPresent(DataFormats.Bitmap) && !d.GetDataPresent(DataFormats.Dib)) return null; var b = Clipboard.GetImage(); return b == null ? null : new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0);   // DIB 의 투명 값은 믿을 수 없어 버린다
        }
        static BitmapSource Solid(BitmapSource b) { return b.Format == PixelFormats.Bgra32 || b.Format == PixelFormats.Bgr32 ? b : new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); }
        /// 그림의 점으로 만든 표시. 파일 형식이나 해상도 정보가 달라도 같은 그림이면 같다.
        static string SignOf(BitmapSource b) { var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); int w = c.PixelWidth, h = c.PixelHeight; var row = new byte[w * 4]; ulong x = 14695981039346656037UL; for (int y = 0; y < h; y++) { c.CopyPixels(new Int32Rect(0, y, w, 1), row, w * 4, 0); for (int i = 0; i < row.Length; i += 4) { uint v = row[i + 3] == 0 ? 0 : BitConverter.ToUInt32(row, i) | 0xff000000; x = (x ^ v) * 1099511628211UL; } } return w + "x" + h + ":" + x.ToString("x"); }
        public void TakeText(string t) { string k = WDir.Clip.Same(t); var was = Clips.FirstOrDefault(c => !c.Image && WDir.Clip.Same(c.Text) == k); if (was != null) { Clips.Remove(was); was.At = DateTime.Now; Clips.Insert(0, was); } else Clips.Insert(0, was = new Clip { Text = t }); Now = was; Trim(); Refresh(); }
        public void TakeImage(BitmapSource b)
        {
            string k = SignOf(b); var was = Clips.FirstOrDefault(c => c.Image && c.Sign == k); if (was != null) { Clips.Remove(was); Clips.Insert(0, was); Now = was; Refresh(); return; }
            try { Directory.CreateDirectory(St.Tmp); string f = Path.Combine(St.Tmp, Ops.Free(St.Tmp, Tr._("캡처_") + DateTime.Now.ToString("MMdd_HHmmss") + ".png")); Ops.Own(f); using (var s = new FileStream(f, FileMode.CreateNew)) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); e.Save(s); } Clips.Insert(0, Now = Make(f, b.PixelWidth, b.PixelHeight, k)); Trim(); Refresh(); } catch (Exception e) { M.Toast(Tr._("클립보드 이미지를 저장하지 못했습니다: ") + e.Message); }
        }
        static Clip Make(string f, int w, int h, string sign) { return new Clip { File = f, W = w, H = h, Sign = sign, Thumb = Load(f, Math.Min(w, 246)) }; }
        void Trim() { int n = 0; foreach (var c in Clips.Where(c => !c.Image).ToList()) if (++n > 200) Clips.Remove(c); }
        /// 전에 쌓아 둔 임시 폴더의 이미지
        public int FromWin = -1; public string FromWinWhy;
        /// 켤 때 윈도우 클립보드 기록(Win+V)에서 가져온다. 오래된 것부터 넣어 최근 것이 맨 앞에 온다.
        public void FromHistory()
        {
            var th = new System.Threading.Thread(() => { string why; var L = WinClip.Read(25, out why); M.Dispatcher.BeginInvoke(new Action(() => { for (int i = L.Count - 1; i >= 0; i--) { var t = L[i] as string; if (t != null) { if (t.Trim() != "") TakeText(t); continue; } try { var d = BitmapDecoder.Create(new MemoryStream((byte[])L[i]), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad); var f = d.Frames[0]; f.Freeze(); TakeImage(f); } catch { } } Now = null; Refresh(); FromWinWhy = why; FromWin = L.Count; })); }) { IsBackground = true, Name = "클립보드 기록" }; th.SetApartmentState(System.Threading.ApartmentState.STA); th.Start(); // 윈도우 클립보드는 STA 스레드에서만 읽힌다
        }
        public void Restore()
        {
            try { if (!Directory.Exists(St.Tmp)) return; foreach (var f in new DirectoryInfo(St.Tmp).GetFiles("*.png").OrderByDescending(x => x.CreationTime).Take(60)) try { var b = Load(f.FullName, 0); Clips.Add(Make(f.FullName, b.PixelWidth, b.PixelHeight, SignOf(b))); Clips[Clips.Count - 1].At = f.CreationTime; } catch { } Refresh(); } catch { }
        }

        /* ---- 나가는 것 ---- */
        /// 다른 프로그램이 클립보드를 잠깐 쥐고 있으면 조금 기다렸다 다시 한다. Sleep 은 안 된다: 쥔 쪽(윈도우의 클립보드 기록)이 우리 창의 대답을 기다리고 있어 서로 막힌다.
        public static void Hold(Action a) { for (int i = 0; ; i++) try { a(); return; } catch (COMException) { if (i > 10) throw; System.Threading.Thread.CurrentThread.Join(25 + i * 10); } }
        public void Put(DataObject d) { d.SetData(Mark, "1"); Hold(() => Clipboard.SetDataObject(d, true)); mySeq = Win.GetClipboardSequenceNumber(); }
        public void Again(Clip c)
        {
            try
            {
                var d = new DataObject(); if (c.Image) { if (!File.Exists(c.File)) { M.Toast(Tr._("이미지 파일이 없어졌습니다: ") + St.Base(c.File)); return; } var b = Load(c.File, 0); d.SetImage(new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0)); d.SetData("PNG", new MemoryStream(File.ReadAllBytes(c.File)), false); } else d.SetText(c.Text, TextDataFormat.UnicodeText);
                Put(d); Now = Done = c; FileList.CutSet.Clear(); Refresh(); if (doneT != null) doneT.Stop(); doneT = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.4) }; doneT.Tick += (s, e) => { doneT.Stop(); Done = null; bool open = big.IsOpen; Refresh(); }; doneT.Start();
            }
            catch (Exception e) { M.Toast(Tr._("복사하지 못했습니다: ") + e.Message); }
        }
        public void Wipe(List<Clip> L)
        {
            if (L.Count == 0) return; var was = Clips.ToList(); var files = L.Where(c => c.Image && File.Exists(c.File)).Select(c => c.File).ToList(); foreach (var c in L) Clips.Remove(c); Refresh(); Done r = null; var gone = new System.Threading.ManualResetEvent(files.Count == 0); if (files.Count > 0) Ops.Run(() => { try { r = Ops.Trash(files, false); } finally { gone.Set(); } }, null);
            Ops.Remember(new Step { Say = Tr._("클립보드 목록을 되돌렸습니다."), Undo = () => { gone.WaitOne(8000); if (r != null) foreach (var m in r.Moved) Ops.Restore(m.Key, m.Value); }, OnUi = () => { foreach (var c in was) if (!Clips.Contains(c) && (!c.Image || File.Exists(c.File))) Clips.Insert(Math.Min(was.IndexOf(c), Clips.Count), c); Refresh(); } }); M.Toast(L.Count + Tr._("개를 지웠습니다. Ctrl+Z로 되돌릴 수 있습니다."));
        }
        public bool BigOpen { get { return big.IsOpen; } }
        public void CloseBig() { big.IsOpen = false; }
        public FrameworkElement CardOf(Clip c) { return new[] { seqBox, imgBox, txtBox }.SelectMany(p => p.Children.OfType<Border>()).FirstOrDefault(b => b.Tag == c); }
    }
}
