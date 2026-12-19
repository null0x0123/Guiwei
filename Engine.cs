using System;
using System.Collections.Generic;

namespace Guiwei
{
    public static class Engine
    {
        private const int Tol = 2;
        private const long ScreenPenalty = 1000000000000L;
        private const long MaxCellsPerScreen = 1000000L;
        private const long MaxCellsTotal = 2000000L;
        private const long HungarianOpsLimit = 40000000L;
        private const long HungarianMemLimit = 2000000L;
        private const long GreedyOpsLimit = 50000000L;

        private sealed class ScreenGrid
        {
            public int LiveIndex;
            public Display Disp;
            public int Cols;
            public int Rows;
            public int Size;
            public int StepX;
            public int StepY;
            public int OriginX;
            public int OriginY;
        }

        private sealed class SavedGrid
        {
            public int Cols;
            public int Rows;
            public int StepX;
            public int StepY;
            public int OriginX;
            public int OriginY;
        }

        private sealed class IconPlan
        {
            public int PlanIndex;
            public int LiveIndex;
            public IconItem Live;
            public IconItem Saved;
            public int TargetScreen;
            public bool DesiredGrid;
            public bool IsFree;
            public int DesiredCol;
            public int DesiredRow;
            public int DesiredX;
            public int DesiredY;
            public long GlobalX;
            public long GlobalY;
            public int GroupId = -1;
            public int SavedDispIndex = -1;
            public int SourceCol;
            public int SourceRow;
            public int SavedEdge;
            public bool Displaced;
            public bool FinalIsGrid;
            public int FinalScreen;
            public int FinalCol;
            public int FinalRow;
            public int FinalX;
            public int FinalY;
        }

        private sealed class CellCand
        {
            public int ScreenIdx;
            public int Col;
            public int Row;
            public long LocalX;
            public long LocalY;
            public long GlobalX;
            public long GlobalY;
        }

        private sealed class Component
        {
            public int ScreenIdx;
            public int ScreenRank;
            public int Category;
            public int SideDist;
            public int MinRow;
            public int MinCol;
            public int MaxRow;
            public int MaxCol;
            public List<int> Remaining;
            public ScreenGrid Grid;
        }

        public static Plan Build(Layout saved, Layout live)
        {
            Plan plan = new Plan();
            try
            {
                return BuildCore(saved, live, plan);
            }
            catch (Exception)
            {
                return Fail(plan, "计算布局时发生异常，无法生成目标布局");
            }
        }

        private static Plan Fail(Plan plan, string message)
        {
            plan.Target = new Layout();
            plan.Error = message;
            plan.Moves = 0;
            plan.NewCount = 0;
            return plan;
        }

        // Explorer exposes the grid spacing but we infer each screen's origin from icons.
        // An empty screen has no evidence. Prefer its own last measured origin over an
        // extrapolation from a different monitor when its local geometry still matches.
        private static Layout CalibrateEmptyScreens(Layout saved, Layout live)
        {
            if (!live.Snap || !saved.Snap || live.Size != saved.Size || saved.Screens == null ||
                saved.Icons == null || live.Icons == null) return live;
            var occupied = new HashSet<string>(StringComparer.Ordinal);
            var measured = new HashSet<string>(StringComparer.Ordinal);
            foreach (var icon in live.Icons) if (icon != null) occupied.Add(icon.Screen);
            foreach (var icon in saved.Icons) if (icon != null) measured.Add(icon.Screen);
            Layout calibrated = null;
            for (int i=0; i<live.Screens.Count; i++)
            {
                var d=live.Screens[i];
                if (d==null || string.IsNullOrEmpty(d.Id) || occupied.Contains(d.Id) || !measured.Contains(d.Id)) continue;
                var old=saved.Screens.Find(s=>s!=null && s.Id==d.Id);
                if (old==null || d.W!=old.W || d.H!=old.H || d.Dpi!=old.Dpi ||
                    d.StepX!=old.StepX || d.StepY!=old.StepY || old.OriginX<0 || old.OriginX>=old.StepX ||
                    old.OriginY<0 || old.OriginY>=old.StepY) continue;
                if (calibrated==null) calibrated=CopyLayout(live);
                calibrated.Screens[i].OriginX=old.OriginX;
                calibrated.Screens[i].OriginY=old.OriginY;
            }
            return calibrated ?? live;
        }

        private static Plan BuildCore(Layout saved, Layout live, Plan plan)
        {
            if (live == null || live.Screens == null || live.Screens.Count == 0)
            {
                return Fail(plan, "当前屏幕信息缺失，无法生成布局");
            }
            if (saved == null)
            {
                return Fail(plan, "缺少已保存的布局，无法恢复");
            }

            live = CalibrateEmptyScreens(saved, live);
            List<Display> liveScreens = live.Screens;
            List<Display> savedScreens = saved.Screens ?? new List<Display>();
            List<IconItem> liveIcons = live.Icons ?? new List<IconItem>();
            List<IconItem> savedIcons = saved.Icons ?? new List<IconItem>();

            int liveSize = live.Size > 0 ? live.Size : (saved.Size > 0 ? saved.Size : 48);
            int savedSize = saved.Size > 0 ? saved.Size : liveSize;
            if (liveSize <= 0) liveSize = 48;
            if (savedSize <= 0) savedSize = liveSize;

            // 建立当前屏幕索引与网格
            Dictionary<string, int> liveById = new Dictionary<string, int>(StringComparer.Ordinal);
            int primaryIdx = -1;
            ScreenGrid[] grids = new ScreenGrid[liveScreens.Count];
            long totalCells = 0;
            for (int i = 0; i < liveScreens.Count; i++)
            {
                Display d = liveScreens[i];
                if (d == null) continue;
                if (primaryIdx < 0 && d.Primary) primaryIdx = i;
                if (!string.IsNullOrEmpty(d.Id) && !liveById.ContainsKey(d.Id)) liveById[d.Id] = i;
            }
            if (primaryIdx < 0)
            {
                for (int i = 0; i < liveScreens.Count; i++)
                {
                    if (liveScreens[i] != null) { primaryIdx = i; break; }
                }
            }
            if (primaryIdx < 0)
            {
                return Fail(plan, "当前屏幕信息缺失，无法生成布局");
            }

            for (int i = 0; i < liveScreens.Count; i++)
            {
                Display d = liveScreens[i];
                if (d == null) continue;
                long colsL, rowsL;
                int stepX, stepY, originX, originY;
                ComputeRawGrid(d, liveSize, out colsL, out rowsL, out stepX, out stepY, out originX, out originY);
                if (colsL > MaxCellsPerScreen || rowsL > MaxCellsPerScreen || colsL * rowsL > MaxCellsPerScreen)
                {
                    return Fail(plan, "屏幕网格规模过大，无法计算布局");
                }
                ScreenGrid sg = new ScreenGrid();
                sg.LiveIndex = i;
                sg.Disp = d;
                sg.Cols = (int)colsL;
                sg.Rows = (int)rowsL;
                sg.Size = liveSize;
                sg.StepX = stepX;
                sg.StepY = stepY;
                sg.OriginX = originX;
                sg.OriginY = originY;
                grids[i] = sg;
                totalCells += colsL * rowsL;
                if (totalCells > MaxCellsTotal)
                {
                    return Fail(plan, "屏幕网格规模过大，无法计算布局");
                }
            }

            List<int> screenOrder = new List<int>();
            screenOrder.Add(primaryIdx);
            for (int i = 0; i < liveScreens.Count; i++)
            {
                if (i != primaryIdx && grids[i] != null) screenOrder.Add(i);
            }

            // 保存布局的屏幕网格缓存
            Dictionary<int, SavedGrid> savedGridCache = new Dictionary<int, SavedGrid>();

            // 匹配：先按 Id，再按唯一 Path
            int nLive = liveIcons.Count;
            int nSaved = savedIcons.Count;
            int[] liveToSaved = new int[nLive];
            bool[] liveMatched = new bool[nLive];
            bool[] savedUsed = new bool[nSaved];
            for (int i = 0; i < nLive; i++) liveToSaved[i] = -1;

            Dictionary<string, Queue<int>> savedById = new Dictionary<string, Queue<int>>(StringComparer.Ordinal);
            for (int j = 0; j < nSaved; j++)
            {
                IconItem sj = savedIcons[j];
                if (sj == null || string.IsNullOrEmpty(sj.Id)) continue;
                Queue<int> q;
                if (!savedById.TryGetValue(sj.Id, out q))
                {
                    q = new Queue<int>();
                    savedById[sj.Id] = q;
                }
                q.Enqueue(j);
            }
            for (int i = 0; i < nLive; i++)
            {
                IconItem li = liveIcons[i];
                if (li == null || string.IsNullOrEmpty(li.Id)) continue;
                Queue<int> q;
                if (savedById.TryGetValue(li.Id, out q) && q.Count > 0)
                {
                    int j = q.Dequeue();
                    liveToSaved[i] = j;
                    liveMatched[i] = true;
                    savedUsed[j] = true;
                }
            }

            Dictionary<string, int> livePathCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> livePathFirst = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> savedPathCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> savedPathFirst = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < nLive; i++)
            {
                if (liveMatched[i] || liveIcons[i] == null) continue;
                string pth = liveIcons[i].Path;
                if (string.IsNullOrEmpty(pth)) continue;
                int cnt;
                livePathCount.TryGetValue(pth, out cnt);
                livePathCount[pth] = cnt + 1;
                if (cnt == 0) livePathFirst[pth] = i;
            }
            for (int j = 0; j < nSaved; j++)
            {
                if (savedUsed[j] || savedIcons[j] == null) continue;
                string pth = savedIcons[j].Path;
                if (string.IsNullOrEmpty(pth)) continue;
                int cnt;
                savedPathCount.TryGetValue(pth, out cnt);
                savedPathCount[pth] = cnt + 1;
                if (cnt == 0) savedPathFirst[pth] = j;
            }
            for (int i = 0; i < nLive; i++)
            {
                if (liveMatched[i] || liveIcons[i] == null) continue;
                string pth = liveIcons[i].Path;
                if (string.IsNullOrEmpty(pth)) continue;
                int lc, sc;
                if (livePathCount.TryGetValue(pth, out lc) && lc == 1 &&
                    savedPathCount.TryGetValue(pth, out sc) && sc == 1)
                {
                    int j = savedPathFirst[pth];
                    if (!savedUsed[j])
                    {
                        liveToSaved[i] = j;
                        liveMatched[i] = true;
                        savedUsed[j] = true;
                    }
                }
            }

