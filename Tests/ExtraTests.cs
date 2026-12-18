using System;
using System.Collections.Generic;
using System.Globalization;
using Guiwei;

namespace Guiwei
{
    public static class ExtraTests
    {
        private static int checks;
        private static string category = "";

        private static void Begin(string name)
        {
            category = name;
        }

        private static void Check(bool ok, string message)
        {
            checks++;
            if (!ok)
            {
                throw new Exception("FAIL [" + category + "]: " + message);
            }
        }

        private static void CheckInt(int actual, int expected, string message)
        {
            checks++;
            if (actual != expected)
            {
                throw new Exception("FAIL [" + category + "]: " + message +
                    " (expected=" + expected.ToString(CultureInfo.InvariantCulture) +
                    ", actual=" + actual.ToString(CultureInfo.InvariantCulture) + ")");
            }
        }

        private static int Scale(int value, int dpi)
        {
            if (dpi <= 0) dpi = 96;
            long scaled = ((long)value * (long)dpi + 48L) / 96L;
            if (scaled < 1L) scaled = 1L;
            return (int)scaled;
        }

        private static Display MakeDisplay(string id, bool primary, int x, int y, int w, int h, int dpi)
        {
            int step = Scale(75, dpi);
            int icon = Scale(48, dpi);
            int margin = (step - icon) / 2;
            if (margin < 0) margin = 0;
            Display d = new Display();
            d.Id = id;
            d.Name = "屏幕-" + id;
            d.Primary = primary;
            d.X = x;
            d.Y = y;
            d.W = w;
            d.H = h;
            d.Dpi = dpi;
            d.StepX = step;
            d.StepY = step;
            d.OriginX = margin;
            d.OriginY = margin;
            return d;
        }

