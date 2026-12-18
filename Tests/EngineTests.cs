using System;
using System.Collections.Generic;
using System.Globalization;
using Guiwei;

namespace Guiwei
{
    public static class EngineTests
    {
        private static int checks;
        private static int categoryStart;
        private static string categoryName = "";

        private sealed class Rng
        {
            private uint state;

            public Rng(uint seed)
            {
                state = seed;
            }

            public int Next(int max)
            {
                if (max <= 1)
                {
                    return 0;
                }
                state = state * 1664525u + 1013904223u;
                return (int)((state >> 8) % (uint)max);
            }

            public bool Chance(int numerator, int denominator)
            {
                return Next(denominator) < numerator;
            }
        }

        private static void Begin(string name)
        {
            categoryName = name;
            categoryStart = checks;
        }

        private static void End()
        {
            Console.WriteLine("  [EngineTests/" + categoryName + "] " +
                (checks - categoryStart).ToString(CultureInfo.InvariantCulture) + " assertions");
        }

        private static void Check(bool ok, string message)
        {
            checks++;
            if (!ok)
            {
                throw new Exception("FAIL [" + categoryName + "]: " + message);
            }
        }

        private static void CheckInt(int actual, int expected, string message)
        {
            checks++;
            if (actual != expected)
            {
                throw new Exception("FAIL [" + categoryName + "]: " + message +
                    " (expected=" + expected.ToString(CultureInfo.InvariantCulture) +
                    ", actual=" + actual.ToString(CultureInfo.InvariantCulture) + ")");
            }
        }

        public static int Run()
        {
            checks = 0;
            categoryName = "";
            categoryStart = 0;

            Begin("单屏精确还原");
            TestSingleScreenExact();
            TestNonGridExact();
            End();

            Begin("冲突优先原位");
            TestConflictPriority();
            End();

            Begin("同ID重命名");
            TestSameIdRename();
            End();

            Begin("软删除");
            TestSoftDelete();
            End();

            Begin("断连与换屏");
            TestDisconnectAndScreenChange();
            End();

            Begin("空屏重连 128 种组合");
            TestEmptyScreenReconnect();
            End();

            Begin("DPI与分辨率");
            TestDpiAndResolutions();
            End();

            Begin("Ctrl+滚轮大小变");
            TestWheelSizeChange();
            End();

            Begin("新图标靠边与留白");
            TestNewIconEdgeAndGap();
            End();

            Begin("容量与错误");
            TestCapacityAndErrors();
            End();

            Begin("93图标匿名样本");
            TestAnon93Sample();
            End();

            Begin("确定性随机排列");
            TestRandomArrangements();
            End();

            return checks;
        }

