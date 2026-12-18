using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Guiwei
{
    public static class DesktopShell
    {
        // Shell COM GUIDs and constants.
        private static readonly Guid CLSID_ShellWindows = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        private static readonly Guid IID_IDispatch = new Guid("00020400-0000-0000-C000-000000000046");
        private static readonly Guid IID_IServiceProvider = new Guid("6D5140C1-7436-11CE-8034-00AA006009FA");
        private static readonly Guid SID_STopLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        private static readonly Guid IID_IShellBrowser = new Guid("000214E2-0000-0000-C000-000000000046");
        private static readonly Guid IID_IFolderView2 = new Guid("1AF3A467-214F-4298-908E-06B03E0B39F9");
        private static readonly Guid IID_IShellFolder = new Guid("000214E6-0000-0000-C000-000000000046");
        private static readonly Guid IID_IEnumIDList = new Guid("000214F2-0000-0000-C000-000000000046");
        private static readonly Guid IID_IShellItem = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");

        private const uint CLSCTX_ALL = 23;
        private const uint SWC_DESKTOP = 8;
        private const int SWFO_NEEDDISPATCH = 1;
        private const uint SVGIO_ALLVIEW = 0x2;
        private const uint FWF_SNAPTOGRID = 0x4;
        private const uint SVSI_POSITIONITEM = 0x80;
        private const uint SVSI_NOTAKEFOCUS = 0x40000000;
        private const uint FILE_SHARE_READ_WRITE_DELETE = 0x7;
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
        private const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000;
        private const int FileIdInfo = 18;
        private const int SIGDN_NORMALDISPLAY = 0x00000000;
        private const int SIGDN_DESKTOPABSOLUTEPARSING = unchecked((int)0x80028000u);
        private const int SIGDN_FILESYSPATH = unchecked((int)0x80058000u);
        private const uint SHGDN_NORMAL = 0x0000;
        private const uint SHGDN_FORPARSING = 0x8000;
        private const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);
        public static Layout Read()
        {
            return RunOnSta<Layout>(delegate
            {
                using (ViewSnapshot snapshot = OpenView())
                {
                    PopulateSnapshot(snapshot);
                    return BuildLayout(snapshot);
                }
            });
        }

        public static void Apply(Layout before, Layout target)
        {
            if (before == null)
            {
                throw new ArgumentNullException("before", "基准布局 before 不能为空。");
            }
            if (target == null)
            {
                throw new ArgumentNullException("target", "目标布局 target 不能为空。");
            }
            RunOnSta<object>(delegate
            {
                ApplyCore(before, target);
                return null;
            });
        }

        public static void ApplyAnimated(Layout before, Layout target, int motion)
        {
            // Explicit application setting wins over the system's client-area animation preference.
            MotionCurve.Run(before,target,motion,motion!=0,Flight.Create,Apply);
        }

        private static void ApplyCore(Layout before, Layout target)
        {
            using (ViewSnapshot snapshot = OpenView())
            {
                PopulateSnapshot(snapshot);
                Layout current = BuildLayout(snapshot);

                if (current.Auto)
                {
                    throw new InvalidOperationException("当前桌面已启用自动排列，无法应用图标位置。");
                }
                EnsureMatchesBefore(before, current);
                if (target.Auto)
                {
                    throw new InvalidOperationException("目标布局标记为自动排列，已拒绝应用图标位置。");
                }

                List<Display> currentScreens = current.Screens ?? new List<Display>();
                Dictionary<string, Display> screenById = new Dictionary<string, Display>();
                foreach (Display d in currentScreens)
                {
                    if (d != null && !screenById.ContainsKey(d.Id ?? ""))
                    {
                        screenById[d.Id ?? ""] = d;
                    }
                }

                List<IconItem> currentIcons = current.Icons ?? new List<IconItem>();
                Dictionary<string, IconItem> currentById = new Dictionary<string, IconItem>();
                foreach (IconItem ci in currentIcons)
                {
                    if (ci != null && !currentById.ContainsKey(ci.Id ?? ""))
                    {
                        currentById[ci.Id ?? ""] = ci;
                    }
                }

                List<IconItem> targetIcons = target.Icons ?? new List<IconItem>();
                Dictionary<string, IconItem> targetById = new Dictionary<string, IconItem>();
                List<IconItem> moves = new List<IconItem>();

                foreach (IconItem ti in targetIcons)
                {
                    if (ti == null)
                    {
                        throw new InvalidOperationException("目标布局包含空的图标项。");
                    }
                    string tid = ti.Id ?? "";
                    if (tid.Length == 0)
                    {
                        throw new InvalidOperationException("目标布局包含缺少 Id 的图标项。");
                    }
                    if (targetById.ContainsKey(tid))
                    {
                        throw new InvalidOperationException("目标布局包含重复图标 Id：" + tid);
                    }
                    targetById[tid] = ti;

                    IconItem ci;
                    if (!currentById.TryGetValue(tid, out ci))
                    {
                        throw new InvalidOperationException("目标布局包含当前桌面不存在的图标：" + tid);
                    }

                    Display screen;
                    if (!screenById.TryGetValue(ti.Screen ?? "", out screen))
                    {
                        throw new InvalidOperationException("目标布局中图标 " + tid + " 引用了未知屏幕：" + (ti.Screen ?? ""));
                    }

                    bool same = string.Equals(ci.Screen ?? "", ti.Screen ?? "", StringComparison.Ordinal)
                        && ci.X == ti.X && ci.Y == ti.Y;
                    if (!same)
                    {
                        moves.Add(ti);
                    }
                }

                if (targetById.Count != currentById.Count)
                {
                    List<string> missing = new List<string>();
                    int missingCount = 0;
                    foreach (string id in currentById.Keys)
                    {
                        if (!targetById.ContainsKey(id))
                        {
                            missingCount++;
                            if (missing.Count < 5)
                            {
                                missing.Add(id);
                            }
                        }
                    }
                    string detail = "";
                    if (missing.Count > 0)
                    {
                        detail = "：" + string.Join("、", missing.ToArray());
                        if (missingCount > missing.Count)
                        {
                            detail += " 等";
                        }
                    }
                    throw new InvalidOperationException("目标布局不完整，缺少 " + missingCount.ToString() + " 个当前桌面图标" + detail + "。");
                }

                if (moves.Count == 0)
                {
                    return;
                }

                Dictionary<string, IntPtr> pidlById = new Dictionary<string, IntPtr>();
                foreach (RawItem ri in snapshot.Items)
                {
                    if (!pidlById.ContainsKey(ri.Id))
                    {
                        pidlById[ri.Id] = ri.Pidl;
                    }
                }

                List<IntPtr> movePidls = new List<IntPtr>();
                List<int> rawXs = new List<int>();
                List<int> rawYs = new List<int>();
                foreach (IconItem ti in moves)
                {
                    IntPtr pidl;
                    if (!pidlById.TryGetValue(ti.Id, out pidl) || pidl == IntPtr.Zero)
                    {
                        throw new InvalidOperationException("缺少图标 " + ti.Id + " 的当前 PIDL，无法移动。");
                    }
                    Display screen = screenById[ti.Screen ?? ""];
                    long rx = (long)screen.X + (long)ti.X - (long)snapshot.ViewOriginX;
                    long ry = (long)screen.Y + (long)ti.Y - (long)snapshot.ViewOriginY;
                    if (rx < int.MinValue || rx > int.MaxValue || ry < int.MinValue || ry > int.MaxValue)
                    {
                        throw new InvalidOperationException("图标 " + ti.Id + " 的目标坐标超出范围。");
                    }
                    movePidls.Add(pidl);
                    rawXs.Add((int)rx);
                    rawYs.Add((int)ry);
                }

                MoveItemsBatch(snapshot, movePidls, rawXs, rawYs);
            }
        }

        private static void MoveItemsBatch(ViewSnapshot snapshot, List<IntPtr> pidls, List<int> xs, List<int> ys)
        {
            int count = pidls.Count;
            if (count == 0)
            {
                return;
            }
            IntPtr apidl = IntPtr.Zero;
            IntPtr apt = IntPtr.Zero;
            try
            {
                apidl = Marshal.AllocCoTaskMem(count * IntPtr.Size);
                apt = Marshal.AllocCoTaskMem(count * 8);
                for (int i = 0; i < count; i++)
                {
                    Marshal.WriteIntPtr(apidl, i * IntPtr.Size, pidls[i]);
                    Marshal.WriteInt32(apt, i * 8, xs[i]);
                    Marshal.WriteInt32(apt, i * 8 + 4, ys[i]);
                }
                SelectAndPositionItemsFn fn = GetComFn<SelectAndPositionItemsFn>(snapshot.FolderView2, 16);
                uint flags = SVSI_POSITIONITEM | SVSI_NOTAKEFOCUS;
                int hr = fn(snapshot.FolderView2, (uint)count, apidl, apt, flags);
                if (hr < 0)
                {
                    throw ShellError("批量移动桌面图标失败", hr);
                }
            }
            finally
            {
                if (apidl != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(apidl);
                }
                if (apt != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(apt);
                }
            }
        }

        private static void EnsureMatchesBefore(Layout before, Layout current)
        {
            List<string> diffs = new List<string>();
            if (before.Size != current.Size)
            {
                diffs.Add("图标尺寸不一致（基准 " + before.Size.ToString() + "，当前 " + current.Size.ToString() + "）");
            }
            if (before.Auto != current.Auto)
            {
                diffs.Add("自动排列状态不一致");
            }
            if (before.Snap != current.Snap)
            {
                diffs.Add("对齐网格状态不一致");
            }

            List<Display> beforeScreens = before.Screens ?? new List<Display>();
            List<Display> currentScreens = current.Screens ?? new List<Display>();
            Dictionary<string, Display> bScreens = new Dictionary<string, Display>();
            Dictionary<string, Display> cScreens = new Dictionary<string, Display>();
            foreach (Display d in beforeScreens)
            {
                if (d != null)
                {
                    bScreens[d.Id ?? ""] = d;
                }
            }
            foreach (Display d in currentScreens)
            {
                if (d != null)
                {
                    cScreens[d.Id ?? ""] = d;
                }
            }
            if (bScreens.Count != cScreens.Count)
            {
                diffs.Add("显示器数量不一致（基准 " + bScreens.Count.ToString() + "，当前 " + cScreens.Count.ToString() + "）");
            }
            foreach (KeyValuePair<string, Display> kv in cScreens)
            {
                Display bd;
                if (!bScreens.TryGetValue(kv.Key, out bd))
                {
                    diffs.Add("缺少显示器 " + kv.Key);
                    continue;
                }
                Display cd = kv.Value;
                if (bd.Primary != cd.Primary || bd.X != cd.X || bd.Y != cd.Y || bd.W != cd.W || bd.H != cd.H
                    || bd.Dpi != cd.Dpi || bd.StepX != cd.StepX || bd.StepY != cd.StepY
                    || bd.OriginX != cd.OriginX || bd.OriginY != cd.OriginY)
                {
                    diffs.Add("显示器 " + kv.Key + " 参数不一致");
                }
            }

            List<IconItem> beforeIcons = before.Icons ?? new List<IconItem>();
            List<IconItem> currentIcons = current.Icons ?? new List<IconItem>();
            Dictionary<string, IconItem> bIcons = new Dictionary<string, IconItem>();
            Dictionary<string, IconItem> cIcons = new Dictionary<string, IconItem>();
            foreach (IconItem it in beforeIcons)
            {
                if (it != null)
                {
                    bIcons[it.Id ?? ""] = it;
                }
            }
            foreach (IconItem it in currentIcons)
            {
                if (it != null)
                {
                    cIcons[it.Id ?? ""] = it;
                }
            }
            if (bIcons.Count != cIcons.Count)
            {
                diffs.Add("图标数量不一致（基准 " + bIcons.Count.ToString() + "，当前 " + cIcons.Count.ToString() + "）");
            }
            foreach (KeyValuePair<string, IconItem> kv in cIcons)
            {
                IconItem bi;
                if (!bIcons.TryGetValue(kv.Key, out bi))
                {
                    diffs.Add("缺少图标 " + kv.Key);
                    continue;
                }
                IconItem ci = kv.Value;
                if (!string.Equals(bi.Screen ?? "", ci.Screen ?? "", StringComparison.Ordinal)
                    || bi.X != ci.X || bi.Y != ci.Y
                    || !string.Equals(bi.Path ?? "", ci.Path ?? "", StringComparison.Ordinal)
                    || !string.Equals(bi.Label ?? "", ci.Label ?? "", StringComparison.Ordinal))
                {
                    diffs.Add("图标 " + kv.Key + " 状态不一致");
                }
            }

            if (diffs.Count > 0)
            {
                int show = diffs.Count > 6 ? 6 : diffs.Count;
                string msg = string.Join("；", diffs.GetRange(0, show).ToArray());
                if (diffs.Count > show)
                {
                    msg += "；等共 " + diffs.Count.ToString() + " 项";
                }
                throw new InvalidOperationException("桌面当前状态与基准布局 before 不一致，已拒绝应用：" + msg + "。");
            }
        }

        private static Layout BuildLayout(ViewSnapshot snapshot)
        {
            List<Display> monitors = Monitors.Read();
            if (monitors == null || monitors.Count == 0)
            {
                throw new InvalidOperationException("未能读取到任何显示器工作区信息。");
            }

            Layout layout = new Layout();
            layout.Screens = new List<Display>();
            layout.Icons = new List<IconItem>();
            layout.Auto = snapshot.Auto;
            layout.Snap = snapshot.Snap;
            layout.Size = snapshot.IconSize;
            layout.Utc = DateTime.UtcNow.Ticks;

            int index = 0;
            foreach (Display m in monitors)
            {
                if (m == null)
                {
                    index++;
                    continue;
                }
                Display d = new Display();
                d.Id = string.IsNullOrEmpty(m.Id) ? ("display-" + index.ToString()) : m.Id;
                d.Name = m.Name ?? "";
                d.Primary = m.Primary;
                d.X = m.X;
                d.Y = m.Y;
                d.W = m.W;
                d.H = m.H;
                d.Dpi = m.Dpi > 0 ? m.Dpi : 96;
                if (d.W <= 0 || d.H <= 0)
                {
                    throw new InvalidOperationException("显示器 " + d.Id + " 的工作区尺寸无效。");
                }
                layout.Screens.Add(d);
                index++;
            }
            if (layout.Screens.Count == 0)
            {
                throw new InvalidOperationException("未能读取到任何有效的显示器工作区信息。");
            }

            Display primary = null;
            foreach (Display d in layout.Screens)
            {
                if (d.Primary)
                {
                    primary = d;
                    break;
                }
            }
            if (primary == null)
            {
                primary = layout.Screens[0];
            }
            int baseDpi = primary.Dpi > 0 ? primary.Dpi : 96;

            if (layout.Size <= 0)
            {
                layout.Size = (int)Math.Round(48.0 * baseDpi / 96.0);
                if (layout.Size < 1)
                {
                    layout.Size = 1;
                }
            }

            foreach (RawItem ri in snapshot.Items)
            {
                int absX = ri.RawX + snapshot.ViewOriginX;
                int absY = ri.RawY + snapshot.ViewOriginY;
                Display screen = FindScreen(layout.Screens, absX, absY);
                IconItem icon = new IconItem();
                icon.Id = ri.Id;
                icon.Path = ri.Path;
                icon.Label = ri.Label;
                icon.Screen = screen.Id;
                icon.X = absX - screen.X;
                icon.Y = absY - screen.Y;

                ri.AbsX = absX;
                ri.AbsY = absY;
                ri.ScreenId = screen.Id;
                ri.RelX = icon.X;
                ri.RelY = icon.Y;
                layout.Icons.Add(icon);
            }

            EstimateGrid(layout, snapshot, primary, baseDpi);
            return layout;
        }

        private static Display FindScreen(List<Display> screens, int x, int y)
        {
            foreach (Display d in screens)
            {
                if (x >= d.X && x < d.X + d.W && y >= d.Y && y < d.Y + d.H)
                {
                    return d;
                }
            }
            Display best = screens[0];
            long bestDist = long.MaxValue;
            foreach (Display d in screens)
            {
                long dx = 0;
                if (x < d.X)
                {
                    dx = (long)d.X - x;
                }
                else if (x >= d.X + d.W)
                {
                    dx = (long)x - ((long)d.X + d.W - 1);
                }
                long dy = 0;
                if (y < d.Y)
                {
                    dy = (long)d.Y - y;
                }
                else if (y >= d.Y + d.H)
                {
                    dy = (long)y - ((long)d.Y + d.H - 1);
                }
                long dist = dx * dx + dy * dy;
                if (dist < bestDist || (dist == bestDist && d.Primary && !best.Primary))
                {
                    bestDist = dist;
                    best = d;
                }
            }
            return best;
        }

        private static void EstimateGrid(Layout layout, ViewSnapshot snapshot, Display primary, int baseDpi)
        {
            int baseStepX = snapshot.SpacingX;
            int baseStepY = snapshot.SpacingY;
            if (baseStepX <= 1)
            {
                baseStepX = (int)Math.Round(75.0 * baseDpi / 96.0);
            }
            if (baseStepY <= 1)
            {
                baseStepY = (int)Math.Round(84.0 * baseDpi / 96.0);
            }
            if (baseStepX < 2)
            {
                baseStepX = 2;
            }
            if (baseStepY < 2)
            {
                baseStepY = 2;
            }

            Dictionary<string, List<RawItem>> byScreen = new Dictionary<string, List<RawItem>>();
            foreach (RawItem ri in snapshot.Items)
            {
                List<RawItem> list;
                if (!byScreen.TryGetValue(ri.ScreenId, out list))
                {
                    list = new List<RawItem>();
                    byScreen[ri.ScreenId] = list;
                }
                list.Add(ri);
            }

            int scaledEvidence = 0;
            int baseEvidence = 0;
            foreach (Display d in layout.Screens)
            {
                List<RawItem> list;
                if (!byScreen.TryGetValue(d.Id, out list) || list.Count < 2)
                {
                    continue;
                }
                int scaledX = ScaleStep(baseStepX, d.Dpi, baseDpi);
                int scaledY = ScaleStep(baseStepY, d.Dpi, baseDpi);
                if (scaledX == baseStepX && scaledY == baseStepY)
                {
                    continue;
                }
                double baseScore = AlignmentScore(list, baseStepX, baseStepY);
                double scaledScore = AlignmentScore(list, scaledX, scaledY);
                if (scaledScore > baseScore + 0.01)
                {
                    scaledEvidence++;
                }
                else if (baseScore > scaledScore + 0.01)
                {
                    baseEvidence++;
                }
            }
            bool preferScaled = scaledEvidence > baseEvidence;

            foreach (Display d in layout.Screens)
            {
                List<RawItem> list;
                if (!byScreen.TryGetValue(d.Id, out list))
                {
                    list = new List<RawItem>();
                }
                int stepX;
                int stepY;
                ChooseSteps(d, list, baseStepX, baseStepY, baseDpi, preferScaled, out stepX, out stepY);
                d.StepX = stepX;
                d.StepY = stepY;

                if (list.Count > 0)
                {
                    int modeX;
                    int modeY;
                    double scoreX;
                    double scoreY;
                    ModeResidue(list, true, stepX, out modeX, out scoreX);
                    ModeResidue(list, false, stepY, out modeY, out scoreY);
                    d.OriginX = modeX;
                    d.OriginY = modeY;
                }
                else
                {
                    d.OriginX = -1;
                    d.OriginY = -1;
                }
            }

            Display source = null;
            foreach (Display d in layout.Screens)
            {
                if (d.Primary && d.OriginX >= 0)
                {
                    source = d;
                    break;
                }
            }
            if (source == null)
            {
                foreach (Display d in layout.Screens)
                {
                    if (d.OriginX >= 0)
                    {
                        source = d;
                        break;
                    }
                }
            }

            if (source != null)
            {
                int sourceRawPhaseX = PositiveMod(source.OriginX + source.X - snapshot.ViewOriginX, source.StepX);
                int sourceRawPhaseY = PositiveMod(source.OriginY + source.Y - snapshot.ViewOriginY, source.StepY);
                foreach (Display d in layout.Screens)
                {
                    if (d.OriginX >= 0)
                    {
                        continue;
                    }
                    if (d.StepX == source.StepX && d.StepY == source.StepY)
                    {
                        d.OriginX = PositiveMod(sourceRawPhaseX + snapshot.ViewOriginX - d.X, d.StepX);
                        d.OriginY = PositiveMod(sourceRawPhaseY + snapshot.ViewOriginY - d.Y, d.StepY);
                    }
                    else
                    {
                        int ox = ScaleCoord(source.OriginX, d.Dpi, source.Dpi);
                        int oy = ScaleCoord(source.OriginY, d.Dpi, source.Dpi);
                        d.OriginX = PositiveMod(ox, d.StepX);
                        d.OriginY = PositiveMod(oy, d.StepY);
                    }
                }
            }
            else
            {
                // No icon anywhere: derive a stable default origin from icon size/DPI and calibrate primary.
                int iconSize = layout.Size > 0 ? layout.Size : (int)Math.Round(48.0 * baseDpi / 96.0);
                if (iconSize < 1)
                {
                    iconSize = 1;
                }
                int pOx = PositiveMod(Math.Max(0, (primary.StepX - iconSize) / 2), primary.StepX);
                int pOy = PositiveMod((int)Math.Round(2.0 * primary.Dpi / 96.0), primary.StepY);
                int rawPhaseX = PositiveMod(pOx + primary.X - snapshot.ViewOriginX, primary.StepX);
                int rawPhaseY = PositiveMod(pOy + primary.Y - snapshot.ViewOriginY, primary.StepY);
                foreach (Display d in layout.Screens)
                {
                    if (object.ReferenceEquals(d, primary))
                    {
                        d.OriginX = pOx;
                        d.OriginY = pOy;
                    }
                    else if (d.StepX == primary.StepX && d.StepY == primary.StepY)
                    {
                        d.OriginX = PositiveMod(rawPhaseX + snapshot.ViewOriginX - d.X, d.StepX);
                        d.OriginY = PositiveMod(rawPhaseY + snapshot.ViewOriginY - d.Y, d.StepY);
                    }
                    else
                    {
                        d.OriginX = PositiveMod(ScaleCoord(pOx, d.Dpi, primary.Dpi), d.StepX);
                        d.OriginY = PositiveMod(ScaleCoord(pOy, d.Dpi, primary.Dpi), d.StepY);
                    }
                }
            }
        }

        private static void ChooseSteps(Display d, List<RawItem> list, int baseStepX, int baseStepY, int baseDpi,
            bool preferScaled, out int stepX, out int stepY)
        {
            int scaledX = ScaleStep(baseStepX, d.Dpi, baseDpi);
            int scaledY = ScaleStep(baseStepY, d.Dpi, baseDpi);
            stepX = baseStepX;
            stepY = baseStepY;

            bool scaledDiffers = scaledX != baseStepX || scaledY != baseStepY;
            if (list.Count >= 2 && scaledDiffers)
            {
                double baseScore = AlignmentScore(list, baseStepX, baseStepY);
                double scaledScore = AlignmentScore(list, scaledX, scaledY);
                if (scaledScore > baseScore + 0.0001)
                {
                    stepX = scaledX;
                    stepY = scaledY;
                }
            }
            else if (preferScaled && scaledDiffers)
            {
                stepX = scaledX;
                stepY = scaledY;
            }

            if (stepX <= 1)
            {
                stepX = baseStepX;
            }
            if (stepY <= 1)
            {
                stepY = baseStepY;
            }
        }

        private static double AlignmentScore(List<RawItem> list, int stepX, int stepY)
        {
            int mx;
            int my;
            double sx;
            double sy;
            ModeResidue(list, true, stepX, out mx, out sx);
            ModeResidue(list, false, stepY, out my, out sy);
            return (sx + sy) * 0.5;
        }

        private static void ModeResidue(List<RawItem> list, bool useX, int step, out int mode, out double score)
        {
            Dictionary<int, int> counts = new Dictionary<int, int>();
            int bestVal = 0;
            int bestCount = 0;
            for (int i = 0; i < list.Count; i++)
            {
                int value = useX ? list[i].RelX : list[i].RelY;
                int r = PositiveMod(value, step);
                int c;
                if (counts.TryGetValue(r, out c))
                {
                    c++;
                }
                else
                {
                    c = 1;
                }
                counts[r] = c;
                if (c > bestCount || (c == bestCount && r < bestVal))
                {
                    bestCount = c;
                    bestVal = r;
                }
            }
            mode = bestVal;
            score = list.Count > 0 ? (double)bestCount / (double)list.Count : 0.0;
        }

        private static int ScaleStep(int step, int dpi, int baseDpi)
        {
            int v = ScaleCoord(step, dpi, baseDpi);
            if (v <= 1)
            {
                v = step;
            }
            if (v < 2)
            {
                v = 2;
            }
            return v;
        }

        private static int ScaleCoord(int value, int dpi, int baseDpi)
        {
            if (dpi <= 0)
            {
                dpi = baseDpi;
            }
            if (baseDpi <= 0)
            {
                baseDpi = 96;
            }
            if (dpi <= 0)
            {
                dpi = 96;
            }
            return (int)Math.Round(value * (double)dpi / (double)baseDpi);
        }

        private static int PositiveMod(int value, int mod)
        {
            if (mod <= 0)
            {
                return 0;
            }
            int r = value % mod;
            if (r < 0)
            {
                r += mod;
            }
            return r;
        }

        private static ViewSnapshot OpenView()
        {
            ViewSnapshot s = new ViewSnapshot();
            try
            {
                s.ShellWindows = CreateShellWindows();
                int hwndFound;
                s.DesktopDispatch = FindDesktopWindow(s.ShellWindows, out hwndFound);

                Guid iidSp = IID_IServiceProvider;
                IntPtr sp;
                int hr = ComQueryInterface(s.DesktopDispatch, ref iidSp, out sp);
                if (hr < 0 || sp == IntPtr.Zero)
                {
                    throw ShellError("无法从桌面 Shell 窗口获取 IServiceProvider 接口", hr);
                }
                s.ServiceProvider = sp;

                Guid sid = SID_STopLevelBrowser;
                Guid iidBrowser = IID_IShellBrowser;
                IntPtr browser;
                QueryServiceFn queryService = GetComFn<QueryServiceFn>(s.ServiceProvider, 3);
                hr = queryService(s.ServiceProvider, ref sid, ref iidBrowser, out browser);
                if (hr < 0 || browser == IntPtr.Zero)
                {
                    throw ShellError("桌面 Shell 服务查询 IShellBrowser 失败", hr);
                }
                s.ShellBrowser = browser;

                IntPtr shellView;
                QueryActiveShellViewFn queryActive = GetComFn<QueryActiveShellViewFn>(s.ShellBrowser, 15);
                hr = queryActive(s.ShellBrowser, out shellView);
                if (hr < 0 || shellView == IntPtr.Zero)
                {
                    throw ShellError("获取桌面 Shell 活动视图失败", hr);
                }
                s.ShellView = shellView;

                IntPtr viewHwnd;
                GetWindowFn getWindow = GetComFn<GetWindowFn>(s.ShellView, 3);
                hr = getWindow(s.ShellView, out viewHwnd);
                if (hr < 0 || viewHwnd == IntPtr.Zero)
                {
                    throw ShellError("获取桌面视图窗口句柄失败", hr);
                }
                s.ViewHwnd = viewHwnd;

                POINT clientOrigin = new POINT();
                clientOrigin.X = 0;
                clientOrigin.Y = 0;
                if (!ClientToScreen(viewHwnd, ref clientOrigin))
                {
                    throw new InvalidOperationException("获取桌面视图客户区屏幕原点失败（Win32 错误码 "
                        + Marshal.GetLastWin32Error().ToString() + "）。");
                }
                s.ViewOriginX = clientOrigin.X;
                s.ViewOriginY = clientOrigin.Y;

                Guid iidFolderView2 = IID_IFolderView2;
                IntPtr folderView2;
                hr = ComQueryInterface(s.ShellView, ref iidFolderView2, out folderView2);
                if (hr < 0 || folderView2 == IntPtr.Zero)
                {
                    throw ShellError("无法从桌面视图获取 IFolderView2 接口", hr);
                }
                s.FolderView2 = folderView2;

                POINT spacing;
                GetSpacingFn getSpacing = GetComFn<GetSpacingFn>(s.FolderView2, 12);
                hr = getSpacing(s.FolderView2, out spacing);
                if (hr < 0)
                {
                    throw ShellError("读取桌面图标网格间距失败", hr);
                }
                s.SpacingX = spacing.X;
                s.SpacingY = spacing.Y;

                GetAutoArrangeFn getAutoArrange = GetComFn<GetAutoArrangeFn>(s.FolderView2, 14);
                hr = getAutoArrange(s.FolderView2);
                if (hr < 0)
                {
                    throw ShellError("读取桌面自动排列状态失败", hr);
                }
                s.Auto = (hr == 0);

                uint folderFlags;
                GetCurrentFolderFlagsFn getFlags = GetComFn<GetCurrentFolderFlagsFn>(s.FolderView2, 25);
                hr = getFlags(s.FolderView2, out folderFlags);
                if (hr < 0)
                {
                    throw ShellError("读取桌面文件夹视图标志失败", hr);
                }
                s.FolderFlags = folderFlags;
                s.Snap = (folderFlags & FWF_SNAPTOGRID) != 0;

                int viewMode;
                int iconSize;
                GetViewModeAndIconSizeFn getViewModeAndIconSize = GetComFn<GetViewModeAndIconSizeFn>(s.FolderView2, 36);
                hr = getViewModeAndIconSize(s.FolderView2, out viewMode, out iconSize);
                if (hr < 0)
                {
                    throw ShellError("读取桌面视图模式与图标尺寸失败", hr);
                }
                s.ViewMode = viewMode;
                s.IconSize = iconSize;
                return s;
            }
            catch
            {
                s.Dispose();
                throw;
            }
        }

        private static void PopulateSnapshot(ViewSnapshot s)
        {
            Guid iidSf = IID_IShellFolder;
            IntPtr shellFolder;
            GetFolderFn getFolder = GetComFn<GetFolderFn>(s.FolderView2, 5);
            int hr = getFolder(s.FolderView2, ref iidSf, out shellFolder);
            if (hr < 0 || shellFolder == IntPtr.Zero)
            {
                throw ShellError("获取桌面 Shell 文件夹失败", hr);
            }
            s.ShellFolder = shellFolder;

            int expected;
            ItemCountFn itemCount = GetComFn<ItemCountFn>(s.FolderView2, 7);
            hr = itemCount(s.FolderView2, SVGIO_ALLVIEW, out expected);
            if (hr < 0)
            {
                throw ShellError("读取桌面图标数量失败", hr);
            }
            if (expected < 0)
            {
                throw new InvalidOperationException("桌面图标数量无效：" + expected.ToString() + "。");
            }

            List<IntPtr> pidls = new List<IntPtr>();
            Guid iidEnum = IID_IEnumIDList;
            IntPtr enumPtr;
            ItemsFn items = GetComFn<ItemsFn>(s.FolderView2, 8);
            hr = items(s.FolderView2, SVGIO_ALLVIEW, ref iidEnum, out enumPtr);
            if (hr >= 0 && enumPtr != IntPtr.Zero)
            {
                s.EnumIdList = enumPtr;
                IEnumNextFn next = GetComFn<IEnumNextFn>(s.EnumIdList, 3);
                while (true)
                {
                    IntPtr pidl;
                    uint fetched;
                    int nhr = next(s.EnumIdList, 1, out pidl, out fetched);
                    if (nhr < 0)
                    {
                        throw ShellError("枚举桌面图标 PIDL 失败", nhr);
                    }
                    if (fetched == 0)
                    {
                        if (pidl != IntPtr.Zero)
                        {
                            CoTaskMemFree(pidl);
                        }
                        break;
                    }
                    if (pidl == IntPtr.Zero)
                    {
                        throw new InvalidOperationException("桌面图标枚举返回了空 PIDL。");
                    }
                    pidls.Add(pidl);
                    s.Pidls.Add(pidl);
                }
            }
            else if (expected == 0)
            {
                ComRelease(ref enumPtr);
            }
            else
            {
                ComRelease(ref enumPtr);
                List<IntPtr> found = new List<IntPtr>();
                if (!TryEnumerateViewItems(s.FolderView2, expected, found))
                {
                    FreePidls(found);
                    throw new InvalidOperationException("桌面图标枚举失败：无法通过 IFolderView.Item 完整取得全部子 PIDL（期望 "
                        + expected.ToString() + " 个图标）。");
                }
                for (int i = 0; i < found.Count; i++)
                {
                    pidls.Add(found[i]);
                    s.Pidls.Add(found[i]);
                }
            }

            if (pidls.Count != expected)
            {
                throw new InvalidOperationException("桌面图标枚举不完整：视图报告 " + expected.ToString()
                    + " 个图标，实际取得 " + pidls.Count.ToString() + " 个。");
            }

            GetItemPositionFn getPosition = GetComFn<GetItemPositionFn>(s.FolderView2, 11);
            for (int i = 0; i < pidls.Count; i++)
            {
                IntPtr pidl = pidls[i];
                POINT pt;
                hr = getPosition(s.FolderView2, pidl, out pt);
                if (hr < 0)
                {
                    throw ShellError("读取桌面图标位置失败（索引 " + i.ToString() + "）", hr);
                }

                string label;
                string path;
                GetItemNames(s, pidl, out label, out path);

                RawItem ri = new RawItem();
                ri.Pidl = pidl;
                ri.RawX = pt.X;
                ri.RawY = pt.Y;
                ri.Label = label;
                ri.Path = path;
                ri.Id = MakeBaseId(path, label);
                s.Items.Add(ri);
            }

            MakeIdsUnique(s.Items);
        }

        private static bool TryEnumerateViewItems(IntPtr folderView, int expected, List<IntPtr> pidls)
        {
            if (expected <= 0)
            {
                return expected == 0;
            }
            ItemFn getItem = GetComFn<ItemFn>(folderView, 6);
            for (int i = 0; i < expected; i++)
            {
                IntPtr pidl = IntPtr.Zero;
                int hr = getItem(folderView, i, out pidl);
                if (hr < 0 || pidl == IntPtr.Zero)
                {
                    if (pidl != IntPtr.Zero)
                    {
                        CoTaskMemFree(pidl);
                    }
                    return false;
                }
                pidls.Add(pidl);
            }
            return true;
        }

        private static void FreePidls(List<IntPtr> pidls)
        {
            if (pidls == null)
            {
                return;
            }
            for (int i = 0; i < pidls.Count; i++)
            {
                if (pidls[i] != IntPtr.Zero)
                {
                    CoTaskMemFree(pidls[i]);
                }
            }
            pidls.Clear();
        }

        private static void GetItemNames(ViewSnapshot s, IntPtr pidl, out string label, out string path)
        {
            label = "";
            path = "";
            if (s.ShellFolder != IntPtr.Zero)
            {
                Guid iidItem = IID_IShellItem;
                IntPtr item;
                int hr = SHCreateItemWithParent(IntPtr.Zero, s.ShellFolder, pidl, ref iidItem, out item);
                if (hr >= 0 && item != IntPtr.Zero)
                {
                    try
                    {
                        label = GetShellItemName(item, SIGDN_NORMALDISPLAY);
                        string fsPath = GetShellItemName(item, SIGDN_FILESYSPATH);
                        if (!string.IsNullOrEmpty(fsPath))
                        {
                            path = fsPath;
                        }
                        else
                        {
                            string parsing = GetShellItemName(item, SIGDN_DESKTOPABSOLUTEPARSING);
                            if (!string.IsNullOrEmpty(parsing))
                            {
                                path = parsing;
                            }
                        }
                    }
                    finally
                    {
                        ComRelease(ref item);
                    }
                }
            }

            if (string.IsNullOrEmpty(label) && s.ShellFolder != IntPtr.Zero)
            {
                string tmp = GetFolderDisplayName(s.ShellFolder, pidl, SHGDN_NORMAL);
                if (!string.IsNullOrEmpty(tmp))
                {
                    label = tmp;
                }
            }
            if (string.IsNullOrEmpty(path) && s.ShellFolder != IntPtr.Zero)
            {
                string tmp = GetFolderDisplayName(s.ShellFolder, pidl, SHGDN_FORPARSING);
                if (!string.IsNullOrEmpty(tmp))
                {
                    path = tmp;
                }
            }
            if (string.IsNullOrEmpty(path))
            {
                path = label;
            }
            if (string.IsNullOrEmpty(label))
            {
                label = path;
            }
            if (label == null)
            {
                label = "";
            }
            if (path == null)
            {
                path = "";
            }
        }

        private static string GetShellItemName(IntPtr shellItem, int sigdn)
        {
            GetDisplayNameFn fn = GetComFn<GetDisplayNameFn>(shellItem, 5);
            IntPtr pszName;
            int hr = fn(shellItem, sigdn, out pszName);
            if (hr < 0 || pszName == IntPtr.Zero)
            {
                if (pszName != IntPtr.Zero)
                {
                    CoTaskMemFree(pszName);
                }
                return "";
            }
            string result = Marshal.PtrToStringUni(pszName);
            CoTaskMemFree(pszName);
            return result ?? "";
        }

        private static string GetFolderDisplayName(IntPtr shellFolder, IntPtr pidl, uint flags)
        {
            IntPtr buf = Marshal.AllocHGlobal(1024);
            try
            {
                ZeroMemory(buf, 1024);
                GetDisplayNameOfFn fn = GetComFn<GetDisplayNameOfFn>(shellFolder, 11);
                int hr = fn(shellFolder, pidl, flags, buf);
                if (hr < 0)
                {
                    return "";
                }
                int type = Marshal.ReadInt32(buf, 0);
                int unionOffset = IntPtr.Size;
                if (type == 0)
                {
                    IntPtr p = Marshal.ReadIntPtr(buf, unionOffset);
                    if (p == IntPtr.Zero)
                    {
                        return "";
                    }
                    string s = Marshal.PtrToStringUni(p);
                    CoTaskMemFree(p);
                    return s ?? "";
                }
                if (type == 1)
                {
                    int offset = Marshal.ReadInt32(buf, unionOffset);
                    return Marshal.PtrToStringUni(new IntPtr(pidl.ToInt64() + (long)offset)) ?? "";
                }
                if (type == 2)
                {
                    return Marshal.PtrToStringAnsi(new IntPtr(buf.ToInt64() + (long)unionOffset)) ?? "";
                }
                return "";
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        private static string MakeBaseId(string path, string label)
        {
            string candidate = path ?? "";
            if (candidate.Length == 0)
            {
                candidate = label ?? "";
            }
            if (candidate.Length > 0 && !candidate.StartsWith("::", StringComparison.Ordinal))
            {
                string fileId;
                if (TryGetFileIdentity(candidate, out fileId))
                {
                    return fileId;
                }
            }
            return candidate;
        }

        private static bool TryGetFileIdentity(string path, out string id)
        {
            id = "";
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            IntPtr handle = CreateFileW(path, 0, FILE_SHARE_READ_WRITE_DELETE, IntPtr.Zero,
                OPEN_EXISTING, FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero);
            if (handle == new IntPtr(-1) || handle == IntPtr.Zero)
            {
                return false;
            }
            IntPtr buffer = IntPtr.Zero;
            try
            {
                buffer = Marshal.AllocHGlobal(24);
                ZeroMemory(buffer, 24);
                if (GetFileInformationByHandleEx(handle, FileIdInfo, buffer, 24))
                {
                    ulong volume = unchecked((ulong)Marshal.ReadInt64(buffer, 0));
                    StringBuilder sb = new StringBuilder(64);
                    sb.Append(volume.ToString("X16"));
                    sb.Append(':');
                    for (int i = 0; i < 16; i++)
                    {
                        sb.Append(Marshal.ReadByte(buffer, 8 + i).ToString("X2"));
                    }
                    id = sb.ToString();
                    return true;
                }

                BY_HANDLE_FILE_INFORMATION info;
                if (GetFileInformationByHandle(handle, out info))
                {
                    ulong fileIndex = ((ulong)info.FileIndexHigh << 32) | (ulong)info.FileIndexLow;
                    id = info.VolumeSerialNumber.ToString("X8") + ":" + fileIndex.ToString("X16");
                    return true;
                }
                return false;
            }
            finally
            {
                if (buffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(buffer);
                }
                CloseHandle(handle);
            }
        }

        private static void MakeIdsUnique(List<RawItem> items)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (RawItem ri in items)
            {
                int c;
                if (counts.TryGetValue(ri.Id, out c))
                {
                    counts[ri.Id] = c + 1;
                }
                else
                {
                    counts[ri.Id] = 1;
                }
            }
            foreach (RawItem ri in items)
            {
                if (counts[ri.Id] > 1)
                {
                    ri.Id = ri.Id + "|" + ri.Path;
                }
            }
            Dictionary<string, bool> used = new Dictionary<string, bool>();
            for (int i = 0; i < items.Count; i++)
            {
                string id = items[i].Id;
                int suffix = 1;
                while (used.ContainsKey(id))
                {
                    suffix++;
                    id = items[i].Id + "#" + suffix.ToString();
                }
                used[id] = true;
                items[i].Id = id;
            }
        }

        private static IntPtr CreateShellWindows()
        {
            Guid clsid = CLSID_ShellWindows;
            Guid iid = IID_IDispatch;
            IntPtr p;
            int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_ALL, ref iid, out p);
            if (hr < 0 || p == IntPtr.Zero)
            {
                throw ShellError("无法创建 ShellWindows COM 对象", hr);
            }
            return p;
        }

        private static IntPtr FindDesktopWindow(IntPtr shellWindows, out int hwndOut)
        {
            hwndOut = 0;
            const int lcid = 0x0400;
            Guid empty = Guid.Empty;
            IntPtr namePtr = IntPtr.Zero;
            IntPtr namesArray = IntPtr.Zero;
            IntPtr args = IntPtr.Zero;
            IntPtr locVar = IntPtr.Zero;
            IntPtr rootVar = IntPtr.Zero;
            IntPtr hwndVar = IntPtr.Zero;
            IntPtr resultVar = IntPtr.Zero;
            try
            {
                namePtr = Marshal.StringToCoTaskMemUni("FindWindowSW");
                namesArray = Marshal.AllocCoTaskMem(IntPtr.Size);
                Marshal.WriteIntPtr(namesArray, namePtr);

                GetIDsOfNamesFn getIds = GetComFn<GetIDsOfNamesFn>(shellWindows, 5);
                int dispId;
                int hr = getIds(shellWindows, ref empty, namesArray, 1, (uint)lcid, out dispId);
                if (hr < 0)
                {
                    throw ShellError("查找 IShellWindows.FindWindowSW 方法失败", hr);
                }

                int stride = VariantStride;
                args = Marshal.AllocCoTaskMem(stride * 5);
                ZeroMemory(args, stride * 5);
                locVar = Marshal.AllocCoTaskMem(stride);
                SetVariantInt32(locVar, stride, 0, (ushort)3, 0);
                rootVar = Marshal.AllocCoTaskMem(stride);
                SetVariantInt32(rootVar, stride, 0, (ushort)3, 0);
                hwndVar = Marshal.AllocCoTaskMem(4);
                Marshal.WriteInt32(hwndVar, 0, 0);
                resultVar = Marshal.AllocCoTaskMem(stride);
                ZeroMemory(resultVar, stride);

                // Invoke arguments are in reverse order:
                // swfwOptions, phwnd, swClass, pvarLocRoot, pvarLoc
                SetVariantInt32(args, stride, 0, (ushort)3, SWFO_NEEDDISPATCH);
                SetVariantByRef(args, stride, 1, (ushort)0x4003, hwndVar);
                SetVariantInt32(args, stride, 2, (ushort)3, (int)SWC_DESKTOP);
                SetVariantByRef(args, stride, 3, (ushort)0x400C, rootVar);
                SetVariantByRef(args, stride, 4, (ushort)0x400C, locVar);

                DISPPARAMS dp = new DISPPARAMS();
                dp.rgvarg = args;
                dp.rgdispidNamedArgs = IntPtr.Zero;
                dp.cArgs = 5;
                dp.cNamedArgs = 0;

                InvokeFn invoke = GetComFn<InvokeFn>(shellWindows, 6);
                uint argErr;
                hr = invoke(shellWindows, dispId, ref empty, (uint)lcid, (ushort)1, ref dp, resultVar, IntPtr.Zero, out argErr);
                if (hr < 0)
                {
                    throw ShellError("调用 IShellWindows.FindWindowSW 失败", hr);
                }

                ushort vt = unchecked((ushort)Marshal.ReadInt16(resultVar, 0));
                IntPtr dispatch = Marshal.ReadIntPtr(resultVar, 8);
                if ((vt != 9 && vt != 13) || dispatch == IntPtr.Zero)
                {
                    if (dispatch != IntPtr.Zero)
                    {
                        ReleaseRaw(dispatch);
                    }
                    throw new InvalidOperationException("IShellWindows.FindWindowSW 未返回桌面 Shell 窗口（Variant 类型 "
                        + vt.ToString() + "）。");
                }
                hwndOut = Marshal.ReadInt32(hwndVar, 0);
                return dispatch;
            }
            finally
            {
                if (namesArray != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(namesArray);
                }
                if (namePtr != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(namePtr);
                }
                if (args != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(args);
                }
                if (locVar != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(locVar);
                }
                if (rootVar != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(rootVar);
                }
                if (hwndVar != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(hwndVar);
                }
                if (resultVar != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(resultVar);
                }
            }
        }

        private static int VariantStride
        {
            get { return IntPtr.Size == 8 ? 24 : 16; }
        }

        private static void ZeroMemory(IntPtr p, int length)
        {
            for (int i = 0; i < length; i++)
            {
                Marshal.WriteByte(p, i, 0);
            }
        }

        private static void SetVariantInt32(IntPtr args, int stride, int index, ushort vt, int value)
        {
            IntPtr p = new IntPtr(args.ToInt64() + (long)index * (long)stride);
            ZeroMemory(p, stride);
            Marshal.WriteInt16(p, 0, unchecked((short)vt));
            Marshal.WriteInt32(p, 8, value);
        }

        private static void SetVariantByRef(IntPtr args, int stride, int index, ushort vt, IntPtr ptr)
        {
            IntPtr p = new IntPtr(args.ToInt64() + (long)index * (long)stride);
            ZeroMemory(p, stride);
            Marshal.WriteInt16(p, 0, unchecked((short)vt));
            Marshal.WriteIntPtr(p, 8, ptr);
        }

        private static IntPtr VtableSlot(IntPtr com, int slot)
        {
            if (com == IntPtr.Zero)
            {
                throw new InvalidOperationException("COM 接口指针为空，无法调用方法。");
            }
            IntPtr vtbl = Marshal.ReadIntPtr(com);
            if (vtbl == IntPtr.Zero)
            {
                throw new InvalidOperationException("COM 虚函数表为空，无法调用方法。");
            }
            IntPtr fn = Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size);
            if (fn == IntPtr.Zero)
            {
                throw new InvalidOperationException("COM 虚函数表槽位为空（槽位 " + slot.ToString() + "）。");
            }
            return fn;
        }

        private static T GetComFn<T>(IntPtr com, int slot) where T : class
        {
            IntPtr fn = VtableSlot(com, slot);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        private static int ComQueryInterface(IntPtr com, ref Guid iid, out IntPtr ppv)
        {
            ppv = IntPtr.Zero;
            QueryInterfaceFn fn = GetComFn<QueryInterfaceFn>(com, 0);
            return fn(com, ref iid, out ppv);
        }

        private static void ComRelease(ref IntPtr com)
        {
            if (com == IntPtr.Zero)
            {
                return;
            }
            IntPtr p = com;
            com = IntPtr.Zero;
            ReleaseRaw(p);
        }

        private static void ReleaseRaw(IntPtr p)
        {
            if (p == IntPtr.Zero)
            {
                return;
            }
            try
            {
                ReleaseFn fn = GetComFn<ReleaseFn>(p, 2);
                fn(p);
            }
            catch
            {
            }
        }

        private static Exception ShellError(string message, int hr)
        {
            string text = message + "（HRESULT=0x" + hr.ToString("X8") + "）";
            Exception inner = null;
            try
            {
                inner = Marshal.GetExceptionForHR(hr);
            }
            catch
            {
                inner = null;
            }
            if (inner != null && !string.IsNullOrEmpty(inner.Message))
            {
                text += "：" + inner.Message;
            }
            return new InvalidOperationException(text, inner);
        }

        private static T RunOnSta<T>(Func<T> action)
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                return RunWithCoInit<T>(action);
            }
            T result = default(T);
            ExceptionDispatchInfo captured = null;
            Thread thread = new Thread(delegate()
            {
                try
                {
                    result = RunWithCoInit<T>(action);
                }
                catch (Exception ex)
                {
                    captured = ExceptionDispatchInfo.Capture(ex);
                }
            });
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (captured != null)
            {
                captured.Throw();
            }
            return result;
        }

        private static T RunWithCoInit<T>(Func<T> action)
        {
            int hr = CoInitializeEx(IntPtr.Zero, 2);
            bool needUninitialize = hr >= 0;
            if (hr < 0 && hr != RPC_E_CHANGED_MODE)
            {
                throw new InvalidOperationException("初始化 COM 单元失败（HRESULT=0x" + hr.ToString("X8") + "）。");
            }
            try
            {
                return action();
            }
            finally
            {
                if (needUninitialize)
                {
                    CoUninitialize();
                }
            }
        }

        private sealed class RawItem
        {
            public IntPtr Pidl;
            public string Id = "";
            public string Path = "";
            public string Label = "";
            public int RawX;
            public int RawY;
            public int AbsX;
            public int AbsY;
            public int RelX;
            public int RelY;
            public string ScreenId = "";
        }

        private sealed class ViewSnapshot : IDisposable
        {
            public IntPtr ShellWindows;
            public IntPtr DesktopDispatch;
            public IntPtr ServiceProvider;
            public IntPtr ShellBrowser;
            public IntPtr ShellView;
            public IntPtr FolderView2;
            public IntPtr ShellFolder;
            public IntPtr EnumIdList;
            public IntPtr ViewHwnd;
            public int ViewOriginX;
            public int ViewOriginY;
            public int SpacingX;
            public int SpacingY;
            public bool Auto;
            public bool Snap;
            public uint FolderFlags;
            public int ViewMode;
            public int IconSize;
            public List<RawItem> Items = new List<RawItem>();
            public List<IntPtr> Pidls = new List<IntPtr>();

            public void Dispose()
            {
                if (Pidls != null)
                {
                    for (int i = 0; i < Pidls.Count; i++)
                    {
                        if (Pidls[i] != IntPtr.Zero)
                        {
                            CoTaskMemFree(Pidls[i]);
                        }
                    }
                    Pidls.Clear();
                }
                ComRelease(ref EnumIdList);
                ComRelease(ref ShellFolder);
                ComRelease(ref FolderView2);
                ComRelease(ref ShellView);
                ComRelease(ref ShellBrowser);
                ComRelease(ref ServiceProvider);
                ComRelease(ref DesktopDispatch);
                ComRelease(ref ShellWindows);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPPARAMS
        {
            public IntPtr rgvarg;
            public IntPtr rgdispidNamedArgs;
            public int cArgs;
            public int cNamedArgs;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BY_HANDLE_FILE_INFORMATION
        {
            public uint FileAttributes;
            public FILETIME CreationTime;
            public FILETIME LastAccessTime;
            public FILETIME LastWriteTime;
            public uint VolumeSerialNumber;
            public uint FileSizeHigh;
            public uint FileSizeLow;
            public uint NumberOfLinks;
            public uint FileIndexHigh;
            public uint FileIndexLow;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryInterfaceFn(IntPtr self, ref Guid riid, out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint ReleaseFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetIDsOfNamesFn(IntPtr self, ref Guid riid, IntPtr rgszNames, uint cNames, uint lcid, out int dispId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int InvokeFn(IntPtr self, int dispIdMember, ref Guid riid, uint lcid, ushort wFlags,
            ref DISPPARAMS pDispParams, IntPtr pVarResult, IntPtr pExcepInfo, out uint puArgErr);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryServiceFn(IntPtr self, ref Guid service, ref Guid riid, out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryActiveShellViewFn(IntPtr self, out IntPtr ppshv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetWindowFn(IntPtr self, out IntPtr hwnd);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetFolderFn(IntPtr self, ref Guid riid, out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int EnumObjectsFn(IntPtr self, IntPtr hwnd, uint flags, out IntPtr ppenum);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ItemFn(IntPtr self, int iItemIndex, out IntPtr ppidl);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ItemsFn(IntPtr self, uint flags, ref Guid riid, out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ItemCountFn(IntPtr self, uint flags, out int count);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetItemPositionFn(IntPtr self, IntPtr pidl, out POINT pt);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetSpacingFn(IntPtr self, out POINT pt);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetAutoArrangeFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetCurrentFolderFlagsFn(IntPtr self, out uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetViewModeAndIconSizeFn(IntPtr self, out int viewMode, out int iconSize);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SelectAndPositionItemsFn(IntPtr self, uint cidl, IntPtr apidl, IntPtr apt, uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int IEnumNextFn(IntPtr self, uint celt, out IntPtr rgelt, out uint fetched);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDisplayNameFn(IntPtr self, int sigdn, out IntPtr pszName);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDisplayNameOfFn(IntPtr self, IntPtr pidl, uint flags, IntPtr pstr);

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr pvReserved, uint dwCoInit);

        [DllImport("ole32.dll")]
        private static extern void CoUninitialize();

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext,
            ref Guid riid, out IntPtr ppv);

        [DllImport("ole32.dll")]
        private static extern void CoTaskMemFree(IntPtr pv);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);


        [DllImport("shell32.dll")]
        private static extern int SHCreateItemWithParent(IntPtr pidlParent, IntPtr psfParent, IntPtr pidl,
            ref Guid riid, out IntPtr ppvItem);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
            IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileInformationByHandleEx(IntPtr hFile, int fileInformationClass,
            IntPtr lpFileInformation, uint dwBufferSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileInformationByHandle(IntPtr hFile, out BY_HANDLE_FILE_INFORMATION lpFileInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);
    }
}