            // 计算每个已匹配图标的期望位置
            List<IconPlan> plans = new List<IconPlan>();
            Dictionary<string, List<int>> groupMap = new Dictionary<string, List<int>>();
            for (int i = 0; i < nLive; i++)
            {
                if (!liveMatched[i]) continue;
                IconItem li = liveIcons[i];
                IconItem si = savedIcons[liveToSaved[i]];
                IconPlan p = new IconPlan();
                p.LiveIndex = i;
                p.Live = li;
                p.Saved = si;

                int targetIdx;
                string screenKey = si.Screen ?? "";
                if (!string.IsNullOrEmpty(screenKey) && liveById.TryGetValue(screenKey, out targetIdx))
                {
                    p.TargetScreen = targetIdx;
                }
                else
                {
                    p.TargetScreen = primaryIdx;
                }
                ScreenGrid grid = grids[p.TargetScreen];
                Display liveDisp = liveScreens[p.TargetScreen];

                // 寻找保存屏幕
                Display savedDisp = null;
                int savedDispIdx = -1;
                if (!string.IsNullOrEmpty(screenKey))
                {
                    for (int j = 0; j < savedScreens.Count; j++)
                    {
                        Display sd = savedScreens[j];
                        if (sd != null && string.Equals(sd.Id, screenKey, StringComparison.Ordinal))
                        {
                            savedDisp = sd;
                            savedDispIdx = j;
                            break;
                        }
                    }
                }
                p.SavedDispIndex = savedDispIdx;

                SavedGrid savedGrid = null;
                if (savedDisp != null)
                {
                    if (!savedGridCache.TryGetValue(savedDispIdx, out savedGrid))
                    {
                        savedGrid = ComputeSavedGrid(savedDisp, savedSize);
                        savedGridCache[savedDispIdx] = savedGrid;
                    }
                }

                int srcCol = 0, srcRow = 0;
                bool onLattice = false;
                if (savedDisp != null && savedGrid != null)
                {
                    srcCol = RoundDiv((long)si.X - savedGrid.OriginX, savedGrid.StepX);
                    srcRow = RoundDiv((long)si.Y - savedGrid.OriginY, savedGrid.StepY);
                    long gx = (long)savedGrid.OriginX + (long)srcCol * savedGrid.StepX;
                    long gy = (long)savedGrid.OriginY + (long)srcRow * savedGrid.StepY;
                    if (srcCol >= 0 && srcRow >= 0 &&
                        Math.Abs((long)si.X - gx) <= Tol && Math.Abs((long)si.Y - gy) <= Tol)
                    {
                        onLattice = true;
                    }
                }
                p.SourceCol = srcCol;
                p.SourceRow = srcRow;

                // 冲突优先级中的“靠边”指标：原保存位置离最近屏幕边界的距离
                if (onLattice && savedGrid != null)
                {
                    int oldC = Math.Max(savedGrid.Cols, srcCol + 1);
                    int oldR = Math.Max(savedGrid.Rows, srcRow + 1);
                    int e1 = Math.Min(srcCol, oldC - 1 - srcCol);
                    int e2 = Math.Min(srcRow, oldR - 1 - srcRow);
                    p.SavedEdge = Math.Min(e1, e2);
                }
                else if (savedDisp != null)
                {
                    int ex = Math.Min(si.X, savedDisp.W - si.X - savedSize);
                    int ey = Math.Min(si.Y, savedDisp.H - si.Y - savedSize);
                    p.SavedEdge = Math.Min(ex, ey);
                }
                else
                {
                    p.SavedEdge = int.MaxValue;
                }

                bool sameEnv = false;
                if (savedDisp != null && savedGrid != null && !string.IsNullOrEmpty(si.Screen) &&
                    string.Equals(savedDisp.Id, liveDisp.Id, StringComparison.Ordinal) &&
                    savedDisp.W == liveDisp.W && savedDisp.H == liveDisp.H &&
                    savedDisp.Dpi == liveDisp.Dpi && savedSize == liveSize &&
                    savedGrid.StepX == grid.StepX && savedGrid.StepY == grid.StepY &&
                    savedGrid.OriginX == grid.OriginX && savedGrid.OriginY == grid.OriginY)
                {
                    sameEnv = true;
                }

                if (sameEnv)
                {
                    // 同环境精确保留保存坐标
                    p.DesiredX = si.X;
                    p.DesiredY = si.Y;
                    if (onLattice && srcCol < grid.Cols && srcRow < grid.Rows)
                    {
                        p.DesiredGrid = true;
                        p.DesiredCol = srcCol;
                        p.DesiredRow = srcRow;
                        p.IsFree = false;
                    }
                    else
                    {
                        p.DesiredGrid = false;
                        p.IsFree = true;
                    }
                }
                else if (savedDisp != null && savedGrid != null && onLattice)
                {
                    // 异环境网格图标：后续按连通分组统一变换
                    p.DesiredGrid = true;
                    p.IsFree = false;
                    string gkey = savedDispIdx.ToString() + "|" + p.TargetScreen.ToString();
                    List<int> glist;
                    if (!groupMap.TryGetValue(gkey, out glist))
                    {
                        glist = new List<int>();
                        groupMap[gkey] = glist;
                    }
                    p.PlanIndex = plans.Count;
                    glist.Add(p.PlanIndex);
                    plans.Add(p);
                    continue;
                }
                else
                {
                    if (savedDisp != null && savedGrid != null)
                    {
                        // 异环境非网格自由摆放：按可用范围归一化重投影，保留边距比例
                        int savedSpanX = Math.Max(0, savedDisp.W - savedSize);
                        int savedSpanY = Math.Max(0, savedDisp.H - savedSize);
                        int liveSpanX = Math.Max(0, liveDisp.W - liveSize);
                        int liveSpanY = Math.Max(0, liveDisp.H - liveSize);
                        int projX = ProjectAxis(si.X, savedSpanX, liveSpanX);
                        int projY = ProjectAxis(si.Y, savedSpanY, liveSpanY);
                        if (live.Snap)
                        {
                            // 当前处于吸附网格模式：对齐到最近合法网格，避免 Explorer 再吸附校验失败
                            int gcol = RoundDiv((long)projX - grid.OriginX, grid.StepX);
                            int grow = RoundDiv((long)projY - grid.OriginY, grid.StepY);
                            if (grid.Cols > 0) gcol = Clamp(gcol, 0, grid.Cols - 1);
                            else gcol = 0;
                            if (grid.Rows > 0) grow = Clamp(grow, 0, grid.Rows - 1);
                            else grow = 0;
                            p.DesiredGrid = true;
                            p.IsFree = false;
                            p.DesiredCol = gcol;
                            p.DesiredRow = grow;
                            p.DesiredX = grid.OriginX + gcol * grid.StepX;
                            p.DesiredY = grid.OriginY + grow * grid.StepY;
                        }
                        else
                        {
                            p.DesiredGrid = false;
                            p.IsFree = true;
                            p.DesiredX = projX;
                            p.DesiredY = projY;
                        }
                    }
                    else
                    {
                        // 缺少保存屏幕信息时保持兼容：仅夹紧到当前屏幕
                        p.DesiredGrid = false;
                        p.IsFree = true;
                        p.DesiredX = Clamp(si.X, 0, Math.Max(0, liveDisp.W - liveSize));
                        p.DesiredY = Clamp(si.Y, 0, Math.Max(0, liveDisp.H - liveSize));
                    }
                }

                p.PlanIndex = plans.Count;
                plans.Add(p);
            }

