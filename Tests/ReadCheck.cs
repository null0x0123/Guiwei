using System;
using System.Collections.Generic;

namespace Guiwei
{
    public class ReadCheck
    {
        [STAThread]
        public static int Main()
        {
            try
            {
                Layout a = DesktopShell.Read();
                Layout b = DesktopShell.Read();
                if (a == null || b == null)
                {
                    throw new InvalidOperationException("DesktopShell.Read returned null");
                }

                bool same = SameLayout(a, b);
                Plan plan = Engine.Build(a, b);
                if (plan == null)
                {
                    throw new InvalidOperationException("Engine.Build returned null");
                }

                int screenCount = a.Screens == null ? 0 : a.Screens.Count;
                int iconCount = a.Icons == null ? 0 : a.Icons.Count;
                int invalid = CountInvalid(a);
                int uniqueScreenIds = CountUniqueScreenIds(a);
                int uniqueIconIds = CountUniqueIconIds(a);

                Console.WriteLine("两次读取一致: " + (same ? "True" : "False"));
                Console.WriteLine("屏幕总数: " + screenCount.ToString());
                if (a.Screens != null)
                {
                    for (int i = 0; i < a.Screens.Count; i++)
                    {
                        Display d = a.Screens[i];
                        if (d == null)
                        {
                            Console.WriteLine("  屏" + (i + 1).ToString() + ": <null>");
                            continue;
                        }
                        Console.WriteLine("  屏" + (i + 1).ToString()
                            + ": DPI=" + d.Dpi.ToString()
                            + " step=" + d.StepX.ToString() + "x" + d.StepY.ToString()
                            + " origin=(" + d.OriginX.ToString() + "," + d.OriginY.ToString() + ")"
                            + " 工作区=(" + d.X.ToString() + "," + d.Y.ToString() + "," + d.W.ToString() + "," + d.H.ToString() + ")");
                    }
                }
                Console.WriteLine("图标总数: " + iconCount.ToString());
                Console.WriteLine("Auto Snap Size: Auto=" + a.Auto.ToString()
                    + " Snap=" + a.Snap.ToString()
                    + " Size=" + a.Size.ToString());
                Console.WriteLine("唯一ID数: 屏=" + uniqueScreenIds.ToString()
                    + " 图标=" + uniqueIconIds.ToString());
                Console.WriteLine("无效点个数: " + invalid.ToString());
                Console.WriteLine("Moves: " + plan.Moves.ToString());
                // The optional live test only reads the icon layer into memory. It never
                // starts the watchdog, changes opacity, repositions icons, or saves images.
                IntPtr view = DesktopPlane.View();
                IntPtr list = DesktopPlane.List(view);
                if (DesktopPlane.SelectLayer(view) != IntPtr.Zero && list != IntPtr.Zero && a.Icons.Count > 0)
                {
                    try
                    {
                        var sprites = Flight.Build(a, a, true);
                        using (var atlas = new Surface(Surface.Bounds(list)))
                        {
                            bool exact = Flight.Capture(atlas, list, sprites);
                            Console.WriteLine("原生透明图标层可用: " + exact);
                            if (exact) Console.WriteLine("原生图标单元数: " + sprites.Count);
                        }
                    }
                    catch (Exception e) { Console.WriteLine("跳过图标层检查: " + e.GetType().Name); }
                }

                var elapsed=System.Diagnostics.Stopwatch.StartNew();
                var previews=PreviewIcons.Collect(a);
                Console.WriteLine("预览读取图标数: "+previews.Count+"/"+iconCount+"  用时 "+elapsed.ElapsedMilliseconds+" ms");
                foreach (var image in previews.Values) if (!image.IsFrozen || image.PixelWidth<1) return 1;
                if (!same || plan.Moves != 0)
                {
                    return 1;
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                return 1;
            }
        }

        private static bool SameLayout(Layout a, Layout b)
        {
            if (object.ReferenceEquals(a, b))
            {
                return true;
            }
            if (a == null || b == null)
            {
                return false;
            }
            if (a.Size != b.Size || a.Auto != b.Auto || a.Snap != b.Snap)
            {
                return false;
            }

            int ac = a.Screens == null ? 0 : a.Screens.Count;
            int bc = b.Screens == null ? 0 : b.Screens.Count;
            if (ac != bc)
            {
                return false;
            }
            for (int i = 0; i < ac; i++)
            {
                Display x = a.Screens[i];
                Display y = b.Screens[i];
                if (x == null || y == null)
                {
                    if (!object.ReferenceEquals(x, y))
                    {
                        return false;
                    }
                    continue;
                }
                if (x.Id != y.Id || x.Name != y.Name || x.Primary != y.Primary
                    || x.X != y.X || x.Y != y.Y || x.W != y.W || x.H != y.H
                    || x.Dpi != y.Dpi || x.StepX != y.StepX || x.StepY != y.StepY
                    || x.OriginX != y.OriginX || x.OriginY != y.OriginY)
                {
                    return false;
                }
            }

            int ai = a.Icons == null ? 0 : a.Icons.Count;
            int bi = b.Icons == null ? 0 : b.Icons.Count;
            if (ai != bi)
            {
                return false;
            }
            for (int i = 0; i < ai; i++)
            {
                IconItem x = a.Icons[i];
                IconItem y = b.Icons[i];
                if (x == null || y == null)
                {
                    if (!object.ReferenceEquals(x, y))
                    {
                        return false;
                    }
                    continue;
                }
                if (x.Id != y.Id || x.Path != y.Path || x.Label != y.Label
                    || x.Screen != y.Screen || x.X != y.X || x.Y != y.Y)
                {
                    return false;
                }
            }
            return true;
        }

        private static int CountInvalid(Layout layout)
        {
            int invalid = 0;
            if (layout == null || layout.Icons == null)
            {
                return 0;
            }
            for (int i = 0; i < layout.Icons.Count; i++)
            {
                IconItem icon = layout.Icons[i];
                if (icon == null)
                {
                    invalid++;
                    continue;
                }
                Display screen = null;
                if (layout.Screens != null)
                {
                    for (int k = 0; k < layout.Screens.Count; k++)
                    {
                        Display d = layout.Screens[k];
                        if (d != null && d.Id == icon.Screen)
                        {
                            screen = d;
                            break;
                        }
                    }
                }
                if (screen == null)
                {
                    invalid++;
                    continue;
                }
                if (icon.X < screen.X || icon.X >= screen.X + screen.W
                    || icon.Y < screen.Y || icon.Y >= screen.Y + screen.H)
                {
                    invalid++;
                }
            }
            return invalid;
        }

        private static int CountUniqueScreenIds(Layout layout)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            if (layout != null && layout.Screens != null)
            {
                for (int i = 0; i < layout.Screens.Count; i++)
                {
                    Display d = layout.Screens[i];
                    if (d != null)
                    {
                        seen.Add(d.Id == null ? "" : d.Id);
                    }
                }
            }
            return seen.Count;
        }

        private static int CountUniqueIconIds(Layout layout)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            if (layout != null && layout.Icons != null)
            {
                for (int i = 0; i < layout.Icons.Count; i++)
                {
                    IconItem icon = layout.Icons[i];
                    if (icon != null)
                    {
                        seen.Add(icon.Id == null ? "" : icon.Id);
                    }
                }
            }
            return seen.Count;
        }
    }
}
