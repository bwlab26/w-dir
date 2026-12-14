// 색, 글꼴, 선 그림, 단추와 입력 칸. 시안의 모양을 그대로 옮긴 것이다.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace WDir
{
    public static class T
    {
        public static Brush B(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
        public static readonly Brush Ground = B("#dcdcd6"), Paper = B("#ffffff"), Ink = B("#191917"), Mute = B("#62625b"), Line = B("#d3d3cb"), Soft = B("#f3f3ef"), Edge = B("#a9a99f"), Edge2 = B("#bfbfb6"),
            Hover = B("#e5e5de"), RowHover = B("#f3f3ee"), Sub = B("#44443e"), Yellow = B("#ffd84a"), Pale = B("#fff1b8"), Paler = B("#fff6cf"), Amber = B("#d99a14"), Green = B("#2b7a39"), Green2 = B("#1f5d2a"), Red = B("#b02a18"), Danger = B("#c2331f"),
            TrayBg = B("#eceae0"), Dark2 = B("#34342f"), Clear = Brushes.Transparent, OkC = B("#1f6b2d"), RunC = B("#7a4f00"), Zip = B("#8a6420"), Pen2 = B("#8d8d84"), Veil = new SolidColorBrush(Color.FromArgb(128, 25, 25, 23));
        public static readonly Brush[] Col = Array.ConvertAll(new[] { "#c2331f", "#1c69ad", "#2b7a39", "#9a5507", "#7a3fa0", "#08746f", "#ad2c67", "#4c5560", "#5c6a10" }, B);
        public static Brush Pane(int i) { return Col[((i % 9) + 9) % 9]; }
        /// 색을 흰 바탕에 섞은 것. a 는 0~1.
        public static Brush Mix(Brush b, double a) { var c = ((SolidColorBrush)b).Color; Func<byte, byte> m = v => (byte)(255 + (v - 255) * a); var r = new SolidColorBrush(Color.FromRgb(m(c.R), m(c.G), m(c.B))); r.Freeze(); return r; }
        public static Brush Alpha(Brush b, double a) { var c = ((SolidColorBrush)b).Color; var r = new SolidColorBrush(Color.FromArgb((byte)(a * 255), c.R, c.G, c.B)); r.Freeze(); return r; }
        public static readonly FontFamily Font = new FontFamily("Pretendard Variable, Pretendard, Malgun Gothic, Segoe UI"), Mono = new FontFamily("Consolas, Malgun Gothic");
        public const string X = "M4,4 L12,12 M12,4 L4,12", Plus = "M8,3 L8,13 M3,8 L13,8", Back = "M10,3 L5,8 L10,13", Up = "M8,13 L8,3 M3.5,7.5 L8,3 L12.5,7.5", Find = "M11,11 L14.5,14.5 M11.5,7 A4.5,4.5 0 1 1 2.5,7 A4.5,4.5 0 0 1 11.5,7 Z",
            Pen = "M2.5,13.5 L3.3,10.3 L11,2.6 L13.4,5 L5.7,12.7 Z", Rows3 = "M1.5,3.5 H14.5 M1.5,8 H14.5 M1.5,12.5 H14.5", Tiles4 = "M2,2 H7 V7 H2 Z M9,2 H14 V7 H9 Z M2,9 H7 V14 H2 Z M9,9 H14 V14 H9 Z", Grid4 = "M1.5,1.5 H14.5 V14.5 H1.5 Z M8,1.5 V14.5 M1.5,8 H14.5", Focus = "M1.5,1.5 H14.5 V14.5 H1.5 Z M10.5,1.5 V14.5 M10.5,8 H14.5", Strip = "M1,2.5 H5 V13.5 H1 Z M6,2.5 H10 V13.5 H6 Z M11,2.5 H15 V13.5 H11 Z",
            Box = "M1.5,4.5 H14.5 V14 H1.5 Z M1.5,4.5 L3.5,1.8 H12.5 L14.5,4.5 M6.5,7.5 H9.5", Next = "M6,3 L11,8 L6,13";

        public static void Install(Application a)
        {
            a.Resources = (ResourceDictionary)XamlReader.Parse(@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style TargetType='ScrollBar'><Setter Property='Background' Value='Transparent'/><Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
 <Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
 <Track.Thumb><Thumb MinHeight='24'><Thumb.Template><ControlTemplate TargetType='Thumb'><Grid Background='Transparent'><Border x:Name='b' CornerRadius='3' Background='#b4b4aa' Margin='2,1'/></Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#85857c'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter>
 <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='9'/><Setter Property='MinHeight' Value='9'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
 <Grid Background='Transparent'><Track x:Name='PART_Track'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageLeftCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageRightCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
 <Track.Thumb><Thumb MinWidth='24'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Background='#b4b4aa' Margin='1,2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers></Style>
<Style TargetType='ToolTip'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='#191917' CornerRadius='6' Padding='9,6' MaxWidth='420'><TextBlock Text='{TemplateBinding Content}' Foreground='White' FontSize='12.5' TextWrapping='Wrap'/></Border></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='tap' TargetType='ButtonBase'><Setter Property='Focusable' Value='False'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='0'/><Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ButtonBase'>
 <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='{Binding Round,RelativeSource={RelativeSource TemplatedParent}}' Padding='{TemplateBinding Padding}' SnapsToDevicePixels='True'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/></Border></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='inp' TargetType='TextBox'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='6' SnapsToDevicePixels='True'>
 <Grid><TextBlock x:Name='h' Text='{Binding Tag,RelativeSource={RelativeSource TemplatedParent}}' Foreground='#74746c' Margin='{TemplateBinding Padding}' VerticalAlignment='Center' IsHitTestVisible='False' TextTrimming='CharacterEllipsis' Visibility='Collapsed'/><ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center' Focusable='False'/></Grid></Border>
 <ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='h' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>");
        }

        public static Path Svg(string d, double size, double w, Brush c)
        {
            return new Path { Data = Geometry.Parse(d), Stroke = c, StrokeThickness = w, Width = 16, Height = 16, LayoutTransform = size == 16 ? Transform.Identity : new ScaleTransform(size / 16, size / 16), IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };
        }
        public static TextBlock Txt(string s, double size = 14, Brush c = null, bool bold = false)
        {
            return new TextBlock { Text = s, FontSize = size, Foreground = c ?? Ink, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        }
        public static FormattedText Ft(string s, double size, Brush c, bool bold, double max)
        {
            var f = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Font, FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), size, c, new NumberSubstitution(), TextFormattingMode.Display, Dpi);
            if (max >= 0) { f.MaxTextWidth = Math.Max(1, max); f.MaxLineCount = 1; f.Trimming = TextTrimming.CharacterEllipsis; } return f;
        }
        public static double Dpi = 1;
        /// 한글을 조합하는 중에 누른 Enter·Esc 도 그 키로 본다(그대로 두면 첫 번째 Enter 가 조합 끝내기에만 쓰여 두 번 눌러야 한다)
        public static System.Windows.Input.Key K(System.Windows.Input.KeyEventArgs e) { return e.Key == System.Windows.Input.Key.ImeProcessed ? e.ImeProcessedKey : e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key; }
        public static Border Kbd(string s) { return new Border { Background = Brushes.White, BorderBrush = B("#b9b9b0"), BorderThickness = new Thickness(1, 1, 1, 2), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 0, 5, 1), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Child = new TextBlock { Text = s, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Ink, Tag = Ink } }; }
        /// 글 칸 오른쪽 끝에 흐린 "Enter": 누르면 끝난다는 표시
        public static Grid Enter(TextBox t)
        {
            var c = B("#a3a39a"); var k = new TextBlock { Text = "Enter", FontSize = 11, Foreground = c, Tag = c, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 1), IsHitTestVisible = false };
            t.Padding = new Thickness(t.Padding.Left, t.Padding.Top, t.Padding.Right + 38, t.Padding.Bottom); var g = new Grid(); g.Children.Add(t); g.Children.Add(k); return g;
        }
        public static TextBox Input(string hint, double h)
        {
            return new TextBox { Style = (Style)Application.Current.Resources["inp"], Tag = hint, Height = h, Background = Brushes.White, BorderBrush = Edge, BorderThickness = new Thickness(1), Padding = new Thickness(7, 0, 5, 0), FontSize = 14, Foreground = Ink, CaretBrush = Ink, SelectionBrush = B("#1c69ad") };
        }
        public static StackPanel H(double gap, params UIElement[] k) { var p = new StackPanel { Orientation = Orientation.Horizontal }; Fill(p, gap, true, k); return p; }
        public static StackPanel V(double gap, params UIElement[] k) { var p = new StackPanel(); Fill(p, gap, false, k); return p; }
        static void Fill(Panel p, double gap, bool h, UIElement[] k)
        {
            for (int i = 0; i < k.Length; i++) { var f = k[i] as FrameworkElement; if (i > 0 && gap != 0 && f != null) f.Margin = h ? new Thickness(f.Margin.Left + gap, f.Margin.Top, f.Margin.Right, f.Margin.Bottom) : new Thickness(f.Margin.Left, f.Margin.Top + gap, f.Margin.Right, f.Margin.Bottom); p.Children.Add(k[i]); }
        }
        /// 너비를 "*", "auto", 숫자로 적는 가로 격자
        public static Grid Cols(string w, params UIElement[] k) { var g = new Grid(); foreach (var s in w.Split(' ')) g.ColumnDefinitions.Add(new ColumnDefinition { Width = Len(s) }); for (int i = 0; i < k.Length; i++) if (k[i] != null) { Grid.SetColumn(k[i], i); g.Children.Add(k[i]); } return g; }
        public static Grid Rows(string w, params UIElement[] k) { var g = new Grid(); foreach (var s in w.Split(' ')) g.RowDefinitions.Add(new RowDefinition { Height = Len(s) }); for (int i = 0; i < k.Length; i++) if (k[i] != null) { Grid.SetRow(k[i], i); g.Children.Add(k[i]); } return g; }
        static GridLength Len(string s) { if (s == "auto") return GridLength.Auto; if (s.EndsWith("*")) return new GridLength(s.Length == 1 ? 1 : double.Parse(s.TrimEnd('*'), CultureInfo.InvariantCulture), GridUnitType.Star); return new GridLength(double.Parse(s, CultureInfo.InvariantCulture)); }
        public static E At<E>(this E e, double l, double t, double r, double b) where E : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
        public static E Tip<E>(this E e, string s) where E : FrameworkElement { e.ToolTip = s; return e; }
        public static Effect Shadow(double blur, double y, double a) { return new DropShadowEffect { BlurRadius = blur, ShadowDepth = y, Direction = 270, Opacity = a, Color = Colors.Black }; }
    }

    /// 마우스를 올리면 색이 바뀌는 단추. 초점을 가져가지 않아 단축키가 끊기지 않는다.
    public sealed class Tap : Button
    {
        public static readonly DependencyProperty RoundProperty = DependencyProperty.Register("Round", typeof(CornerRadius), typeof(Tap), new PropertyMetadata(new CornerRadius(6)));
        public CornerRadius Round { get { return (CornerRadius)GetValue(RoundProperty); } set { SetValue(RoundProperty, value); } }
        Brush bg = Brushes.Transparent, fg = T.Ink, hbg = T.Hover, hfg, edge, hedge; public Action<bool> Over;
        public Tap(object content, Action click)
        {
            Style = (Style)Application.Current.Resources["tap"]; string s = content as string; Content = s != null ? T.Txt(s) : content; if (s != null) AutomationProperties.SetName(this, s);
            if (click != null) Click += (o, e) => { e.Handled = true; click(); }; IsEnabledChanged += (o, e) => Opacity = IsEnabled ? 1 : 0.35; Paint();
        }
        public Tap Look(Brush back, Brush fore, Brush hoverBack, Brush hoverFore = null) { bg = back; fg = fore; hbg = hoverBack; hfg = hoverFore; Paint(); return this; }
        public Tap Edge(Brush e, Brush he) { edge = e; hedge = he; BorderThickness = new Thickness(1); Paint(); return this; }
        public Tap Size(double w, double h) { if (!double.IsNaN(w)) Width = w; Height = h; return this; }
        public Tap Pad(double x) { Padding = new Thickness(x, 0, x, 0); return this; }
        public Tap R(double r) { Round = new CornerRadius(r); return this; }
        public Tap Wide() { HorizontalContentAlignment = HorizontalAlignment.Stretch; return this; }
        public Tap Name_(string n) { AutomationProperties.SetName(this, n); ToolTip = n; return this; }
        public void Paint() { bool h = IsMouseOver && IsEnabled; Background = h ? hbg : bg; if (edge != null) BorderBrush = h ? hedge : edge; Tint(Content, h && hfg != null ? hfg : fg); }
        /// Tag 에 색이 들어 있는 글자와 그림은 제 색을 지킨다
        static void Tint(object o, Brush c)
        {
            var t = o as TextBlock; if (t != null) { if (!(t.Tag is Brush)) t.Foreground = c; return; } var p = o as Path; if (p != null) { if (!(p.Tag is Brush)) p.Stroke = c; return; }
            var g = o as Panel; if (g != null) foreach (var k in g.Children) Tint(k, c);
        }
        protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); Paint(); if (Over != null) Over(true); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Paint(); if (Over != null) Over(false); }
        public static Tap Ico(string d, string tip, Action a, double box = 28, double size = 16) { return new Tap(T.Svg(d, size, 1.9, T.Sub), a).Look(T.Clear, T.Sub, T.Hover).Size(box, box).R(5).Name_(tip); }
        public static Tap Btn(object c, Action a) { return new Tap(c, a).Look(T.Paper, T.Ink, T.Paper).Edge(T.Line, T.Pen2).Size(double.NaN, 34).Pad(12).R(7); }
        public static Tap Dark(object c, Action a, double h = 34) { return new Tap(c, a).Look(T.Ink, Brushes.White, T.Dark2).Size(double.NaN, h).Pad(12).R(7); }
    }
}