            // 异环境网格连通分组变换
            int nextGroupId = 0;
            Dictionary<int, List<int>> groupMembers = new Dictionary<int, List<int>>();
            foreach (KeyValuePair<string, List<int>> kv in groupMap)
            {
                List<int> memberPlans = kv.Value;
                Dictionary<long, List<int>> cellMap = new Dictionary<long, List<int>>();
                for (int k = 0; k < memberPlans.Count; k++)
                {
                    int pi = memberPlans[k];
                    IconPlan p = plans[pi];
                    long ck = CellKey(p.SourceCol, p.SourceRow);
                    List<int> lst;
                    if (!cellMap.TryGetValue(ck, out lst))
                    {
                        lst = new List<int>();
                        cellMap[ck] = lst;
                    }
                    lst.Add(pi);
                }

                HashSet<long> visited = new HashSet<long>();
                foreach (long startKey in cellMap.Keys)
                {
                    if (visited.Contains(startKey)) continue;
                    List<long> compKeys = new List<long>();
                    Queue<long> queue = new Queue<long>();
                    queue.Enqueue(startKey);
                    visited.Add(startKey);
                    int minC = int.MaxValue, maxC = int.MinValue;
                    int minR = int.MaxValue, maxR = int.MinValue;
                    while (queue.Count > 0)
                    {
                        long cur = queue.Dequeue();
                        compKeys.Add(cur);
                        int c = (int)(cur >> 32);
                        int r = (int)(cur & 0xffffffffL);
                        if (c < minC) minC = c;
                        if (c > maxC) maxC = c;
                        if (r < minR) minR = r;
                        if (r > maxR) maxR = r;
                        for (int dr = -1; dr <= 1; dr++)
                        {
                            for (int dc = -1; dc <= 1; dc++)
                            {
                                if (dr == 0 && dc == 0) continue;
                                int nc = c + dc;
                                int nr = r + dr;
                                if (nc < 0 || nr < 0) continue;
                                long nk = CellKey(nc, nr);
                                if (cellMap.ContainsKey(nk) && !visited.Contains(nk))
                                {
                                    visited.Add(nk);
                                    queue.Enqueue(nk);
                                }
                            }
                        }
                    }

                    IconPlan first = plans[cellMap[startKey][0]];
                    SavedGrid sg = savedGridCache[first.SavedDispIndex];
                    ScreenGrid tgrid = grids[first.TargetScreen];
                    int oldCols = Math.Max(sg.Cols, maxC + 1);
                    int oldRows = Math.Max(sg.Rows, maxR + 1);
                    int newMinC, shiftC, newMinR, shiftR;
                    MapAxis(minC, maxC, oldCols, tgrid.Cols, out newMinC, out shiftC);
                    MapAxis(minR, maxR, oldRows, tgrid.Rows, out newMinR, out shiftR);

                    int gid = nextGroupId++;
                    List<int> allMembers = new List<int>();
                    for (int k = 0; k < compKeys.Count; k++)
                    {
                        List<int> cellPlans = cellMap[compKeys[k]];
                        for (int m = 0; m < cellPlans.Count; m++) allMembers.Add(cellPlans[m]);
                    }
                    groupMembers[gid] = allMembers;
                    for (int k = 0; k < allMembers.Count; k++)
                    {
                        IconPlan p = plans[allMembers[k]];
                        p.DesiredGrid = true;
                        p.IsFree = false;
                        p.DesiredCol = p.SourceCol + shiftC;
                        p.DesiredRow = p.SourceRow + shiftR;
                        p.DesiredX = tgrid.OriginX + p.DesiredCol * tgrid.StepX;
                        p.DesiredY = tgrid.OriginY + p.DesiredRow * tgrid.StepY;
                        p.GroupId = gid;
                    }
                }
            }

            for (int i = 0; i < plans.Count; i++)
            {
                IconPlan p = plans[i];
                Display td = liveScreens[p.TargetScreen];
                p.GlobalX = (long)td.X + p.DesiredX;
                p.GlobalY = (long)td.Y + p.DesiredY;
            }

            bool[][] blockedFree = new bool[liveScreens.Count][];
            bool[][] occupiedGrid = new bool[liveScreens.Count][];
            for (int i = 0; i < liveScreens.Count; i++)
            {
                if (grids[i] == null)
                {
                    blockedFree[i] = new bool[0];
                    occupiedGrid[i] = new bool[0];
                }
                else
                {
                    int cnt = grids[i].Cols * grids[i].Rows;
                    blockedFree[i] = new bool[cnt];
                    occupiedGrid[i] = new bool[cnt];
                }
            }

            List<int> displaced = new List<int>();

            // 自由摆放点冲突：保留一个，其余进入统一匹配
            List<int> freePlans = new List<int>();
            for (int i = 0; i < plans.Count; i++)
            {
                if (!plans[i].DesiredGrid) freePlans.Add(i);
            }
            freePlans.Sort(delegate(int a, int b)
            {
                IconPlan pa = plans[a];
                IconPlan pb = plans[b];
                int cmp = pa.TargetScreen.CompareTo(pb.TargetScreen);
                if (cmp != 0) return cmp;
                cmp = pa.DesiredX.CompareTo(pb.DesiredX);
                if (cmp != 0) return cmp;
                cmp = pa.DesiredY.CompareTo(pb.DesiredY);
                if (cmp != 0) return cmp;
                return pa.LiveIndex.CompareTo(pb.LiveIndex);
            });
            bool[] freeDone = new bool[freePlans.Count];
            for (int i = 0; i < freePlans.Count; i++)
            {
                if (freeDone[i]) continue;
                List<int> cluster = new List<int>();
                cluster.Add(freePlans[i]);
                freeDone[i] = true;
                Queue<int> clusterQueue = new Queue<int>();
                clusterQueue.Enqueue(freePlans[i]);
                while (clusterQueue.Count > 0)
                {
                    int curIdx = clusterQueue.Dequeue();
                    IconPlan cur = plans[curIdx];
                    for (int j = i + 1; j < freePlans.Count; j++)
                    {
                        if (freeDone[j]) continue;
                        int candIdx = freePlans[j];
                        IconPlan q = plans[candIdx];
                        if (q.TargetScreen != cur.TargetScreen) continue;
                        if (!RectOverlap(cur.DesiredX, cur.DesiredY, liveSize,
                            q.DesiredX, q.DesiredY, liveSize)) continue;
                        cluster.Add(candIdx);
                        freeDone[j] = true;
                        clusterQueue.Enqueue(candIdx);
                    }
                }
                int winner = cluster[0];
                for (int k = 1; k < cluster.Count; k++)
                {
                    if (ComparePriority(plans[cluster[k]], plans[winner], liveScreens) < 0)
                    {
                        winner = cluster[k];
                    }
                }
                IconPlan wp = plans[winner];
                wp.FinalIsGrid = false;
                wp.FinalScreen = wp.TargetScreen;
                wp.FinalX = wp.DesiredX;
                wp.FinalY = wp.DesiredY;
                MarkFreeBlocks(blockedFree[wp.TargetScreen], grids[wp.TargetScreen], wp.FinalX, wp.FinalY, liveSize);
                for (int k = 0; k < cluster.Count; k++)
                {
                    int idx = cluster[k];
                    if (idx == winner) continue;
                    plans[idx].Displaced = true;
                    displaced.Add(idx);
                }
            }

            // Try an intact translation before splitting a group over spare cells.
            ShiftConflictingGroups(plans, groupMembers, grids, blockedFree);

