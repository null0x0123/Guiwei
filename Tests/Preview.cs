using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Guiwei
{
    /// <summary>
    /// 离屏预览与演示数据：仅构造演示模式 Controller，不启动真实程序入口，不调用 Window.Show。
    /// </summary>
    public class Preview
    {
        private static readonly string[] DemoCategories = new string[]
        {
            "计划", "报表", "相册", "项目",
            "简报", "笔记", "图表", "资料"
        };

        private static readonly string[] DemoExtensions = new string[]
        {
            ".docx", ".xlsx", ".png", "", ".pptx", ".txt", ".svg", ".pdf"
        };

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if (args == null || args.Length < 1 || args[0] == null || args[0].Trim().Length == 0)
                {
                    Console.Error.WriteLine("用法: Preview <输出目录>");
                    return 2;
                }

                string outDir = Path.GetFullPath(args[0].Trim());
                Directory.CreateDirectory(outDir);

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                Controller ctl = new Controller(Sample(), Demo());
                ForceDemo(ctl);
                MainWindow win = new MainWindow(ctl);
                win.RefreshData();
                PumpDispatcher();

                double pageW, pageH;
                ChoosePageSize(win, out pageW, out pageH);

                for (int page = 0; page < 4; page++)
                {
                    win.RefreshData();
                    win.ShowPage(page);
                    PumpDispatcher();
                    string file = Path.Combine(outDir, page.ToString(CultureInfo.InvariantCulture) + ".png");
                    RenderWindowPage(win, pageW, pageH, file);
                    Console.WriteLine("已输出 " + file);
                }

                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                var settingsScroll=(ScrollViewer)typeof(MainWindow).GetField("_contentScroll",flags).GetValue(win);
                settingsScroll.ScrollToEnd();
                PumpDispatcher();
                RenderWindowPage(win,pageW,pageH,Path.Combine(outDir,"commands-default.png"));
                var toggle=(CheckBox)typeof(MainWindow).GetField("_commandSwitch",flags).GetValue(win);
                ((TextBox)typeof(MainWindow).GetField("_commandName",flags).GetValue(win)).Text="gw, 归位, desk";
                ((TextBox)typeof(MainWindow).GetField("_undoName",flags).GetValue(win)).Text="gwz, 撤销, 回退";
                ((TextBox)typeof(MainWindow).GetField("_saveName",flags).GetValue(win)).Text="gws, 保存布局, 记住";
                toggle.IsChecked=true;
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ((FrameworkElement)typeof(MainWindow).GetField("_toast",flags).GetValue(win)).Visibility=Visibility.Collapsed;
                var scroll=(ScrollViewer)typeof(MainWindow).GetField("_contentScroll",flags).GetValue(win);
                scroll.ScrollToEnd();
                PumpDispatcher();
                RenderWindowPage(win,pageW,pageH,Path.Combine(outDir,"commands.png"));
                Window motionWindow=win.BuildMotionWindow(1);
                RenderWindowPage(motionWindow,812,572,Path.Combine(outDir,"motion.png"));
                Library lightSample=Sample();
                lightSample.Settings.Appearance=Options.AppearanceLight;
                var lightCtl=new Controller(lightSample,Demo());
                ForceDemo(lightCtl);
                var lightWin=new MainWindow(lightCtl);
                lightWin.RefreshData(); lightWin.ShowPage(0); PumpDispatcher();
                RenderWindowPage(lightWin,pageW,pageH,Path.Combine(outDir,"light.png"));

                // 首用状态：空资料库配合演示实时布局，仍为离线演示模式。
                try
                {
                    Library fresh = new Library();
                    Controller firstCtl = new Controller(fresh, Demo());
                    ForceDemo(firstCtl);
                    MainWindow firstWin = new MainWindow(firstCtl);
                    firstWin.RefreshData();
                    firstWin.ShowPage(0);
                    PumpDispatcher();
                    string file = Path.Combine(outDir, "first-use.png");
                    RenderWindowPage(firstWin, pageW, pageH, file);
                    Console.WriteLine("已输出 " + file);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("警告: 首用画面未能输出: " + ex.Message);
                }

                // 最小宽度：优先采用窗口 MinWidth，未设置时尝试 960。
                try
                {
                    double minW = 960.0;
                    if (!double.IsNaN(win.MinWidth) && !double.IsInfinity(win.MinWidth) &&
                        win.MinWidth >= 420.0 && win.MinWidth <= 2600.0)
                    {
                        minW = win.MinWidth;
                    }
                    if (minW > pageW)
                    {
                        minW = pageW;
                    }
                    double minH = pageH;
                    if (!double.IsNaN(win.MinHeight) && !double.IsInfinity(win.MinHeight) &&
                        win.MinHeight > minH && win.MinHeight <= 1800.0)
                    {
                        minH = win.MinHeight;
                    }
                    win.RefreshData();
                    win.ShowPage(0);
                    PumpDispatcher();
                    string file = Path.Combine(outDir, "min-width.png");
                    RenderWindowPage(win, minW, minH, file);
                    Console.WriteLine("已输出 " + file);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("警告: 最小宽度画面未能输出: " + ex.Message);
                }

                try
                {
                    app.Shutdown();
                }
                catch (Exception)
                {
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.ToString());
                return 1;
            }
        }

        /// <summary>约 70 个模拟图标的演示布局：2560x1392，Step 75x84，Origin 17,2，Size 41，四角成块、中间留白。</summary>
        public static Layout Demo()
        {
            Layout l = MakeSingleDemoLayout(Ticks(0, 0), false, true);
            Display d = l.Screens[0];
            List<IconItem> icons = MakeIconSet(72, "demo");
            int idx = 0;

            // 左上 5x4 = 20
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            // 右上 5x4 = 20
            for (int row = 0; row < 4; row++)
            {
                for (int col = 29; col <= 33; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            // 左下 4x4 = 16
            for (int row = 12; row <= 15; row++)
            {
                for (int col = 0; col <= 3; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            // 右下 4x4 = 16
            for (int row = 12; row <= 15; row++)
            {
                for (int col = 30; col <= 33; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        /// <summary>测试资料库：通用布局、2 个专属方案、5 条不同历史与撤销快照。</summary>
        public static Library Sample()
        {
            Library lib = new Library();
            Options opt = new Options();
            opt.Startup = true;
            opt.Poll = 10;
            opt.Stable = 60;
            opt.Hotkey = "Ctrl+Alt+Shift+D";
            opt.Paused = false;
            lib.Settings = opt;

            Layout demo = Demo();
            Layout common = MakeCommonLayout();
            lib.Common = common;

            Profile dedicated = new Profile();
            dedicated.Key = State.Key(demo);
            dedicated.Title = "演示主屏方案";
            dedicated.Saved = MakeDedicatedLayout();
            lib.Profiles.Add(dedicated);

            Layout dual = MakeDualProfileLayout();
            Profile dualProfile = new Profile();
            dualProfile.Key = State.Key(dual);
            dualProfile.Title = "演示双屏方案";
            dualProfile.Saved = dual;
            lib.Profiles.Add(dualProfile);

            lib.History.Add(MakeHistoryTopRows());
            lib.History.Add(MakeHistoryDual());
            lib.History.Add(MakeHistoryVertical());
            lib.History.Add(MakeHistoryCorners());
            lib.History.Add(MakeHistoryLaptop());
            lib.History[1].Source = Layout.SourceManualDedicated;
            lib.History[3].Source = Layout.SourceManualCommon;

            lib.Undo = MakeUndoLayout();
            return lib;
        }

        private static void ForceDemo(Controller ctl)
        {
            if (ctl == null)
            {
                throw new ArgumentNullException("ctl");
            }
            if (!ctl.Demo)
            {
                ctl.Demo = true;
            }
        }

        private static void ChoosePageSize(MainWindow win, out double width, out double height)
        {
            width = 1280.0;
            height = 840.0;
            if (!double.IsNaN(win.Width) && !double.IsInfinity(win.Width) && win.Width >= 800.0 && win.Width <= 2600.0)
            {
                width = win.Width;
            }
            if (!double.IsNaN(win.Height) && !double.IsInfinity(win.Height) && win.Height >= 560.0 && win.Height <= 1800.0)
            {
                height = win.Height;
            }
            if (!double.IsNaN(win.MinWidth) && !double.IsInfinity(win.MinWidth) && win.MinWidth > width && win.MinWidth <= 2600.0)
            {
                width = win.MinWidth;
            }
            if (!double.IsNaN(win.MinHeight) && !double.IsInfinity(win.MinHeight) && win.MinHeight > height && win.MinHeight <= 1800.0)
            {
                height = win.MinHeight;
            }
        }

        private static void PumpDispatcher()
        {
            try
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                if (dispatcher == null)
                {
                    return;
                }
                DispatcherFrame frame = new DispatcherFrame();
                dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate()
                {
                    frame.Continue = false;
                }));
                Dispatcher.PushFrame(frame);
            }
            catch (Exception)
            {
            }
        }

        private static void RenderWindowPage(Window win, double width, double height, string path)
        {
            if (win == null)
            {
                throw new ArgumentNullException("win");
            }
            if (width < 1.0)
            {
                width = 1.0;
            }
            if (height < 1.0)
            {
                height = 1.0;
            }

            try
            {
                win.WindowStartupLocation = WindowStartupLocation.Manual;
                win.Left = -30000.0;
                win.Top = -30000.0;
                win.ShowInTaskbar = false;
                win.ShowActivated = false;
                win.Width = width;
                win.Height = height;
            }
            catch (Exception)
            {
            }

            // 让窗口模板与布局在离屏状态完成，供 ShowPage 中依赖 ActualWidth/Height 的逻辑使用。
            try
            {
                win.ApplyTemplate();
                ApplyTemplatesDeep(win);
                win.InvalidateMeasure();
                win.InvalidateArrange();
                win.Measure(new Size(width, height));
                win.Arrange(new Rect(0.0, 0.0, width, height));
                win.UpdateLayout();
            }
            catch (Exception)
            {
            }
            PumpDispatcher();

            UIElement root = win.Content as UIElement;
            Brush background = win.Background;
            if (root == null)
            {
                RenderElementOrThrow(win, background ?? Brushes.White, width, height, path, true);
                return;
            }
            if (background == null)
            {
                Panel panel = root as Panel;
                if (panel != null)
                {
                    background = panel.Background;
                }
            }
            if (background == null)
            {
                background = Brushes.White;
            }

            bool hasContent;
            RenderTargetBitmap bmp = RenderOffscreen(root, null, width, height, out hasContent);
            if (hasContent)
            {
                SavePng(bmp, path);
                return;
            }

            // 后备路径：直接渲染已完成模板的 Window 视觉树。
            RenderElementOrThrow(win, background, width, height, path, true);
        }

        private static void RenderElementOrThrow(UIElement element, Brush background,
            double width, double height, string path, bool isWindow)
        {
            if (isWindow)
            {
                try
                {
                    FrameworkElement fe = element as FrameworkElement;
                    if (fe != null)
                    {
                        fe.ApplyTemplate();
                    }
                    ApplyTemplatesDeep(element);
                }
                catch (Exception)
                {
                }
            }
            bool hasContent;
            RenderTargetBitmap bmp = RenderOffscreen(element, background, width, height, out hasContent);
            if (!hasContent)
            {
                throw new InvalidOperationException("离屏渲染结果为空: " + path);
            }
            SavePng(bmp, path);
        }

        private static RenderTargetBitmap RenderOffscreen(UIElement element, Brush background,
            double width, double height, out bool hasContent)
        {
            if (element == null)
            {
                throw new ArgumentNullException("element");
            }
            ApplyTemplatesDeep(element);
            element.InvalidateMeasure();
            element.InvalidateArrange();
            element.Measure(new Size(width, height));
            element.Arrange(new Rect(0.0, 0.0, width, height));
            element.UpdateLayout();
            ApplyTemplatesDeep(element);
            element.InvalidateMeasure();
            element.InvalidateArrange();
            element.Measure(new Size(width, height));
            element.Arrange(new Rect(0.0, 0.0, width, height));
            element.UpdateLayout();

            int pixelW = (int)Math.Ceiling(width);
            int pixelH = (int)Math.Ceiling(height);
            if (pixelW < 1)
            {
                pixelW = 1;
            }
            if (pixelH < 1)
            {
                pixelH = 1;
            }

            RenderTargetBitmap bmp = new RenderTargetBitmap(pixelW, pixelH, 96.0, 96.0, PixelFormats.Pbgra32);
            if (background != null)
            {
                DrawingVisual bgVisual = new DrawingVisual();
                using (DrawingContext dc = bgVisual.RenderOpen())
                {
                    dc.DrawRectangle(background, null, new Rect(0.0, 0.0, width, height));
                }
                bmp.Render(bgVisual);
            }
            bmp.Render(element);
            hasContent = HasVisibleContent(bmp);
            return bmp;
        }

        private static void ApplyTemplatesDeep(DependencyObject node)
        {
            if (node == null)
            {
                return;
            }
            FrameworkElement fe = node as FrameworkElement;
            if (fe != null)
            {
                try
                {
                    fe.ApplyTemplate();
                }
                catch (Exception)
                {
                }
            }
            int count = 0;
            try
            {
                count = VisualTreeHelper.GetChildrenCount(node);
            }
            catch (Exception)
            {
                count = 0;
            }
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = null;
                try
                {
                    child = VisualTreeHelper.GetChild(node, i);
                }
                catch (Exception)
                {
                    child = null;
                }
                if (child != null)
                {
                    ApplyTemplatesDeep(child);
                }
            }
        }

        private static bool HasVisibleContent(RenderTargetBitmap bmp)
        {
            int w = bmp.PixelWidth;
            int h = bmp.PixelHeight;
            if (w <= 0 || h <= 0)
            {
                return false;
            }
            int stride = w * 4;
            byte[] pixels = new byte[stride * h];
            bmp.CopyPixels(pixels, stride, 0);
            int total = w * h;
            int opaque = 0;
            int different = 0;
            bool hasFirst = false;
            byte b0 = 0, g0 = 0, r0 = 0;
            for (int i = 0; i < total; i++)
            {
                int o = i * 4;
                byte b = pixels[o];
                byte g = pixels[o + 1];
                byte r = pixels[o + 2];
                byte a = pixels[o + 3];
                if (a < 8)
                {
                    continue;
                }
                opaque++;
                if (!hasFirst)
                {
                    b0 = b;
                    g0 = g;
                    r0 = r;
                    hasFirst = true;
                }
                else if (b != b0 || g != g0 || r != r0)
                {
                    different++;
                }
            }
            if (opaque < (total * 3) / 4)
            {
                return false;
            }
            return different >= 32;
        }

        private static void SavePng(RenderTargetBitmap bitmap, string path)
        {
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                encoder.Save(stream);
            }
        }

        private static void Place(IconItem icon, Display d, int col, int row)
        {
            icon.Screen = d.Id;
            icon.X = d.OriginX + col * d.StepX;
            icon.Y = d.OriginY + row * d.StepY;
        }

        private static List<IconItem> MakeIconSet(int count, string idPrefix)
        {
            List<IconItem> list = new List<IconItem>();
            for (int i = 0; i < count; i++)
            {
                int category = i % DemoCategories.Length;
                string label = DemoCategories[category] + " " + (i + 1).ToString("00", CultureInfo.InvariantCulture);
                string ext = DemoExtensions[category];
                string folder = DemoCategories[category];
                string path;
                if (ext.Length == 0)
                {
                    path = @"C:\GuiweiDemo\" + idPrefix + @"\" + folder + @"\" + label;
                }
                else
                {
                    path = @"C:\GuiweiDemo\" + idPrefix + @"\" + folder + @"\" + label + ext;
                }

                IconItem icon = new IconItem();
                icon.Id = idPrefix + "-" + (i + 1).ToString("000", CultureInfo.InvariantCulture);
                icon.Path = path;
                icon.Label = label;
                icon.Screen = "";
                icon.X = 0;
                icon.Y = 0;
                list.Add(icon);
            }
            return list;
        }

        private static Display MakeDisplay(string id, string name, bool primary,
            int x, int y, int w, int h, int dpi, int stepX, int stepY, int originX, int originY)
        {
            Display d = new Display();
            d.Id = id;
            d.Name = name;
            d.Primary = primary;
            d.X = x;
            d.Y = y;
            d.W = w;
            d.H = h;
            d.Dpi = dpi;
            d.StepX = stepX;
            d.StepY = stepY;
            d.OriginX = originX;
            d.OriginY = originY;
            return d;
        }

        private static Layout MakeSingleDemoLayout(long utc, bool auto, bool snap)
        {
            Layout l = new Layout();
            l.Utc = utc;
            l.Size = 41;
            l.Auto = auto;
            l.Snap = snap;
            l.Screens.Add(MakeDisplay("DEMO-MAIN", "演示主屏", true, 0, 0, 2560, 1392, 96, 75, 84, 17, 2));
            return l;
        }

        private static Layout MakeCommonLayout()
        {
            Layout l = MakeSingleDemoLayout(Ticks(0, 0), false, true);
            Display d = l.Screens[0];
            List<IconItem> icons = MakeIconSet(72, "demo");
            int idx = 0;
            // 类似系统自动排列：按列从上到下（每列 16 行），左起 4 整列加第 5 列 8 个。
            for (int col = 0; col < 5 && idx < icons.Count; col++)
            {
                for (int row = 0; row < 16 && idx < icons.Count; row++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static Layout MakeDedicatedLayout()
        {
            Layout l = MakeSingleDemoLayout(Ticks(0, 0), false, true);
            Display d = l.Screens[0];
            List<IconItem> icons = MakeIconSet(72, "demo");
            int idx = 0;
            // 居中 8x9 整齐方块（列 13..20，行 4..12）。
            for (int row = 4; row <= 12; row++)
            {
                for (int col = 13; col <= 20; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static Layout MakeUndoLayout()
        {
            Layout l = MakeSingleDemoLayout(Ticks(0, 3), false, true);
            Display d = l.Screens[0];
            List<IconItem> icons = MakeIconSet(72, "demo");
            int idx = 0;
            for (int row = 0; row <= 5; row++)
            {
                for (int col = 0; col <= 5; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            for (int row = 10; row <= 15; row++)
            {
                for (int col = 28; col <= 33; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static Layout MakeHistoryTopRows()
        {
            Layout l = MakeSingleDemoLayout(Ticks(0, 1), false, true);
            Display d = l.Screens[0];
            List<IconItem> icons = MakeIconSet(72, "demo");
            int idx = 0;
            // 顶部两整行加第三行 4 个。
            for (int row = 0; row <= 2 && idx < icons.Count; row++)
            {
                for (int col = 0; col <= 33 && idx < icons.Count; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static Layout MakeHistoryDual()
        {
            Layout l = new Layout();
            l.Utc = Ticks(0, 4);
            l.Size = 41;
            l.Auto = false;
            l.Snap = true;
            Display left = MakeDisplay("DEMO-L1", "演示主屏", true, 0, 0, 1920, 1080, 96, 75, 84, 17, 2);
            Display right = MakeDisplay("DEMO-R1", "演示副屏", false, 1920, 28, 1280, 1024, 96, 75, 84, 17, 2);
            l.Screens.Add(left);
            l.Screens.Add(right);
            List<IconItem> icons = MakeIconSet(44, "hist2");
            int idx = 0;
            // 主屏左上 7x4 = 28
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 7; col++)
                {
                    Place(icons[idx++], left, col, row);
                }
            }
            // 副屏右上 4x4 = 16（列 13..16）
            for (int row = 0; row < 4; row++)
            {
                for (int col = 13; col <= 16; col++)
                {
                    Place(icons[idx++], right, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static Layout MakeHistoryVertical()
        {
            Layout l = new Layout();
            l.Utc = Ticks(0, 9);
            l.Size = 41;
            l.Auto = false;
            l.Snap = true;
            Display main = MakeDisplay("DEMO-L1", "演示主屏", true, 0, 0, 1920, 1080, 96, 75, 84, 17, 2);
            Display vertical = MakeDisplay("DEMO-V1", "竖屏副屏", false, -1080, 0, 1080, 1920, 96, 75, 84, 17, 2);
            l.Screens.Add(main);
            l.Screens.Add(vertical);
            List<IconItem> icons = MakeIconSet(44, "hist3");
            int idx = 0;
            // 主屏右下 5x4 = 20（列 20..24，行 9..12）
            for (int row = 9; row <= 12; row++)
            {
                for (int col = 20; col <= 24; col++)
                {
                    Place(icons[idx++], main, col, row);
                }
            }
            // 左置竖屏左上 4x6 = 24
            for (int row = 0; row < 6; row++)
            {
                for (int col = 0; col < 4; col++)
                {
                    Place(icons[idx++], vertical, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static Layout MakeHistoryCorners()
        {
            Layout l = new Layout();
            l.Utc = Ticks(1, 2);
            l.Size = 41;
            l.Auto = false;
            l.Snap = false;
            Display d = MakeDisplay("DEMO-L1", "演示主屏", true, 0, 0, 1920, 1080, 96, 75, 84, 17, 2);
            l.Screens.Add(d);
            List<IconItem> icons = MakeIconSet(36, "hist4");
            int idx = 0;
            for (int row = 0; row <= 2; row++)
            {
                for (int col = 0; col <= 2; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            for (int row = 0; row <= 2; row++)
            {
                for (int col = 22; col <= 24; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            for (int row = 10; row <= 12; row++)
            {
                for (int col = 0; col <= 2; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            for (int row = 10; row <= 12; row++)
            {
                for (int col = 22; col <= 24; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static Layout MakeHistoryLaptop()
        {
            Layout l = new Layout();
            l.Utc = Ticks(2, 6);
            l.Size = 41;
            l.Auto = false;
            l.Snap = true;
            Display d = MakeDisplay("DEMO-P1", "演示笔记本屏", true, 0, 0, 1366, 768, 96, 75, 84, 17, 2);
            l.Screens.Add(d);
            List<IconItem> icons = MakeIconSet(20, "hist5");
            int idx = 0;
            for (int row = 0; row < 5; row++)
            {
                for (int col = 0; col < 4; col++)
                {
                    Place(icons[idx++], d, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static Layout MakeDualProfileLayout()
        {
            Layout l = new Layout();
            l.Utc = Ticks(0, 2);
            l.Size = 41;
            l.Auto = false;
            l.Snap = true;
            Display left = MakeDisplay("DEMO-L1", "演示主屏", true, 0, 0, 1920, 1080, 96, 75, 84, 17, 2);
            Display right = MakeDisplay("DEMO-R1", "演示副屏", false, 1920, 28, 1280, 1024, 96, 75, 84, 17, 2);
            l.Screens.Add(left);
            l.Screens.Add(right);
            List<IconItem> icons = MakeIconSet(40, "dual");
            int idx = 0;
            // 主屏左上 5x6 = 30
            for (int row = 0; row < 6; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    Place(icons[idx++], left, col, row);
                }
            }
            // 副屏左上 5x2 = 10
            for (int row = 0; row < 2; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    Place(icons[idx++], right, col, row);
                }
            }
            l.Icons.AddRange(icons);
            return l;
        }

        private static long Ticks(int daysAgo, int hoursAgo)
        {
            DateTime t = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
            return t.AddDays(-daysAgo).AddHours(-hoursAgo).Ticks;
        }
    }
}