        private static Display MakeCustomDisplay(string id, bool primary, int x, int y, int w, int h,
            int dpi, int stepX, int stepY, int originX, int originY)
        {
            Display d = new Display();
            d.Id = id;
            d.Name = "屏幕-" + id;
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

        private static Display CloneDisplay(Display s)
        {
            Display d = new Display();
            d.Id = s.Id;
            d.Name = s.Name;
            d.Primary = s.Primary;
            d.X = s.X;
            d.Y = s.Y;
            d.W = s.W;
            d.H = s.H;
            d.Dpi = s.Dpi;
            d.StepX = s.StepX;
            d.StepY = s.StepY;
            d.OriginX = s.OriginX;
            d.OriginY = s.OriginY;
            return d;
        }

        private static Layout MakeLayout(Display[] screens, int size, bool snap)
        {
            Layout l = new Layout();
            l.Size = size;
            l.Auto = true;
            l.Snap = snap;
            l.Screens = new List<Display>();
            for (int i = 0; i < screens.Length; i++)
            {
                l.Screens.Add(CloneDisplay(screens[i]));
            }
            l.Icons = new List<IconItem>();
            return l;
        }

        private static Layout CloneLayout(Layout src)
        {
            Layout l = new Layout();
            l.Utc = src.Utc;
            l.Size = src.Size;
            l.Auto = src.Auto;
            l.Snap = src.Snap;
            l.Screens = new List<Display>();
            for (int i = 0; i < src.Screens.Count; i++)
            {
                l.Screens.Add(CloneDisplay(src.Screens[i]));
            }
            l.Icons = new List<IconItem>();
            for (int i = 0; i < src.Icons.Count; i++)
            {
                IconItem s = src.Icons[i];
                IconItem d = new IconItem();
                d.Id = s.Id;
                d.Path = s.Path;
                d.Label = s.Label;
                d.Screen = s.Screen;
                d.X = s.X;
                d.Y = s.Y;
                l.Icons.Add(d);
            }
            return l;
        }

        private static IconItem AddIcon(Layout l, string id, string screenId, int x, int y)
        {
            return AddIcon(l, id, "图标-" + id, "C:\\guiwei-extra\\" + id + ".lnk", screenId, x, y);
        }

        private static IconItem AddIcon(Layout l, string id, string label, string path,
            string screenId, int x, int y)
        {
            IconItem icon = new IconItem();
            icon.Id = id;
            icon.Label = label;
            icon.Path = path;
            icon.Screen = screenId;
            icon.X = x;
            icon.Y = y;
            l.Icons.Add(icon);
            return icon;
        }

        private static IconItem FindIcon(Layout l, string id)
        {
            for (int i = 0; i < l.Icons.Count; i++)
            {
                if (l.Icons[i] != null && string.Equals(l.Icons[i].Id, id, StringComparison.Ordinal))
                {
                    return l.Icons[i];
                }
            }
            return null;
        }

        private static Display FindDisplay(Layout l, string screenId)
        {
            for (int i = 0; i < l.Screens.Count; i++)
            {
                if (l.Screens[i] != null &&
                    string.Equals(l.Screens[i].Id, screenId, StringComparison.Ordinal))
                {
                    return l.Screens[i];
                }
            }
            return null;
        }

        private static int StepX(Display d, int size)
        {
            return d.StepX > 0 ? d.StepX : size + 27;
        }

        private static int StepY(Display d, int size)
        {
            return d.StepY > 0 ? d.StepY : size + 36;
        }

        private static void GetGrid(Display d, int size, out int cols, out int rows)
        {
            int stepX = StepX(d, size);
            int stepY = StepY(d, size);
            int labelReserve = Math.Max(4, size / 2);
            long usableW = (long)d.W - d.OriginX - size;
            long usableH = (long)d.H - d.OriginY - size - labelReserve;
            long c = usableW >= 0 ? usableW / stepX + 1 : 0;
            long r = usableH >= 0 ? usableH / stepY + 1 : 0;
            if (c < 0) c = 0;
            if (r < 0) r = 0;
            cols = (int)c;
            rows = (int)r;
        }

        private static int CellX(Display d, int col, int size)
        {
            return d.OriginX + col * StepX(d, size);
        }

        private static int CellY(Display d, int row, int size)
        {
            return d.OriginY + row * StepY(d, size);
        }

        private static int RoundDiv(long value, int step)
        {
            if (step <= 0) return 0;
            double q = (double)value / (double)step;
            return (int)Math.Round(q, MidpointRounding.AwayFromZero);
        }

        private static void GetCell(Display d, IconItem icon, int size, out int col, out int row)
        {
            col = RoundDiv((long)icon.X - d.OriginX, StepX(d, size));
            row = RoundDiv((long)icon.Y - d.OriginY, StepY(d, size));
        }

        private static bool IsGridAligned(Display d, IconItem icon, int size)
        {
            long dx = (long)icon.X - d.OriginX;
            long dy = (long)icon.Y - d.OriginY;
            return dx % StepX(d, size) == 0 && dy % StepY(d, size) == 0;
        }

        private static void CheckNoOverlap(Layout target, string name)
        {
            int size = target.Size > 0 ? target.Size : 48;
            for (int i = 0; i < target.Icons.Count; i++)
            {
                IconItem a = target.Icons[i];
                Display da = FindDisplay(target, a.Screen);
                Check(da != null, name + ": icon " + a.Id + " has screen");
                if (da != null)
                {
                    Check(a.X >= 0 && a.Y >= 0 && (long)a.X + size <= da.W && (long)a.Y + size <= da.H,
                        name + ": icon " + a.Id + " inside bounds");
                }
                for (int j = i + 1; j < target.Icons.Count; j++)
                {
                    IconItem b = target.Icons[j];
                    if (!string.Equals(a.Screen, b.Screen, StringComparison.Ordinal)) continue;
                    bool overlap = (long)a.X < (long)b.X + size && (long)a.X + size > b.X &&
                        (long)a.Y < (long)b.Y + size && (long)a.Y + size > b.Y;
                    Check(!overlap, name + ": no overlap " + a.Id + " vs " + b.Id);
                }
            }
        }

        private static void CheckIdempotent(Layout saved, Plan plan, string name)
        {
            Plan second = Engine.Build(saved, plan.Target);
            Check(second != null && second.Error == "", name + ": second no error");
            CheckInt(second.Moves, 0, name + ": second moves zero");
            CheckInt(second.NewCount, plan.NewCount, name + ": second NewCount");
            CheckInt(second.Target.Icons.Count, plan.Target.Icons.Count, name + ": second icon count");
            for (int i = 0; i < plan.Target.Icons.Count; i++)
            {
                IconItem a = plan.Target.Icons[i];
                IconItem b = second.Target.Icons[i];
                Check(a.Screen == b.Screen && a.X == b.X && a.Y == b.Y,
                    name + ": second keeps " + a.Id + " position");
            }
        }

        private static List<IconItem> NewIcons(Layout saved, Layout target)
        {
            HashSet<string> savedIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < saved.Icons.Count; i++) savedIds.Add(saved.Icons[i].Id ?? "");
            List<IconItem> result = new List<IconItem>();
            for (int i = 0; i < target.Icons.Count; i++)
            {
                if (!savedIds.Contains(target.Icons[i].Id ?? "")) result.Add(target.Icons[i]);
            }
            return result;
        }