            // 网格期望位置冲突与溢出
            Dictionary<string, List<int>> cellGroups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (int i = 0; i < plans.Count; i++)
            {
                IconPlan p = plans[i];
                if (!p.DesiredGrid) continue;
                ScreenGrid sg = grids[p.TargetScreen];
                if (p.DesiredCol < 0 || p.DesiredRow < 0 || p.DesiredCol >= sg.Cols || p.DesiredRow >= sg.Rows)
                {
                    p.Displaced = true;
                    displaced.Add(i);
                    continue;
                }
                string key = p.TargetScreen.ToString() + "|" + p.DesiredCol.ToString() + "|" + p.DesiredRow.ToString();
                List<int> lst;
                if (!cellGroups.TryGetValue(key, out lst))
                {
                    lst = new List<int>();
                    cellGroups[key] = lst;
                }
                lst.Add(i);
            }
            List<string> cellKeys = new List<string>(cellGroups.Keys);
            cellKeys.Sort(StringComparer.Ordinal);
            for (int ki = 0; ki < cellKeys.Count; ki++)
            {
                List<int> lst = cellGroups[cellKeys[ki]];
                IconPlan p0 = plans[lst[0]];
                ScreenGrid sg = grids[p0.TargetScreen];
                int cellIdx = p0.DesiredRow * sg.Cols + p0.DesiredCol;
                if (blockedFree[p0.TargetScreen][cellIdx])
                {
                    for (int k = 0; k < lst.Count; k++)
                    {
                        plans[lst[k]].Displaced = true;
                        displaced.Add(lst[k]);
                    }
                    continue;
                }
                int winner = lst[0];
                for (int k = 1; k < lst.Count; k++)
                {
                    if (ComparePriority(plans[lst[k]], plans[winner], liveScreens) < 0) winner = lst[k];
                }
                IconPlan wp = plans[winner];
                wp.FinalIsGrid = true;
                wp.FinalScreen = wp.TargetScreen;
                wp.FinalCol = wp.DesiredCol;
                wp.FinalRow = wp.DesiredRow;
                wp.FinalX = wp.DesiredX;
                wp.FinalY = wp.DesiredY;
                occupiedGrid[wp.TargetScreen][cellIdx] = true;
                for (int k = 0; k < lst.Count; k++)
                {
                    int idx = lst[k];
                    if (idx == winner) continue;
                    plans[idx].Displaced = true;
                    displaced.Add(idx);
                }
            }

            // 冲突/溢出图标统一匹配到空格（矩形匈牙利，巨大输入降级或报错防护）
            if (displaced.Count > 0)
            {
                List<CellCand> cells = new List<CellCand>();
                for (int so = 0; so < screenOrder.Count; so++)
                {
                    int si = screenOrder[so];
                    ScreenGrid sg = grids[si];
                    if (sg == null || sg.Cols <= 0 || sg.Rows <= 0) continue;
                    Display d = liveScreens[si];
                    for (int r = 0; r < sg.Rows; r++)
                    {
                        for (int c = 0; c < sg.Cols; c++)
                        {
                            int cellIdx = r * sg.Cols + c;
                            if (occupiedGrid[si][cellIdx] || blockedFree[si][cellIdx]) continue;
                            CellCand cand = new CellCand();
                            cand.ScreenIdx = si;
                            cand.Col = c;
                            cand.Row = r;
                            cand.LocalX = (long)sg.OriginX + (long)c * sg.StepX;
                            cand.LocalY = (long)sg.OriginY + (long)r * sg.StepY;
                            cand.GlobalX = (long)d.X + cand.LocalX;
                            cand.GlobalY = (long)d.Y + cand.LocalY;
                            cells.Add(cand);
                        }
                    }
                }
                if (displaced.Count > cells.Count)
                {
                    return Fail(plan, "可用网格位置不足，无法放置冲突或溢出的图标");
                }
                int R = displaced.Count;
                int C = cells.Count;
                if ((long)R * C > GreedyOpsLimit)
                {
                    return Fail(plan, "图标与网格数量过多，无法在有限时间内完成匹配");
                }
                int[] assign = null;
                if ((long)R * R * C <= HungarianOpsLimit && (long)R * C <= HungarianMemLimit)
                {
                    long[] cost = new long[R * C];
                    for (int r = 0; r < R; r++)
                    {
                        IconPlan p = plans[displaced[r]];
                        for (int c = 0; c < C; c++)
                        {
                            cost[r * C + c] = MatchCost(p, cells[c], plans, groupMembers);
                        }
                    }
                    assign = Hungarian(cost, R, C);
                }
                if (assign == null)
                {
                    assign = new int[R];
                    bool[] usedCell = new bool[C];
                    for (int r = 0; r < R; r++)
                    {
                        IconPlan p = plans[displaced[r]];
                        long best = long.MaxValue;
                        int bestC = -1;
                        for (int c = 0; c < C; c++)
                        {
                            if (usedCell[c]) continue;
                            long val = MatchCost(p, cells[c], plans, groupMembers);
                            if (val < best)
                            {
                                best = val;
                                bestC = c;
                            }
                        }
                        if (bestC < 0)
                        {
                            return Fail(plan, "可用网格位置不足，无法放置冲突或溢出的图标");
                        }
                        assign[r] = bestC;
                        usedCell[bestC] = true;
                    }
                }
                for (int r = 0; r < R; r++)
                {
                    int ci = assign[r];
                    if (ci < 0 || ci >= C)
                    {
                        return Fail(plan, "可用网格位置不足，无法放置冲突或溢出的图标");
                    }
                    CellCand cand = cells[ci];
                    IconPlan p = plans[displaced[r]];
                    p.FinalIsGrid = true;
                    p.FinalScreen = cand.ScreenIdx;
                    p.FinalCol = cand.Col;
                    p.FinalRow = cand.Row;
                    p.FinalX = (int)cand.LocalX;
                    p.FinalY = (int)cand.LocalY;
                    ScreenGrid csg = grids[cand.ScreenIdx];
                    occupiedGrid[cand.ScreenIdx][cand.Row * csg.Cols + cand.Col] = true;
                }
            }

            int[] finalScreen = new int[nLive];
            int[] finalX = new int[nLive];
            int[] finalY = new int[nLive];
            bool[] hasFinal = new bool[nLive];
            for (int i = 0; i < plans.Count; i++)
            {
                IconPlan p = plans[i];
                finalScreen[p.LiveIndex] = p.FinalScreen;
                finalX[p.LiveIndex] = p.FinalX;
                finalY[p.LiveIndex] = p.FinalY;
                hasFinal[p.LiveIndex] = true;
            }

