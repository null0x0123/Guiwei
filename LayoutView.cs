using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Guiwei
{
    /// <summary>
    /// 桌面布局微缩图：按多屏物理坐标比例绘制显示器、网格与图标块，支持单屏聚焦、屏幕标签与悬停提示。
    /// </summary>
    public class LayoutView : FrameworkElement
    {
        private sealed class Palette
        {
            public Brush PrimaryFill;
            public Brush SecondaryFill;
            public Pen PrimaryBorder;
            public Pen SecondaryBorder;
            public Pen GridPen;
            public Brush ShadowSoft;
            public Brush Shadow;
            public Brush BadgeBg;
            public Brush SecondaryBadgeBg;
            public Pen SecondaryBadgeBorder;
            public Brush BadgeFg;
            public Brush SecondaryBadgeFg;
            public Brush PrimaryDot;
            public Brush[] IconFills;
            public Brush IconShadow;
            public Pen IconBorder;
            public Brush IconGlyph;
            public Pen HoverRing;
            public Brush TooltipBg;
            public Pen TooltipBorder;
            public Brush TooltipFg;
            public Brush TooltipShadow;
            public Brush PlaceholderBg;
            public Pen PlaceholderBorder;
            public Brush PlaceholderFg;
        }

        private sealed class IconHit
        {
            public Rect Bounds;
            public string Label;

            public IconHit(Rect bounds, string label)
            {
                Bounds = bounds;
                Label = label;
            }
        }

        private static readonly Typeface UiFont = new Typeface(
            new FontFamily("Microsoft YaHei UI, Segoe UI, SimSun"),
            FontStyles.Normal,
            FontWeights.Normal,
            FontStretches.Normal);

        private static readonly Typeface UiBoldFont = new Typeface(
            new FontFamily("Microsoft YaHei UI, Segoe UI, SimSun"),
            FontStyles.Normal,
            FontWeights.Bold,
            FontStretches.Normal);

        private static readonly Palette LightPalette = BuildLightPalette();
        private static readonly Palette DarkPalette = BuildDarkPalette();

        private readonly Layout layout;
        private readonly bool darkMode;
        private readonly string focusScreenId;
        private bool showScreenLabels;
        private readonly List<IconHit> hits = new List<IconHit>();
        private int hoverIndex = -1;
        private PreviewIcons artwork;

        internal void UseIcons(PreviewIcons source)
        {
            if (source == null) return;
            artwork = source;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            Loaded += delegate { source.Changed += InvalidateVisual; InvalidateVisual(); };
            Unloaded += delegate { source.Changed -= InvalidateVisual; };
        }

        public LayoutView(Layout data, bool dark)
            : this(data, dark, null, false)
        {
        }

        public LayoutView(Layout data, bool dark, string screenId, bool showLabels)
        {
            Layout copy = null;
            if (data != null)
            {
                try
                {
                    copy = Codec.Copy<Layout>(data);
                }
                catch (Exception)
                {
                    copy = null;
                }
            }
            this.layout = copy ?? new Layout();
            this.darkMode = dark;
            this.showScreenLabels = showLabels;
            this.focusScreenId = ResolveFocusScreen(this.layout, screenId);
            this.ClipToBounds = true;
            this.Focusable = false;
            this.SnapsToDevicePixels = true;
            this.UseLayoutRounding = true;
        }

        public Layout Data
        {
            get { return layout; }
        }

        public bool IsDark
        {
            get { return darkMode; }
        }

        public string FocusScreenId
        {
            get { return focusScreenId; }
        }

        public bool ShowScreenLabels
        {
            get { return showScreenLabels; }
            set
            {
                if (showScreenLabels != value)
                {
                    showScreenLabels = value;
                    InvalidateVisual();
                }
            }
        }

        public static List<Display> ValidScreens(Layout layoutData)
        {
            List<Display> list = new List<Display>();
            if (layoutData == null || layoutData.Screens == null)
            {
                return list;
            }
            for (int i = 0; i < layoutData.Screens.Count; i++)
            {
                Display d = layoutData.Screens[i];
                if (d == null || d.W <= 0 || d.H <= 0)
                {
                    continue;
                }
                list.Add(d);
            }
            return list;
        }

        public static int ScreenNumber(Layout layoutData, string screenId)
        {
            List<Display> screens = ValidScreens(layoutData);
            for (int i = 0; i < screens.Count; i++)
            {
                if (string.Equals(screens[i].Id ?? "", screenId ?? "", StringComparison.Ordinal))
                {
                    return i + 1;
                }
            }
            return 0;
        }

        public static int CountIconsForScreen(Layout layoutData, string screenId)
        {
            if (layoutData == null || layoutData.Icons == null)
            {
                return 0;
            }
            string id = screenId ?? "";
            Display screen = null;
            List<Display> screens = ValidScreens(layoutData);
            for (int i = 0; i < screens.Count; i++)
            {
                if (string.Equals(screens[i].Id ?? "", id, StringComparison.Ordinal))
                {
                    screen = screens[i];
                    break;
                }
            }
            int count = 0;
            for (int i = 0; i < layoutData.Icons.Count; i++)
            {
                IconItem icon = layoutData.Icons[i];
                if (icon == null)
                {
                    continue;
                }
                if (!string.Equals(icon.Screen ?? "", id, StringComparison.Ordinal))
                {
                    continue;
                }
                if (screen != null)
                {
                    if (icon.X < 0 || icon.Y < 0 || icon.X >= screen.W || icon.Y >= screen.H)
                    {
                        continue;
                    }
                }
                count++;
            }
            return count;
        }

        public static string DefaultFocusScreenId(Layout layoutData)
        {
            List<Display> screens = ValidScreens(layoutData);
            if (screens.Count == 0)
            {
                return "";
            }
            Display primary = null;
            Display most = null;
            int mostCount = -1;
            for (int i = 0; i < screens.Count; i++)
            {
                Display d = screens[i];
                int count = CountIconsForScreen(layoutData, d.Id);
                if (d.Primary && primary == null)
                {
                    primary = d;
                }
                if (count > mostCount)
                {
                    mostCount = count;
                    most = d;
                }
            }
            if (primary != null && CountIconsForScreen(layoutData, primary.Id) > 0)
            {
                return primary.Id ?? "";
            }
            if (most != null && mostCount > 0)
            {
                return most.Id ?? "";
            }
            if (primary != null)
            {
                return primary.Id ?? "";
            }
            return screens[0].Id ?? "";
        }

        private static string ResolveFocusScreen(Layout layoutData, string screenId)
        {
            if (string.IsNullOrEmpty(screenId))
            {
                return null;
            }
            List<Display> screens = ValidScreens(layoutData);
            for (int i = 0; i < screens.Count; i++)
            {
                if (string.Equals(screens[i].Id ?? "", screenId, StringComparison.Ordinal))
                {
                    return screens[i].Id ?? "";
                }
            }
            return null;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double aspect = GetAspectRatio();
            bool wInf = double.IsInfinity(availableSize.Width) || double.IsNaN(availableSize.Width);
            bool hInf = double.IsInfinity(availableSize.Height) || double.IsNaN(availableSize.Height);

            if (!wInf && !hInf)
            {
                if (availableSize.Width <= 0.0 || availableSize.Height <= 0.0)
                {
                    return new Size(0.0, 0.0);
                }
                double fitW = availableSize.Width;
                double fitH = fitW / aspect;
                if (fitH > availableSize.Height)
                {
                    fitH = availableSize.Height;
                    fitW = fitH * aspect;
                }
                return new Size(Math.Max(0.0, fitW), Math.Max(0.0, fitH));
            }
            if (!wInf)
            {
                if (availableSize.Width <= 0.0)
                {
                    return new Size(0.0, 0.0);
                }
                return new Size(availableSize.Width, availableSize.Width / aspect);
            }
            if (!hInf)
            {
                if (availableSize.Height <= 0.0)
                {
                    return new Size(0.0, 0.0);
                }
                return new Size(availableSize.Height * aspect, availableSize.Height);
            }

            double naturalW = 520.0;
            double naturalH = naturalW / aspect;
            if (naturalH > 360.0)
            {
                naturalH = 360.0;
                naturalW = naturalH * aspect;
            }
            return new Size(naturalW, naturalH);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            if (hoverIndex != -1)
            {
                hoverIndex = -1;
                Cursor = Cursors.Arrow;
            }
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e == null)
            {
                return;
            }
            int index = HitTestIcon(e.GetPosition(this));
            if (index != hoverIndex)
            {
                hoverIndex = index;
                Cursor = index >= 0 ? Cursors.Hand : Cursors.Arrow;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIndex != -1)
            {
                hoverIndex = -1;
                Cursor = Cursors.Arrow;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (dc == null)
            {
                return;
            }
            double width = ActualWidth;
            double height = ActualHeight;
            hits.Clear();
            if (width <= 0.0 || height <= 0.0 || double.IsNaN(width) || double.IsNaN(height))
            {
                hoverIndex = -1;
                return;
            }

            // 透明底让整块区域都能接收悬停事件。
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0.0, 0.0, width, height));

            Palette p = darkMode ? DarkPalette : LightPalette;
            double ppd = GetPixelsPerDip();

            double minX, minY, virtW, virtH;
            if (!TryGetBounds(out minX, out minY, out virtW, out virtH))
            {
                DrawPlaceholder(dc, p, new Rect(0.0, 0.0, width, height), ppd);
                hoverIndex = -1;
                return;
            }

            List<Display> screens = CollectScreens();
            double pad = Math.Min(18.0, Math.Max(4.0, Math.Min(width, height) * 0.055));
            if (screens.Count==1) pad=1;
            double labelBand = (showScreenLabels && screens.Count > 1)
                ? Math.Min(22.0, Math.Max(16.0, height * 0.065))
                : 0.0;
            double availW = width - pad * 2.0;
            double availH = height - pad * 2.0 - labelBand;
            if (availW <= 1.0 || availH <= 1.0)
            {
                pad = 0.0;
                labelBand = 0.0;
                availW = width;
                availH = height;
            }
            double scale = Math.Min(availW / virtW, availH / virtH);
            if (scale <= 0.0 || double.IsNaN(scale) || double.IsInfinity(scale))
            {
                hoverIndex = -1;
                return;
            }

            double mapW = virtW * scale;
            double mapH = virtH * scale;
            double originCtrlX = (width - mapW) / 2.0;
            double originCtrlY = pad + labelBand + (availH - mapH) / 2.0;
            double radius = Math.Max(3.0, Math.Min(14.0, Math.Min(mapW, mapH) * 0.045));

            List<Display> ordered = new List<Display>();
            for (int pass = 0; pass < 2; pass++)
            {
                bool primaryPass = pass == 1;
                for (int i = 0; i < screens.Count; i++)
                {
                    Display d = screens[i];
                    if (d.Primary == primaryPass)
                    {
                        ordered.Add(d);
                    }
                }
            }

            double iconBase = layout.Size > 0 ? (double)layout.Size : 48.0;
            List<IconItem> icons = layout.Icons ?? new List<IconItem>();
            List<Rect> screenRects = new List<Rect>();
            List<Display> drawnScreens = new List<Display>();

            for (int i = 0; i < ordered.Count; i++)
            {
                Display d = ordered[i];
                Rect mr = new Rect(
                    originCtrlX + ((double)d.X - minX) * scale,
                    originCtrlY + ((double)d.Y - minY) * scale,
                    (double)d.W * scale,
                    (double)d.H * scale);
                if (mr.Width <= 0.0 || mr.Height <= 0.0)
                {
                    continue;
                }

                double shadowShift = Math.Min(4.0, Math.Max(1.0, radius * 0.35));
                dc.DrawRoundedRectangle(p.ShadowSoft, null,
                    new Rect(mr.X, mr.Y + shadowShift * 1.7, mr.Width, mr.Height), radius, radius);
                dc.DrawRoundedRectangle(p.Shadow, null,
                    new Rect(mr.X, mr.Y + shadowShift * 0.75, mr.Width, mr.Height), radius, radius);

                dc.DrawRoundedRectangle(d.Primary ? p.PrimaryFill : p.SecondaryFill, null, mr, radius, radius);

                RectangleGeometry clip = new RectangleGeometry(mr, radius, radius);
                dc.PushClip(clip);
                Sky.Paint(dc,mr);
                DrawIcons(dc, p, d, icons, iconBase, minX, minY, originCtrlX, originCtrlY, scale, mr, ppd);
                dc.Pop();

                Pen border = d.Primary ? p.PrimaryBorder : p.SecondaryBorder;
                if(screens.Count>1) dc.DrawRoundedRectangle(null, border, mr, radius, radius);
                screenRects.Add(mr);
                drawnScreens.Add(d);
            }

            if (showScreenLabels && screenRects.Count > 1)
            {
                DrawScreenLabels(dc, p, drawnScreens, screenRects, width, height, ppd);
            }

            if (hoverIndex >= hits.Count)
            {
                hoverIndex = -1;
            }
            if (hoverIndex >= 0 && hoverIndex < hits.Count)
            {
                IconHit hit = hits[hoverIndex];
                double ring = 1.5;
                Rect ringRect = new Rect(
                    hit.Bounds.X - ring,
                    hit.Bounds.Y - ring,
                    hit.Bounds.Width + ring * 2.0,
                    hit.Bounds.Height + ring * 2.0);
                double rr = Math.Min(6.0, Math.Max(2.0, hit.Bounds.Width * 0.28));
                dc.DrawRoundedRectangle(null, p.HoverRing, ringRect, rr, rr);
                DrawTooltip(dc, p, hit, width, height, ppd);
            }
        }

        private List<Display> CollectScreens()
        {
            List<Display> screens = ValidScreens(layout);
            if (focusScreenId == null)
            {
                return screens;
            }
            List<Display> filtered = new List<Display>();
            for (int i = 0; i < screens.Count; i++)
            {
                if (string.Equals(screens[i].Id ?? "", focusScreenId, StringComparison.Ordinal))
                {
                    filtered.Add(screens[i]);
                    break;
                }
            }
            if (filtered.Count == 0)
            {
                return screens;
            }
            return filtered;
        }

        private bool TryGetBounds(out double minX, out double minY, out double width, out double height)
        {
            minX = 0.0;
            minY = 0.0;
            width = 0.0;
            height = 0.0;
            List<Display> screens = CollectScreens();
            if (screens.Count == 0)
            {
                return false;
            }
            bool any = false;
            double x0 = 0.0, y0 = 0.0, x1 = 0.0, y1 = 0.0;
            for (int i = 0; i < screens.Count; i++)
            {
                Display d = screens[i];
                if (d == null || d.W <= 0 || d.H <= 0)
                {
                    continue;
                }
                double l = d.X;
                double t = d.Y;
                double r = (double)d.X + (double)d.W;
                double b = (double)d.Y + (double)d.H;
                if (!any)
                {
                    x0 = l;
                    y0 = t;
                    x1 = r;
                    y1 = b;
                    any = true;
                }
                else
                {
                    if (l < x0) x0 = l;
                    if (t < y0) y0 = t;
                    if (r > x1) x1 = r;
                    if (b > y1) y1 = b;
                }
            }
            if (!any)
            {
                return false;
            }
            minX = x0;
            minY = y0;
            width = x1 - x0;
            height = y1 - y0;
            return width > 0.0 && height > 0.0 &&
                !double.IsNaN(width) && !double.IsNaN(height) &&
                !double.IsInfinity(width) && !double.IsInfinity(height);
        }

        private double GetAspectRatio()
        {
            double minX, minY, w, h;
            if (TryGetBounds(out minX, out minY, out w, out h))
            {
                double aspect = w / h;
                if (aspect > 0.0 && !double.IsNaN(aspect) && !double.IsInfinity(aspect))
                {
                    return aspect;
                }
            }
            return 16.0 / 9.0;
        }

        private void DrawIcons(DrawingContext dc, Palette p, Display d, List<IconItem> icons,
            double iconBase, double minX, double minY, double originCtrlX, double originCtrlY, double scale, Rect mr, double ppd)
        {
            double stepMin = 0.0;
            if (d.StepX > 0 && d.StepY > 0)
            {
                stepMin = Math.Min(d.StepX, d.StepY);
            }
            else if (d.StepX > 0)
            {
                stepMin = d.StepX;
            }
            else if (d.StepY > 0)
            {
                stepMin = d.StepY;
            }

            double baseSize = Math.Max(iconBase,stepMin*.73);
            if (stepMin > 0.0 && baseSize > stepMin * 0.9)
            {
                baseSize = stepMin * 0.9;
            }
            if (baseSize < 8.0)
            {
                baseSize = 8.0;
            }

            double block = baseSize * scale;
            if (block < 2.0)
            {
                block = 2.0;
            }
            double maxBlock = Math.Min(mr.Width, mr.Height) * 0.65;
            if (maxBlock < 2.0)
            {
                maxBlock = 2.0;
            }
            if (block > maxBlock)
            {
                block = maxBlock;
            }

            double cellWidth=(d.StepX>0?d.StepX:iconBase*1.6)*scale;
            double cellHeight=(d.StepY>0?d.StepY:iconBase*2.0)*scale;
            bool captions=mr.Width>=18 && mr.Height>=130 && cellWidth>=18 && cellHeight>=22;
            double font=Math.Max(8.5,Math.Min(12.5,cellWidth*.235));
            int lineCount=cellHeight>=76 && cellWidth>=54?2:1;
            double lineHeight=Math.Ceiling(font*1.36);
            double textHeight=lineHeight*lineCount;
            double gap=cellHeight>=40?2:1;
            double originalSize=block;
            if (captions) block=Math.Min(block,cellHeight-textHeight-gap-2);
            int first=hits.Count;
            double corner = Math.Max(1.0, Math.Min(5.0, block * 0.24));
            double shadowOffset = Math.Max(0.4, block * 0.07);
            int toneCount = p.IconFills.Length;

            for (int i = 0; i < icons.Count; i++)
            {
                IconItem icon = icons[i];
                if (icon == null)
                {
                    continue;
                }
                if (!string.Equals(icon.Screen ?? "", d.Id ?? "", StringComparison.Ordinal))
                {
                    continue;
                }
                // IconItem.X/Y 为相对所属显示器工作区左上角的坐标。
                if (icon.X < 0 || icon.Y < 0)
                {
                    continue;
                }
                if (icon.X >= d.W || icon.Y >= d.H)
                {
                    continue;
                }

                double ix = originCtrlX + ((double)d.X + (double)icon.X - minX) * scale;
                double iy = originCtrlY + ((double)d.Y + (double)icon.Y - minY) * scale;
                if (captions)
                {
                    double measured=(d.StepX-2*d.OriginX)*scale;
                    double centerWidth=d.OriginX>0 && measured>cellWidth*.28 && measured<=cellWidth*.92 ? measured : originalSize;
                    ix=Math.Max(mr.Left,Math.Min(mr.Right-block,ix+(centerWidth-block)/2));
                    iy=Math.Max(mr.Top,Math.Min(mr.Bottom-block-textHeight-gap-2,iy));
                }
                Rect rect = new Rect(ix, iy, block, block);
                if (rect.Width <= 0.0 || rect.Height <= 0.0)
                {
                    continue;
                }

                var image = artwork == null ? null : artwork.Get(icon);
                if (image != null)
                {
                    dc.DrawImage(image,rect);
                }
                else
                {
                    int tone = ToneIndex(icon, toneCount);
                    if (block >= 4.0)
                    {
                        dc.DrawRoundedRectangle(p.IconShadow, null,
                            new Rect(rect.X, rect.Y + shadowOffset, rect.Width, rect.Height), corner, corner);
                    }
                    Sky.Icon(dc,rect,tone+i*7);
                }
                hits.Add(new IconHit(rect, NormalizeLabel(icon.Label)));
            }
            if (!captions) return;
            // Draw a name only in the space below its icon. Reserve occupied rectangles
            // before drawing to protect free-positioned icons as well as aligned grids.
            double width=Math.Min(mr.Width-2,cellWidth-2);
            for (int i=first; i<hits.Count; i++)
            {
                var hit=hits[i];
                var tile=hit.Bounds;
                double left=Math.Max(mr.Left+1,Math.Min(mr.Right-width-1,tile.X+(tile.Width-width)*.5));
                var box=new Rect(left,tile.Bottom+gap,width,textHeight);
                bool clear=true;
                for(int j=first;j<hits.Count;j++)
                {
                    if(j!=i && box.IntersectsWith(hits[j].Bounds)){clear=false;break;}
                }
                if(!clear) continue;
                var text=MakeText(hit.Label,font,UiFont,Brushes.Black,ppd);
                text.MaxLineCount=lineCount;
                text.MaxTextWidth=width;
                text.Trimming=TextTrimming.CharacterEllipsis;
                text.TextAlignment=TextAlignment.Center;
                double y=box.Y+Math.Max(0,(lineHeight-text.Height)/2);
                dc.PushOpacity(.76);
                dc.DrawText(text,new Point(left-.6,y+.6));
                dc.DrawText(text,new Point(left+.6,y+.6));
                dc.DrawText(text,new Point(left,y-.55));
                dc.Pop();
                text.SetForegroundBrush(Brushes.White);
                dc.DrawText(text,new Point(left,y));
                box.Height=Math.Min(textHeight,Math.Max(lineHeight,text.Height));
                hit.Bounds=Rect.Union(tile,box);
            }
        }

        private void DrawScreenLabels(DrawingContext dc, Palette p, List<Display> screens,
            List<Rect> rects, double width, double height, double ppd)
        {
            List<Rect> placed = new List<Rect>();
            for (int i = 0; i < screens.Count && i < rects.Count; i++)
            {
                Display d = screens[i];
                Rect mr = rects[i];
                int number = ScreenNumber(layout, d.Id);
                int count = CountIconsForScreen(layout, d.Id);
                StringBuilder sb = new StringBuilder();
                sb.Append("屏幕 ");
                sb.Append(number > 0 ? number.ToString(CultureInfo.InvariantCulture) : "?");
                if (d.Primary)
                {
                    sb.Append(" · 主屏");
                }
                sb.Append(" · ");
                sb.Append(count.ToString(CultureInfo.InvariantCulture));
                sb.Append(" 图标");
                FormattedText ft = MakeText(sb.ToString(), 10.5, d.Primary ? UiBoldFont : UiFont,
                    d.Primary ? p.BadgeFg : p.SecondaryBadgeFg, ppd);
                double bw = ft.WidthIncludingTrailingWhitespace + 12.0;
                double bh = ft.Height + 3.0;
                const double gap = 4.0;
                Rect[] candidates = new Rect[]
                {
                    new Rect(mr.X + (mr.Width - bw) / 2.0, mr.Top - bh - gap, bw, bh),
                    new Rect(mr.X + (mr.Width - bw) / 2.0, mr.Bottom + gap, bw, bh),
                    new Rect(mr.Right + gap, mr.Y + (mr.Height - bh) / 2.0, bw, bh),
                    new Rect(mr.Left - bw - gap, mr.Y + (mr.Height - bh) / 2.0, bw, bh)
                };
                bool found = false;
                Rect chosen = new Rect();
                for (int c = 0; c < candidates.Length; c++)
                {
                    Rect candidate = candidates[c];
                    if (candidate.X < 2.0 || candidate.Y < 2.0 ||
                        candidate.Right > width - 2.0 || candidate.Bottom > height - 2.0)
                    {
                        continue;
                    }
                    if (IntersectsAny(candidate, rects, i))
                    {
                        continue;
                    }
                    if (IntersectsAny(candidate, placed, -1))
                    {
                        continue;
                    }
                    chosen = candidate;
                    found = true;
                    break;
                }
                if (!found)
                {
                    // 空间不足时宁可不画标签，也不覆盖图标。
                    continue;
                }
                double rr = Math.Min(4.5, bh / 2.0);
                if (d.Primary)
                {
                    dc.DrawRoundedRectangle(p.BadgeBg, null, chosen, rr, rr);
                }
                else
                {
                    dc.DrawRoundedRectangle(p.SecondaryBadgeBg, p.SecondaryBadgeBorder, chosen, rr, rr);
                }
                dc.DrawText(ft, new Point(chosen.X + 6.0, chosen.Y + 1.5));
                placed.Add(chosen);
            }
        }

        private static bool IntersectsAny(Rect candidate, List<Rect> rects, int skipIndex)
        {
            Rect inflated = new Rect(candidate.X - 1.0, candidate.Y - 1.0,
                candidate.Width + 2.0, candidate.Height + 2.0);
            for (int i = 0; i < rects.Count; i++)
            {
                if (i == skipIndex)
                {
                    continue;
                }
                if (inflated.IntersectsWith(rects[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static void DrawTooltip(DrawingContext dc, Palette p, IconHit hit,
            double width, double height, double ppd)
        {
            double maxTextWidth = Math.Max(48.0, Math.Min(260.0, width - 28.0));
            FormattedText ft = MakeText(hit.Label, 12.0, UiFont, p.TooltipFg, ppd);
            ft.MaxTextWidth = maxTextWidth;
            ft.MaxTextHeight = Math.Max(16.0,height-18);
            ft.Trimming = TextTrimming.CharacterEllipsis;
            double padX = 8.0;
            double padY = 4.0;
            double tw = Math.Min(ft.WidthIncludingTrailingWhitespace, maxTextWidth) + padX * 2.0;
            double th = ft.Height + padY * 2.0;
            if (tw > width - 8.0)
            {
                tw = Math.Max(24.0, width - 8.0);
            }
            double x = hit.Bounds.X + hit.Bounds.Width / 2.0 - tw / 2.0;
            double y = hit.Bounds.Bottom + 7.0;
            if (y + th > height - 4.0)
            {
                y = hit.Bounds.Top - th - 7.0;
            }
            if (y < 4.0)
            {
                y = 4.0;
            }
            if (y + th > height - 4.0)
            {
                y = Math.Max(4.0, height - th - 4.0);
            }
            if (x < 4.0)
            {
                x = 4.0;
            }
            if (x + tw > width - 4.0)
            {
                x = width - tw - 4.0;
            }
            if (x < 4.0)
            {
                x = 4.0;
            }

            Rect tr = new Rect(x, y, tw, th);
            double rr = 5.0;
            dc.DrawRoundedRectangle(p.TooltipShadow, null,
                new Rect(tr.X, tr.Y + 1.5, tr.Width, tr.Height), rr, rr);
            dc.DrawRoundedRectangle(p.TooltipBg, p.TooltipBorder, tr, rr, rr);
            dc.DrawText(ft, new Point(tr.X + padX, tr.Y + padY));
        }

        private static void DrawPlaceholder(DrawingContext dc, Palette p, Rect area, double ppd)
        {
            double inset = Math.Min(area.Width, area.Height) * 0.07;
            if (inset < 3.0)
            {
                inset = 3.0;
            }
            double rw = area.Width - inset * 2.0;
            double rh = area.Height - inset * 2.0;
            if (rw <= 1.0 || rh <= 1.0)
            {
                return;
            }
            Rect r = new Rect(area.X + inset, area.Y + inset, rw, rh);
            double rad = Math.Min(12.0, Math.Min(rw, rh) * 0.1);
            dc.DrawRoundedRectangle(p.PlaceholderBg, p.PlaceholderBorder, r, rad, rad);

            double fs = Math.Max(10.0, Math.Min(14.0, Math.Min(area.Width, area.Height) * 0.085));
            FormattedText ft = MakeText("暂无布局数据", fs, UiFont, p.PlaceholderFg, ppd);
            double tx = area.X + (area.Width - ft.WidthIncludingTrailingWhitespace) / 2.0;
            double ty = area.Y + (area.Height - ft.Height) / 2.0;
            if (tx < area.X + 2.0) tx = area.X + 2.0;
            if (ty < area.Y + 2.0) ty = area.Y + 2.0;
            dc.DrawText(ft, new Point(tx, ty));
        }

        private int HitTestIcon(Point point)
        {
            for (int i = hits.Count - 1; i >= 0; i--)
            {
                Rect r = hits[i].Bounds;
                if (point.X >= r.X - 1.0 && point.X <= r.Right + 1.0 &&
                    point.Y >= r.Y - 1.0 && point.Y <= r.Bottom + 1.0)
                {
                    return i;
                }
            }
            return -1;
        }

        private double GetPixelsPerDip()
        {
            try
            {
                DpiScale scale = VisualTreeHelper.GetDpi(this);
                if (scale.PixelsPerDip > 0.0)
                {
                    return scale.PixelsPerDip;
                }
            }
            catch (Exception)
            {
            }
            return 1.0;
        }

        private static FormattedText MakeText(string text, double emSize, Typeface typeface, Brush brush, double ppd)
        {
            return new FormattedText(
                text ?? "",
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                emSize,
                brush,
                ppd);
        }

        private static int ToneIndex(IconItem icon, int count)
        {
            if (count <= 1)
            {
                return 0;
            }
            string key = (icon.Id ?? "") + "|" + (icon.Label ?? "");
            uint hash = 2166136261u;
            for (int i = 0; i < key.Length; i++)
            {
                unchecked
                {
                    hash ^= (uint)key[i];
                    hash *= 16777619u;
                }
            }
            return (int)(hash % (uint)count);
        }

        private static string NormalizeLabel(string raw)
        {
            string s = raw ?? "";
            StringBuilder sb = new StringBuilder(s.Length);
            bool pendingSpace = false;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (char.IsWhiteSpace(ch) || char.IsControl(ch))
                {
                    if (sb.Length > 0)
                    {
                        pendingSpace = true;
                    }
                    continue;
                }
                if (pendingSpace)
                {
                    sb.Append(' ');
                    pendingSpace = false;
                }
                sb.Append(ch);
            }
            string text = sb.ToString();
            if (text.Length == 0)
            {
                return "图标";
            }
            return text;
        }

        private static Palette BuildLightPalette()
        {
            Palette p = new Palette();
            p.PrimaryFill = Gradient3(0xF7FCFB, 0xD8EFEA, 0xB7E0D7);
            p.SecondaryFill = Gradient3(0xFFFFFF, 0xEAF2F8, 0xD6E3EE);
            p.PrimaryBorder = MakePen(0xFF0B6E63, 1.8);
            p.SecondaryBorder = MakePen(0xFF7E93A8, 1.2);
            p.GridPen = MakePen(0x3D1A645B, 0.9);
            p.ShadowSoft = MakeSolid(0x12183B35);
            p.Shadow = MakeSolid(0x1E183B35);
            p.BadgeBg = MakeSolid(0xFF0F6359);
            p.SecondaryBadgeBg = MakeSolid(0xF2FFFFFF);
            p.SecondaryBadgeBorder = MakePen(0x8090A8A0, 0.9);
            p.BadgeFg = MakeSolid(0xFFFFFFFF);
            p.SecondaryBadgeFg = MakeSolid(0xFF31564F);
            p.PrimaryDot = MakeSolid(0xFF0F6359);
            p.IconFills = new Brush[]
            {
                Gradient2(0x4FBFAF, 0x1C8377),
                Gradient2(0x6BA9DB, 0x2D6EA6),
                Gradient2(0x7FBE8E, 0x3F8050),
                Gradient2(0xD4B06A, 0x9C7523),
                Gradient2(0x8C9BD0, 0x4B5A9A),
                Gradient2(0x55BFC8, 0x1E8791)
            };
            p.IconShadow = MakeSolid(0x30123B35);
            p.IconBorder = MakePen(0x5210302A, 0.6);
            p.IconGlyph = MakeSolid(0xD9FFFFFF);
            p.HoverRing = MakePen(0xFF0F6359, 1.8);
            p.TooltipBg = MakeSolid(0xFF17322D);
            p.TooltipBorder = MakePen(0xFF3B9A8D, 1.0);
            p.TooltipFg = MakeSolid(0xFFF3FCFA);
            p.TooltipShadow = MakeSolid(0x4010201C);
            p.PlaceholderBg = MakeSolid(0x55E7F5F1);
            p.PlaceholderBorder = MakePen(0xFFA9D2C8, 1.0);
            p.PlaceholderFg = MakeSolid(0xFF4F716A);
            return p;
        }

        private static Palette BuildDarkPalette()
        {
            Palette p = new Palette();
            p.PrimaryFill = Gradient3(0x223840, 0x1A2E35, 0x14252B);
            p.SecondaryFill = Gradient3(0x1E2B36, 0x17232D, 0x121B24);
            p.PrimaryBorder = MakePen(0xFF63D0BF, 1.8);
            p.SecondaryBorder = MakePen(0xFF7B97AC, 1.2);
            p.GridPen = MakePen(0x4A9AD8CC, 0.9);
            p.ShadowSoft = MakeSolid(0x4010201C);
            p.Shadow = MakeSolid(0x6B0A1614);
            p.BadgeBg = MakeSolid(0xFF0E6A5E);
            p.SecondaryBadgeBg = MakeSolid(0xF21D2E38);
            p.SecondaryBadgeBorder = MakePen(0x997391A0, 0.9);
            p.BadgeFg = MakeSolid(0xFFFFFFFF);
            p.SecondaryBadgeFg = MakeSolid(0xFFC7DCEA);
            p.PrimaryDot = MakeSolid(0xFF63D0BF);
            p.IconFills = new Brush[]
            {
                Gradient2(0x63D0C0, 0x2A9689),
                Gradient2(0x7FC4EE, 0x3A80B8),
                Gradient2(0x8FD3A1, 0x4E9460),
                Gradient2(0xE6C37F, 0xA98536),
                Gradient2(0xA9B7E5, 0x6677B8),
                Gradient2(0x6CD4DB, 0x2F9CA6)
            };
            p.IconShadow = MakeSolid(0x5410201C);
            p.IconBorder = MakePen(0x6B061210, 0.6);
            p.IconGlyph = MakeSolid(0xD9FFFFFF);
            p.HoverRing = MakePen(0xFF8BE5D7, 1.8);
            p.TooltipBg = MakeSolid(0xFF0E2420);
            p.TooltipBorder = MakePen(0xFF58B7A9, 1.0);
            p.TooltipFg = MakeSolid(0xFFF3FCFA);
            p.TooltipShadow = MakeSolid(0x6610201C);
            p.PlaceholderBg = MakeSolid(0x1FFFFFFF);
            p.PlaceholderBorder = MakePen(0xFF5F9088, 1.0);
            p.PlaceholderFg = MakeSolid(0xFFA9D3CA);
            return p;
        }

        private static Brush Gradient2(uint top, uint bottom)
        {
            LinearGradientBrush brush = new LinearGradientBrush(
                Rgb(top),
                Rgb(bottom),
                new Point(0.15, 0.0),
                new Point(0.85, 1.0));
            brush.Freeze();
            return brush;
        }

        private static Brush Gradient3(uint c0, uint c1, uint c2)
        {
            LinearGradientBrush brush = new LinearGradientBrush();
            brush.StartPoint = new Point(0.0, 0.0);
            brush.EndPoint = new Point(1.0, 1.0);
            brush.GradientStops.Add(new GradientStop(Rgb(c0), 0.0));
            brush.GradientStops.Add(new GradientStop(Rgb(c1), 0.52));
            brush.GradientStops.Add(new GradientStop(Rgb(c2), 1.0));
            brush.Freeze();
            return brush;
        }

        private static SolidColorBrush MakeSolid(uint argb)
        {
            SolidColorBrush brush = new SolidColorBrush(Argb(argb));
            brush.Freeze();
            return brush;
        }

        private static Pen MakePen(uint argb, double thickness)
        {
            Pen pen = new Pen(MakeSolid(argb), thickness);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;
            pen.Freeze();
            return pen;
        }

        private static Color Rgb(uint value)
        {
            return Color.FromRgb(
                (byte)((value >> 16) & 0xFFu),
                (byte)((value >> 8) & 0xFFu),
                (byte)(value & 0xFFu));
        }

        private static Color Argb(uint value)
        {
            return Color.FromArgb(
                (byte)((value >> 24) & 0xFFu),
                (byte)((value >> 16) & 0xFFu),
                (byte)((value >> 8) & 0xFFu),
                (byte)(value & 0xFFu));
        }
    }
}