        private static int Scale(int value, int dpi)
        {
            if (dpi <= 0)
            {
                dpi = 96;
            }
            long scaled = ((long)value * (long)dpi + 48L) / 96L;
            if (scaled < 1L)
            {
                scaled = 1L;
            }
            return (int)scaled;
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

        private static List<Display> CloneScreens(List<Display> list)
        {
            List<Display> result = new List<Display>();
            for (int i = 0; i < list.Count; i++)
            {
                result.Add(CloneDisplay(list[i]));
            }
            return result;
        }

        private static Layout MakeLayout(Display[] screens, int size)
        {
            List<Display> list = new List<Display>();
            for (int i = 0; i < screens.Length; i++)
            {
                list.Add(CloneDisplay(screens[i]));
            }
            return MakeLayout(list, size);
        }

        private static Layout MakeLayout(List<Display> screens, int size)
        {
            Layout l = new Layout();
            l.Size = size;
            l.Auto = true;
            l.Snap = true;
            l.Screens = CloneScreens(screens);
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
            l.Screens = CloneScreens(src.Screens);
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

        private static Display MakeDisplay(string id, bool primary, int x, int y, int w, int h, int dpi)
        {
            int step = Scale(75, dpi);
            int icon = Scale(48, dpi);
            int margin = (step - icon) / 2;
            if (margin < 0)
            {
                margin = 0;
            }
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
            int dpi, int stepX, int stepY, int relOriginX, int relOriginY)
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
            d.OriginX = relOriginX;
            d.OriginY = relOriginY;
            return d;
        }

        private static int StepXOf(Display d, int size)
        {
            return d.StepX > 0 ? d.StepX : size + 27;
        }

        private static int StepYOf(Display d, int size)
        {
            return d.StepY > 0 ? d.StepY : size + 36;
        }

        private static void GetGrid(Display d, int size, out int cols, out int rows)
        {
            int stepX = StepXOf(d, size);
            int stepY = StepYOf(d, size);
            int offX = d.OriginX;
            int offY = d.OriginY;
            int labelReserve = Math.Max(4, size / 2);
            long usableW = (long)d.W - offX - size;
            long usableH = (long)d.H - offY - size - labelReserve;
            long c = usableW >= 0 ? usableW / stepX + 1 : 0;
            long r = usableH >= 0 ? usableH / stepY + 1 : 0;
            if (c < 0)
            {
                c = 0;
            }
            if (r < 0)
            {
                r = 0;
            }
            if (c > 1000000L)
            {
                c = 1000000L;
            }
            if (r > 1000000L)
            {
                r = 1000000L;
            }
            cols = (int)c;
            rows = (int)r;
        }

        private static int CellX(Display d, int col, int size)
        {
            return d.OriginX + col * StepXOf(d, size);
        }

        private static int CellY(Display d, int row, int size)
        {
            return d.OriginY + row * StepYOf(d, size);
        }

        private static int RoundDiv(long value, int step)
        {
            if (step <= 0)
            {
                return 0;
            }
            double q = (double)value / (double)step;
            return (int)Math.Round(q, MidpointRounding.AwayFromZero);
        }

        private static IconItem AddIcon(Layout l, string id, string screenId, int x, int y)
        {
            IconItem icon = new IconItem();
            icon.Id = id;
            icon.Label = "图标-" + id;
            icon.Path = "C:\\guiwei-test\\" + id + ".lnk";
            icon.Screen = screenId;
            icon.X = x;
            icon.Y = y;
            l.Icons.Add(icon);
            return icon;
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

        private static Display FindDisplay(Layout l, string screenId)
        {
            for (int i = 0; i < l.Screens.Count; i++)
            {
                Display d = l.Screens[i];
                if (d != null && string.Equals(d.Id, screenId, StringComparison.Ordinal))
                {
                    return d;
                }
            }
            return null;
        }

        private static IconItem FindIcon(Layout l, string id)
        {
            for (int i = 0; i < l.Icons.Count; i++)
            {
                IconItem icon = l.Icons[i];
                if (icon != null && string.Equals(icon.Id, id, StringComparison.Ordinal))
                {
                    return icon;
                }
            }
            return null;
        }

        private static bool IsGridAligned(Display d, IconItem icon, int size)
        {
            int stepX = StepXOf(d, size);
            int stepY = StepYOf(d, size);
            long dx = (long)icon.X - d.OriginX;
            long dy = (long)icon.Y - d.OriginY;
            return dx % stepX == 0 && dy % stepY == 0;
        }

        private static void GetCell(Display d, IconItem icon, int size, out int col, out int row)
        {
            col = RoundDiv((long)icon.X - d.OriginX, StepXOf(d, size));
            row = RoundDiv((long)icon.Y - d.OriginY, StepYOf(d, size));
        }

        private static void ValidateTarget(Layout live, Plan plan, string name)
        {
            Check(plan != null, name + ": plan not null");
            Check(plan.Target != null, name + ": target not null");
            Check(plan.Target.Screens != null, name + ": target screens not null");
            Check(plan.Target.Icons != null, name + ": target icons not null");
            CheckInt(plan.Target.Screens.Count, live.Screens.Count, name + ": target screen count");
            int size = plan.Target.Size > 0 ? plan.Target.Size : (live.Size > 0 ? live.Size : 48);
            if (live.Size > 0)
            {
                CheckInt(plan.Target.Size, live.Size, name + ": target keeps live size");
            }
            for (int i = 0; i < live.Screens.Count; i++)
            {
                Display l = live.Screens[i];
                Display t = plan.Target.Screens[i];
                Check(t != null, name + ": target screen " + i + " not null");
                Check(string.Equals(l.Id, t.Id, StringComparison.Ordinal), name + ": screen Id preserved");
                Check(l.Primary == t.Primary, name + ": screen Primary preserved");
                Check(l.X == t.X && l.Y == t.Y && l.W == t.W && l.H == t.H,
                    name + ": screen geometry preserved");
                Check(l.Dpi == t.Dpi && l.StepX == t.StepX && l.StepY == t.StepY &&
                    l.OriginX == t.OriginX && l.OriginY == t.OriginY,
                    name + ": screen grid preserved");
            }
            CheckInt(plan.Target.Icons.Count, live.Icons.Count, name + ": target icon count");
            for (int i = 0; i < live.Icons.Count; i++)
            {
                IconItem li = live.Icons[i];
                IconItem ti = plan.Target.Icons[i];
                Check(li != null && ti != null, name + ": icon " + i + " not null");
                Check(string.Equals(li.Id, ti.Id, StringComparison.Ordinal), name + ": icon Id order preserved");
                Check(string.Equals(li.Path ?? "", ti.Path ?? "", StringComparison.Ordinal), name + ": icon Path from live");
                Check(string.Equals(li.Label ?? "", ti.Label ?? "", StringComparison.Ordinal), name + ": icon Label from live");
                Display d = FindDisplay(plan.Target, ti.Screen);
                Check(d != null, name + ": icon " + ti.Id + " references live screen");
                if (d != null)
                {
                    Check(ti.X >= 0 && ti.Y >= 0 &&
                        (long)ti.X + size <= d.W &&
                        (long)ti.Y + size <= d.H,
                        name + ": icon " + ti.Id + " inside screen bounds");
                }
            }
            for (int i = 0; i < plan.Target.Icons.Count; i++)
            {
                IconItem a = plan.Target.Icons[i];
                Display da = FindDisplay(plan.Target, a.Screen);
                if (da == null)
                {
                    continue;
                }
                for (int j = i + 1; j < plan.Target.Icons.Count; j++)
                {
                    IconItem b = plan.Target.Icons[j];
                    if (!string.Equals(a.Screen, b.Screen, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    bool overlap = (long)a.X < (long)b.X + size && (long)a.X + size > b.X &&
                        (long)a.Y < (long)b.Y + size && (long)a.Y + size > b.Y;
                    Check(!overlap, name + ": icons " + a.Id + " and " + b.Id + " do not overlap");
                }
            }
            Check(plan.Moves >= 0 && plan.Moves <= live.Icons.Count, name + ": Moves in range");
            Check(plan.NewCount >= 0 && plan.NewCount <= live.Icons.Count, name + ": NewCount in range");
        }

        private static void ValidateMoves(Layout live, Plan plan, string name)
        {
            int moved = 0;
            for (int i = 0; i < live.Icons.Count; i++)
            {
                IconItem li = live.Icons[i];
                IconItem ti = plan.Target.Icons[i];
                if (!string.Equals(li.Screen ?? "", ti.Screen ?? "", StringComparison.Ordinal))
                {
                    moved++;
                }
                else if (Math.Abs((long)li.X - ti.X) > 2L || Math.Abs((long)li.Y - ti.Y) > 2L)
                {
                    moved++;
                }
            }
            CheckInt(plan.Moves, moved, name + ": Moves equals changed icons");
        }

        private static void ValidateExactRestored(Layout saved, Plan plan, string name)
        {
            Dictionary<string, IconItem> savedById = new Dictionary<string, IconItem>(StringComparer.Ordinal);
            for (int i = 0; i < saved.Icons.Count; i++)
            {
                IconItem si = saved.Icons[i];
                if (si != null && !savedById.ContainsKey(si.Id ?? ""))
                {
                    savedById[si.Id ?? ""] = si;
                }
            }
            for (int i = 0; i < plan.Target.Icons.Count; i++)
            {
                IconItem ti = plan.Target.Icons[i];
                IconItem si;
                if (!savedById.TryGetValue(ti.Id ?? "", out si))
                {
                    continue;
                }
                Check(string.Equals(ti.Screen, si.Screen, StringComparison.Ordinal),
                    name + ": restored icon " + ti.Id + " screen equals saved");
                CheckInt(ti.X, si.X, name + ": restored icon " + ti.Id + " X equals saved");
                CheckInt(ti.Y, si.Y, name + ": restored icon " + ti.Id + " Y equals saved");
            }
        }

        private static void ValidateGridAligned(Layout target, int size, string name)
        {
            for (int i = 0; i < target.Icons.Count; i++)
            {
                IconItem icon = target.Icons[i];
                Display d = FindDisplay(target, icon.Screen);
                Check(d != null, name + ": grid icon has screen");
                if (d != null)
                {
                    Check(IsGridAligned(d, icon, size), name + ": icon " + icon.Id + " aligned to grid");
                }
            }
        }

        private static void ValidateNewIcons(Layout saved, Plan plan, string name, int maxRing)
        {
            int size = plan.Target.Size > 0 ? plan.Target.Size : 48;
            HashSet<string> savedIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < saved.Icons.Count; i++)
            {
                if (saved.Icons[i] != null)
                {
                    savedIds.Add(saved.Icons[i].Id ?? "");
                }
            }
            int newFound = 0;
            for (int i = 0; i < plan.Target.Icons.Count; i++)
            {
                IconItem ni = plan.Target.Icons[i];
                if (savedIds.Contains(ni.Id ?? ""))
                {
                    continue;
                }
                newFound++;
                Display d = FindDisplay(plan.Target, ni.Screen);
                Check(d != null, name + ": new icon has screen");
                if (d == null)
                {
                    continue;
                }
                Check(IsGridAligned(d, ni, size), name + ": new icon " + ni.Id + " aligned to grid");
                int nc, nr, cols, rows;
                GetCell(d, ni, size, out nc, out nr);
                GetGrid(d, size, out cols, out rows);
                Check(nc >= 0 && nr >= 0 && nc < cols && nr < rows,
                    name + ": new icon " + ni.Id + " cell inside grid");
                if (maxRing >= 0)
                {
                    int ring = Math.Min(Math.Min(nc, nr), Math.Min(cols - 1 - nc, rows - 1 - nr));
                    Check(ring <= maxRing, name + ": new icon " + ni.Id + " near edge (ring=" +
                        ring.ToString(CultureInfo.InvariantCulture) + ")");
                }
                for (int j = 0; j < plan.Target.Icons.Count; j++)
                {
                    IconItem oi = plan.Target.Icons[j];
                    if (object.ReferenceEquals(oi, ni) || !savedIds.Contains(oi.Id ?? ""))
                    {
                        continue;
                    }
                    if (!string.Equals(oi.Screen, ni.Screen, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    int oc, orow;
                    GetCell(d, oi, size, out oc, out orow);
                    int dc = Math.Abs(nc - oc);
                    int dr = Math.Abs(nr - orow);
                    Check(dc >= 2 || dr >= 2,
                        name + ": new icon " + ni.Id + " keeps one cell gap from old icon " + oi.Id);
                }
            }
            CheckInt(newFound, plan.NewCount, name + ": NewCount matches new icons in target");
        }

        private static void ValidateIdempotent(Layout saved, Plan plan, string name)
        {
            Plan second = Engine.Build(saved, plan.Target);
            Check(second != null && second.Target != null, name + ": second plan not null");
            Check(second.Error == "", name + ": second build no error (" + second.Error + ")");
            CheckInt(second.Moves, 0, name + ": second build Moves");
            CheckInt(second.NewCount, plan.NewCount, name + ": second build NewCount");
            CheckInt(second.Target.Icons.Count, plan.Target.Icons.Count, name + ": second build icon count");
            for (int i = 0; i < plan.Target.Icons.Count; i++)
            {
                IconItem a = plan.Target.Icons[i];
                IconItem b = second.Target.Icons[i];
                Check(string.Equals(a.Screen, b.Screen, StringComparison.Ordinal) &&
                    a.X == b.X && a.Y == b.Y,
                    name + ": second build keeps icon " + a.Id + " position");
            }
        }

        private static void TestEmptyScreenReconnect()
        {
            // Vary all identifiers, positions, grid phases and counts. No real desktop data.
            int[][] hardware={
                new[]{1366,720,96,32,64,78},
                new[]{1920,1032,120,40,86,109},
                new[]{2560,1380,144,48,117,147},
                new[]{3840,2064,192,56,166,206}
            };
            int cases=0;
            foreach(var hw in hardware)
            foreach(int count in new[]{1,12,37,64})
            for(int direction=0;direction<4;direction++)
            foreach(bool main in new[]{false,true})
            {
                string suffix=(++cases).ToString(CultureInfo.InvariantCulture);
                var ext=new Display{Id="panel-"+suffix,Primary=main,W=hw[0],H=hw[1],Dpi=hw[2],
                    StepX=hw[4],StepY=hw[5],OriginX=(hw[4]-hw[3]*hw[2]/96)/2,OriginY=2};
                var laptop=new Display{Id="mobile-"+suffix,Primary=!main,W=2880,H=1752,Dpi=168,
                    StepX=132,StepY=164,OriginX=19,OriginY=4};
                var secondary=main?laptop:ext;
                var primary=main?ext:laptop;
                if(direction==0)secondary.X=-secondary.W;
                if(direction==1)secondary.X=primary.W;
                if(direction==2)secondary.Y=-secondary.H;
                if(direction==3)secondary.Y=primary.H;
                var saved=new Layout{Size=hw[3],Snap=true};
                saved.Screens.Add(ext);saved.Screens.Add(laptop);
                for(int i=0;i<count;i++)
                    saved.Icons.Add(new IconItem{Id="file-"+i,Screen=ext.Id,
                        X=ext.OriginX+(i%8)*ext.StepX,Y=ext.OriginY+(i/8)*ext.StepY});
                var current=Codec.Copy<Layout>(saved);
                current.Screens[0].OriginX+=7;
                current.Screens[0].OriginY+=17;
                current.Screens.Reverse();
                for(int i=0;i<count;i++){
                    var icon=current.Icons[i];
                    icon.Screen=laptop.Id; icon.X=laptop.OriginX+i%8*laptop.StepX;
                    icon.Y=laptop.OriginY+i/8*laptop.StepY;
                }
                var single=Codec.Copy<Layout>(current);
                single.Screens.RemoveAt(1);
                single.Screens[0].Primary=true;
                single.Screens[0].X=single.Screens[0].Y=0;
                var state=new Library();
                State.SetActive(state,saved,saved);
                Check(State.Active(state,single)==null,"unseen single screen");
                State.SetActive(state,single,single);
                var plan=Engine.Build(State.Active(state,current),current);
                Check(string.IsNullOrEmpty(plan.Error),"cross-screen plan "+suffix+" "+plan.Error);
                CheckInt(plan.Moves,count,"icon count "+suffix);
                for(int i=0;i<count;i++){
                    var a=saved.Icons[i];var b=plan.Target.Icons[i];
                    Check(b.Id==a.Id && b.Screen==a.Screen && b.X==a.X && b.Y==a.Y,"cross-screen landing "+suffix);
                }
                CheckInt(Engine.Build(saved,plan.Target).Moves,0,"repeat restore "+suffix);
                CheckInt(Engine.Build(State.Active(state,single),single).Moves,0,"laptop unchanged "+suffix);
            }
            CheckInt(cases,128,"coverage matrix");
        }

        private static void TestSingleScreenExact()
        {
            Display d = MakeDisplay("SINGLE-A", true, 0, 0, 1920, 1080, 96);
            int size = 48;
            int[,] cells = new int[,]
            {
                { 0, 0 }, { 3, 2 }, { 7, 5 }, { 12, 1 }, { 24, 0 }, { 0, 13 },
                { 24, 13 }, { 5, 7 }, { 10, 10 }, { 18, 3 }, { 21, 12 }, { 15, 8 }
            };
            int count = cells.GetLength(0);
            Layout saved = MakeLayout(new Display[] { d }, size);
            for (int i = 0; i < count; i++)
            {
                AddIcon(saved, "sgl-" + i.ToString(CultureInfo.InvariantCulture),
                    "SINGLE-A", CellX(d, cells[i, 0], size), CellY(d, cells[i, 1], size));
            }
            Layout live = MakeLayout(new Display[] { d }, size);
            for (int i = 0; i < count; i++)
            {
                int x;
                int y;
                if (i == 0)
                {
                    x = 9999;
                    y = 9999;
                }
                else if (i == 1)
                {
                    x = -500;
                    y = -500;
                }
                else
                {
                    int other = (i * 7 + 4) % count;
                    x = CellX(d, cells[other, 0], size);
                    y = CellY(d, cells[other, 1], size);
                }
                AddIcon(live, "sgl-" + i.ToString(CultureInfo.InvariantCulture), "SINGLE-A", x, y);
            }
            Plan plan = Engine.Build(saved, live);
            Check(plan != null, "single plan not null");
            Check(plan.Error == "", "single restore no error: " + plan.Error);
            ValidateTarget(live, plan, "single restore");
            ValidateExactRestored(saved, plan, "single restore");
            ValidateGridAligned(plan.Target, plan.Target.Size, "single restore");
            CheckInt(plan.NewCount, 0, "single restore NewCount");
            ValidateMoves(live, plan, "single restore");
            Check(plan.Moves > 0, "single restore has moves");
            ValidateIdempotent(saved, plan, "single restore");

            Layout liveExact = CloneLayout(saved);
            Plan zero = Engine.Build(saved, liveExact);
            Check(zero != null && zero.Error == "", "single exact no error");
            ValidateTarget(liveExact, zero, "single exact");
            ValidateExactRestored(saved, zero, "single exact");
            CheckInt(zero.Moves, 0, "single exact Moves");
            CheckInt(zero.NewCount, 0, "single exact NewCount");
        }

        private static void TestNonGridExact()
        {
            Display d = MakeDisplay("SINGLE-FREE", true, 0, 0, 1920, 1080, 96);
            int size = 48;
            int[,] pos = new int[,]
            {
                { 100, 120 }, { 230, 130 }, { 350, 400 }, { 500, 420 }
            };
            int count = pos.GetLength(0);
            Layout saved = MakeLayout(new Display[] { d }, size);
            for (int i = 0; i < count; i++)
            {
                AddIcon(saved, "free-" + i.ToString(CultureInfo.InvariantCulture),
                    "SINGLE-FREE", pos[i, 0], pos[i, 1]);
            }
            Layout live = MakeLayout(new Display[] { d }, size);
            for (int i = 0; i < count; i++)
            {
                AddIcon(live, "free-" + i.ToString(CultureInfo.InvariantCulture),
                    "SINGLE-FREE", 800 + i * 3, 600 + i * 2);
            }
            Plan plan = Engine.Build(saved, live);
            Check(plan != null && plan.Error == "", "non-grid restore no error: " + (plan == null ? "null" : plan.Error));
            ValidateTarget(live, plan, "non-grid restore");
            ValidateExactRestored(saved, plan, "non-grid restore");
            ValidateMoves(live, plan, "non-grid restore");
            CheckInt(plan.NewCount, 0, "non-grid restore NewCount");
            ValidateIdempotent(saved, plan, "non-grid restore");
        }

        private static void TestConflictPriority()
        {
            Display d = MakeDisplay("CONFLICT-A", true, 0, 0, 1920, 1080, 96);
            int size = 48;
            int tx = CellX(d, 6, size);
            int ty = CellY(d, 6, size);
            Layout saved = MakeLayout(new Display[] { d }, size);
            AddIcon(saved, "conf-a", "CONFLICT-A", tx, ty);
            AddIcon(saved, "conf-b", "CONFLICT-A", tx, ty);
            Layout live = MakeLayout(new Display[] { d }, size);
            AddIcon(live, "conf-a", "CONFLICT-A", CellX(d, 10, size), CellY(d, 8, size));
            AddIcon(live, "conf-b", "CONFLICT-A", tx, ty);
            Plan plan = Engine.Build(saved, live);
            Check(plan != null && plan.Error == "", "grid conflict no error: " + (plan == null ? "null" : plan.Error));
            ValidateTarget(live, plan, "grid conflict");
            IconItem tb = FindIcon(plan.Target, "conf-b");
            IconItem ta = FindIcon(plan.Target, "conf-a");
            Check(tb != null && ta != null, "grid conflict both icons present");
            Check(tb.Screen == "CONFLICT-A" && tb.X == tx && tb.Y == ty, "grid conflict in-place icon keeps saved position");
            Check(!(ta.X == tx && ta.Y == ty), "grid conflict displaced icon leaves contested position");
            CheckInt(plan.Moves, 1, "grid conflict only displaced icon moves");
            ValidateMoves(live, plan, "grid conflict");
            CheckInt(plan.NewCount, 0, "grid conflict NewCount");
            ValidateIdempotent(saved, plan, "grid conflict");

            Layout savedFree = MakeLayout(new Display[] { d }, size);
            AddIcon(savedFree, "free-conf-p", "CONFLICT-A", 500, 400);
            AddIcon(savedFree, "free-conf-q", "CONFLICT-A", 500, 400);
            Layout liveFree = MakeLayout(new Display[] { d }, size);
            AddIcon(liveFree, "free-conf-p", "CONFLICT-A", 900, 300);
            AddIcon(liveFree, "free-conf-q", "CONFLICT-A", 500, 400);
            Plan planFree = Engine.Build(savedFree, liveFree);
            Check(planFree != null && planFree.Error == "", "free conflict no error: " +
                (planFree == null ? "null" : planFree.Error));
            ValidateTarget(liveFree, planFree, "free conflict");
            IconItem tq = FindIcon(planFree.Target, "free-conf-q");
            IconItem tp = FindIcon(planFree.Target, "free-conf-p");
            Check(tq != null && tp != null, "free conflict both icons present");
            Check(tq.X == 500 && tq.Y == 400, "free conflict in-place icon stays");
            Check(!(tp.X == 500 && tp.Y == 400), "free conflict other icon displaced");
            CheckInt(planFree.NewCount, 0, "free conflict NewCount");
            ValidateMoves(liveFree, planFree, "free conflict");
            ValidateIdempotent(savedFree, planFree, "free conflict");
        }

        private static void TestSameIdRename()
        {
            Display d = MakeDisplay("RENAME-A", true, 0, 0, 1920, 1080, 96);
            int size = 48;
            int sx = CellX(d, 3, size);
            int sy = CellY(d, 2, size);
            Layout saved = MakeLayout(new Display[] { d }, size);
            AddIcon(saved, "rename-1", "旧名称", "C:\\guiwei-test\\old\\app.lnk", "RENAME-A", sx, sy);
            AddIcon(saved, "keep-2", "保留图标", "C:\\guiwei-test\\old\\keep.lnk",
                "RENAME-A", CellX(d, 5, size), CellY(d, 4, size));
            Layout live = MakeLayout(new Display[] { d }, size);
            AddIcon(live, "rename-1", "新名称", "C:\\guiwei-test\\new\\renamed.lnk",
                "RENAME-A", CellX(d, 10, size), CellY(d, 8, size));
            AddIcon(live, "keep-2", "保留图标", "C:\\guiwei-test\\old\\keep.lnk",
                "RENAME-A", CellX(d, 5, size), CellY(d, 4, size));
            Plan plan = Engine.Build(saved, live);
            Check(plan != null && plan.Error == "", "rename no error: " + (plan == null ? "null" : plan.Error));
            ValidateTarget(live, plan, "rename");
            IconItem ti = FindIcon(plan.Target, "rename-1");
            Check(ti != null, "rename icon present");
            Check(ti.Label == "新名称" && ti.Path == "C:\\guiwei-test\\new\\renamed.lnk",
                "rename keeps live label and path");
            Check(ti.Screen == "RENAME-A" && ti.X == sx && ti.Y == sy,
                "rename restores saved position");
            CheckInt(plan.NewCount, 0, "rename NewCount zero");
            CheckInt(plan.Moves, 1, "rename Moves count");
            ValidateMoves(live, plan, "rename");
            ValidateIdempotent(saved, plan, "rename");

            Layout liveAtTarget = CloneLayout(plan.Target);
            Plan plan2 = Engine.Build(saved, liveAtTarget);
            Check(plan2 != null && plan2.Error == "", "rename idempotent no error");
            CheckInt(plan2.Moves, 0, "rename idempotent Moves zero");
            CheckInt(plan2.NewCount, 0, "rename idempotent NewCount zero");
            IconItem ti2 = FindIcon(plan2.Target, "rename-1");
            Check(ti2 != null && ti2.Label == "新名称" && ti2.Path == "C:\\guiwei-test\\new\\renamed.lnk",
                "rename idempotent keeps live metadata");
        }

        private static void TestSoftDelete()
        {
            Display d = MakeDisplay("SOFT-A", true, 0, 0, 1920, 1080, 96);
            int size = 48;
            int ax = CellX(d, 3, size);
            int ay = CellY(d, 3, size);
            int cx = CellX(d, 7, size);
            int cy = CellY(d, 5, size);
            Layout saved = MakeLayout(new Display[] { d }, size);
            AddIcon(saved, "soft-a", "SOFT-A", ax, ay);
            AddIcon(saved, "soft-b", "SOFT-A", CellX(d, 10, size), CellY(d, 10, size));
            AddIcon(saved, "soft-c", "SOFT-A", cx, cy);
            Layout live = MakeLayout(new Display[] { d }, size);
            AddIcon(live, "soft-a", "SOFT-A", CellX(d, 12, size), CellY(d, 4, size));
            AddIcon(live, "soft-c", "SOFT-A", CellX(d, 1, size), CellY(d, 9, size));
            Plan plan = Engine.Build(saved, live);
            Check(plan != null && plan.Error == "", "soft delete no error: " + (plan == null ? "null" : plan.Error));
            ValidateTarget(live, plan, "soft delete");
            CheckInt(plan.Target.Icons.Count, 2, "soft delete target has only live icons");
            Check(FindIcon(plan.Target, "soft-b") == null, "soft deleted ghost icon absent from target");
            Check(FindIcon(plan.Target, "soft-a") != null && FindIcon(plan.Target, "soft-c") != null,
                "soft delete keeps live icons");
            ValidateExactRestored(saved, plan, "soft delete");
            CheckInt(plan.NewCount, 0, "soft delete NewCount zero");
            ValidateMoves(live, plan, "soft delete");
            ValidateIdempotent(saved, plan, "soft delete");

            Layout liveWithNew = CloneLayout(live);
            AddIcon(liveWithNew, "soft-new-d", "新增D", "C:\\guiwei-test\\soft\\new-d.lnk",
                "SOFT-A", CellX(d, 15, size), CellY(d, 7, size));
            AddIcon(liveWithNew, "soft-new-e", "新增E", "C:\\guiwei-test\\soft\\new-e.lnk",
                "SOFT-A", CellX(d, 20, size), CellY(d, 2, size));
            Plan plan2 = Engine.Build(saved, liveWithNew);
            Check(plan2 != null && plan2.Error == "", "soft delete + new no error: " +
                (plan2 == null ? "null" : plan2.Error));
            ValidateTarget(liveWithNew, plan2, "soft delete + new");
            CheckInt(plan2.Target.Icons.Count, 4, "soft delete + new target count");
            CheckInt(plan2.NewCount, 2, "soft delete + new NewCount");
            Check(FindIcon(plan2.Target, "soft-b") == null, "ghost still absent with new icons");
            ValidateExactRestored(saved, plan2, "soft delete + new");
            ValidateNewIcons(saved, plan2, "soft delete + new", 0);
            ValidateMoves(liveWithNew, plan2, "soft delete + new");
            ValidateIdempotent(saved, plan2, "soft delete + new");
        }

        private static void TestDisconnectAndScreenChange()
        {
            int size = 48;
            Display oldD = MakeDisplay("ONLY-OLD", true, 0, 0, 1920, 1080, 96);
            Layout savedSingle = MakeLayout(new Display[] { oldD }, size);
            for (int k = 0; k < 6; k++)
            {
                AddIcon(savedSingle, "one-" + k.ToString(CultureInfo.InvariantCulture), "ONLY-OLD",
                    CellX(oldD, 2 + k, size), CellY(oldD, 2 + (k % 3), size));
            }
            Display newD = MakeDisplay("ONLY-NEW", true, 0, 0, 1920, 1080, 96);
            Layout liveSingle = MakeLayout(new Display[] { newD }, size);
            for (int k = 0; k < 6; k++)
            {
                AddIcon(liveSingle, "one-" + k.ToString(CultureInfo.InvariantCulture), "ONLY-NEW",
                    CellX(newD, 18 - k, size), CellY(newD, 9 - (k % 4), size));
            }
            Plan planSingle = Engine.Build(savedSingle, liveSingle);
            Check(planSingle != null && planSingle.Error == "",
                "single screen replaced no error: " + (planSingle == null ? "null" : planSingle.Error));
            ValidateTarget(liveSingle, planSingle, "single screen replaced");
            for (int i = 0; i < planSingle.Target.Icons.Count; i++)
            {
                IconItem ti = planSingle.Target.Icons[i];
                IconItem si = FindIcon(savedSingle, ti.Id);
                Check(ti.Screen == "ONLY-NEW", "single screen replaced lands on new screen");
                Check(si != null && ti.X == si.X && ti.Y == si.Y,
                    "single screen same geometry preserves coordinates");
            }
            CheckInt(planSingle.NewCount, 0, "single screen replaced NewCount");
            ValidateMoves(liveSingle, planSingle, "single screen replaced");
            ValidateIdempotent(savedSingle, planSingle, "single screen replaced");

            Display top = MakeDisplay("DUAL-TOP", true, 0, 0, 1920, 1080, 96);
            Display bottom = MakeDisplay("DUAL-BOT", false, 0, 1080, 1920, 1080, 96);
            Layout savedDual = MakeLayout(new Display[] { top, bottom }, size);
            for (int k = 0; k < 5; k++)
            {
                AddIcon(savedDual, "dual-top-" + k.ToString(CultureInfo.InvariantCulture), "DUAL-TOP",
                    CellX(top, k, size), CellY(top, 0, size));
                AddIcon(savedDual, "dual-bot-" + k.ToString(CultureInfo.InvariantCulture), "DUAL-BOT",
                    CellX(bottom, 15 + k, size), CellY(bottom, 3, size));
            }

            Display topLive = CloneDisplay(top);
            topLive.Primary = true;
            Layout liveTop = MakeLayout(new Display[] { topLive }, size);
            for (int k = 0; k < 5; k++)
            {
                AddIcon(liveTop, "dual-top-" + k.ToString(CultureInfo.InvariantCulture), "DUAL-TOP",
                    CellX(topLive, 18 + k, size), CellY(topLive, 8, size));
                AddIcon(liveTop, "dual-bot-" + k.ToString(CultureInfo.InvariantCulture), "DUAL-TOP",
                    CellX(topLive, 2 + k, size), CellY(topLive, 11, size));
            }
            Plan planTop = Engine.Build(savedDual, liveTop);
            Check(planTop != null && planTop.Error == "",
                "vertical dual bottom disconnect no error: " + (planTop == null ? "null" : planTop.Error));
            ValidateTarget(liveTop, planTop, "vertical dual bottom disconnect");
            for (int i = 0; i < planTop.Target.Icons.Count; i++)
            {
                Check(planTop.Target.Icons[i].Screen == "DUAL-TOP",
                    "bottom disconnect target stays on live top screen");
            }
            for (int k = 0; k < 5; k++)
            {
                IconItem ti = FindIcon(planTop.Target, "dual-top-" + k.ToString(CultureInfo.InvariantCulture));
                IconItem si = FindIcon(savedDual, "dual-top-" + k.ToString(CultureInfo.InvariantCulture));
                Check(ti != null && si != null && ti.X == si.X && ti.Y == si.Y,
                    "connected top screen icon stays at saved position");
            }
            CheckInt(planTop.NewCount, 0, "vertical dual bottom disconnect NewCount");
            ValidateMoves(liveTop, planTop, "vertical dual bottom disconnect");
            ValidateIdempotent(savedDual, planTop, "vertical dual bottom disconnect");

            Display botLive = CloneDisplay(bottom);
            botLive.Primary = true;
            Layout liveBot = MakeLayout(new Display[] { botLive }, size);
            for (int k = 0; k < 5; k++)
            {
                AddIcon(liveBot, "dual-top-" + k.ToString(CultureInfo.InvariantCulture), "DUAL-BOT",
                    CellX(botLive, 4 + k, size), CellY(botLive, 7, size));
                AddIcon(liveBot, "dual-bot-" + k.ToString(CultureInfo.InvariantCulture), "DUAL-BOT",
                    CellX(botLive, 19 + k, size), CellY(botLive, 1, size));
            }
            Plan planBot = Engine.Build(savedDual, liveBot);
            Check(planBot != null && planBot.Error == "",
                "vertical dual top disconnect no error: " + (planBot == null ? "null" : planBot.Error));
            ValidateTarget(liveBot, planBot, "vertical dual top disconnect");
            for (int i = 0; i < planBot.Target.Icons.Count; i++)
            {
                Check(planBot.Target.Icons[i].Screen == "DUAL-BOT",
                    "top disconnect target stays on live bottom screen");
            }
            for (int k = 0; k < 5; k++)
            {
                IconItem ti = FindIcon(planBot.Target, "dual-bot-" + k.ToString(CultureInfo.InvariantCulture));
                IconItem si = FindIcon(savedDual, "dual-bot-" + k.ToString(CultureInfo.InvariantCulture));
                Check(ti != null && si != null && ti.X == si.X && ti.Y == si.Y,
                    "connected bottom screen icon stays at saved position");
            }
            CheckInt(planBot.NewCount, 0, "vertical dual top disconnect NewCount");
            ValidateMoves(liveBot, planBot, "vertical dual top disconnect");
            ValidateIdempotent(savedDual, planBot, "vertical dual top disconnect");
        }

        private static void TestDpiAndResolutions()
        {
            int[] dpis = new int[] { 96, 120, 144, 168, 192 };
            int[][] res = new int[][]
            {
                new int[] { 1920, 1080 },
                new int[] { 2560, 1440 },
                new int[] { 2560, 1600 },
                new int[] { 3840, 2160 },
                new int[] { 1080, 1920 },
                new int[] { 1440, 2560 }
            };
            Rng rng = new Rng(0x0D91C0DEu);
            int caseIndex = 0;
            for (int di = 0; di < dpis.Length; di++)
            {
                for (int ri = 0; ri < res.Length; ri++)
                {
                    int dpi = dpis[di];
                    int w = res[ri][0];
                    int h = res[ri][1];
                    int size = Scale(48, dpi);
                    string id = "DPI-" + dpi.ToString(CultureInfo.InvariantCulture) + "-" +
                        w.ToString(CultureInfo.InvariantCulture) + "x" + h.ToString(CultureInfo.InvariantCulture);
                    string name = "dpi-case-" + caseIndex.ToString(CultureInfo.InvariantCulture) + "-" + id;
                    Display d = MakeDisplay(id, true, 0, 0, w, h, dpi);
                    int cols, rows;
                    GetGrid(d, size, out cols, out rows);
                    Check(cols > 0 && rows > 0, name + ": grid non-empty");
                    int capacity = cols * rows;
                    Check(capacity >= 20, name + ": capacity enough");
                    int n = 8;
                    if (n > capacity)
                    {
                        n = capacity;
                    }
                    Layout saved = MakeLayout(new Display[] { d }, size);
                    HashSet<int> used = new HashSet<int>();
                    int[] chosenCols = new int[n];
                    int[] chosenRows = new int[n];
                    chosenCols[0] = cols - 1;
                    chosenRows[0] = rows - 1;
                    used.Add((rows - 1) * cols + (cols - 1));
                    if (n > 1)
                    {
                        chosenCols[1] = 0;
                        chosenRows[1] = 0;
                        used.Add(0);
                    }
                    for (int k = 2; k < n; k++)
                    {
                        int c, r, key;
                        do
                        {
                            c = rng.Next(cols);
                            r = rng.Next(rows);
                            key = r * cols + c;
                        } while (used.Contains(key));
                        used.Add(key);
                        chosenCols[k] = c;
                        chosenRows[k] = r;
                    }
                    for (int k = 0; k < n; k++)
                    {
                        AddIcon(saved, "dpi-" + caseIndex.ToString(CultureInfo.InvariantCulture) + "-" +
                            k.ToString(CultureInfo.InvariantCulture), id,
                            CellX(d, chosenCols[k], size), CellY(d, chosenRows[k], size));
                    }
                    Layout live = MakeLayout(new Display[] { d }, size);
                    for (int k = 0; k < n; k++)
                    {
                        int x;
                        int y;
                        if (k % 3 == 0)
                        {
                            x = w + 80 + k * 7;
                            y = h + 80 + k * 5;
                        }
                        else if (k % 3 == 1)
                        {
                            x = rng.Next(Math.Max(1, w - size));
                            y = rng.Next(Math.Max(1, h - size));
                        }
                        else
                        {
                            int c = rng.Next(cols);
                            int r = rng.Next(rows);
                            x = CellX(d, c, size);
                            y = CellY(d, r, size);
                        }
                        if (k == 0)
                        {
                            x = d.X + size;
                            y = d.Y + size;
                        }
                        AddIcon(live, "dpi-" + caseIndex.ToString(CultureInfo.InvariantCulture) + "-" +
                            k.ToString(CultureInfo.InvariantCulture), id, x, y);
                    }
                    Plan plan = Engine.Build(saved, live);
                    Check(plan != null, name + ": plan not null");
                    Check(plan.Error == "", name + ": no error (" + plan.Error + ")");
                    ValidateTarget(live, plan, name);
                    ValidateExactRestored(saved, plan, name);
                    ValidateGridAligned(plan.Target, plan.Target.Size, name);
                    CheckInt(plan.NewCount, 0, name + ": NewCount");
                    ValidateMoves(live, plan, name);
                    Check(plan.Moves > 0, name + ": scrambled icons cause Moves");
                    ValidateIdempotent(saved, plan, name);
                    caseIndex++;
                }
            }
        }

        private static void TestWheelSizeChange()
        {
            Display d = MakeDisplay("WHEEL-UP", true, 0, 0, 1920, 1080, 96);
            int savedSize = 48;
            int liveSize = 64;
            int[,] cells = new int[,]
            {
                { 0, 0 }, { 3, 2 }, { 8, 5 }, { 14, 9 }, { 20, 12 },
                { 24, 13 }, { 12, 13 }, { 5, 10 }, { 17, 4 }, { 22, 7 }
            };
            int count = cells.GetLength(0);
            Layout saved = MakeLayout(new Display[] { d }, savedSize);
            for (int i = 0; i < count; i++)
            {
                AddIcon(saved, "wheel-up-" + i.ToString(CultureInfo.InvariantCulture), "WHEEL-UP",
                    CellX(d, cells[i, 0], savedSize), CellY(d, cells[i, 1], savedSize));
            }
            Layout live = MakeLayout(new Display[] { d }, liveSize);
            for (int i = 0; i < count; i++)
            {
                AddIcon(live, "wheel-up-" + i.ToString(CultureInfo.InvariantCulture), "WHEEL-UP",
                    CellX(d, cells[i, 0], savedSize), CellY(d, cells[i, 1], savedSize));
            }
            Plan plan = Engine.Build(saved, live);
            Check(plan != null && plan.Error == "", "wheel grow no error: " + (plan == null ? "null" : plan.Error));
            ValidateTarget(live, plan, "wheel grow");
            CheckInt(plan.Target.Size, liveSize, "wheel grow adopts live size");
            ValidateGridAligned(plan.Target, plan.Target.Size, "wheel grow");
            CheckInt(plan.NewCount, 0, "wheel grow NewCount");
            ValidateMoves(live, plan, "wheel grow");
            Check(plan.Moves > 0, "wheel grow moves overflowing icons");
            ValidateIdempotent(saved, plan, "wheel grow");

            Display d2 = MakeDisplay("WHEEL-DOWN", true, 0, 0, 1920, 1080, 96);
            int savedSize2 = 72;
            int liveSize2 = 48;
            int[,] cells2 = new int[,]
            {
                { 0, 0 }, { 4, 3 }, { 9, 6 }, { 15, 9 }, { 22, 12 },
                { 12, 12 }, { 7, 4 }, { 20, 7 }, { 2, 11 }, { 18, 1 }
            };
            int count2 = cells2.GetLength(0);
            Layout saved2 = MakeLayout(new Display[] { d2 }, savedSize2);
            for (int i = 0; i < count2; i++)
            {
                AddIcon(saved2, "wheel-down-" + i.ToString(CultureInfo.InvariantCulture), "WHEEL-DOWN",
                    CellX(d2, cells2[i, 0], savedSize2), CellY(d2, cells2[i, 1], savedSize2));
            }
            Layout live2 = MakeLayout(new Display[] { d2 }, liveSize2);
            for (int i = 0; i < count2; i++)
            {
                AddIcon(live2, "wheel-down-" + i.ToString(CultureInfo.InvariantCulture), "WHEEL-DOWN",
                    CellX(d2, cells2[i, 0], savedSize2), CellY(d2, cells2[i, 1], savedSize2));
            }
            Plan plan2 = Engine.Build(saved2, live2);
            Check(plan2 != null && plan2.Error == "", "wheel shrink no error: " + (plan2 == null ? "null" : plan2.Error));
            ValidateTarget(live2, plan2, "wheel shrink");
            CheckInt(plan2.Target.Size, liveSize2, "wheel shrink adopts live size");
            ValidateGridAligned(plan2.Target, plan2.Target.Size, "wheel shrink");
            CheckInt(plan2.NewCount, 0, "wheel shrink NewCount");
            ValidateMoves(live2, plan2, "wheel shrink");
            ValidateIdempotent(saved2, plan2, "wheel shrink");
        }

        private static void TestNewIconEdgeAndGap()
        {
            Display d = MakeDisplay("NEW-EDGE", true, 0, 0, 1920, 1080, 96);
            int size = 48;
            Layout saved = MakeLayout(new Display[] { d }, size);
            for (int r = 5; r <= 8; r++)
            {
                for (int c = 8; c <= 12; c++)
                {
                    AddIcon(saved, "old-c-" + r.ToString(CultureInfo.InvariantCulture) + "-" +
                        c.ToString(CultureInfo.InvariantCulture), "NEW-EDGE",
                        CellX(d, c, size), CellY(d, r, size));
                }
            }
            Layout live = CloneLayout(saved);
            for (int k = 0; k < 5; k++)
            {
                AddIcon(live, "new-c-" + k.ToString(CultureInfo.InvariantCulture), "NEW-EDGE",
                    CellX(d, 2 + k, size), CellY(d, 2 + k, size));
            }
            Plan plan = Engine.Build(saved, live);
            Check(plan != null && plan.Error == "", "new center block no error: " +
                (plan == null ? "null" : plan.Error));
            ValidateTarget(live, plan, "new center block");
            ValidateExactRestored(saved, plan, "new center block");
            CheckInt(plan.NewCount, 5, "new center block NewCount");
            ValidateNewIcons(saved, plan, "new center block", 0);
            ValidateMoves(live, plan, "new center block");
            ValidateIdempotent(saved, plan, "new center block");

            Layout savedCorner = MakeLayout(new Display[] { d }, size);
            AddIcon(savedCorner, "old-corner", "NEW-EDGE", CellX(d, 0, size), CellY(d, 0, size));
            Layout liveCorner = CloneLayout(savedCorner);
            AddIcon(liveCorner, "new-corner", "NEW-EDGE", CellX(d, 10, size), CellY(d, 10, size));
            Plan planCorner = Engine.Build(savedCorner, liveCorner);
            Check(planCorner != null && planCorner.Error == "", "new corner no error: " +
                (planCorner == null ? "null" : planCorner.Error));
            ValidateTarget(liveCorner, planCorner, "new corner");
            ValidateExactRestored(savedCorner, planCorner, "new corner");
            CheckInt(planCorner.NewCount, 1, "new corner NewCount");
            ValidateNewIcons(savedCorner, planCorner, "new corner", 0);
            ValidateIdempotent(savedCorner, planCorner, "new corner");
        }

        private static void TestCapacityAndErrors()
        {
            Display d = MakeDisplay("CAP-A", true, 0, 0, 1920, 1080, 96);
            int size = 48;
            Layout savedBase = MakeLayout(new Display[] { d }, size);
            AddIcon(savedBase, "cap-base", "CAP-A", CellX(d, 0, size), CellY(d, 0, size));

            Plan pNullSaved = Engine.Build(null, savedBase);
            Check(pNullSaved != null && pNullSaved.Error != "", "null saved returns Error");
            Plan pNullLive = Engine.Build(savedBase, null);
            Check(pNullLive != null && pNullLive.Error != "", "null live returns Error");
            Layout noScreens = new Layout();
            noScreens.Size = size;
            noScreens.Screens = new List<Display>();
            noScreens.Icons = new List<IconItem>();
            Plan pNoScreens = Engine.Build(savedBase, noScreens);
            Check(pNoScreens != null && pNoScreens.Error != "", "no live screens returns Error");

            Display tiny = MakeDisplay("TINY-A", true, 0, 0, 120, 120, 96);
            int tcols, trows;
            GetGrid(tiny, size, out tcols, out trows);
            CheckInt(tcols * trows, 1, "tiny screen grid capacity one");
            Layout savedTiny = MakeLayout(new Display[] { tiny }, size);
            AddIcon(savedTiny, "tiny-1", "TINY-A", CellX(tiny, 0, size), CellY(tiny, 0, size));
            Layout liveTiny = CloneLayout(savedTiny);
            Plan pTinyOk = Engine.Build(savedTiny, liveTiny);
            Check(pTinyOk != null && pTinyOk.Error == "", "tiny feasible no error: " +
                (pTinyOk == null ? "null" : pTinyOk.Error));
            ValidateTarget(liveTiny, pTinyOk, "tiny feasible");
            CheckInt(pTinyOk.Moves, 0, "tiny feasible Moves zero");
            Layout liveTinyTooMany = CloneLayout(liveTiny);
            AddIcon(liveTinyTooMany, "tiny-2", "TINY-A", CellX(tiny, 0, size), CellY(tiny, 0, size));
            AddIcon(liveTinyTooMany, "tiny-3", "TINY-A", CellX(tiny, 0, size), CellY(tiny, 0, size));
            Plan pTinyFull = Engine.Build(savedTiny, liveTinyTooMany);
            Check(pTinyFull != null && pTinyFull.Error != "", "tiny over capacity returns Error");
            Layout savedTinyConflict = MakeLayout(new Display[] { tiny }, size);
            AddIcon(savedTinyConflict, "tiny-c1", "TINY-A", CellX(tiny, 0, size), CellY(tiny, 0, size));
            AddIcon(savedTinyConflict, "tiny-c2", "TINY-A", CellX(tiny, 0, size), CellY(tiny, 0, size));
            Layout liveTinyConflict = CloneLayout(savedTinyConflict);
            Plan pTinyConflict = Engine.Build(savedTinyConflict, liveTinyConflict);
            Check(pTinyConflict != null && pTinyConflict.Error != "",
                "tiny matched conflict over capacity returns Error");

            Layout denseSaved = MakeLayout(new Display[] { d }, size);
            for (int r = 1; r <= 11; r += 2)
            {
                for (int c = 1; c <= 23; c += 2)
                {
                    AddIcon(denseSaved, "dens-" + r.ToString(CultureInfo.InvariantCulture) + "-" +
                        c.ToString(CultureInfo.InvariantCulture), "CAP-A",
                        CellX(d, c, size), CellY(d, r, size));
                }
            }
            Layout denseLive = CloneLayout(denseSaved);
            Plan pDenseOk = Engine.Build(denseSaved, denseLive);
            Check(pDenseOk != null && pDenseOk.Error == "", "dense gap base no error: " +
                (pDenseOk == null ? "null" : pDenseOk.Error));
            ValidateTarget(denseLive, pDenseOk, "dense gap base");
            CheckInt(pDenseOk.Moves, 0, "dense gap base Moves zero");
            ValidateIdempotent(denseSaved, pDenseOk, "dense gap base");

            Layout denseWith5 = CloneLayout(denseLive);
            for (int k = 0; k < 5; k++)
            {
                AddIcon(denseWith5, "dens-new-" + k.ToString(CultureInfo.InvariantCulture), "CAP-A",
                    CellX(d, k, size), CellY(d, 2, size));
            }
            Plan pDense5 = Engine.Build(denseSaved, denseWith5);
            Check(pDense5 != null && pDense5.Error == "", "dense safe boundary 5 new no error: " +
                (pDense5 == null ? "null" : pDense5.Error));
            ValidateTarget(denseWith5, pDense5, "dense safe boundary 5 new");
            CheckInt(pDense5.NewCount, 5, "dense safe boundary NewCount");
            ValidateNewIcons(denseSaved, pDense5, "dense safe boundary 5 new", 0);
            ValidateIdempotent(denseSaved, pDense5, "dense safe boundary 5 new");

            Layout denseWith26 = CloneLayout(denseLive);
            for (int k = 0; k < 26; k++)
            {
                AddIcon(denseWith26, "dens-over-" + k.ToString(CultureInfo.InvariantCulture), "CAP-A",
                    CellX(d, k % 25, size), CellY(d, 2, size));
            }
            Plan pDense26 = Engine.Build(denseSaved, denseWith26);
            Check(pDense26 != null && pDense26.Error != "",
                "dense safe boundary 26 new over capacity returns Error");
        }

        private static void AddSampleCells(List<int[]> cells, int row, int[] cols)
        {
            for (int i = 0; i < cols.Length; i++)
            {
                cells.Add(new int[] { cols[i], row });
            }
        }

        private static void AddSampleCellsRange(List<int[]> cells, int row, int first, int last)
        {
            for (int c = first; c <= last; c++)
            {
                cells.Add(new int[] { c, row });
            }
        }

        private static List<int[]> Sample93Cells()
        {
            List<int[]> cells = new List<int[]>();
            AddSampleCells(cells, 0, new int[] { 0, 1, 7, 13, 14, 17, 18 });
            AddSampleCellsRange(cells, 0, 26, 33);
            AddSampleCells(cells, 1, new int[] { 0, 1, 13, 14 });
            AddSampleCellsRange(cells, 1, 26, 33);
            AddSampleCells(cells, 2, new int[] { 0, 1 });
            AddSampleCellsRange(cells, 2, 26, 33);
            AddSampleCellsRange(cells, 3, 26, 33);
            AddSampleCells(cells, 4, new int[] { 0 });
            AddSampleCells(cells, 5, new int[] { 0, 1 });
            AddSampleCells(cells, 6, new int[] { 0 });
            AddSampleCells(cells, 7, new int[] { 0, 1 });
            AddSampleCells(cells, 8, new int[] { 0 });
            AddSampleCellsRange(cells, 12, 0, 5);
            AddSampleCellsRange(cells, 12, 31, 33);
            AddSampleCellsRange(cells, 13, 0, 5);
            AddSampleCellsRange(cells, 13, 30, 33);
            AddSampleCellsRange(cells, 14, 0, 5);
            AddSampleCellsRange(cells, 14, 29, 33);
            AddSampleCellsRange(cells, 15, 0, 5);
            AddSampleCellsRange(cells, 15, 29, 33);
            if (cells.Count != 93)
            {
                throw new Exception("sample cell count is not 93: " + cells.Count.ToString(CultureInfo.InvariantCulture));
            }
            return cells;
        }

        private static Display MakeSampleDisplay(string id, int w, int h)
        {
            return MakeCustomDisplay(id, true, 0, 0, w, h, 96, 75, 84, 17, 2);
        }

        private static Layout BuildSampleLayout(string screenId, int w, int h, int size)
        {
            Display d = MakeSampleDisplay(screenId, w, h);
            Layout l = MakeLayout(new Display[] { d }, size);
            List<int[]> cells = Sample93Cells();
            for (int i = 0; i < cells.Count; i++)
            {
                int col = cells[i][0];
                int row = cells[i][1];
                AddIcon(l, "anon-" + i.ToString("000", CultureInfo.InvariantCulture),
                    "匿名图标" + i.ToString(CultureInfo.InvariantCulture),
                    "C:\\guiwei-test\\anon\\item" + i.ToString(CultureInfo.InvariantCulture) + ".lnk",
                    screenId, CellX(d, col, size), CellY(d, row, size));
            }
            return l;
        }

        private static void ScrambleSampleLive(Layout live, Layout saved, int size)
        {
            List<int[]> cells = Sample93Cells();
            for (int i = 0; i < live.Icons.Count; i++)
            {
                IconItem ti = live.Icons[i];
                if (i % 17 == 0)
                {
                    ti.X = 4000 + i * 3;
                    ti.Y = 3000 + i * 2;
                }
                else if (i % 19 == 0)
                {
                    ti.X = -300 - i;
                    ti.Y = -200 - i;
                }
                else
                {
                    int[] cell = cells[(i * 13 + 7) % cells.Count];
                    Display d = live.Screens[0];
                    ti.X = CellX(d, cell[0], size);
                    ti.Y = CellY(d, cell[1], size);
                }
            }
        }

        private static void TestAnon93Sample()
        {
            int size = 41;
            int w = 2560;
            int h = 1392;
            Layout saved = BuildSampleLayout("SAMPLE-93", w, h, size);
            CheckInt(saved.Icons.Count, 93, "sample saved icon count");
            Display sd = saved.Screens[0];
            int cols, rows;
            GetGrid(sd, size, out cols, out rows);
            CheckInt(cols, 34, "sample grid columns");
            CheckInt(rows, 16, "sample grid rows");

            Layout liveSame = CloneLayout(saved);
            ScrambleSampleLive(liveSame, saved, size);
            Plan pSame = Engine.Build(saved, liveSame);
            Check(pSame != null && pSame.Error == "", "sample same env no error: " +
                (pSame == null ? "null" : pSame.Error));
            ValidateTarget(liveSame, pSame, "sample same env");
            ValidateExactRestored(saved, pSame, "sample same env");
            ValidateGridAligned(pSame.Target, pSame.Target.Size, "sample same env");
            CheckInt(pSame.NewCount, 0, "sample same env NewCount");
            ValidateMoves(liveSame, pSame, "sample same env");
            Check(pSame.Moves > 0, "sample same env moves scrambled icons");
            ValidateIdempotent(saved, pSame, "sample same env");

            Layout liveExact = CloneLayout(saved);
            Plan pExact = Engine.Build(saved, liveExact);
            Check(pExact != null && pExact.Error == "", "sample exact no error");
            CheckInt(pExact.Moves, 0, "sample exact Moves zero");
            CheckInt(pExact.NewCount, 0, "sample exact NewCount zero");
            ValidateExactRestored(saved, pExact, "sample exact");

            Layout liveNewId = BuildSampleLayout("SAMPLE-NEW", w, h, size);
            ScrambleSampleLive(liveNewId, saved, size);
            Display nd = liveNewId.Screens[0];
            for (int i = 0; i < liveNewId.Icons.Count; i++)
            {
                liveNewId.Icons[i].Screen = "SAMPLE-NEW";
            }
            Plan pSwap = Engine.Build(saved, liveNewId);
            Check(pSwap != null && pSwap.Error == "", "sample screen id swap no error: " +
                (pSwap == null ? "null" : pSwap.Error));
            ValidateTarget(liveNewId, pSwap, "sample screen id swap");
            for (int i = 0; i < pSwap.Target.Icons.Count; i++)
            {
                IconItem ti = pSwap.Target.Icons[i];
                IconItem si = FindIcon(saved, ti.Id);
                Check(ti.Screen == "SAMPLE-NEW", "sample screen swap target screen updated");
                Check(si != null && ti.X == si.X && ti.Y == si.Y,
                    "sample screen swap same grid preserves coordinates");
            }
            ValidateGridAligned(pSwap.Target, pSwap.Target.Size, "sample screen id swap");
            CheckInt(pSwap.NewCount, 0, "sample screen id swap NewCount");
            ValidateMoves(liveNewId, pSwap, "sample screen id swap");
            ValidateIdempotent(saved, pSwap, "sample screen id swap");

            Layout liveSmall = BuildSampleLayout("SAMPLE-SMALL", 1920, 1080, size);
            Display sm = liveSmall.Screens[0];
            List<int[]> sampleCells = Sample93Cells();
            for (int i = 0; i < liveSmall.Icons.Count; i++)
            {
                liveSmall.Icons[i].Screen = "SAMPLE-SMALL";
                int[] cell = sampleCells[(i * 5 + 3) % sampleCells.Count];
                liveSmall.Icons[i].X = CellX(sm, cell[0], size);
                liveSmall.Icons[i].Y = CellY(sm, cell[1], size);
            }
            Plan pSmall = Engine.Build(saved, liveSmall);
            Check(pSmall != null && pSmall.Error == "", "sample screen 1080p no error: " +
                (pSmall == null ? "null" : pSmall.Error));
            ValidateTarget(liveSmall, pSmall, "sample screen 1080p");
            ValidateGridAligned(pSmall.Target, pSmall.Target.Size, "sample screen 1080p");
            CheckInt(pSmall.Target.Icons.Count, 93, "sample screen 1080p keeps 93 icons");
            CheckInt(pSmall.NewCount, 0, "sample screen 1080p NewCount");
            ValidateMoves(liveSmall, pSmall, "sample screen 1080p");
            Check(pSmall.Moves > 0, "sample screen 1080p moves icons");
            for (int i = 0; i < pSmall.Target.Icons.Count; i++)
            {
                Check(pSmall.Target.Icons[i].Screen == "SAMPLE-SMALL", "sample screen 1080p screen id");
            }
            ValidateIdempotent(saved, pSmall, "sample screen 1080p");

            Layout liveBig = CloneLayout(saved);
            liveBig.Size = 72;
            Plan pBig = Engine.Build(saved, liveBig);
            Check(pBig != null && pBig.Error == "", "sample icon enlarge no error: " +
                (pBig == null ? "null" : pBig.Error));
            ValidateTarget(liveBig, pBig, "sample icon enlarge");
            CheckInt(pBig.Target.Size, 72, "sample icon enlarge adopts live size");
            ValidateGridAligned(pBig.Target, pBig.Target.Size, "sample icon enlarge");
            CheckInt(pBig.Target.Icons.Count, 93, "sample icon enlarge keeps 93 icons");
            CheckInt(pBig.NewCount, 0, "sample icon enlarge NewCount");
            ValidateMoves(liveBig, pBig, "sample icon enlarge");
            Check(pBig.Moves > 0, "sample icon enlarge moves edge icons");
            ValidateIdempotent(saved, pBig, "sample icon enlarge");
        }

        private static void TestRandomArrangements()
        {
            RunRandomGeneral();
            RunRandomDisconnects();
            RunDenseRandom();
        }

        private static void RunRandomGeneral()
        {
            Rng rng = new Rng(0x5EED1234u);
            int[] dpiSet = new int[] { 96, 120, 144, 168, 192 };
            for (int ci = 0; ci < 36; ci++)
            {
                int preset = rng.Next(8);
                int dpi = dpiSet[rng.Next(dpiSet.Length)];
                int size = Scale(48, dpi);
                string prefix = "RND" + ci.ToString(CultureInfo.InvariantCulture);
                List<Display> screens = new List<Display>();
                if (preset == 0)
                {
                    screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 1920, 1080, dpi));
                }
                else if (preset == 1)
                {
                    if (rng.Chance(1, 2))
                    {
                        screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 1080, 1920, dpi));
                    }
                    else
                    {
                        screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 2560, 1440, dpi));
                    }
                }
                else if (preset == 2)
                {
                    screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 1920, 1080, dpi));
                    screens.Add(MakeDisplay(prefix + "-R", false, 1920, 0, 2560, 1440, dpi));
                }
                else if (preset == 3)
                {
                    screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 1920, 1080, dpi));
                    screens.Add(MakeDisplay(prefix + "-L", false, -1920, 0, 1920, 1080, dpi));
                }
                else if (preset == 4)
                {
                    screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 1920, 1080, dpi));
                    screens.Add(MakeDisplay(prefix + "-B", false, 0, 1080, 1920, 1080, dpi));
                }
                else if (preset == 5)
                {
                    screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 1920, 1080, dpi));
                    screens.Add(MakeDisplay(prefix + "-T", false, 0, -1080, 1920, 1080, dpi));
                }
                else if (preset == 6)
                {
                    screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 1920, 1080, dpi));
                    screens.Add(MakeDisplay(prefix + "-R", false, 1920, 0, 1920, 1080, dpi));
                    screens.Add(MakeDisplay(prefix + "-B", false, 0, 1080, 1920, 1080, dpi));
                }
                else
                {
                    int pick = rng.Next(4);
                    if (pick == 0)
                    {
                        screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 3840, 2160, dpi));
                    }
                    else if (pick == 1)
                    {
                        screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 2560, 1600, dpi));
                    }
                    else if (pick == 2)
                    {
                        screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 1440, 2560, dpi));
                    }
                    else
                    {
                        screens.Add(MakeDisplay(prefix + "-P", true, 0, 0, 2560, 1440, dpi));
                    }
                }

                Layout saved = MakeLayout(screens, size);
                int nSaved = 3 + rng.Next(6);
                HashSet<long> used = new HashSet<long>();
                for (int k = 0; k < nSaved; k++)
                {
                    int si = 0;
                    int c = 0;
                    int r = 0;
                    while (true)
                    {
                        si = rng.Next(screens.Count);
                        Display sd = screens[si];
                        int cols, rows;
                        GetGrid(sd, size, out cols, out rows);
                        int minC = 2;
                        int maxC = cols - 3;
                        if (maxC < minC)
                        {
                            minC = 0;
                            maxC = cols - 1;
                        }
                        int minR = 2;
                        int maxR = rows - 3;
                        if (maxR < minR)
                        {
                            minR = 0;
                            maxR = rows - 1;
                        }
                        c = minC + rng.Next(maxC - minC + 1);
                        r = minR + rng.Next(maxR - minR + 1);
                        long key = ((long)si * 1000000L + (long)c) * 1000000L + (long)r;
                        if (!used.Contains(key))
                        {
                            used.Add(key);
                            break;
                        }
                    }
                    Display chosen = screens[si];
                    AddIcon(saved, "rg-" + ci.ToString(CultureInfo.InvariantCulture) + "-s" +
                        k.ToString(CultureInfo.InvariantCulture), chosen.Id,
                        CellX(chosen, c, size), CellY(chosen, r, size));
                }

                int ghostCount = 0;
                if (nSaved >= 4 && rng.Chance(1, 3))
                {
                    ghostCount = 1;
                }
                if (nSaved >= 7 && rng.Chance(1, 5))
                {
                    ghostCount = 2;
                }
                Layout live = MakeLayout(screens, size);
                for (int k = ghostCount; k < saved.Icons.Count; k++)
                {
                    IconItem si = saved.Icons[k];
                    IconItem li = new IconItem();
                    li.Id = si.Id;
                    li.Path = si.Path;
                    li.Label = si.Label;
                    if (rng.Chance(1, 5))
                    {
                        li.Path = si.Path + ".renamed";
                        li.Label = si.Label + "改";
                    }
                    Display ld = live.Screens[rng.Next(live.Screens.Count)];
                    int lcols, lrows;
                    GetGrid(ld, size, out lcols, out lrows);
                    if (rng.Chance(1, 5))
                    {
                        li.X = -120 - rng.Next(300);
                        li.Y = -120 - rng.Next(300);
                    }
                    else
                    {
                        int lc = rng.Next(Math.Max(1, lcols));
                        int lr = rng.Next(Math.Max(1, lrows));
                        li.X = CellX(ld, lc, size);
                        li.Y = CellY(ld, lr, size);
                    }
                    li.Screen = ld.Id;
                    live.Icons.Add(li);
                }
                int newCount = 0;
                if (rng.Chance(1, 2))
                {
                    newCount = 1 + rng.Next(3);
                }
                for (int k = 0; k < newCount; k++)
                {
                    Display ld = live.Screens[rng.Next(live.Screens.Count)];
                    int lcols, lrows;
                    GetGrid(ld, size, out lcols, out lrows);
                    int lc = rng.Next(Math.Max(1, lcols));
                    int lr = rng.Next(Math.Max(1, lrows));
                    string nid = "rg-" + ci.ToString(CultureInfo.InvariantCulture) + "-n" +
                        k.ToString(CultureInfo.InvariantCulture);
                    AddIcon(live, nid, "新增" + nid,
                        "C:\\guiwei-test\\random\\rg" + ci.ToString(CultureInfo.InvariantCulture) +
                        "\\new" + k.ToString(CultureInfo.InvariantCulture) + ".lnk",
                        ld.Id, CellX(ld, lc, size), CellY(ld, lr, size));
                }
                Plan plan = Engine.Build(saved, live);
                string name = "random-general-" + ci.ToString(CultureInfo.InvariantCulture);
                Check(plan != null, name + ": plan not null");
                Check(plan.Error == "", name + ": no error (" + plan.Error + ")");
                ValidateTarget(live, plan, name);
                ValidateExactRestored(saved, plan, name);
                CheckInt(plan.NewCount, newCount, name + ": NewCount");
                ValidateMoves(live, plan, name);
                ValidateNewIcons(saved, plan, name, 1);
                ValidateIdempotent(saved, plan, name);
            }
        }

        private static void RunRandomDisconnects()
        {
            int size = 48;
            for (int di = 0; di < 8; di++)
            {
                bool vertical = di < 4;
                bool keepSecond = (di % 2 == 1);
                int dpi;
                if (vertical)
                {
                    dpi = di < 2 ? 96 : 144;
                }
                else
                {
                    dpi = di < 6 ? 120 : 192;
                }
                size = Scale(48, dpi);
                string prefix = "RDISC" + di.ToString(CultureInfo.InvariantCulture);
                Display first;
                Display second;
                if (vertical)
                {
                    first = MakeDisplay(prefix + "-TOP", true, 0, 0, 1920, 1080, dpi);
                    second = MakeDisplay(prefix + "-BOT", false, 0, 1080, 1920, 1080, dpi);
                }
                else
                {
                    first = MakeDisplay(prefix + "-LEFT", true, 0, 0, 1920, 1080, dpi);
                    second = MakeDisplay(prefix + "-RIGHT", false, 1920, 0, 1920, 1080, dpi);
                }
                Layout saved = MakeLayout(new Display[] { first, second }, size);
                int cols, rows;
                GetGrid(first, size, out cols, out rows);
                for (int k = 0; k < 3; k++)
                {
                    AddIcon(saved, "rd-" + di.ToString(CultureInfo.InvariantCulture) + "-a" +
                        k.ToString(CultureInfo.InvariantCulture), prefix + "-" + (vertical ? "TOP" : "LEFT"),
                        CellX(first, 1 + k, size), CellY(first, 2, size));
                }
                for (int k = 0; k < 3; k++)
                {
                    AddIcon(saved, "rd-" + di.ToString(CultureInfo.InvariantCulture) + "-b" +
                        k.ToString(CultureInfo.InvariantCulture), prefix + "-" + (vertical ? "BOT" : "RIGHT"),
                        CellX(second, cols - 4 + k, size), CellY(second, 2, size));
                }
                Display kept = keepSecond ? second : first;
                Display keptLive = CloneDisplay(kept);
                keptLive.Primary = true;
                Layout live = MakeLayout(new Display[] { keptLive }, size);
                for (int k = 0; k < saved.Icons.Count; k++)
                {
                    IconItem si = saved.Icons[k];
                    int lc;
                    int lr;
                    if (k < 3)
                    {
                        lc = 4 + k;
                        lr = 5;
                    }
                    else
                    {
                        lc = 10 + (k - 3);
                        lr = 8;
                    }
                    AddIcon(live, si.Id, si.Label, si.Path, keptLive.Id,
                        CellX(keptLive, lc, size), CellY(keptLive, lr, size));
                }
                int mNew = 1 + (di % 2);
                for (int k = 0; k < mNew; k++)
                {
                    string nid = "rd-" + di.ToString(CultureInfo.InvariantCulture) + "-n" +
                        k.ToString(CultureInfo.InvariantCulture);
                    AddIcon(live, nid, "新增" + nid,
                        "C:\\guiwei-test\\random\\rd" + di.ToString(CultureInfo.InvariantCulture) +
                        "\\new" + k.ToString(CultureInfo.InvariantCulture) + ".lnk",
                        keptLive.Id, CellX(keptLive, 15 + k, size), CellY(keptLive, 4, size));
                }
                Plan plan = Engine.Build(saved, live);
                string name = "random-disconnect-" + di.ToString(CultureInfo.InvariantCulture);
                Check(plan != null, name + ": plan not null");
                Check(plan.Error == "", name + ": no error (" + plan.Error + ")");
                ValidateTarget(live, plan, name);
                CheckInt(plan.NewCount, mNew, name + ": NewCount");
                ValidateMoves(live, plan, name);
                ValidateNewIcons(saved, plan, name, -1);
                ValidateIdempotent(saved, plan, name);
            }
        }

        private static void RunDenseRandom()
        {
            Rng rng = new Rng(0xDEADBEEFu);
            {
                Display d = MakeDisplay("DENSE-1", true, 0, 0, 1920, 1080, 96);
                int size = 48;
                int cols, rows;
                GetGrid(d, size, out cols, out rows);
                Layout saved = MakeLayout(new Display[] { d }, size);
                HashSet<int> used = new HashSet<int>();
                for (int k = 0; k < 120; k++)
                {
                    int c, r, key;
                    do
                    {
                        c = rng.Next(cols);
                        r = rng.Next(rows);
                        key = r * cols + c;
                    } while (used.Contains(key));
                    used.Add(key);
                    AddIcon(saved, "dense1-" + k.ToString(CultureInfo.InvariantCulture), "DENSE-1",
                        CellX(d, c, size), CellY(d, r, size));
                }
                Layout live = CloneLayout(saved);
                for (int k = 0; k < live.Icons.Count; k++)
                {
                    int c = rng.Next(cols);
                    int r = rng.Next(rows);
                    live.Icons[k].X = CellX(d, c, size);
                    live.Icons[k].Y = CellY(d, r, size);
                }
                Plan plan = Engine.Build(saved, live);
                Check(plan != null && plan.Error == "", "dense-1 no error: " +
                    (plan == null ? "null" : plan.Error));
                ValidateTarget(live, plan, "dense-1");
                ValidateExactRestored(saved, plan, "dense-1");
                ValidateGridAligned(plan.Target, plan.Target.Size, "dense-1");
                CheckInt(plan.NewCount, 0, "dense-1 NewCount");
                ValidateMoves(live, plan, "dense-1");
                ValidateIdempotent(saved, plan, "dense-1");
            }
            {
                Display d = MakeDisplay("DENSE-2", true, 0, 0, 2560, 1440, 96);
                int size = 48;
                int cols, rows;
                GetGrid(d, size, out cols, out rows);
                Layout saved = MakeLayout(new Display[] { d }, size);
                HashSet<int> used = new HashSet<int>();
                for (int k = 0; k < 220; k++)
                {
                    int c, r, key;
                    do
                    {
                        c = 1 + rng.Next(20);
                        r = 1 + rng.Next(15);
                        key = r * cols + c;
                    } while (used.Contains(key));
                    used.Add(key);
                    AddIcon(saved, "dense2-" + k.ToString(CultureInfo.InvariantCulture), "DENSE-2",
                        CellX(d, c, size), CellY(d, r, size));
                }
                Layout live = MakeLayout(new Display[] { d }, size);
                for (int k = 0; k < saved.Icons.Count; k++)
                {
                    IconItem si = saved.Icons[k];
                    int c = rng.Next(cols);
                    int r = rng.Next(rows);
                    AddIcon(live, si.Id, si.Label, si.Path, "DENSE-2",
                        CellX(d, c, size), CellY(d, r, size));
                }
                for (int k = 0; k < 4; k++)
                {
                    string nid = "dense2-new-" + k.ToString(CultureInfo.InvariantCulture);
                    AddIcon(live, nid, "新增" + nid,
                        "C:\\guiwei-test\\random\\dense2\\new" + k.ToString(CultureInfo.InvariantCulture) + ".lnk",
                        "DENSE-2", CellX(d, 5 + k, size), CellY(d, 5 + k, size));
                }
                Plan plan = Engine.Build(saved, live);
                Check(plan != null && plan.Error == "", "dense-2 no error: " +
                    (plan == null ? "null" : plan.Error));
                ValidateTarget(live, plan, "dense-2");
                ValidateExactRestored(saved, plan, "dense-2");
                CheckInt(plan.NewCount, 4, "dense-2 NewCount");
                ValidateMoves(live, plan, "dense-2");
                ValidateNewIcons(saved, plan, "dense-2", 1);
                ValidateIdempotent(saved, plan, "dense-2");
            }
            {
                Display d = MakeDisplay("DENSE-3", true, 0, 0, 1080, 1920, 144);
                int size = Scale(48, 144);
                int cols, rows;
                GetGrid(d, size, out cols, out rows);
                Layout saved = MakeLayout(new Display[] { d }, size);
                HashSet<int> used = new HashSet<int>();
                for (int k = 0; k < 70; k++)
                {
                    int c, r, key;
                    do
                    {
                        c = rng.Next(cols);
                        r = rng.Next(rows);
                        key = r * cols + c;
                    } while (used.Contains(key));
                    used.Add(key);
                    AddIcon(saved, "dense3-" + k.ToString(CultureInfo.InvariantCulture), "DENSE-3",
                        CellX(d, c, size), CellY(d, r, size));
                }
                Layout live = CloneLayout(saved);
                for (int k = 0; k < live.Icons.Count; k++)
                {
                    int c = rng.Next(cols);
                    int r = rng.Next(rows);
                    live.Icons[k].X = CellX(d, c, size);
                    live.Icons[k].Y = CellY(d, r, size);
                }
                Plan plan = Engine.Build(saved, live);
                Check(plan != null && plan.Error == "", "dense-3 no error: " +
                    (plan == null ? "null" : plan.Error));
                ValidateTarget(live, plan, "dense-3");
                ValidateExactRestored(saved, plan, "dense-3");
                ValidateGridAligned(plan.Target, plan.Target.Size, "dense-3");
                CheckInt(plan.NewCount, 0, "dense-3 NewCount");
                ValidateMoves(live, plan, "dense-3");
                ValidateIdempotent(saved, plan, "dense-3");
            }
        }
    }
}