            // 新图标：名称自然排序，集中放置到有安全间隔的连续块
            List<int> newIndices = new List<int>();
            for (int i = 0; i < nLive; i++)
            {
                if (!liveMatched[i]) newIndices.Add(i);
            }
            int newCount = newIndices.Count;
            if (newCount > 0)
            {
                bool[][] safe = new bool[liveScreens.Count][];
                for (int i = 0; i < liveScreens.Count; i++)
                {
                    int cnt = grids[i] == null ? 0 : grids[i].Cols * grids[i].Rows;
                    safe[i] = new bool[cnt];
                    for (int k = 0; k < cnt; k++) safe[i][k] = true;
                }
                for (int i = 0; i < plans.Count; i++)
                {
                    IconPlan p = plans[i];
                    ScreenGrid sg = grids[p.FinalScreen];
                    if (sg == null || sg.Cols <= 0 || sg.Rows <= 0) continue;
                    bool[] sk = safe[p.FinalScreen];
                    if (p.FinalIsGrid)
                    {
                        MarkBuffer3x3(sk, sg, p.FinalCol, p.FinalRow);
                    }
                    else
                    {
                        int nc = RoundDiv((long)p.FinalX - sg.OriginX, sg.StepX);
                        int nr = RoundDiv((long)p.FinalY - sg.OriginY, sg.StepY);
                        MarkBuffer3x3(sk, sg, nc, nr);
                        for (int dr = -3; dr <= 3; dr++)
                        {
                            for (int dc = -3; dc <= 3; dc++)
                            {
                                int c = nc + dc;
                                int r = nr + dr;
                                if (c < 0 || r < 0 || c >= sg.Cols || r >= sg.Rows) continue;
                                long gx = (long)sg.OriginX + (long)c * sg.StepX;
                                long gy = (long)sg.OriginY + (long)r * sg.StepY;
                                if (RectOverlap(p.FinalX, p.FinalY, liveSize, gx, gy, liveSize))
                                {
                                    MarkBuffer3x3(sk, sg, c, r);
                                }
                            }
                        }
                        // 新图标与自由图标之间严格保持至少 2*StepX 或 2*StepY 的锚点间距（含对角线）
                        for (int dr = -3; dr <= 3; dr++)
                        {
                            for (int dc = -3; dc <= 3; dc++)
                            {
                                int c = nc + dc;
                                int r = nr + dr;
                                if (c < 0 || r < 0 || c >= sg.Cols || r >= sg.Rows) continue;
                                long gx = (long)sg.OriginX + (long)c * sg.StepX;
                                long gy = (long)sg.OriginY + (long)r * sg.StepY;
                                long dx = gx - p.FinalX;
                                long dy = gy - p.FinalY;
                                if (dx < 0) dx = -dx;
                                if (dy < 0) dy = -dy;
                                if (dx < 2L * sg.StepX && dy < 2L * sg.StepY)
                                {
                                    sk[r * sg.Cols + c] = false;
                                }
                            }
                        }
                    }
                }
                long safeTotal = 0;
                for (int i = 0; i < liveScreens.Count; i++)
                {
                    if (safe[i] == null) continue;
                    for (int k = 0; k < safe[i].Length; k++)
                    {
                        if (safe[i][k]) safeTotal++;
                    }
                }
                if (safeTotal < newCount)
                {
                    return Fail(plan, "空白网格位置不足，无法放置新图标");
                }

                List<Component> comps = new List<Component>();
                for (int rank = 0; rank < screenOrder.Count; rank++)
                {
                    int si = screenOrder[rank];
                    ScreenGrid sg = grids[si];
                    if (sg == null || sg.Cols <= 0 || sg.Rows <= 0) continue;
                    bool[] sk = safe[si];
                    bool[] vis = new bool[sk.Length];
                    for (int start = 0; start < sk.Length; start++)
                    {
                        if (!sk[start] || vis[start]) continue;
                        Component comp = new Component();
                        comp.ScreenIdx = si;
                        comp.ScreenRank = rank;
                        comp.Grid = sg;
                        comp.Remaining = new List<int>();
                        int minR = int.MaxValue, maxR = int.MinValue;
                        int minC = int.MaxValue, maxC = int.MinValue;
                        Queue<int> q = new Queue<int>();
                        q.Enqueue(start);
                        vis[start] = true;
                        while (q.Count > 0)
                        {
                            int cur = q.Dequeue();
                            comp.Remaining.Add(cur);
                            int r = cur / sg.Cols;
                            int c = cur % sg.Cols;
                            if (r < minR) minR = r;
                            if (r > maxR) maxR = r;
                            if (c < minC) minC = c;
                            if (c > maxC) maxC = c;
                            if (r > 0)
                            {
                                int nb = cur - sg.Cols;
                                if (sk[nb] && !vis[nb]) { vis[nb] = true; q.Enqueue(nb); }
                            }
                            if (r + 1 < sg.Rows)
                            {
                                int nb = cur + sg.Cols;
                                if (sk[nb] && !vis[nb]) { vis[nb] = true; q.Enqueue(nb); }
                            }
                            if (c > 0)
                            {
                                int nb = cur - 1;
                                if (sk[nb] && !vis[nb]) { vis[nb] = true; q.Enqueue(nb); }
                            }
                            if (c + 1 < sg.Cols)
                            {
                                int nb = cur + 1;
                                if (sk[nb] && !vis[nb]) { vis[nb] = true; q.Enqueue(nb); }
                            }
                        }
                        comp.MinRow = minR;
                        comp.MaxRow = maxR;
                        comp.MinCol = minC;
                        comp.MaxCol = maxC;
                        int dL = minC;
                        int dR = sg.Cols - 1 - maxC;
                        int dT = minR;
                        int dB = sg.Rows - 1 - maxR;
                        int minD = Math.Min(Math.Min(dL, dR), Math.Min(dT, dB));
                        int margin = Math.Min(sg.Cols, sg.Rows) / 4;
                        if (minD <= margin)
                        {
                            if (dL == minD) comp.Category = 0;
                            else if (dR == minD) comp.Category = 1;
                            else if (dT == minD) comp.Category = 2;
                            else comp.Category = 3;
                            comp.SideDist = minD;
                        }
                        else
                        {
                            comp.Category = 4;
                            comp.SideDist = minD;
                        }
                        comps.Add(comp);
                    }
                }
                comps.Sort(delegate(Component a, Component b)
                {
                    int cmp = a.ScreenRank.CompareTo(b.ScreenRank);
                    if (cmp != 0) return cmp;
                    cmp = a.Category.CompareTo(b.Category);
                    if (cmp != 0) return cmp;
                    cmp = a.SideDist.CompareTo(b.SideDist);
                    if (cmp != 0) return cmp;
                    cmp = a.MinRow.CompareTo(b.MinRow);
                    if (cmp != 0) return cmp;
                    cmp = a.MinCol.CompareTo(b.MinCol);
                    if (cmp != 0) return cmp;
                    cmp = a.MaxRow.CompareTo(b.MaxRow);
                    if (cmp != 0) return cmp;
                    cmp = a.MaxCol.CompareTo(b.MaxCol);
                    if (cmp != 0) return cmp;
                    return b.Remaining.Count.CompareTo(a.Remaining.Count);
                });

                NaturalStringComparer natural = new NaturalStringComparer();
                newIndices.Sort(delegate(int ia, int ib)
                {
                    IconItem a = liveIcons[ia];
                    IconItem b = liveIcons[ib];
                    string na = NameKey(a);
                    string nb = NameKey(b);
                    int cmp = natural.Compare(na, nb);
                    if (cmp != 0) return cmp;
                    string pa = a == null ? "" : (a.Path ?? "");
                    string pb = b == null ? "" : (b.Path ?? "");
                    cmp = string.CompareOrdinal(pa, pb);
                    if (cmp != 0) return cmp;
                    string ida = a == null ? "" : (a.Id ?? "");
                    string idb = b == null ? "" : (b.Id ?? "");
                    cmp = string.CompareOrdinal(ida, idb);
                    if (cmp != 0) return cmp;
                    return ia.CompareTo(ib);
                });

                int pos = 0;
                while (pos < newCount)
                {
                    int remaining = newCount - pos;
                    Component chosen = null;
                    int take = 0;
                    for (int k = 0; k < comps.Count; k++)
                    {
                        if (comps[k].Remaining.Count == 0) continue;
                        if (comps[k].Remaining.Count >= remaining)
                        {
                            chosen = comps[k];
                            take = remaining;
                            break;
                        }
                    }
                    if (chosen == null)
                    {
                        for (int k = 0; k < comps.Count; k++)
                        {
                            if (comps[k].Remaining.Count == 0) continue;
                            chosen = comps[k];
                            take = Math.Min(remaining, chosen.Remaining.Count);
                            break;
                        }
                    }
                    if (chosen == null)
                    {
                        return Fail(plan, "空白网格位置不足，无法放置新图标");
                    }
                    ScreenGrid sg = chosen.Grid;
                    List<int> chunk = PickNewChunk(chosen, take, sg);
                    if (chunk.Count == 0)
                    {
                        return Fail(plan, "空白网格位置不足，无法放置新图标");
                    }
                    for (int k = 0; k < chunk.Count; k++) chosen.Remaining.Remove(chunk[k]);
                    chunk.Sort(delegate(int a, int b)
                    {
                        int ar = a / sg.Cols, ac = a % sg.Cols;
                        int br = b / sg.Cols, bc = b % sg.Cols;
                        if (ar != br) return ar.CompareTo(br);
                        return ac.CompareTo(bc);
                    });
                    for (int k = 0; k < chunk.Count; k++)
                    {
                        int li = newIndices[pos + k];
                        int cellIdx = chunk[k];
                        int r = cellIdx / sg.Cols;
                        int c = cellIdx % sg.Cols;
                        finalScreen[li] = chosen.ScreenIdx;
                        finalX[li] = sg.OriginX + c * sg.StepX;
                        finalY[li] = sg.OriginY + r * sg.StepY;
                        hasFinal[li] = true;
                    }
                    pos += chunk.Count;
                }
            }