        private static void CheckNewConnected(Layout saved, Plan plan, string name)
        {
            Layout target = plan.Target;
            int size = target.Size;
            List<IconItem> fresh = NewIcons(saved, target);
            CheckInt(fresh.Count, plan.NewCount, name + ": NewCount matches");
            Check(fresh.Count > 0, name + ": has new icons");
            for (int i = 0; i < fresh.Count; i++)
            {
                IconItem ni = fresh[i];
                Display d = FindDisplay(target, ni.Screen);
                Check(d != null, name + ": new icon screen");
                Check(IsGridAligned(d, ni, size), name + ": new grid aligned " + ni.Id);
                int nc, nr, cols, rows;
                GetCell(d, ni, size, out nc, out nr);
                GetGrid(d, size, out cols, out rows);
                Check(nc >= 0 && nr >= 0 && nc < cols && nr < rows, name + ": new inside grid " + ni.Id);
                for (int j = 0; j < target.Icons.Count; j++)
                {
                    IconItem oi = target.Icons[j];
                    if (object.ReferenceEquals(oi, ni) || !string.Equals(oi.Screen, ni.Screen, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    IconItem si = FindIcon(saved, oi.Id);
                    if (si == null) continue;
                    Display sd = FindDisplay(saved, si.Screen);
                    bool oldGrid = false;
                    if (sd != null && si.Screen == oi.Screen || sd != null)
                    {
                        int oc0, or0;
                        GetCell(sd, si, size, out oc0, out or0);
                        long gx = (long)sd.OriginX + (long)oc0 * StepX(sd, size);
                        long gy = (long)sd.OriginY + (long)or0 * StepY(sd, size);
                        if (oc0 >= 0 && or0 >= 0 &&
                            Math.Abs((long)si.X - gx) <= 2 && Math.Abs((long)si.Y - gy) <= 2)
                        {
                            oldGrid = true;
                        }
                    }
                    if (oldGrid)
                    {
                        int oc, orow;
                        GetCell(d, oi, size, out oc, out orow);
                        int dc = Math.Abs(nc - oc);
                        int dr = Math.Abs(nr - orow);
                        Check(dc >= 2 || dr >= 2,
                            name + ": new " + ni.Id + " keeps gap from old " + oi.Id);
                    }
                    else
                    {
                        long dx = Math.Abs((long)ni.X - oi.X);
                        long dy = Math.Abs((long)ni.Y - oi.Y);
                        Check(dx >= 2L * StepX(d, size) || dy >= 2L * StepY(d, size),
                            name + ": new " + ni.Id + " keeps 2-step anchor gap from free " + oi.Id +
                            " dx=" + dx.ToString(CultureInfo.InvariantCulture) +
                            " dy=" + dy.ToString(CultureInfo.InvariantCulture));
                    }
                }
            }
            // new icons themselves must form one 4-connected group on one screen
            string groupScreen = fresh[0].Screen;
            for (int i = 0; i < fresh.Count; i++)
            {
                Check(fresh[i].Screen == groupScreen, name + ": new icons on one screen");
            }
            Display gd = FindDisplay(target, groupScreen);
            int[] cellCols = new int[fresh.Count];
            int[] cellRows = new int[fresh.Count];
            for (int i = 0; i < fresh.Count; i++)
            {
                GetCell(gd, fresh[i], size, out cellCols[i], out cellRows[i]);
            }
            bool[] seen = new bool[fresh.Count];
            Queue<int> q = new Queue<int>();
            q.Enqueue(0);
            seen[0] = true;
            int reached = 0;
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                reached++;
                for (int j = 0; j < fresh.Count; j++)
                {
                    if (seen[j]) continue;
                    int dc = Math.Abs(cellCols[cur] - cellCols[j]);
                    int dr = Math.Abs(cellRows[cur] - cellRows[j]);
                    if (dc + dr == 1)
                    {
                        seen[j] = true;
                        q.Enqueue(j);
                    }
                }
            }
            CheckInt(reached, fresh.Count, name + ": new icons 4-connected");
        }

        private static void TestLeftMultipleGaps()
        {
            Begin("左边多个断续空格");
            Display d = MakeDisplay("EX-LEFT", true, 0, 0, 1920, 1080, 96);
            int size = 48;
            Layout saved = MakeLayout(new Display[] { d }, size, true);
            AddIcon(saved, "left-old-0", "EX-LEFT", CellX(d, 0, size), CellY(d, 2, size));
            AddIcon(saved, "left-old-1", "EX-LEFT", CellX(d, 0, size), CellY(d, 8, size));

            // 3 个新图标：最左列存在连续段（rows 4..6），应取连续一条而非断续空格
            Layout live3 = CloneLayout(saved);
            for (int k = 1; k <= 3; k++)
            {
                AddIcon(live3, "left-new-3-" + k.ToString(CultureInfo.InvariantCulture),
                    "新增图标" + k.ToString(CultureInfo.InvariantCulture),
                    "C:\\guiwei-extra\\left3\\" + k.ToString(CultureInfo.InvariantCulture) + ".lnk",
                    "EX-LEFT", CellX(d, 10 + k, size), CellY(d, 6, size));
            }
            Plan p3 = Engine.Build(saved, live3);
            Check(p3 != null && p3.Error == "", "left3 no error: " + (p3 == null ? "null" : p3.Error));
            CheckNoOverlap(p3.Target, "left3");
            CheckNewConnected(saved, p3, "left3");
            List<IconItem> fresh3 = NewIcons(saved, p3.Target);
            for (int i = 0; i < fresh3.Count; i++)
            {
                CheckInt(fresh3[i].X, CellX(d, 0, size), "left3 icon on col0 " + fresh3[i].Id);
                CheckInt(fresh3[i].Y, CellY(d, 4 + i, size), "left3 contiguous rows " + fresh3[i].Id);
            }
            CheckIdempotent(saved, p3, "left3");

            // 6 个新图标：单列连续段放不下全部，须从靠边一格 4 邻域扩展且整体连通
            Layout live6 = CloneLayout(saved);
            for (int k = 1; k <= 6; k++)
            {
                AddIcon(live6, "left-new-6-" + k.ToString(CultureInfo.InvariantCulture),
                    "新增图标" + k.ToString(CultureInfo.InvariantCulture),
                    "C:\\guiwei-extra\\left6\\" + k.ToString(CultureInfo.InvariantCulture) + ".lnk",
                    "EX-LEFT", CellX(d, 12 + k, size), CellY(d, 7, size));
            }
            Plan p6 = Engine.Build(saved, live6);
            Check(p6 != null && p6.Error == "", "left6 no error: " + (p6 == null ? "null" : p6.Error));
            CheckNoOverlap(p6.Target, "left6");
            CheckNewConnected(saved, p6, "left6");
            List<IconItem> fresh6 = NewIcons(saved, p6.Target);
            for (int i = 0; i < fresh6.Count; i++)
            {
                int c, r;
                GetCell(d, fresh6[i], size, out c, out r);
                Check(c <= 3, "left6 stays near left edge, col=" + c.ToString(CultureInfo.InvariantCulture));
            }
            CheckIdempotent(saved, p6, "left6");
        }

        private static void TestFreeVerticalResizeAndCollision()
        {
            Begin("上下变大碰撞与自由摆放重投影");
            int size = 48;
            Display savedDisp = MakeDisplay("EX-FREE-RESIZE", true, 0, 0, 1920, 1080, 96);
            Layout saved = MakeLayout(new Display[] { savedDisp }, size, false);
            AddIcon(saved, "fr-a", "EX-FREE-RESIZE", 100, 120);
            AddIcon(saved, "fr-b", "EX-FREE-RESIZE", 1800, 980);
            AddIcon(saved, "fr-c", "EX-FREE-RESIZE", 1000, 900);
            AddIcon(saved, "fr-d", "EX-FREE-RESIZE", 1000, 960);

            // 高度变大：按可用范围归一化重投影，右下角图标应仍在右下角附近，而不是停在旧坐标
            Display tallDisp = MakeDisplay("EX-FREE-RESIZE", true, 0, 0, 1920, 1440, 96);
            Layout liveTall = MakeLayout(new Display[] { tallDisp }, size, false);
            for (int i = 0; i < saved.Icons.Count; i++)
            {
                IconItem si = saved.Icons[i];
                AddIcon(liveTall, si.Id, si.Label, si.Path, "EX-FREE-RESIZE",
                    si.X, Math.Min(si.Y, 100));
            }
            Plan pTall = Engine.Build(saved, liveTall);
            Check(pTall != null && pTall.Error == "", "tall no error: " +
                (pTall == null ? "null" : pTall.Error));
            CheckNoOverlap(pTall.Target, "tall");
            int savedSpanY = savedDisp.H - size;
            int tallSpanY = tallDisp.H - size;
            int expAY = (int)Math.Round(980.0 / savedSpanY * tallSpanY, MidpointRounding.AwayFromZero);
            int expCY = (int)Math.Round(900.0 / savedSpanY * tallSpanY, MidpointRounding.AwayFromZero);
            int expDY = (int)Math.Round(960.0 / savedSpanY * tallSpanY, MidpointRounding.AwayFromZero);
            IconItem ta = FindIcon(pTall.Target, "fr-a");
            IconItem tb = FindIcon(pTall.Target, "fr-b");
            IconItem tc = FindIcon(pTall.Target, "fr-c");
            IconItem td = FindIcon(pTall.Target, "fr-d");
            Check(tb != null, "tall fr-b exists");
            CheckInt(tb.Y, expAY, "tall fr-b projected Y near bottom");
            CheckInt(tb.X, 1800, "tall fr-b X preserved");
            Check(tb.Y > 1080, "tall fr-b not left at old Y");
            Check(tc != null && td != null, "tall collision icons exist");
            // fr-c/fr-d 在高度变大后分开，应保留重投影位置（仍非网格）
            CheckInt(tc.Y, expCY, "tall fr-c projected Y");
            CheckInt(td.Y, expDY, "tall fr-d projected Y");
            Check(!IsGridAligned(tallDisp, tc, size), "tall free icon stays non-grid");
            CheckIdempotent(saved, pTall, "tall");

            // 高度变小：fr-c/fr-d 归一化后纵向距离小于图标高度，必须消解碰撞且不重叠
            Display shortDisp = MakeDisplay("EX-FREE-RESIZE", true, 0, 0, 1920, 600, 96);
            Layout liveShort = MakeLayout(new Display[] { shortDisp }, size, false);
            for (int i = 0; i < saved.Icons.Count; i++)
            {
                IconItem si = saved.Icons[i];
                AddIcon(liveShort, si.Id, si.Label, si.Path, "EX-FREE-RESIZE", si.X, si.Y);
            }
            Plan pShort = Engine.Build(saved, liveShort);
            Check(pShort != null && pShort.Error == "", "short no error: " +
                (pShort == null ? "null" : pShort.Error));
            CheckNoOverlap(pShort.Target, "short");
            // 被挤出的图标也必须落在屏幕合法位置内
            for (int i = 0; i < pShort.Target.Icons.Count; i++)
            {
                IconItem ti = pShort.Target.Icons[i];
                Display td2 = FindDisplay(pShort.Target, ti.Screen);
                Check(ti.X >= 0 && ti.Y >= 0 && (long)ti.X + size <= td2.W &&
                    (long)ti.Y + size <= td2.H, "short inside bounds " + ti.Id);
            }
            CheckIdempotent(saved, pShort, "short");
        }

        private static void TestFreeScaleAndSnapSwitch()
        {
            Begin("自由摆放缩放与网格切换");
            int size = 48;
            Display savedDisp = MakeDisplay("EX-FREE-SW", true, 0, 0, 1920, 1080, 96);
            Layout saved = MakeLayout(new Display[] { savedDisp }, size, false);
            AddIcon(saved, "fs-a", "EX-FREE-SW", 100, 120);
            AddIcon(saved, "fs-b", "EX-FREE-SW", 1800, 980);
            AddIcon(saved, "fs-c", "EX-FREE-SW", 760, 520);

            // 同环境：即使 live.Snap=true，仍精确保留原有自由摆放
            Layout liveSame = MakeLayout(new Display[] { savedDisp }, size, true);
            liveSame.Icons = CloneLayout(saved).Icons;
            for (int i = 0; i < liveSame.Icons.Count; i++)
            {
                liveSame.Icons[i].Screen = "EX-FREE-SW";
                liveSame.Icons[i].X = 300 + i * 10;
                liveSame.Icons[i].Y = 200 + i * 7;
            }
            Plan pSame = Engine.Build(saved, liveSame);
            Check(pSame != null && pSame.Error == "", "same free no error: " +
                (pSame == null ? "null" : pSame.Error));
            for (int i = 0; i < saved.Icons.Count; i++)
            {
                IconItem ti = FindIcon(pSame.Target, saved.Icons[i].Id);
                Check(ti != null, "same free target exists " + saved.Icons[i].Id);
                CheckInt(ti.X, saved.Icons[i].X, "same free exact X " + saved.Icons[i].Id);
                CheckInt(ti.Y, saved.Icons[i].Y, "same free exact Y " + saved.Icons[i].Id);
                Check(!IsGridAligned(savedDisp, ti, size), "same free stays free " + saved.Icons[i].Id);
            }
            CheckIdempotent(saved, pSame, "same free");

            // 异环境 live.Snap=false：缩放后归一化重投影并保持自由（非网格）
            Display bigDisp = MakeDisplay("EX-FREE-SW", true, 0, 0, 2560, 1440, 96);
            Layout liveBig = MakeLayout(new Display[] { bigDisp }, size, false);
            for (int i = 0; i < saved.Icons.Count; i++)
            {
                IconItem si = saved.Icons[i];
                AddIcon(liveBig, si.Id, si.Label, si.Path, "EX-FREE-SW", 10, 10);
            }
            Plan pBig = Engine.Build(saved, liveBig);
            Check(pBig != null && pBig.Error == "", "big free no error: " +
                (pBig == null ? "null" : pBig.Error));
            CheckNoOverlap(pBig.Target, "big free");
            int savedSpanX = savedDisp.W - size;
            int bigSpanX = bigDisp.W - size;
            int savedSpanY = savedDisp.H - size;
            int bigSpanY = bigDisp.H - size;
            IconItem ba = FindIcon(pBig.Target, "fs-a");
            IconItem bb = FindIcon(pBig.Target, "fs-b");
            CheckInt(ba.X, (int)Math.Round(100.0 / savedSpanX * bigSpanX, MidpointRounding.AwayFromZero),
                "big fs-a projected X");
            CheckInt(ba.Y, (int)Math.Round(120.0 / savedSpanY * bigSpanY, MidpointRounding.AwayFromZero),
                "big fs-a projected Y");
            CheckInt(bb.X, (int)Math.Round(1800.0 / savedSpanX * bigSpanX, MidpointRounding.AwayFromZero),
                "big fs-b projected X");
            CheckInt(bb.Y, (int)Math.Round(980.0 / savedSpanY * bigSpanY, MidpointRounding.AwayFromZero),
                "big fs-b projected Y");
            Check(bb.X > 1920 && bb.Y > 1080, "big right-bottom icon keeps relative corner");
            Check(!IsGridAligned(bigDisp, ba, size), "big free stays free");
            Check(!IsGridAligned(bigDisp, bb, size), "big free stays free right-bottom");
            CheckIdempotent(saved, pBig, "big free");

            // 异环境 live.Snap=true：原自由摆放必须对齐到最近合法网格，重复归位稳定
            Layout savedNear = MakeLayout(new Display[] { savedDisp }, size, false);
            AddIcon(savedNear, "snap-a", "EX-FREE-SW", 101, 121);
            AddIcon(savedNear, "snap-b", "EX-FREE-SW", 109, 126);
            AddIcon(savedNear, "snap-c", "EX-FREE-SW", 1801, 981);
            Layout liveSnap = MakeLayout(new Display[] { bigDisp }, size, true);
            for (int i = 0; i < savedNear.Icons.Count; i++)
            {
                IconItem si = savedNear.Icons[i];
                AddIcon(liveSnap, si.Id, si.Label, si.Path, "EX-FREE-SW", 50, 50);
            }
            Plan pSnap = Engine.Build(savedNear, liveSnap);
            Check(pSnap != null && pSnap.Error == "", "snap switch no error: " +
                (pSnap == null ? "null" : pSnap.Error));
            CheckNoOverlap(pSnap.Target, "snap switch");
            int colsB, rowsB;
            GetGrid(bigDisp, size, out colsB, out rowsB);
            for (int i = 0; i < pSnap.Target.Icons.Count; i++)
            {
                IconItem ti = pSnap.Target.Icons[i];
                Display td = FindDisplay(pSnap.Target, ti.Screen);
                Check(IsGridAligned(td, ti, size), "snap switch grid aligned " + ti.Id);
                int c, r;
                GetCell(td, ti, size, out c, out r);
                Check(c >= 0 && r >= 0 && c < colsB && r < rowsB, "snap switch legal cell " + ti.Id);
            }
            IconItem sa = FindIcon(pSnap.Target, "snap-a");
            IconItem sc = FindIcon(pSnap.Target, "snap-c");
            Check(sa != null && sa.X >= 0 && sa.Y >= 0, "snap-a present");
            Check(sc != null && sc.X > 1920 && sc.Y > 1080, "snap-c stays near projected corner");
            CheckIdempotent(savedNear, pSnap, "snap switch");

            // 异环境 Snap=false 但有两个接近的自由图标缩到重叠：不得碰撞重叠且幂等
            Layout savedClose = MakeLayout(new Display[] { savedDisp }, size, false);
            AddIcon(savedClose, "cl-a", "EX-FREE-SW", 1000, 900);
            AddIcon(savedClose, "cl-b", "EX-FREE-SW", 1000, 960);
            Display smallDisp = MakeDisplay("EX-FREE-SW", true, 0, 0, 1280, 720, 96);
            Layout liveClose = MakeLayout(new Display[] { smallDisp }, size, false);
            AddIcon(liveClose, "cl-a", "EX-FREE-SW", 20, 20);
            AddIcon(liveClose, "cl-b", "EX-FREE-SW", 20, 20);
            Plan pClose = Engine.Build(savedClose, liveClose);
            Check(pClose != null && pClose.Error == "", "close free no error: " +
                (pClose == null ? "null" : pClose.Error));
            CheckNoOverlap(pClose.Target, "close free");
            CheckIdempotent(savedClose, pClose, "close free");

            // 异环境重投影后自由图标与网格图标落到同一区域：不得重叠
            Display crossSavedDisp = MakeDisplay("EX-CROSS", true, 0, 0, 2560, 1440, 96);
            Layout crossSaved = MakeLayout(new Display[] { crossSavedDisp }, size, true);
            AddIcon(crossSaved, "cross-grid", "EX-CROSS",
                CellX(crossSavedDisp, 12, size), CellY(crossSavedDisp, 12, size));
            AddIcon(crossSaved, "cross-free", "EX-CROSS", 1000, 870);
            Display crossLiveDisp = MakeDisplay("EX-CROSS", true, 0, 0, 1280, 720, 96);
            Layout crossLive = MakeLayout(new Display[] { crossLiveDisp }, size, false);
            AddIcon(crossLive, "cross-grid", "EX-CROSS", CellX(crossLiveDisp, 1, size),
                CellY(crossLiveDisp, 1, size));
            AddIcon(crossLive, "cross-free", "EX-CROSS", 10, 10);
            Plan pCross = Engine.Build(crossSaved, crossLive);
            Check(pCross != null && pCross.Error == "", "cross collision no error: " +
                (pCross == null ? "null" : pCross.Error));
            CheckNoOverlap(pCross.Target, "cross collision");
            CheckIdempotent(crossSaved, pCross, "cross collision");
        }

        private static void TestNewIconSpacingAgainstFree()
        {
            Begin("新图标与自由图标锚点间距");
            int size = 48;
            Display d = MakeDisplay("EX-NEW-FREE", true, 0, 0, 1920, 1080, 96);
            Layout saved = MakeLayout(new Display[] { d }, size, true);
            AddIcon(saved, "nf-free-0", "EX-NEW-FREE", 100, 120);
            AddIcon(saved, "nf-free-1", "EX-NEW-FREE", 500, 400);
            AddIcon(saved, "nf-free-2", "EX-NEW-FREE", 900, 700);
            Layout live = CloneLayout(saved);
            live.Snap = false;
            for (int k = 1; k <= 5; k++)
            {
                AddIcon(live, "nf-new-" + k.ToString(CultureInfo.InvariantCulture),
                    "新增图标" + k.ToString(CultureInfo.InvariantCulture),
                    "C:\\guiwei-extra\\nf\\" + k.ToString(CultureInfo.InvariantCulture) + ".lnk",
                    "EX-NEW-FREE", 1200 + k * 4, 300);
            }
            Plan plan = Engine.Build(saved, live);
            Check(plan != null && plan.Error == "", "new vs free no error: " +
                (plan == null ? "null" : plan.Error));
            CheckNoOverlap(plan.Target, "new vs free");
            CheckNewConnected(saved, plan, "new vs free");
            CheckIdempotent(saved, plan, "new vs free");
        }

        private static void AddSampleCells(List<int[]> cells, int row, int[] cols)
        {
            for (int i = 0; i < cols.Length; i++) cells.Add(new int[] { cols[i], row });
        }

        private static void AddSampleRange(List<int[]> cells, int row, int first, int last)
        {
            for (int c = first; c <= last; c++) cells.Add(new int[] { c, row });
        }

        private static List<int[]> Sample93Cells()
        {
            List<int[]> cells = new List<int[]>();
            AddSampleCells(cells, 0, new int[] { 0, 1, 7, 13, 14, 17, 18 });
            AddSampleRange(cells, 0, 26, 33);
            AddSampleCells(cells, 1, new int[] { 0, 1, 13, 14 });
            AddSampleRange(cells, 1, 26, 33);
            AddSampleCells(cells, 2, new int[] { 0, 1 });
            AddSampleRange(cells, 2, 26, 33);
            AddSampleRange(cells, 3, 26, 33);
            AddSampleCells(cells, 4, new int[] { 0 });
            AddSampleCells(cells, 5, new int[] { 0, 1 });
            AddSampleCells(cells, 6, new int[] { 0 });
            AddSampleCells(cells, 7, new int[] { 0, 1 });
            AddSampleCells(cells, 8, new int[] { 0 });
            AddSampleRange(cells, 12, 0, 5);
            AddSampleRange(cells, 12, 31, 33);
            AddSampleRange(cells, 13, 0, 5);
            AddSampleRange(cells, 13, 30, 33);
            AddSampleRange(cells, 14, 0, 5);
            AddSampleRange(cells, 14, 29, 33);
            AddSampleRange(cells, 15, 0, 5);
            AddSampleRange(cells, 15, 29, 33);
            if (cells.Count != 93)
            {
                throw new Exception("extra sample cell count is not 93: " +
                    cells.Count.ToString(CultureInfo.InvariantCulture));
            }
            return cells;
        }

        private static void TestSample93Plus6()
        {
            Begin("真实网格75x84 Size41 Origin17,2 93点加6新图标");
            int size = 41;
            Display d = MakeCustomDisplay("EX-93", true, 0, 0, 2560, 1392, 96, 75, 84, 17, 2);
            Layout saved = MakeLayout(new Display[] { d }, size, true);
            List<int[]> cells = Sample93Cells();
            for (int i = 0; i < cells.Count; i++)
            {
                int col = cells[i][0];
                int row = cells[i][1];
                AddIcon(saved, "ex93-old-" + i.ToString("000", CultureInfo.InvariantCulture),
                    "旧图标" + i.ToString(CultureInfo.InvariantCulture),
                    "C:\\guiwei-extra\\ex93\\old" + i.ToString(CultureInfo.InvariantCulture) + ".lnk",
                    "EX-93", CellX(d, col, size), CellY(d, row, size));
            }
            CheckInt(saved.Icons.Count, 93, "sample saved 93");
            Layout live = MakeLayout(new Display[] { d }, size, true);
            for (int i = 0; i < saved.Icons.Count; i++)
            {
                IconItem si = saved.Icons[i];
                int[] cell = cells[(i * 13 + 7) % cells.Count];
                AddIcon(live, si.Id, si.Label, si.Path, "EX-93",
                    CellX(d, cell[0], size), CellY(d, cell[1], size));
            }
            for (int k = 1; k <= 6; k++)
            {
                AddIcon(live, "ex93-new-" + k.ToString(CultureInfo.InvariantCulture),
                    "新增图标" + k.ToString(CultureInfo.InvariantCulture),
                    "C:\\guiwei-extra\\ex93\\new" + k.ToString(CultureInfo.InvariantCulture) + ".lnk",
                    "EX-93", CellX(d, 10 + k, size), CellY(d, 6, size));
            }
            Plan plan = Engine.Build(saved, live);
            Check(plan != null && plan.Error == "", "sample+6 no error: " +
                (plan == null ? "null" : plan.Error));
            CheckNoOverlap(plan.Target, "sample+6");
            CheckInt(plan.NewCount, 6, "sample+6 NewCount");
            for (int i = 0; i < saved.Icons.Count; i++)
            {
                IconItem si = saved.Icons[i];
                IconItem ti = FindIcon(plan.Target, si.Id);
                Check(ti != null, "sample+6 old exists " + si.Id);
                CheckInt(ti.X, si.X, "sample+6 old X restored " + si.Id);
                CheckInt(ti.Y, si.Y, "sample+6 old Y restored " + si.Id);
            }
            CheckNewConnected(saved, plan, "sample+6");
            CheckIdempotent(saved, plan, "sample+6");
            Plan exact = Engine.Build(saved, CloneLayout(saved));
            Check(exact != null && exact.Error == "", "sample exact no error");
            CheckInt(exact.Moves, 0, "sample exact zero moves");
        }

        public static int Main()
        {
            try
            {
                checks = 0;
                category = "";
                TestLeftMultipleGaps();
                TestFreeVerticalResizeAndCollision();
                TestFreeScaleAndSnapSwitch();
                TestNewIconSpacingAgainstFree();
                TestSample93Plus6();
                Console.WriteLine("EXTRA TESTS PASSED: assertions=" + checks.ToString(CultureInfo.InvariantCulture));
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("EXTRA TEST FAILURE: " + ex.ToString());
                return 1;
            }
        }
    }
}