            // 生成完整目标布局（live 深拷贝）
            Layout target = CopyLayout(live);
            if (target.Icons.Count != nLive)
            {
                return Fail(plan, "当前图标数据异常，无法生成目标布局");
            }
            for (int i = 0; i < nLive; i++)
            {
                if (!hasFinal[i])
                {
                    return Fail(plan, "布局计算不完整，无法生成目标布局");
                }
                Display fd = liveScreens[finalScreen[i]];
                if (fd == null)
                {
                    return Fail(plan, "目标屏幕信息缺失，无法生成目标布局");
                }
                IconItem ti = target.Icons[i];
                ti.Screen = fd.Id;
                ti.X = finalX[i];
                ti.Y = finalY[i];
            }
            int moves = 0;
            for (int i = 0; i < nLive; i++)
            {
                IconItem li = liveIcons[i];
                IconItem ti = target.Icons[i];
                if (li == null) continue;
                if (!string.Equals(li.Screen ?? "", ti.Screen ?? "", StringComparison.Ordinal))
                {
                    moves++;
                }
                else if (Math.Abs((long)li.X - ti.X) > Tol || Math.Abs((long)li.Y - ti.Y) > Tol)
                {
                    moves++;
                }
            }
            plan.Target = target;
            plan.Error = "";
            plan.Moves = moves;
            plan.NewCount = newCount;
            return plan;
        }

        private static int ProjectAxis(int value, int savedSpan, int liveSpan)
        {
            if (liveSpan <= 0) return 0;
            if (savedSpan <= 0) return 0;
            double ratio = (double)value / (double)savedSpan;
            if (ratio < 0.0) ratio = 0.0;
            if (ratio > 1.0) ratio = 1.0;
            int result = (int)Math.Round(ratio * (double)liveSpan, MidpointRounding.AwayFromZero);
            if (result < 0) result = 0;
            if (result > liveSpan) result = liveSpan;
            return result;
        }

        private static int CompareCategoryCell(int a, int b, ScreenGrid sg, int category)
        {
            if (a == b) return 0;
            int ar = a / sg.Cols, ac = a % sg.Cols;
            int br = b / sg.Cols, bc = b % sg.Cols;
            switch (category)
            {
                case 0:
                    if (ac != bc) return ac < bc ? -1 : 1;
                    if (ar != br) return ar < br ? -1 : 1;
                    break;
                case 1:
                    if (ac != bc) return ac > bc ? -1 : 1;
                    if (ar != br) return ar < br ? -1 : 1;
                    break;
                case 2:
                    if (ar != br) return ar < br ? -1 : 1;
                    if (ac != bc) return ac < bc ? -1 : 1;
                    break;
                case 3:
                    if (ar != br) return ar > br ? -1 : 1;
                    if (ac != bc) return ac < bc ? -1 : 1;
                    break;
                default:
                    if (ar != br) return ar < br ? -1 : 1;
                    if (ac != bc) return ac < bc ? -1 : 1;
                    break;
            }
            return a.CompareTo(b);
        }

        private static List<int> FindStraightRun(HashSet<int> rem, ScreenGrid sg, int category, int take)
        {
            if (take <= 0) return new List<int>();
            List<int> result = new List<int>();
            if (category == 0 || category == 1)
            {
                int band = Math.Min(sg.Cols, sg.Rows) / 4;
                int cStart = category == 0 ? 0 : sg.Cols - 1;
                int cEnd = category == 0 ? Math.Min(sg.Cols - 1, band) : Math.Max(0, sg.Cols - 1 - band);
                int cStep = category == 0 ? 1 : -1;
                for (int c = cStart; ; c += cStep)
                {
                    int runStart = -1;
                    for (int r = 0; r <= sg.Rows; r++)
                    {
                        bool has = r < sg.Rows && rem.Contains(r * sg.Cols + c);
                        if (has)
                        {
                            if (runStart < 0) runStart = r;
                        }
                        else if (runStart >= 0)
                        {
                            int len = r - runStart;
                            if (len >= take)
                            {
                                for (int k = 0; k < take; k++)
                                {
                                    result.Add((runStart + k) * sg.Cols + c);
                                }
                                return result;
                            }
                            runStart = -1;
                        }
                    }
                    if (c == cEnd) break;
                }
                return null;
            }
            int edgeBand = Math.Min(sg.Cols, sg.Rows) / 4;
            int rStart;
            int rEnd;
            int rStep;
            if (category == 2)
            {
                rStart = 0;
                rEnd = Math.Min(sg.Rows - 1, edgeBand);
                rStep = 1;
            }
            else if (category == 3)
            {
                rStart = sg.Rows - 1;
                rEnd = Math.Max(0, sg.Rows - 1 - edgeBand);
                rStep = -1;
            }
            else
            {
                rStart = 0;
                rEnd = sg.Rows - 1;
                rStep = 1;
            }
            for (int r = rStart; ; r += rStep)
            {
                int hStart = -1;
                for (int c = 0; c <= sg.Cols; c++)
                {
                    bool has = c < sg.Cols && rem.Contains(r * sg.Cols + c);
                    if (has)
                    {
                        if (hStart < 0) hStart = c;
                    }
                    else if (hStart >= 0)
                    {
                        int len = c - hStart;
                        if (len >= take)
                        {
                            for (int k = 0; k < take; k++)
                            {
                                result.Add(r * sg.Cols + hStart + k);
                            }
                            return result;
                        }
                        hStart = -1;
                    }
                }
                if (r == rEnd) break;
            }
            return null;
        }

        private static List<int> PickNewChunk(Component chosen, int take, ScreenGrid sg)
        {
            List<int> result = new List<int>();
            if (take <= 0 || chosen.Remaining.Count == 0) return result;
            if (take > chosen.Remaining.Count) take = chosen.Remaining.Count;
            HashSet<int> rem = new HashSet<int>(chosen.Remaining);
            int category = chosen.Category;
            List<int> line = FindStraightRun(rem, sg, category, take);
            if (line != null) return line;

            List<int> seeds = new List<int>(chosen.Remaining);
            seeds.Sort(delegate(int a, int b)
            {
                return CompareCategoryCell(a, b, sg, category);
            });
            HashSet<int> visited = new HashSet<int>();
            List<int> chosenComp = null;
            int startSeed = seeds[0];
            List<int> fallbackComp = null;
            int fallbackSeed = seeds[0];
            for (int si = 0; si < seeds.Count; si++)
            {
                int seed = seeds[si];
                if (visited.Contains(seed)) continue;
                List<int> comp = new List<int>();
                Queue<int> q = new Queue<int>();
                q.Enqueue(seed);
                visited.Add(seed);
                while (q.Count > 0)
                {
                    int cur = q.Dequeue();
                    comp.Add(cur);
                    int r = cur / sg.Cols;
                    int c = cur % sg.Cols;
                    if (r > 0)
                    {
                        int nb = cur - sg.Cols;
                        if (rem.Contains(nb) && !visited.Contains(nb))
                        {
                            visited.Add(nb);
                            q.Enqueue(nb);
                        }
                    }
                    if (r + 1 < sg.Rows)
                    {
                        int nb = cur + sg.Cols;
                        if (rem.Contains(nb) && !visited.Contains(nb))
                        {
                            visited.Add(nb);
                            q.Enqueue(nb);
                        }
                    }
                    if (c > 0)
                    {
                        int nb = cur - 1;
                        if (rem.Contains(nb) && !visited.Contains(nb))
                        {
                            visited.Add(nb);
                            q.Enqueue(nb);
                        }
                    }
                    if (c + 1 < sg.Cols)
                    {
                        int nb = cur + 1;
                        if (rem.Contains(nb) && !visited.Contains(nb))
                        {
                            visited.Add(nb);
                            q.Enqueue(nb);
                        }
                    }
                }
                if (comp.Count >= take)
                {
                    chosenComp = comp;
                    startSeed = seed;
                    break;
                }
                if (fallbackComp == null)
                {
                    fallbackComp = comp;
                    fallbackSeed = seed;
                }
            }
            if (chosenComp == null)
            {
                chosenComp = fallbackComp;
                startSeed = fallbackSeed;
                if (chosenComp == null) return result;
                if (take > chosenComp.Count) take = chosenComp.Count;
            }

            HashSet<int> compSet = new HashSet<int>(chosenComp);
            HashSet<int> selected = new HashSet<int>();
            List<int> frontier = new List<int>();
            result.Add(startSeed);
            selected.Add(startSeed);
            AddFrontierNeighbors(frontier, selected, compSet, startSeed, sg);
            while (result.Count < take && frontier.Count > 0)
            {
                int bestIdx = 0;
                for (int k = 1; k < frontier.Count; k++)
                {
                    if (CompareCategoryCell(frontier[k], frontier[bestIdx], sg, category) < 0)
                    {
                        bestIdx = k;
                    }
                }
                int cur = frontier[bestIdx];
                frontier.RemoveAt(bestIdx);
                result.Add(cur);
                AddFrontierNeighbors(frontier, selected, compSet, cur, sg);
            }
            return result;
        }

        private static void AddFrontierNeighbors(List<int> frontier, HashSet<int> selected,
            HashSet<int> compSet, int cell, ScreenGrid sg)
        {
            int r = cell / sg.Cols;
            int c = cell % sg.Cols;
            if (r > 0)
            {
                int nb = cell - sg.Cols;
                if (compSet.Contains(nb) && !selected.Contains(nb))
                {
                    selected.Add(nb);
                    frontier.Add(nb);
                }
            }
            if (r + 1 < sg.Rows)
            {
                int nb = cell + sg.Cols;
                if (compSet.Contains(nb) && !selected.Contains(nb))
                {
                    selected.Add(nb);
                    frontier.Add(nb);
                }
            }
            if (c > 0)
            {
                int nb = cell - 1;
                if (compSet.Contains(nb) && !selected.Contains(nb))
                {
                    selected.Add(nb);
                    frontier.Add(nb);
                }
            }
            if (c + 1 < sg.Cols)
            {
                int nb = cell + 1;
                if (compSet.Contains(nb) && !selected.Contains(nb))
                {
                    selected.Add(nb);
                    frontier.Add(nb);
                }
            }
        }

        private static void ComputeRawGrid(Display d, int size, out long cols, out long rows,
            out int stepX, out int stepY, out int originX, out int originY)
        {
            stepX = d.StepX > 0 ? d.StepX : size + 27;
            stepY = d.StepY > 0 ? d.StepY : size + 36;
            if (stepX <= 0) stepX = 1;
            if (stepY <= 0) stepY = 1;
            originX = d.OriginX;
            originY = d.OriginY;
            int labelReserve = Math.Max(4, size / 2);
            long usableW = (long)d.W - originX - size;
            long usableH = (long)d.H - originY - size - labelReserve;
            cols = usableW >= 0 ? usableW / stepX + 1 : 0;
            rows = usableH >= 0 ? usableH / stepY + 1 : 0;
            if (cols < 0) cols = 0;
            if (rows < 0) rows = 0;
        }

        private static SavedGrid ComputeSavedGrid(Display d, int size)
        {
            long colsL, rowsL;
            int stepX, stepY, originX, originY;
            ComputeRawGrid(d, size, out colsL, out rowsL, out stepX, out stepY, out originX, out originY);
            SavedGrid sg = new SavedGrid();
            sg.Cols = colsL > 1000000L ? 1000000 : (int)colsL;
            sg.Rows = rowsL > 1000000L ? 1000000 : (int)rowsL;
            sg.StepX = stepX;
            sg.StepY = stepY;
            sg.OriginX = originX;
            sg.OriginY = originY;
            return sg;
        }

        private static int RoundDiv(long value, int step)
        {
            if (step <= 0) return 0;
            double q = (double)value / (double)step;
            return (int)Math.Round(q, MidpointRounding.AwayFromZero);
        }

        private static int Clamp(int v, int lo, int hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        private static long CellKey(int col, int row)
        {
            return ((long)(uint)col << 32) | (uint)row;
        }

        private static bool RectOverlap(long ax, long ay, int asz, long bx, long by, int bsz)
        {
            return ax < bx + bsz && ax + asz > bx && ay < by + bsz && ay + asz > by;
        }

        private static void MarkFreeBlocks(bool[] blocked, ScreenGrid sg, int fx, int fy, int size)
        {
            if (blocked == null || sg == null || sg.Cols <= 0 || sg.Rows <= 0) return;
            int nc = RoundDiv((long)fx - sg.OriginX, sg.StepX);
            int nr = RoundDiv((long)fy - sg.OriginY, sg.StepY);
            if (nc >= 0 && nr >= 0 && nc < sg.Cols && nr < sg.Rows)
            {
                blocked[nr * sg.Cols + nc] = true;
            }
            for (int dr = -2; dr <= 2; dr++)
            {
                for (int dc = -2; dc <= 2; dc++)
                {
                    int c = nc + dc;
                    int r = nr + dr;
                    if (c < 0 || r < 0 || c >= sg.Cols || r >= sg.Rows) continue;
                    long gx = (long)sg.OriginX + (long)c * sg.StepX;
                    long gy = (long)sg.OriginY + (long)r * sg.StepY;
                    if (RectOverlap(fx, fy, size, gx, gy, size))
                    {
                        blocked[r * sg.Cols + c] = true;
                    }
                }
            }
        }

        private static void MarkBuffer3x3(bool[] safe, ScreenGrid sg, int col, int row)
        {
            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    int c = col + dc;
                    int r = row + dr;
                    if (c < 0 || r < 0 || c >= sg.Cols || r >= sg.Rows) continue;
                    safe[r * sg.Cols + c] = false;
                }
            }
        }

        // Reserve all original destinations, so moving one group cannot create a
        // new conflict with a different group. Fixed and free icons stay put.
        private static void ShiftConflictingGroups(List<IconPlan> plans, Dictionary<int,List<int>> groups,
            ScreenGrid[] grids, bool[][] blocked)
        {
            if (groups.Count == 0) return;
            var occupied = new Dictionary<long,int>[grids.Length];
            for (int i=0; i<grids.Length; ++i) occupied[i] = new Dictionary<long,int>();
            foreach (var p in plans)
                if (p.DesiredGrid) ReserveCell(occupied[p.TargetScreen],p,1);

            // Move small groups first. Break ties by the original source, not by
            // Explorer enumeration order or the current (possibly shuffled) positions.
            var ordered = new List<List<int>>(groups.Values);
            ordered.Sort(delegate(List<int> a, List<int> b) {
                int c = a.Count.CompareTo(b.Count);
                if (c!=0) return c;
                var left=plans[a[0]];
                var right=plans[b[0]];
                c=String.CompareOrdinal(left.Saved.Screen,right.Saved.Screen);
                if (c!=0) return c;
                return MinCell(a,plans).CompareTo(MinCell(b,plans));
            });
            foreach (var group in ordered)
            {
                if (group.Count < 2) continue;
                int index = plans[group[0]].TargetScreen;
                var cells = occupied[index];
                var grid = grids[index];
                foreach (int i in group) ReserveCell(cells,plans[i],-1);
                // Limit the local search. Large overflows still use the general
                // displacement solver, which can place icons on another screen.
                bool placed = false;
                for (int r=0; r<=12 && !placed; ++r)
                for (int y=-r; y<=r && !placed; ++y)
                {
                    int span = r - Math.Abs(y);
                    for (int x=-span; x<=span; x+=Math.Max(1,span*2))
                    {
                        bool fits = true;
                        foreach (int i in group)
                        {
                            var p = plans[i];
                            int col=p.DesiredCol+x, row=p.DesiredRow+y;
                            if (col<0 || row<0 || col>=grid.Cols || row>=grid.Rows ||
                                blocked[index][row*grid.Cols+col] || cells.ContainsKey(CellKey(col,row)))
                            { fits=false; break; }
                        }
                        if (!fits) continue;
                        foreach (int i in group)
                        {
                            var p=plans[i];
                            p.DesiredCol+=x; p.DesiredRow+=y;
                            p.DesiredX+=x*grid.StepX; p.DesiredY+=y*grid.StepY;
                            p.GlobalX=(long)grid.Disp.X+p.DesiredX; p.GlobalY=(long)grid.Disp.Y+p.DesiredY;
                        }
                        placed=true;
                        break;
                    }
                }
                foreach (int i in group) ReserveCell(cells,plans[i],1);
            }
        }

        private static long MinCell(List<int> group, List<IconPlan> plans)
        {
            long min=long.MaxValue;
            foreach (int i in group) min=Math.Min(min,CellKey(plans[i].SourceCol,plans[i].SourceRow));
            return min;
        }

        private static void ReserveCell(Dictionary<long,int> cells, IconPlan p, int change)
        {
            long key=CellKey(p.DesiredCol,p.DesiredRow);
            int count;
            cells.TryGetValue(key,out count);
            if (count+change==0) cells.Remove(key);
            else cells[key]=count+change;
        }

        private static void MapAxis(int min, int max, int oldN, int newN, out int newMin, out int shift)
        {
            int n = max - min + 1;
            if (newN <= 0 || newN < n)
            {
                newMin = 0;
                shift = -min;
                return;
            }
            int lo = min;
            if (lo < 0) lo = 0;
            int hi = oldN - n - min;
            if (hi < 0) hi = 0;
            int margin = oldN / 4;
            bool nearLow = lo <= margin && lo <= hi;
            bool nearHigh = hi <= margin && hi < lo;
            int target;
            if (nearLow)
            {
                target = min;
            }
            else if (nearHigh)
            {
                target = newN - n - hi;
            }
            else
            {
                if (oldN <= 1) target = 0;
                else
                {
                    double oldCenter = ((double)min + (double)max) / 2.0;
                    double newCenter = oldCenter * (double)(newN - 1) / (double)(oldN - 1);
                    // A perfectly centered block can straddle two equally near
                    // cells after a parity change. Keep the leading (top/left)
                    // one, independent of display enumeration and floating point.
                    target = lo == hi ? (newN - n) / 2 :
                        (int)Math.Round(newCenter - (double)(n - 1) / 2.0, MidpointRounding.AwayFromZero);
                }
            }
            if (target < 0) target = 0;
            if (target > newN - n) target = newN - n;
            newMin = target;
            shift = newMin - min;
        }

        private static string GetIdKey(IconItem icon)
        {
            if (icon == null) return "";
            if (!string.IsNullOrEmpty(icon.Id)) return icon.Id;
            if (!string.IsNullOrEmpty(icon.Path)) return icon.Path;
            return icon.Label ?? "";
        }

        private static string NameKey(IconItem icon)
        {
            if (icon == null) return "";
            if (!string.IsNullOrEmpty(icon.Label)) return icon.Label;
            if (!string.IsNullOrEmpty(icon.Path)) return icon.Path;
            return icon.Id ?? "";
        }

        private static bool IsAtTarget(IconPlan p, List<Display> liveScreens)
        {
            Display d = liveScreens[p.TargetScreen];
            if (d == null || p.Live == null) return false;
            return string.Equals(p.Live.Screen ?? "", d.Id ?? "", StringComparison.Ordinal) &&
                   Math.Abs((long)p.Live.X - p.DesiredX) <= Tol &&
                   Math.Abs((long)p.Live.Y - p.DesiredY) <= Tol;
        }

        private static int ComparePriority(IconPlan a, IconPlan b, List<Display> liveScreens)
        {
            bool aa = IsAtTarget(a, liveScreens);
            bool bb = IsAtTarget(b, liveScreens);
            if (aa != bb) return aa ? -1 : 1;
            int cmp = a.SavedEdge.CompareTo(b.SavedEdge);
            if (cmp != 0) return cmp;
            cmp = string.CompareOrdinal(GetIdKey(a.Live), GetIdKey(b.Live));
            if (cmp != 0) return cmp;
            return a.LiveIndex.CompareTo(b.LiveIndex);
        }

        private static long MatchCost(IconPlan p, CellCand cell, List<IconPlan> plans,
            Dictionary<int, List<int>> groupMembers)
        {
            long dx = cell.GlobalX - p.GlobalX;
            long dy = cell.GlobalY - p.GlobalY;
            if (dx < 0) dx = -dx;
            if (dy < 0) dy = -dy;
            long cost = dx + dy;
            if (p.TargetScreen != cell.ScreenIdx) cost += ScreenPenalty;
            if (p.GroupId >= 0)
            {
                List<int> members;
                if (groupMembers.TryGetValue(p.GroupId, out members) && members.Count > 1)
                {
                    long best = long.MaxValue;
                    for (int k = 0; k < members.Count; k++)
                    {
                        int mi = members[k];
                        if (mi == p.PlanIndex) continue;
                        IconPlan m = plans[mi];
                        long gx = cell.GlobalX - m.GlobalX;
                        long gy = cell.GlobalY - m.GlobalY;
                        if (gx < 0) gx = -gx;
                        if (gy < 0) gy = -gy;
                        long d = gx + gy;
                        if (d < best) best = d;
                    }
                    if (best != long.MaxValue) cost += (best * 35) / 100;
                }
            }
            return cost;
        }

        private static int[] Hungarian(long[] cost, int n, int m)
        {
            const long INF = long.MaxValue / 4;
            long[] u = new long[n + 1];
            long[] v = new long[m + 1];
            int[] p = new int[m + 1];
            int[] way = new int[m + 1];
            for (int i = 1; i <= n; i++)
            {
                p[0] = i;
                int j0 = 0;
                long[] minv = new long[m + 1];
                bool[] used = new bool[m + 1];
                for (int j = 1; j <= m; j++) minv[j] = INF;
                do
                {
                    used[j0] = true;
                    int i0 = p[j0];
                    long delta = INF;
                    int j1 = 0;
                    int rowBase = (i0 - 1) * m;
                    for (int j = 1; j <= m; j++)
                    {
                        if (used[j]) continue;
                        long cur = cost[rowBase + j - 1] - u[i0] - v[j];
                        if (cur < minv[j])
                        {
                            minv[j] = cur;
                            way[j] = j0;
                        }
                        if (minv[j] < delta)
                        {
                            delta = minv[j];
                            j1 = j;
                        }
                    }
                    if (j1 == 0) return null;
                    for (int j = 0; j <= m; j++)
                    {
                        if (used[j])
                        {
                            u[p[j]] += delta;
                            v[j] -= delta;
                        }
                        else if (j > 0)
                        {
                            minv[j] -= delta;
                        }
                    }
                    j0 = j1;
                } while (p[j0] != 0);
                do
                {
                    int j1 = way[j0];
                    p[j0] = p[j1];
                    j0 = j1;
                } while (j0 != 0);
            }
            int[] assign = new int[n];
            for (int i = 0; i < n; i++) assign[i] = -1;
            for (int j = 1; j <= m; j++)
            {
                if (p[j] != 0) assign[p[j] - 1] = j - 1;
            }
            return assign;
        }

        private static Layout CopyLayout(Layout src)
        {
            Layout dst = new Layout();
            if (src == null) return dst;
            dst.Utc = src.Utc;
            dst.Size = src.Size;
            dst.Auto = src.Auto;
            dst.Snap = src.Snap;
            dst.Screens = new List<Display>();
            if (src.Screens != null)
            {
                for (int i = 0; i < src.Screens.Count; i++)
                {
                    Display s = src.Screens[i];
                    if (s == null) continue;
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
                    dst.Screens.Add(d);
                }
            }
            dst.Icons = new List<IconItem>();
            if (src.Icons != null)
            {
                for (int i = 0; i < src.Icons.Count; i++)
                {
                    IconItem s = src.Icons[i];
                    IconItem d = new IconItem();
                    if (s != null)
                    {
                        d.Id = s.Id;
                        d.Path = s.Path;
                        d.Label = s.Label;
                        d.Screen = s.Screen;
                        d.X = s.X;
                        d.Y = s.Y;
                    }
                    dst.Icons.Add(d);
                }
            }
            return dst;
        }

        private sealed class NaturalStringComparer : IComparer<string>
        {
            public int Compare(string x, string y)
            {
                if (object.ReferenceEquals(x, y)) return 0;
                if (x == null) return -1;
                if (y == null) return 1;
                int i = 0, j = 0;
                int nx = x.Length, ny = y.Length;
                while (i < nx && j < ny)
                {
                    char cx = x[i];
                    char cy = y[j];
                    bool dx = cx >= '0' && cx <= '9';
                    bool dy = cy >= '0' && cy <= '9';
                    if (dx && dy)
                    {
                        int si = i;
                        while (i < nx && x[i] >= '0' && x[i] <= '9') i++;
                        int sj = j;
                        while (j < ny && y[j] >= '0' && y[j] <= '9') j++;
                        int xs = si;
                        while (xs < i - 1 && x[xs] == '0') xs++;
                        int ys = sj;
                        while (ys < j - 1 && y[ys] == '0') ys++;
                        int lx = i - xs;
                        int ly = j - ys;
                        if (lx != ly) return lx < ly ? -1 : 1;
                        for (int k = 0; k < lx; k++)
                        {
                            if (x[xs + k] != y[ys + k]) return x[xs + k] < y[ys + k] ? -1 : 1;
                        }
                    }
                    else
                    {
                        char ux = char.ToUpperInvariant(cx);
                        char uy = char.ToUpperInvariant(cy);
                        if (ux != uy) return ux < uy ? -1 : 1;
                        i++;
                        j++;
                    }
                }
                if (i < nx) return 1;
                if (j < ny) return -1;
                return string.CompareOrdinal(x, y);
            }
        }
    }
}
