using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Guiwei
{
    public class Controller
    {
        public Library Data;
        public Layout Live;
        public string Status;
        public bool Demo;

        private const string RunValueName = "GuiweiDesktop";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const int HotkeyId = 0x4757;
        private const int WmHotkey = 0x0312;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModShift = 0x0004;
        private const uint ModWin = 0x0008;
        private const uint ModNoRepeat = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private string dataDir;
        private Dispatcher uiDispatcher;
        private DispatcherTimer timer;
        private Sampler sampler;
        private bool busy;
        private bool applying;
        private bool exitAfterApply;
        private readonly bool oneShot;
        private bool disposedRuntime;
        private bool systemEventsHooked;
        private HwndSource hotkeySource;
        private IntPtr hotkeyHwnd = IntPtr.Zero;
        private bool hotkeyActive;
        private uint registeredMods;
        private uint registeredVk;
        private long lastHotkeyTicks;

        internal event Action Changed;
        internal event Action HotkeyPressed;

        internal bool IsBusy
        {
            get { return busy; }
        }

        public Controller(Library data, Layout live)
        {
            Demo = true;
            Data = NormalizeLibrary(data);
            Live = live != null ? live : new Layout();
            Status = "演示模式：所有操作仅作用于内存数据。";
        }

        public Controller() : this(false) {}
        internal Controller(bool once)
        {
            oneShot = once;
            Demo = false;
            uiDispatcher = Dispatcher.CurrentDispatcher;
            dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GuiweiDesktop",
                "Data");

            if (oneShot) return;
            Library loaded;
            try
            {
                loaded = State.Load(dataDir);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("读取配置数据失败：" + ex.Message, ex);
            }

            Data = NormalizeLibrary(loaded);
            SyncStartupFromRegistry();
            Live = null;
            Status = "归位已在后台运行。";
            sampler = new Sampler();

            string warning = "";

            try
            {
                string canonical;
                string error;
                uint mods;
                uint vk;
                if (!ApplyHotkeyRegistration(Data.Settings.Hotkey, out canonical, out error, out mods, out vk))
                {
                    warning = AppendMessage(warning, error);
                }
            }
            catch (Exception ex)
            {
                warning = AppendMessage(warning, "初始化全局热键失败：" + ex.Message);
            }

            try
            {
                HookSystemEvents();
            }
            catch (Exception ex)
            {
                warning = AppendMessage(warning, "监听系统事件失败：" + ex.Message);
            }

            try
            {
                StartTimer();
            }
            catch (Exception ex)
            {
                warning = AppendMessage(warning, "启动后台采样失败：" + ex.Message);
            }

            BackgroundSampleOnce();

            if (warning.Length > 0)
            {
                if (string.IsNullOrEmpty(Status))
                {
                    Status = warning;
                }
                else
                {
                    Status = warning + " " + Status;
                }
            }
        }

        public void Refresh()
        {
            Enter();
            try
            {
                if (Demo)
                {
                    Status = "演示模式：数据已刷新。";
                    return;
                }
                ReloadAll();
                Status = "已刷新配置和桌面布局。";
            }
            finally
            {
                Leave();
            }
        }

        public void SaveCurrent() { SaveLayout(null); }
        public void SaveProfile() { SaveLayout(true); }
        public void SaveGlobal() { SaveLayout(false); }

        private void SaveLayout(bool? dedicated)
        {
            Enter();
            try
            {
                if (Demo) Data = NormalizeLibrary(Data);
                else ReloadAll();
                if (!dedicated.HasValue)
                {
                    LayoutMatch match;
                    State.Resolve(Data, Live, out match);
                    dedicated = match == LayoutMatch.Dedicated || match == LayoutMatch.PrimarySwitch;
                }
                CaptureAndSaveStandard(!Demo, dedicated.Value);
            }
            finally
            {
                Leave();
            }
        }

        public void RemoveProfile(string key)
        {
            Enter();
            try
            {
                if (string.IsNullOrEmpty(key))
                {
                    throw new InvalidOperationException("请选择要移除的屏幕组合配置。");
                }
                Data = NormalizeLibrary(Data);
                int index = -1;
                for (int i = 0; i < Data.Profiles.Count; i++)
                {
                    Profile profile = Data.Profiles[i];
                    if (profile != null && string.Equals(profile.Key ?? "", key, StringComparison.Ordinal))
                    {
                        index = i;
                        break;
                    }
                }
                if (index < 0)
                {
                    throw new InvalidOperationException("未找到要移除的屏幕组合配置。");
                }

                Library backup = Demo ? null : Codec.Copy<Library>(Data);
                Data.Profiles.RemoveAt(index);
                if (!Demo)
                {
                    try
                    {
                        State.Save(dataDir, Data);
                    }
                    catch (Exception ex)
                    {
                        if (backup != null)
                        {
                            Data = backup;
                        }
                        throw new InvalidOperationException("保存配置失败：" + ex.Message, ex);
                    }
                }
                Status = "已移除屏幕组合配置，其他组合保持不变。";
            }
            finally
            {
                Leave();
            }
        }

        public async Task RestoreAsync(bool instant = false)
        {
            Enter();
            try
            {
                if (Demo)
                {
                    RestoreDemo();
                    return;
                }

                ReloadAll();
                Layout standard = State.Active(Data, Live);
                if (standard == null)
                {
                    throw new NoStandardException();
                }
                EnsureAutoArrangeOff(Live);
                Plan plan = BuildPlanChecked(standard, Live);
                if (plan.Moves <= 0)
                {
                    ResetSamplerAndResample();
                    Status = "桌面图标已在标准位置，无需恢复。";
                    return;
                }

                Layout original = Codec.Copy<Layout>(Live);
                Layout target = Codec.Copy<Layout>(plan.Target);
                int moves = plan.Moves;

                Layout previousUndo = Data.Undo;
                Data.Undo = Codec.Copy<Layout>(original);
                try
                {
                    State.Save(dataDir, Data);
                }
                catch (Exception ex)
                {
                    Data.Undo = previousUndo;
                    throw new InvalidOperationException("写入撤销备份失败，已取消恢复：" + ex.Message, ex);
                }

                Layout verified = await ApplyAsync(original, target, instant ? 0 : Data.Settings.Motion);
                Live = verified;
                ResetSamplerAndResample();
                Status = "已恢复标准布局，共调整 " + moves.ToString(CultureInfo.InvariantCulture) + " 个图标。";
            }
            finally
            {
                Leave();
            }
        }

        public async Task UndoAsync(bool instant = false)
        {
            Enter();
            try
            {
                if (Demo)
                {
                    UndoDemo();
                    return;
                }

                ReloadAll();
                if (Data.Undo == null)
                {
                    throw new UndoUnavailableException();
                }
                EnsureUndoCombination();
                Layout snapshot = Codec.Copy<Layout>(Data.Undo);
                if (snapshot == null)
                {
                    throw new UndoUnavailableException();
                }
                EnsureAutoArrangeOff(Live);
                Plan plan = BuildPlanChecked(snapshot, Live);
                Layout original = Codec.Copy<Layout>(Live);
                if (plan.Moves > 0)
                {
                    Layout target = Codec.Copy<Layout>(plan.Target);
                    Layout verified = await ApplyAsync(original, target, instant ? 0 : Data.Settings.Motion);
                    Live = verified;
                }

                Layout backupUndo = Data.Undo;
                Data.Undo = null;
                try
                {
                    State.Save(dataDir, Data);
                }
                catch (Exception ex)
                {
                    Data.Undo = backupUndo;
                    throw new InvalidOperationException("桌面已撤销，但保存配置失败：" + ex.Message, ex);
                }
                ResetSamplerAndResample();
                Status = "已恢复到上一次恢复前的桌面布局。";
            }
            finally
            {
                Leave();
            }
        }

        public Task UseHistoryAsync(Layout l) { return AdoptAsync(l, false); }
        internal Task UseCommonAsync(Layout l) { return AdoptAsync(l, true); }

        private async Task AdoptAsync(Layout l, bool useCommon)
        {
            Enter();
            try
            {
                if (l == null)
                {
                    throw new InvalidOperationException("历史布局无效，无法使用。");
                }
                Layout snapshot = Codec.Copy<Layout>(l);
                if (snapshot == null)
                {
                    throw new InvalidOperationException("历史布局无效，无法使用。");
                }

                if (Demo) Data = NormalizeLibrary(Data);
                else ReloadAll();
                if (useCommon)
                {
                    snapshot = State.Active(new Library {Common=snapshot}, Live);
                    if (snapshot == null) throw new InvalidOperationException("无法适配通用布局，请检查显示器连接。");
                }
                if (Demo)
                {
                    UseHistoryDemo(snapshot);
                    return;
                }
                EnsureAutoArrangeOff(Live);
                Plan plan = BuildPlanChecked(snapshot, Live);
                Layout original = Codec.Copy<Layout>(Live);
                int moves = plan.Moves;

                if (moves > 0)
                {
                    Layout target = Codec.Copy<Layout>(plan.Target);
                    Layout previousUndo = Data.Undo;
                    Data.Undo = Codec.Copy<Layout>(original);
                    try
                    {
                        State.Save(dataDir, Data);
                    }
                    catch (Exception ex)
                    {
                        Data.Undo = previousUndo;
                        throw new InvalidOperationException("写入撤销备份失败，已取消使用历史布局：" + ex.Message, ex);
                    }

                    Layout verified = await ApplyAsync(original, target, Data.Settings.Motion);
                    Live = verified;
                }

                // 保留历史快照原有的屏幕数据，不用当前屏幕信息覆盖它。
                AdoptVerifiedLayout(snapshot);
                try
                {
                    State.Save(dataDir, Data);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("历史布局已应用到桌面，但保存标准配置失败：" + ex.Message, ex);
                }

                ResetSamplerAndResample();
                if (moves > 0)
                {
                    Status = "已采用历史布局并设为当前标准。";
                }
                else
                {
                    Status = "当前桌面已符合所选历史布局，已将其设为当前标准。";
                }
            }
            finally
            {
                Leave();
            }
        }

        public void Configure(Options o)
        {
            // Only this dispatcher accesses Data. The worker has two detached layouts and a mode.
            bool duringApply = applying;
            if (!duringApply) Enter();
            try
            {
                if (o == null)
                {
                    throw new InvalidOperationException("设置内容无效。");
                }
                Options next = Codec.Copy<Options>(o);
                if (next == null)
                {
                    throw new InvalidOperationException("设置内容无效。");
                }
                if (next.Poll < 1 || next.Poll > 1440)
                {
                    throw new InvalidOperationException("采样间隔必须在 1 到 1440 分钟之间。");
                }
                if (next.Stable < 0 || next.Stable > 10080)
                {
                    throw new InvalidOperationException("稳定时长必须在 0 到 10080 分钟之间。");
                }
                if (next.Motion < 0 || next.Motion > 6)
                {
                    throw new InvalidOperationException("复原动画选项无效，请选择 0 到 6 之间的选项。");
                }

                string canonical;
                string error;
                uint mods;
                uint vk;
                if (!TryParseHotkey(next.Hotkey, out mods, out vk, out canonical, out error))
                {
                    throw new InvalidOperationException(error);
                }
                next.Hotkey = canonical;

                Data = NormalizeLibrary(Data);
                if (Demo)
                {
                    Data.Settings = next;
                    Status = "设置已更新（演示模式）。";
                    return;
                }

                Options old = Codec.Copy<Options>(Data.Settings);
                if (old == null)
                {
                    old = new Options();
                }

                bool startupChanged = old.Startup != next.Startup;
                if (startupChanged)
                {
                    try
                    {
                        ApplyStartup(next.Startup);
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException("更新开机启动项失败：" + ex.Message, ex);
                    }
                }

                string registeredCanonical;
                string registerError;
                uint registeredHotMods;
                uint registeredHotVk;
                if (!ApplyHotkeyRegistration(next.Hotkey, out registeredCanonical, out registerError, out registeredHotMods, out registeredHotVk))
                {
                    if (startupChanged)
                    {
                        try
                        {
                            ApplyStartup(old.Startup);
                        }
                        catch
                        {
                        }
                    }
                    throw new InvalidOperationException(registerError);
                }

                Data.Settings = next;
                try
                {
                    State.Save(dataDir, Data);
                }
                catch (Exception ex)
                {
                    Data.Settings = old;
                    if (startupChanged)
                    {
                        try
                        {
                            ApplyStartup(old.Startup);
                        }
                        catch
                        {
                        }
                    }
                    try
                    {
                        string rollbackCanonical;
                        string rollbackError;
                        uint rollbackMods;
                        uint rollbackVk;
                        ApplyHotkeyRegistration(old.Hotkey, out rollbackCanonical, out rollbackError, out rollbackMods, out rollbackVk);
                    }
                    catch
                    {
                    }
                    throw new InvalidOperationException("保存设置失败：" + ex.Message, ex);
                }

                bool timingChanged = old.Poll != next.Poll || old.Stable != next.Stable || old.Paused != next.Paused;
                if (timingChanged)
                {
                    if (sampler != null)
                    {
                        sampler.Reset();
                    }
                    StartTimer();
                }
                Status = "设置已保存。";
            }
            finally
            {
                if (!duringApply) Leave();
            }
        }

        public void Exit()
        {
            if (busy)
            {
                exitAfterApply = true;
                Status = "正在完成桌面操作，完成后将退出。";
                NotifyChanged();
                return;
            }
            if (Demo)
            {
                Status = "演示模式：退出操作已忽略。";
                return;
            }

            CleanupRuntime();
            Status = "归位已退出后台。";
            try
            {
                if (Application.Current != null)
                {
                    Application.Current.Dispatcher.BeginInvoke(
                        DispatcherPriority.Send,
                        new Action(delegate
                        {
                            try
                            {
                                if (Application.Current != null)
                                {
                                    Application.Current.Shutdown();
                                }
                            }
                            catch
                            {
                            }
                        }));
                }
            }
            catch
            {
            }
        }

        internal void NotifyChanged()
        {
            Action handler = Changed;
            if (handler == null)
            {
                return;
            }
            try
            {
                handler();
            }
            catch
            {
            }
        }

        internal void ShutdownRuntime()
        {
            CleanupRuntime();
        }

        private void Enter()
        {
            if (busy)
            {
                throw new InvalidOperationException("正在执行其他操作，请稍候再试。");
            }
            busy = true;
        }

        private void Leave()
        {
            busy = false;
            if (exitAfterApply) { exitAfterApply = false; Exit(); }
        }

        private static Library NormalizeLibrary(Library lib)
        {
            if (lib == null)
            {
                lib = new Library();
            }
            if (lib.Settings == null)
            {
                lib.Settings = new Options();
            }
            if (lib.Settings.Hotkey == null)
            {
                lib.Settings.Hotkey = "";
            }
            if (lib.Settings.Motion < 0 || lib.Settings.Motion > 6)
            {
                lib.Settings.Motion = 0;
            }
            if (lib.Profiles == null)
            {
                lib.Profiles = new List<Profile>();
            }
            if (lib.History == null)
            {
                lib.History = new List<Layout>();
            }
            return lib;
        }

        private void ReloadAll()
        {
            Library loaded;
            try
            {
                loaded = State.Load(dataDir);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("读取配置数据失败：" + ex.Message, ex);
            }
            Data = NormalizeLibrary(loaded);
            SyncStartupFromRegistry();

            Layout current;
            try
            {
                current = DesktopShell.Read();
            }
            catch (Exception ex)
            {
                if (sampler != null)
                {
                    sampler.Reset();
                }
                throw new InvalidOperationException("读取桌面图标布局失败：" + ex.Message, ex);
            }
            if (current == null)
            {
                if (sampler != null)
                {
                    sampler.Reset();
                }
                throw new InvalidOperationException("读取桌面图标布局失败：返回数据为空。");
            }
            Live = current;
        }

        private void CaptureAndSaveStandard(bool persist, bool dedicated)
        {
            if (Live == null)
            {
                throw new InvalidOperationException("当前桌面布局无效，无法保存。");
            }
            Layout captured = Codec.Copy<Layout>(Live);
            if (captured == null)
            {
                throw new InvalidOperationException("当前桌面布局无效，无法保存。");
            }

            captured.Utc = DateTime.UtcNow.Ticks;
            Library backup = persist ? Codec.Copy<Library>(Data) : null;
            try
            {
                if (!State.ValidScreens(Live))
                    throw new InvalidOperationException("显示器信息不完整，请刷新后重试。");
                if (dedicated) State.SetActive(Data, Live, captured);
                else Data.Common = captured;
                State.RecordManualHistory(Data, captured, dedicated, captured.Utc);

                if (persist)
                {
                    try
                    {
                        State.Save(dataDir, Data);
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException("保存配置失败：" + ex.Message, ex);
                    }
                }
            }
            catch (InvalidOperationException)
            {
                if (backup != null) Data = backup;
                throw;
            }
            catch (Exception ex)
            {
                if (persist && backup != null)
                {
                    Data = backup;
                }
                throw new InvalidOperationException("保存当前布局失败：" + ex.Message, ex);
            }

            Status = dedicated ? "已为当前屏幕组合单独保存标准布局。" :
                "已保存通用布局。专属布局优先，其他屏幕自动适配。";
        }

        private void AdoptVerifiedLayout(Layout snapshot)
        {
            // A history entry may originate on a different monitor set. Keep its source
            // immutable and remember the verified positions in the current environment.
            Layout standard = Codec.Copy<Layout>(Live);
            standard.Utc = DateTime.UtcNow.Ticks;
            standard.Source = snapshot.Source;
            State.SetActive(Data, Live, standard);
        }

        private static void EnsureAutoArrangeOff(Layout live)
        {
            if (live != null && live.Auto)
            {
                throw new InvalidOperationException("检测到桌面已开启“自动排列图标”，无法恢复图标位置。请右键桌面，选择“查看”，取消勾选“自动排列图标”后重试。");
            }
        }

        private static Plan BuildPlanChecked(Layout saved, Layout live)
        {
            Plan plan;
            try
            {
                plan = Engine.Build(saved, live);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("计算布局方案失败：" + ex.Message, ex);
            }
            if (plan == null)
            {
                throw new InvalidOperationException("计算布局方案失败：未返回有效方案。");
            }
            if (!string.IsNullOrEmpty(plan.Error))
            {
                throw new InvalidOperationException("无法恢复布局：" + AddGridShortageAdvice(plan.Error));
            }
            if (plan.Moves > 0 && plan.Target == null)
            {
                throw new InvalidOperationException("无法恢复布局：方案缺少目标坐标。");
            }
            return plan;
        }

        internal static string AddGridShortageAdvice(string error)
        {
            if (string.IsNullOrEmpty(error))
            {
                return "";
            }
            if (error.IndexOf("网格", StringComparison.Ordinal) >= 0 &&
                error.IndexOf("不足", StringComparison.Ordinal) >= 0 &&
                error.IndexOf("Ctrl", StringComparison.Ordinal) < 0)
            {
                return error + "。请按 Ctrl+向下滚动鼠标滚轮缩小桌面图标后重试。";
            }
            return error;
        }

        private const int PositionTolerance = 2;

        private static bool VerifyApplied(Layout expected, Layout actual)
        {
            if (expected == null || actual == null)
            {
                return false;
            }
            if (expected.Icons == null || expected.Icons.Count == 0)
            {
                return true;
            }
            if (actual.Icons == null)
            {
                return false;
            }
            for (int i = 0; i < expected.Icons.Count; i++)
            {
                IconItem want = expected.Icons[i];
                if (want == null)
                {
                    continue;
                }
                IconItem found = null;
                for (int j = 0; j < actual.Icons.Count; j++)
                {
                    IconItem candidate = actual.Icons[j];
                    if (candidate == null)
                    {
                        continue;
                    }
                    if (!string.IsNullOrEmpty(want.Id))
                    {
                        if (string.Equals(candidate.Id ?? "", want.Id ?? "", StringComparison.Ordinal))
                        {
                            found = candidate;
                            break;
                        }
                    }
                    else if (string.Equals(candidate.Path ?? "", want.Path ?? "", StringComparison.Ordinal) &&
                             string.Equals(candidate.Label ?? "", want.Label ?? "", StringComparison.Ordinal))
                    {
                        found = candidate;
                        break;
                    }
                }
                if (found == null ||
                    Math.Abs((long)found.X - (long)want.X) > PositionTolerance ||
                    Math.Abs((long)found.Y - (long)want.Y) > PositionTolerance)
                {
                    return false;
                }
                if (!string.IsNullOrEmpty(want.Screen) &&
                    !string.Equals(found.Screen ?? "", want.Screen ?? "", StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }

        private static Dictionary<string, Display> IndexScreens(Layout layout)
        {
            Dictionary<string, Display> map = new Dictionary<string, Display>(StringComparer.Ordinal);
            if (layout != null && layout.Screens != null)
            {
                for (int i = 0; i < layout.Screens.Count; i++)
                {
                    Display d = layout.Screens[i];
                    if (d == null)
                    {
                        continue;
                    }
                    string id = d.Id ?? "";
                    if (!map.ContainsKey(id))
                    {
                        map[id] = d;
                    }
                }
            }
            return map;
        }

        // An empty screen has an inferred grid origin. It changes when icons move in or out.
        // Physical geometry, grid spacing and every icon position remain checked independently.
        private static bool SameScreenLayoutAndSize(Layout baseline, Layout current)
        {
            if (baseline == null || current == null)
            {
                return false;
            }
            if (baseline.Size != current.Size || baseline.Auto != current.Auto || baseline.Snap != current.Snap)
            {
                return false;
            }
            Dictionary<string, Display> a = IndexScreens(baseline);
            Dictionary<string, Display> b = IndexScreens(current);
            if (a.Count != b.Count)
            {
                return false;
            }
            foreach (KeyValuePair<string, Display> kv in b)
            {
                Display bd;
                if (!a.TryGetValue(kv.Key, out bd))
                {
                    return false;
                }
                Display cd = kv.Value;
                if (bd.Primary != cd.Primary ||
                    bd.X != cd.X || bd.Y != cd.Y || bd.W != cd.W || bd.H != cd.H ||
                    bd.Dpi != cd.Dpi ||
                    bd.StepX != cd.StepX || bd.StepY != cd.StepY)
                {
                    return false;
                }
            }
            return true;
        }

        private static Dictionary<string, IconItem> IndexIcons(Layout layout)
        {
            Dictionary<string, IconItem> map = new Dictionary<string, IconItem>(StringComparer.Ordinal);
            if (layout != null && layout.Icons != null)
            {
                for (int i = 0; i < layout.Icons.Count; i++)
                {
                    IconItem item = layout.Icons[i];
                    if (item == null)
                    {
                        continue;
                    }
                    string id = item.Id ?? "";
                    if (!map.ContainsKey(id))
                    {
                        map[id] = item;
                    }
                }
            }
            return map;
        }

        private static bool SameIconIdSet(Dictionary<string, IconItem> a, Dictionary<string, IconItem> b)
        {
            if (a == null || b == null || a.Count != b.Count)
            {
                return false;
            }
            foreach (string id in a.Keys)
            {
                if (!b.ContainsKey(id))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool MatchesPosition(IconItem current, IconItem reference)
        {
            if (current == null || reference == null)
            {
                return false;
            }
            if (!string.Equals(current.Screen ?? "", reference.Screen ?? "", StringComparison.Ordinal))
            {
                return false;
            }
            return Math.Abs((long)current.X - (long)reference.X) <= PositionTolerance &&
                   Math.Abs((long)current.Y - (long)reference.Y) <= PositionTolerance;
        }

        private static bool IsSafeToRollback(Layout current, Layout original, Layout target, out string reason)
        {
            reason = "";
            if (current == null || original == null || target == null)
            {
                reason = "布局基准数据不完整";
                return false;
            }
            if (!SameScreenLayoutAndSize(original, current) || !SameScreenLayoutAndSize(target, current))
            {
                reason = "屏幕布局或图标尺寸已发生变化";
                return false;
            }

            Dictionary<string, IconItem> currentIcons = IndexIcons(current);
            Dictionary<string, IconItem> originalIcons = IndexIcons(original);
            Dictionary<string, IconItem> targetIcons = IndexIcons(target);
            if (!SameIconIdSet(currentIcons, originalIcons) || !SameIconIdSet(currentIcons, targetIcons))
            {
                reason = "桌面图标集合已发生变化";
                return false;
            }

            foreach (KeyValuePair<string, IconItem> kv in currentIcons)
            {
                IconItem ci = kv.Value;
                IconItem oi = originalIcons[kv.Key];
                IconItem ti = targetIcons[kv.Key];
                if (!MatchesPosition(ci, oi) && !MatchesPosition(ci, ti))
                {
                    reason = "桌面图标 " + kv.Key + " 处于原布局与目标布局之外的其他位置";
                    return false;
                }
            }
            return true;
        }

        // Keep COM, animation HWNDs, DWM waits and rollback on a dedicated STA.
        // The captured dispatcher resumes the controller after the worker has released its windows.
        internal static Task<T> OnLayoutThread<T>(Func<T> job)
        {
            var completion = new TaskCompletionSource<T>();
            var worker = new Thread(new ThreadStart(delegate
            {
                try { completion.TrySetResult(job()); }
                catch (Exception ex) { completion.TrySetException(ex); }
            }));
            worker.Name = "GuiweiLayout";
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            return completion.Task;
        }

        internal async Task<Layout> ApplyAsync(Layout original, Layout target, int mode)
        {
            applying = true;
            try
            {
                return await OnLayoutThread(delegate { return ApplyWithVerifyAndRollback(original, target, original, mode); });
            }
            finally { applying = false; }
        }

        private static Layout ApplyWithVerifyAndRollback(Layout original, Layout target, Layout rollbackTarget, int mode)
        {
            if (original == null || target == null)
            {
                throw new InvalidOperationException("无法恢复布局：目标或原始布局为空。");
            }

            try
            {
                DesktopShell.ApplyAnimated(original, target, mode);
            }
            catch (Exception ex)
            {
                string rollbackNote = TryRollback(original, target, rollbackTarget != null ? rollbackTarget : original);
                throw new InvalidOperationException("应用布局失败：" + ex.Message + rollbackNote, ex);
            }

            string reason;
            Layout actual = ReadSettled(target, DesktopShell.Read, Thread.Sleep, out reason);
            if (actual != null) return actual;
            Layout late;
            string note = TryRollback(original, target, rollbackTarget ?? original, out late);
            if (late != null) return late;
            throw new InvalidOperationException("恢复后校验失败（" + reason + "）。" + note);
        }

        internal static Layout ReadSettled(Layout target, Func<Layout> read, Action<int> delay, out string reason)
        {
            reason = "桌面图标未全部到达目标位置";
            foreach (int wait in new int[] { 50, 140, 300, 450 })
            {
                delay(wait);
                try
                {
                    Layout actual = read();
                    if (actual == null) continue;
                    if (!SameScreenLayoutAndSize(target, actual))
                    {
                        reason = "显示器或网格参数发生变化";
                        continue;
                    }
                    if (VerifyApplied(target, actual)) return actual;
                    reason = "桌面图标未全部到达目标位置";
                }
                catch (Exception ex) { reason = "重新读取桌面失败：" + ex.Message; }
            }
            return null;
        }

        private static string TryRollback(Layout original, Layout target, Layout originalTarget)
        {
            Layout ignored;
            return TryRollback(original, target, originalTarget, out ignored);
        }

        private static string TryRollback(Layout original, Layout target, Layout originalTarget, out Layout late)
        {
            late = null;
            if (originalTarget == null)
            {
                return " 无法回滚：原始布局数据不可用。";
            }

            Layout before;
            try
            {
                before = DesktopShell.Read();
            }
            catch (Exception ex)
            {
                return " 重新读取桌面失败（" + ex.Message + "），无法确认当前状态，已停止回滚以免覆盖其他操作；已保留备份。";
            }
            if (before == null)
            {
                return " 重新读取桌面失败：返回数据为空，无法确认当前状态，已停止回滚以免覆盖其他操作；已保留备份。";
            }

            // A slow Shell may finish between the last verification read and rollback.
            if (SameScreenLayoutAndSize(target, before) && VerifyApplied(target, before))
            {
                late = before;
                return " 目标位置已确认，未回滚。";
            }
            string unsafeReason;
            if (!IsSafeToRollback(before, original, target, out unsafeReason))
            {
                return " 检测到" + unsafeReason + "，已停止回滚以免覆盖其他操作；已保留备份。";
            }

            try
            {
                DesktopShell.Apply(before, originalTarget);
                Thread.Sleep(150);
                Layout restored = null;
                try
                {
                    restored = DesktopShell.Read();
                }
                catch
                {
                    restored = null;
                }
                if (restored != null && VerifyApplied(originalTarget, restored))
                {
                    return " 已按原始坐标回滚。";
                }
                return " 已尝试按原始坐标回滚，但回滚结果校验未通过，请手动检查桌面图标位置；已保留备份。";
            }
            catch (Exception rollbackEx)
            {
                return " 回滚原始坐标失败：" + rollbackEx.Message + "。请手动检查桌面图标位置；已保留备份。";
            }
        }

        private static void CopyLayoutInto(Layout destination, Layout source)
        {
            if (destination == null || source == null)
            {
                return;
            }
            Layout copy = Codec.Copy<Layout>(source);
            if (copy == null)
            {
                return;
            }
            destination.Utc = copy.Utc;
            destination.Size = copy.Size;
            destination.Auto = copy.Auto;
            destination.Snap = copy.Snap;
            destination.Screens = copy.Screens != null ? copy.Screens : new List<Display>();
            destination.Icons = copy.Icons != null ? copy.Icons : new List<IconItem>();
        }

        private void ApplyDemoVerified(Layout original, Layout target)
        {
            CopyLayoutInto(Live, target);
            Layout actual = Codec.Copy<Layout>(Live);
            if (!VerifyApplied(target, actual))
            {
                CopyLayoutInto(Live, original);
                throw new InvalidOperationException("应用布局后校验失败，已按原始坐标回滚。");
            }
        }

        private void RestoreDemo()
        {
            Data = NormalizeLibrary(Data);
            Layout standard = State.Active(Data, Live);
            if (standard == null)
            {
                throw new InvalidOperationException("当前屏幕组合尚未保存标准布局，请先保存当前布局。");
            }
            EnsureAutoArrangeOff(Live);
            Plan plan = BuildPlanChecked(standard, Live);
            if (plan.Moves <= 0)
            {
                Status = "桌面图标已在标准位置，无需恢复。";
                return;
            }

            Layout original = Codec.Copy<Layout>(Live);
            Layout target = Codec.Copy<Layout>(plan.Target);
            int moves = plan.Moves;
            Data.Undo = Codec.Copy<Layout>(original);
            ApplyDemoVerified(original, target);
            Status = "已恢复标准布局，共调整 " + moves.ToString(CultureInfo.InvariantCulture) + " 个图标。";
        }

        private void EnsureUndoCombination()
        {
            if (State.Key(Data.Undo) != State.Key(Live))
                throw new UndoUnavailableException(true);
        }

        private void UndoDemo()
        {
            Data = NormalizeLibrary(Data);
            if (Data.Undo == null)
            {
                throw new UndoUnavailableException();
            }
            EnsureUndoCombination();
            Layout snapshot = Codec.Copy<Layout>(Data.Undo);
            if (snapshot == null)
            {
                throw new UndoUnavailableException();
            }
            EnsureAutoArrangeOff(Live);
            Plan plan = BuildPlanChecked(snapshot, Live);
            Layout original = Codec.Copy<Layout>(Live);
            if (plan.Moves > 0)
            {
                Layout target = Codec.Copy<Layout>(plan.Target);
                ApplyDemoVerified(original, target);
            }
            Data.Undo = null;
            Status = "已恢复到上一次恢复前的桌面布局。";
        }

        private void UseHistoryDemo(Layout snapshot)
        {
            EnsureAutoArrangeOff(Live);
            Plan plan = BuildPlanChecked(snapshot, Live);
            Layout original = Codec.Copy<Layout>(Live);
            int moves = plan.Moves;
            if (moves > 0)
            {
                Layout target = Codec.Copy<Layout>(plan.Target);
                Data.Undo = Codec.Copy<Layout>(original);
                ApplyDemoVerified(original, target);
            }
            AdoptVerifiedLayout(snapshot);
            if (moves > 0)
            {
                Status = "已采用历史布局并设为当前标准。";
            }
            else
            {
                Status = "当前桌面已符合所选历史布局，已将其设为当前标准。";
            }
        }

        private static string AppendMessage(string current, string addition)
        {
            if (string.IsNullOrEmpty(current))
            {
                return addition ?? "";
            }
            if (string.IsNullOrEmpty(addition))
            {
                return current;
            }
            return current + " " + addition;
        }

        private void BackgroundSampleOnce(Layout known = null)
        {
            if (Demo || oneShot)
            {
                return;
            }
            if (Data == null || Data.Settings == null)
            {
                return;
            }
            if (Data.Settings.Paused)
            {
                if (sampler != null)
                {
                    sampler.Reset();
                }
                return;
            }

            Layout current;
            try
            {
                current = known ?? DesktopShell.Read();
            }
            catch (Exception ex)
            {
                if (sampler != null)
                {
                    sampler.Reset();
                }
                Status = "后台读取桌面失败，已重置采样计时：" + ex.Message;
                return;
            }
            if (current == null)
            {
                if (sampler != null)
                {
                    sampler.Reset();
                }
                Status = "后台读取桌面失败，已重置采样计时。";
                return;
            }

            Live = current;
            bool saved;
            try
            {
                saved = sampler.Observe(Data, current, DateTime.UtcNow.Ticks);
            }
            catch (Exception ex)
            {
                sampler.Reset();
                Status = "后台采样失败，已重置采样计时：" + ex.Message;
                return;
            }

            if (saved)
            {
                try
                {
                    State.Save(dataDir, Data);
                    Status = "已自动记录稳定后的桌面布局历史。";
                }
                catch (Exception ex)
                {
                    sampler.Reset();
                    Status = "后台保存采样历史失败：" + ex.Message;
                    return;
                }
                NotifyChanged();
            }
        }

        private void ResetSamplerAndResample()
        {
            if (Demo || oneShot)
            {
                return;
            }
            if (sampler != null)
            {
                sampler.Reset();
            }
            try
            {
                BackgroundSampleOnce(Live);
            }
            catch
            {
                if (sampler != null)
                {
                    sampler.Reset();
                }
            }
        }

        private void StartTimer()
        {
            if (Demo)
            {
                return;
            }
            if (timer == null)
            {
                timer = new DispatcherTimer(DispatcherPriority.Background, uiDispatcher);
                timer.Tick += OnTimerTick;
            }
            timer.Stop();
            Options options = (Data != null && Data.Settings != null) ? Data.Settings : new Options();
            int poll = options.Poll > 0 ? options.Poll : 10;
            if (poll > 1440)
            {
                poll = 1440;
            }
            timer.Interval = TimeSpan.FromMinutes(poll);
            timer.Start();
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            if (Demo || disposedRuntime || busy)
            {
                return;
            }
            busy = true;
            try
            {
                BackgroundSampleOnce();
            }
            catch
            {
                if (sampler != null)
                {
                    sampler.Reset();
                }
            }
            finally
            {
                busy = false;
            }
        }

        private void HookSystemEvents()
        {
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            try
            {
                SystemEvents.PowerModeChanged += OnPowerModeChanged;
            }
            catch
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                throw;
            }
            systemEventsHooked = true;
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            PostRuntimeReset(true);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                PostRuntimeReset(true);
            }
            else if (e.Mode == PowerModes.Suspend)
            {
                PostRuntimeReset(false);
            }
        }

        private DispatcherTimer displayRefresh;
        private void PostRuntimeReset(bool resampleNow)
        {
            if (Demo || disposedRuntime || uiDispatcher == null)
            {
                return;
            }
            try
            {
                uiDispatcher.BeginInvoke(
                    DispatcherPriority.Background,
                    new Action(delegate
                    {
                        if (Demo || disposedRuntime)
                        {
                            return;
                        }
                        if (sampler != null)
                        {
                            sampler.Reset();
                        }
                        StartTimer();
                        if (displayRefresh != null) displayRefresh.Stop();
                        if (!resampleNow) return;
                        // Coalesce the burst of DPI, resolution and primary-display events.
                        displayRefresh = new DispatcherTimer(DispatcherPriority.Background, uiDispatcher);
                        displayRefresh.Interval = TimeSpan.FromMilliseconds(600);
                        displayRefresh.Tick += delegate(object sender, EventArgs e)
                        {
                            DispatcherTimer pending = (DispatcherTimer)sender;
                            if (busy && !disposedRuntime && pending == displayRefresh) return;
                            pending.Stop();
                            if (disposedRuntime || pending != displayRefresh) return;
                            busy = true;
                            try
                            {
                                if (Data.Settings.Paused) Live = DesktopShell.Read();
                                else BackgroundSampleOnce();
                                NotifyChanged();
                            }
                            catch
                            {
                                if (sampler != null)
                                {
                                    sampler.Reset();
                                }
                            }
                            finally
                            {
                                busy = false;
                            }
                        };
                        displayRefresh.Start();
                    }));
            }
            catch
            {
            }
        }

        private void CleanupRuntime()
        {
            if (displayRefresh != null) displayRefresh.Stop();
            if (disposedRuntime)
            {
                return;
            }
            disposedRuntime = true;

            if (systemEventsHooked)
            {
                try
                {
                    SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                    SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                }
                catch
                {
                }
                systemEventsHooked = false;
            }

            if (timer != null)
            {
                try
                {
                    timer.Stop();
                    timer.Tick -= OnTimerTick;
                }
                catch
                {
                }
                timer = null;
            }

            if (hotkeyHwnd != IntPtr.Zero && hotkeyActive)
            {
                try
                {
                    UnregisterHotKey(hotkeyHwnd, HotkeyId);
                }
                catch
                {
                }
            }
            hotkeyActive = false;
            registeredMods = 0;
            registeredVk = 0;

            if (hotkeySource != null)
            {
                try
                {
                    hotkeySource.RemoveHook(HotkeyWndProc);
                    hotkeySource.Dispose();
                }
                catch
                {
                }
                hotkeySource = null;
                hotkeyHwnd = IntPtr.Zero;
            }
        }

        private static string GetExecutablePath()
        {
            try
            {
                return Process.GetCurrentProcess().MainModule.FileName;
            }
            catch
            {
                try
                {
                    return System.Reflection.Assembly.GetExecutingAssembly().Location;
                }
                catch
                {
                    return "";
                }
            }
        }

        private static string BuildStartupCommand(string exe)
        {
            return "\"" + exe + "\" --background";
        }

        private static bool IsOwnStartupCommand(string value, string exe)
        {
            if (value == null || string.IsNullOrEmpty(exe))
            {
                return false;
            }
            return string.Equals(value.Trim(), BuildStartupCommand(exe), StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryReadRunValue(out bool exists, out string value)
        {
            exists = false;
            value = null;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null)
                    {
                        return true;
                    }
                    object raw = key.GetValue(RunValueName, null);
                    if (raw == null)
                    {
                        return true;
                    }
                    exists = true;
                    value = Convert.ToString(raw, CultureInfo.InvariantCulture);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private void SyncStartupFromRegistry()
        {
            if (Demo || Data == null || Data.Settings == null)
            {
                return;
            }
            string exe = GetExecutablePath();
            if (string.IsNullOrEmpty(exe))
            {
                return;
            }
            bool exists;
            string value;
            if (!TryReadRunValue(out exists, out value))
            {
                return;
            }
            Data.Settings.Startup = exists && IsOwnStartupCommand(value, exe);
        }

        private static void ApplyStartup(bool enabled)
        {
            string exe = GetExecutablePath();
            if (enabled && string.IsNullOrEmpty(exe))
            {
                throw new InvalidOperationException("无法确定程序路径，不能写入开机启动项。");
            }

            bool exists;
            string currentValue;
            if (!TryReadRunValue(out exists, out currentValue))
            {
                throw new InvalidOperationException("无法读取开机启动项「GuiweiDesktop」，不能确认其是否被其他程序占用，已拒绝修改。");
            }
            if (exists)
            {
                if (string.IsNullOrEmpty(exe))
                {
                    throw new InvalidOperationException("无法确定程序路径，不能确认开机启动项「GuiweiDesktop」是否属于本应用，已拒绝修改。");
                }
                if (!IsOwnStartupCommand(currentValue, exe))
                {
                    throw new InvalidOperationException("开机自启项「GuiweiDesktop」已被其他程序占用，不能修改或删除。请先移除该项后重试。");
                }
            }

            if (enabled)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null)
                    {
                        throw new InvalidOperationException("无法打开当前用户的开机启动注册表项。");
                    }
                    key.SetValue(RunValueName, BuildStartupCommand(exe), RegistryValueKind.String);
                }
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
        }

        private void EnsureHotkeySource()
        {
            if (hotkeySource != null && hotkeyHwnd != IntPtr.Zero)
            {
                return;
            }
            HwndSourceParameters parameters = new HwndSourceParameters("GuiweiDesktopHotkeySink");
            parameters.WindowStyle = 0;
            parameters.ExtendedWindowStyle = 0;
            parameters.ParentWindow = new IntPtr(-3);
            parameters.Width = 0;
            parameters.Height = 0;
            try
            {
                hotkeySource = new HwndSource(parameters);
            }
            catch
            {
                HwndSourceParameters fallback = new HwndSourceParameters("GuiweiDesktopHotkeySink");
                fallback.WindowStyle = 0;
                fallback.ExtendedWindowStyle = 0;
                fallback.ParentWindow = IntPtr.Zero;
                fallback.Width = 0;
                fallback.Height = 0;
                hotkeySource = new HwndSource(fallback);
            }
            hotkeySource.AddHook(HotkeyWndProc);
            hotkeyHwnd = hotkeySource.Handle;
            if (hotkeyHwnd == IntPtr.Zero)
            {
                throw new InvalidOperationException("无法创建热键消息窗口。");
            }
        }

        private bool ApplyHotkeyRegistration(string text, out string canonical, out string error, out uint mods, out uint vk)
        {
            if (!TryParseHotkey(text, out mods, out vk, out canonical, out error))
            {
                return false;
            }
            if (Demo)
            {
                return true;
            }
            if (hotkeyHwnd == IntPtr.Zero)
            {
                try
                {
                    EnsureHotkeySource();
                }
                catch (Exception ex)
                {
                    error = "无法初始化全局热键监听：" + ex.Message;
                    return false;
                }
            }

            bool hadOld = hotkeyActive;
            uint oldMods = registeredMods;
            uint oldVk = registeredVk;

            if (canonical.Length == 0)
            {
                if (hadOld)
                {
                    UnregisterHotKey(hotkeyHwnd, HotkeyId);
                    hotkeyActive = false;
                    registeredMods = 0;
                    registeredVk = 0;
                }
                return true;
            }

            if (hadOld && oldMods == mods && oldVk == vk)
            {
                return true;
            }

            if (hadOld)
            {
                UnregisterHotKey(hotkeyHwnd, HotkeyId);
                hotkeyActive = false;
            }

            bool ok;
            try
            {
                ok = RegisterHotKey(hotkeyHwnd, HotkeyId, mods | ModNoRepeat, vk);
            }
            catch
            {
                ok = false;
            }
            if (!ok)
            {
                int code = 0;
                try
                {
                    code = Marshal.GetLastWin32Error();
                }
                catch
                {
                    code = 0;
                }
                if (hadOld)
                {
                    try
                    {
                        if (RegisterHotKey(hotkeyHwnd, HotkeyId, oldMods | ModNoRepeat, oldVk))
                        {
                            hotkeyActive = true;
                            registeredMods = oldMods;
                            registeredVk = oldVk;
                        }
                    }
                    catch
                    {
                    }
                }
                error = "热键 " + canonical + " 注册失败，可能已被其他程序占用。请更换组合键或清空热键。";
                if (code != 0)
                {
                    error += "（错误码 " + code.ToString(CultureInfo.InvariantCulture) + "）";
                }
                return false;
            }

            hotkeyActive = true;
            registeredMods = mods;
            registeredVk = vk;
            return true;
        }

        private IntPtr HotkeyWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
            {
                handled = true;
                long now = DateTime.UtcNow.Ticks;
                if (now - lastHotkeyTicks < TimeSpan.TicksPerMillisecond * 300)
                {
                    return IntPtr.Zero;
                }
                lastHotkeyTicks = now;
                try
                {
                    if (uiDispatcher != null)
                    {
                        uiDispatcher.BeginInvoke(DispatcherPriority.Input, new Action(OnHotkeyTriggered));
                    }
                }
                catch
                {
                }
            }
            return IntPtr.Zero;
        }

        private void OnHotkeyTriggered()
        {
            if (Demo || disposedRuntime)
            {
                return;
            }
            Action handler = HotkeyPressed;
            if (handler == null)
            {
                return;
            }
            try
            {
                handler();
            }
            catch (Exception ex)
            {
                Status = "热键操作失败：" + ex.Message;
            }
        }

        internal static bool TryParseHotkey(string text, out uint mods, out uint vk, out string canonical, out string error)
        {
            mods = 0;
            vk = 0;
            canonical = "";
            error = "";

            string s = text == null ? "" : text.Trim();
            if (s.Length == 0)
            {
                return true;
            }

            string[] parts = s.Split(new char[] { '+' });
            bool ctrl = false;
            bool alt = false;
            bool shift = false;
            bool win = false;
            bool hasKey = false;
            uint keyVk = 0;
            string keyName = "";

            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                if (token.Length == 0)
                {
                    error = "热键格式无效，请使用例如 Ctrl+Alt+Shift+D 的格式。";
                    return false;
                }
                string lower = token.ToLowerInvariant();
                if (lower == "ctrl" || lower == "control")
                {
                    ctrl = true;
                    continue;
                }
                if (lower == "alt")
                {
                    alt = true;
                    continue;
                }
                if (lower == "shift")
                {
                    shift = true;
                    continue;
                }
                if (lower == "win" || lower == "windows" || lower == "super")
                {
                    win = true;
                    continue;
                }
                if (hasKey)
                {
                    error = "热键只能包含一个主按键，请使用例如 Ctrl+Alt+Shift+D 的格式。";
                    return false;
                }
                if (!TryParseHotkeyKey(token, out keyVk, out keyName))
                {
                    error = "不支持的热键按键：" + token + "。请使用例如 Ctrl+Alt+Shift+D 的格式。";
                    return false;
                }
                hasKey = true;
            }

            if (!hasKey)
            {
                error = "热键缺少主按键，请使用例如 Ctrl+Alt+Shift+D 的格式。";
                return false;
            }

            if (ctrl)
            {
                mods |= ModControl;
            }
            if (alt)
            {
                mods |= ModAlt;
            }
            if (shift)
            {
                mods |= ModShift;
            }
            if (win)
            {
                mods |= ModWin;
            }
            vk = keyVk;

            StringBuilder sb = new StringBuilder();
            if (ctrl)
            {
                sb.Append("Ctrl+");
            }
            if (alt)
            {
                sb.Append("Alt+");
            }
            if (shift)
            {
                sb.Append("Shift+");
            }
            if (win)
            {
                sb.Append("Win+");
            }
            sb.Append(keyName);
            canonical = sb.ToString();
            return true;
        }

        private static bool TryParseHotkeyKey(string token, out uint vk, out string name)
        {
            vk = 0;
            name = "";
            string upper = token.ToUpperInvariant();
            if (upper.Length == 1)
            {
                char c = upper[0];
                if (c >= 'A' && c <= 'Z')
                {
                    vk = (uint)(0x41 + (c - 'A'));
                    name = c.ToString();
                    return true;
                }
                if (c >= '0' && c <= '9')
                {
                    vk = (uint)(0x30 + (c - '0'));
                    name = c.ToString();
                    return true;
                }
            }
            if (upper.Length >= 2 && upper[0] == 'F')
            {
                int number;
                if (int.TryParse(upper.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
                    number >= 1 && number <= 24)
                {
                    vk = (uint)(0x70 + number - 1);
                    name = "F" + number.ToString(CultureInfo.InvariantCulture);
                    return true;
                }
            }

            switch (upper)
            {
                case "SPACE":
                    vk = 0x20;
                    name = "Space";
                    return true;
                case "TAB":
                    vk = 0x09;
                    name = "Tab";
                    return true;
                case "ENTER":
                case "RETURN":
                    vk = 0x0D;
                    name = "Enter";
                    return true;
                case "ESC":
                case "ESCAPE":
                    vk = 0x1B;
                    name = "Esc";
                    return true;
                case "BACKSPACE":
                case "BACK":
                    vk = 0x08;
                    name = "Backspace";
                    return true;
                case "INSERT":
                case "INS":
                    vk = 0x2D;
                    name = "Insert";
                    return true;
                case "DELETE":
                case "DEL":
                    vk = 0x2E;
                    name = "Delete";
                    return true;
                case "HOME":
                    vk = 0x24;
                    name = "Home";
                    return true;
                case "END":
                    vk = 0x23;
                    name = "End";
                    return true;
                case "PAGEUP":
                case "PGUP":
                    vk = 0x21;
                    name = "PageUp";
                    return true;
                case "PAGEDOWN":
                case "PGDN":
                    vk = 0x22;
                    name = "PageDown";
                    return true;
                case "UP":
                    vk = 0x26;
                    name = "Up";
                    return true;
                case "DOWN":
                    vk = 0x28;
                    name = "Down";
                    return true;
                case "LEFT":
                    vk = 0x25;
                    name = "Left";
                    return true;
                case "RIGHT":
                    vk = 0x27;
                    name = "Right";
                    return true;
                case "PRINTSCREEN":
                case "PRTSC":
                    vk = 0x2C;
                    name = "PrintScreen";
                    return true;
                case "PAUSE":
                    vk = 0x13;
                    name = "Pause";
                    return true;
            }
            return false;
        }
    }

    internal sealed class InstanceNames
    {
        public string MutexName;
        public string SettingsEvent;
        public string BackgroundEvent;
        public string SmartEvent;
        public string ExitEvent;

        public static InstanceNames Create()
        {
            string sid = "";
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    if (identity != null && identity.User != null)
                    {
                        sid = identity.User.Value;
                    }
                }
            }
            catch
            {
                sid = "";
            }
            if (string.IsNullOrEmpty(sid))
            {
                try
                {
                    sid = Environment.UserDomainName + "_" + Environment.UserName;
                }
                catch
                {
                    sid = "user";
                }
            }

            int sessionId = 0;
            try
            {
                sessionId = Process.GetCurrentProcess().SessionId;
            }
            catch
            {
                sessionId = 0;
            }

            string prefix = "Local\\GuiweiDesktop_" +
                            sessionId.ToString(CultureInfo.InvariantCulture) + "_" +
                            SanitizeName(sid);
            InstanceNames names = new InstanceNames();
            names.MutexName = prefix + "_Mutex";
            names.SettingsEvent = prefix + "_Settings";
            names.BackgroundEvent = prefix + "_Background";
            names.SmartEvent = prefix + "_Smart";
            names.ExitEvent = prefix + "_Exit";
            return names;
        }

        private static string SanitizeName(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "user";
            }
            StringBuilder sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if ((c >= 'a' && c <= 'z') ||
                    (c >= 'A' && c <= 'Z') ||
                    (c >= '0' && c <= '9') ||
                    c == '-' || c == '_')
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('_');
                }
            }
            return sb.ToString();
        }
    }

    internal sealed class AppHost : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private readonly Application app;
        private readonly Controller controller;
        private readonly Dispatcher dispatcher;
        private readonly EventWaitHandle settingsEvent;
        private readonly EventWaitHandle backgroundEvent;
        private readonly EventWaitHandle smartEvent;
        private readonly EventWaitHandle exitEvent;
        private readonly ManualResetEvent stopEvent;
        private Thread listenerThread;
        private RestoreChannel commands;
        private MainWindow window;
        private bool smartRunning;
        private bool disposed;
        private volatile bool exitRequested;

        public AppHost(
            Application app,
            Controller controller,
            EventWaitHandle settingsEvent,
            EventWaitHandle backgroundEvent,
            EventWaitHandle smartEvent,
            EventWaitHandle exitEvent)
        {
            this.app = app;
            this.controller = controller;
            this.dispatcher = app.Dispatcher;
            this.settingsEvent = settingsEvent;
            this.backgroundEvent = backgroundEvent;
            this.smartEvent = smartEvent;
            this.exitEvent = exitEvent;
            stopEvent = new ManualResetEvent(false);
            controller.HotkeyPressed += HandleHotkey;
        }

        public void Start()
        {
            listenerThread = new Thread(ListenLoop);
            listenerThread.IsBackground = true;
            listenerThread.Name = "GuiweiInstanceListener";
            listenerThread.Start();
            try
            {
                commands = new RestoreChannel(InstanceNames.Create().MutexName, dispatcher,
                    command => RestoreCommand.Execute(controller, command, exitRequested || disposed));
            }
            catch (Exception ex) { controller.Status = "命令行暂不可用：" + ex.Message; }
        }

        public void QueueOpenSettings(bool refresh)
        {
            Post(DispatcherPriority.ApplicationIdle, true, delegate { SafeOpenSettings(refresh); });
        }

        public void QueueBackgroundOnly()
        {
            Post(DispatcherPriority.ApplicationIdle, false, delegate { HandleBackgroundSignal(); });
        }

        public void QueueSmart()
        {
            Post(DispatcherPriority.ApplicationIdle, false, HandleSmart);
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            exitRequested = true;
            if (commands != null) commands.Dispose();
            try
            {
                controller.HotkeyPressed -= HandleHotkey;
            }
            catch
            {
            }
            try
            {
                stopEvent.Set();
            }
            catch
            {
            }
            if (listenerThread != null)
            {
                try
                {
                    if (listenerThread.IsAlive)
                    {
                        listenerThread.Join(1500);
                    }
                }
                catch
                {
                }
            }
            try
            {
                stopEvent.Dispose();
            }
            catch
            {
            }
            try
            {
                controller.ShutdownRuntime();
            }
            catch
            {
            }
            try
            {
                if (window != null)
                {
                    window.Close();
                }
            }
            catch
            {
            }
        }

        private void ListenLoop()
        {
            WaitHandle[] handles = new WaitHandle[]
            {
                exitEvent, settingsEvent, backgroundEvent, smartEvent, stopEvent
            };
            while (!disposed)
            {
                int index;
                try
                {
                    index = WaitHandle.WaitAny(handles);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (ThreadInterruptedException)
                {
                    break;
                }
                if (index == WaitHandle.WaitTimeout)
                {
                    continue;
                }
                if (index == 0)
                {
                    exitRequested = true;
                    PostExit();
                    break;
                }
                if (index == 1)
                {
                    Post(DispatcherPriority.Normal, true, delegate { SafeOpenSettings(true); });
                }
                else if (index == 2)
                {
                    Post(DispatcherPriority.Background, false, delegate { HandleBackgroundSignal(); });
                }
                else if (index == 3)
                {
                    Post(DispatcherPriority.Normal, false, HandleSmart);
                }
                else
                {
                    break;
                }
            }
        }

        private void Post(DispatcherPriority priority, bool isSettings, Action action)
        {
            try
            {
                dispatcher.BeginInvoke(
                    priority,
                    new Action(delegate
                    {
                        if (exitRequested || disposed)
                        {
                            return;
                        }
                        try
                        {
                            action();
                        }
                        catch (Exception ex)
                        {
                            if (isSettings)
                            {
                                ShowError(ex.Message);
                            }
                            else
                            {
                                try
                                {
                                    controller.Status = "操作失败：" + ex.Message;
                                    controller.NotifyChanged();
                                }
                                catch
                                {
                                }
                            }
                        }
                    }));
            }
            catch
            {
            }
        }

        private void PostExit()
        {
            try
            {
                dispatcher.BeginInvoke(
                    DispatcherPriority.Send,
                    new Action(delegate
                    {
                        try
                        {
                            controller.Exit();
                        }
                        catch
                        {
                        }
                    }));
            }
            catch
            {
            }
        }

        private void HandleBackgroundSignal()
        {
            // 已在后台常驻，无需再次显示或移动任何图标。
        }

        private void SafeOpenSettings(bool refresh)
        {
            try
            {
                OpenSettings(refresh);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void HandleHotkey()
        {
            if (exitRequested || disposed)
            {
                return;
            }
            SafeOpenSettings(true);
        }

        private void OpenSettings(bool refresh)
        {
            if (exitRequested)
            {
                return;
            }
            Exception refreshError = null;
            if (refresh && !controller.IsBusy)
            {
                try
                {
                    controller.Refresh();
                }
                catch (Exception ex)
                {
                    refreshError = ex;
                }
            }

            MainWindow w = window;
            if (w == null)
            {
                w = new MainWindow(controller);
                window = w;
                w.Closed += delegate
                {
                    if (object.ReferenceEquals(window, w))
                    {
                        window = null;
                    }
                };
                w.Show();
            }
            else
            {
                try
                {
                    w.RefreshData();
                }
                catch
                {
                }
            }
            ActivateWindow(w);
            if (refreshError != null)
            {
                ShowError(refreshError.Message);
            }
        }

        private static void ActivateWindow(Window w)
        {
            if (w == null)
            {
                return;
            }
            try
            {
                if (w.WindowState == WindowState.Minimized)
                {
                    w.WindowState = WindowState.Normal;
                }
                if (!w.IsVisible)
                {
                    w.Show();
                }
                w.Activate();
                IntPtr handle = new WindowInteropHelper(w).Handle;
                if (handle != IntPtr.Zero)
                {
                    SetForegroundWindow(handle);
                }
                w.Focus();
            }
            catch
            {
            }
        }

        private async void HandleSmart()
        {
            if (exitRequested || smartRunning)
            {
                return;
            }
            smartRunning = true;
            bool openSettings = false;
            bool restored = false;
            string errorMessage = null;
            try
            {
                if (controller.IsBusy)
                {
                    return;
                }
                try
                {
                    controller.Refresh();
                    if (controller.Live == null)
                    {
                        throw new InvalidOperationException("读取桌面图标布局失败。");
                    }
                    Layout standard = State.Active(controller.Data, controller.Live);
                    if (standard == null)
                    {
                        openSettings = true;
                    }
                    else
                    {
                        Plan plan;
                        try
                        {
                            plan = Engine.Build(standard, controller.Live);
                        }
                        catch (Exception ex)
                        {
                            throw new InvalidOperationException("计算恢复方案失败：" + ex.Message, ex);
                        }
                        if (plan == null)
                        {
                            throw new InvalidOperationException("计算恢复方案失败：未返回有效方案。");
                        }
                        if (!string.IsNullOrEmpty(plan.Error))
                        {
                            errorMessage = "无法自动恢复：" + Controller.AddGridShortageAdvice(plan.Error);
                        }
                        else if (plan.Moves == 0)
                        {
                            openSettings = true;
                        }
                        else
                        {
                            await controller.RestoreAsync();
                            restored = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    errorMessage = ex.Message;
                }

                if (restored)
                {
                    controller.NotifyChanged();
                }
                if (openSettings && errorMessage == null)
                {
                    OpenSettings(false);
                }
                if (errorMessage != null)
                {
                    ShowError(errorMessage);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                smartRunning = false;
            }
        }

        private void ShowError(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                message = "操作失败。";
            }
            try
            {
                Window owner = window;
                if (owner != null && owner.IsVisible)
                {
                    MessageBox.Show(owner, message, "归位", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    MessageBox.Show(message, "归位", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch
            {
            }
        }
    }

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == MotionGuard.Switch) return MotionGuard.Watch(args);
            bool background = HasArgument(args, "--background");
            bool settings = HasArgument(args, "--settings");
            bool exit = HasArgument(args, "--exit");
            InstanceNames names = InstanceNames.Create();

            LayoutCommand command;
            if (RestoreCommand.Parse(args, out command))
                return RestoreCommand.Run(names.MutexName, command);
            if (args != null && args.Length != 0 && (args.Length != 1 || !(exit || settings || background))) return 2;
            if (exit)
            {
                HandleExitRequest(names);
                return 0;
            }

            Mutex mutex = null;
            bool createdNew = false;
            try
            {
                mutex = new Mutex(true, names.MutexName, out createdNew);
            }
            catch (Exception ex)
            {
                if (!background)
                {
                    ShowFatal("归位启动失败：" + ex.Message);
                }
                return 1;
            }

            if (!createdNew)
            {
                string targetEvent = settings
                    ? names.SettingsEvent
                    : (background ? names.BackgroundEvent : names.SmartEvent);
                TrySignalExisting(targetEvent);
                if (mutex != null)
                {
                    try
                    {
                        mutex.Dispose();
                    }
                    catch
                    {
                    }
                }
                return 0;
            }

            EventWaitHandle settingsEvent = null;
            EventWaitHandle backgroundEvent = null;
            EventWaitHandle smartEvent = null;
            EventWaitHandle exitEvent = null;
            AppHost host = null;
            Controller controller = null;
            int exitCode = 0;
            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
                {
                    e.Handled = true;
                    try
                    {
                        if (controller != null)
                        {
                            controller.Status = "发生错误：" + e.Exception.Message;
                            controller.NotifyChanged();
                        }
                    }
                    catch
                    {
                    }
                    if (!background)
                    {
                        try
                        {
                            MessageBox.Show("归位发生错误：" + e.Exception.Message, "归位", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                        catch
                        {
                        }
                    }
                };

                settingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, names.SettingsEvent);
                backgroundEvent = new EventWaitHandle(false, EventResetMode.AutoReset, names.BackgroundEvent);
                smartEvent = new EventWaitHandle(false, EventResetMode.AutoReset, names.SmartEvent);
                exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, names.ExitEvent);

                try
                {
                    controller = new Controller();
                }
                catch (Exception ex)
                {
                    if (!background)
                    {
                        ShowFatal(ex.Message);
                    }
                    return 1;
                }

                host = new AppHost(app, controller, settingsEvent, backgroundEvent, smartEvent, exitEvent);
                host.Start();
                if (settings)
                {
                    host.QueueOpenSettings(true);
                }
                else if (background)
                {
                    host.QueueBackgroundOnly();
                }
                else
                {
                    host.QueueSmart();
                }
                exitCode = app.Run();
            }
            catch (Exception ex)
            {
                if (!background)
                {
                    ShowFatal("归位运行出错：" + ex.Message);
                }
                exitCode = 1;
            }
            finally
            {
                if (host != null)
                {
                    try
                    {
                        host.Dispose();
                    }
                    catch
                    {
                    }
                }
                if (controller != null)
                {
                    try
                    {
                        controller.ShutdownRuntime();
                    }
                    catch
                    {
                    }
                }
                if (settingsEvent != null)
                {
                    try { settingsEvent.Dispose(); } catch { }
                }
                if (backgroundEvent != null)
                {
                    try { backgroundEvent.Dispose(); } catch { }
                }
                if (smartEvent != null)
                {
                    try { smartEvent.Dispose(); } catch { }
                }
                if (exitEvent != null)
                {
                    try { exitEvent.Dispose(); } catch { }
                }
                if (mutex != null)
                {
                    try
                    {
                        mutex.ReleaseMutex();
                    }
                    catch
                    {
                    }
                    try
                    {
                        mutex.Dispose();
                    }
                    catch
                    {
                    }
                }
            }
            return exitCode;
        }

        private static bool HasArgument(string[] args, string name)
        {
            if (args == null)
            {
                return false;
            }
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TrySignalExisting(string eventName)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                try
                {
                    using (EventWaitHandle wait = EventWaitHandle.OpenExisting(eventName))
                    {
                        wait.Set();
                        return true;
                    }
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                    Thread.Sleep(50);
                }
                catch (UnauthorizedAccessException)
                {
                    return false;
                }
            }
            return false;
        }

        private static void HandleExitRequest(InstanceNames names)
        {
            Mutex existing = null;
            try
            {
                existing = Mutex.OpenExisting(names.MutexName);
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return;
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }

            try
            {
                bool signaled = false;
                for (int attempt = 0; attempt < 60 && !signaled; attempt++)
                {
                    try
                    {
                        using (EventWaitHandle wait = EventWaitHandle.OpenExisting(names.ExitEvent))
                        {
                            wait.Set();
                            signaled = true;
                        }
                    }
                    catch (WaitHandleCannotBeOpenedException)
                    {
                        Thread.Sleep(50);
                    }
                    catch (UnauthorizedAccessException)
                    {
                        break;
                    }
                }
                if (signaled)
                {
                    try
                    {
                        if (existing.WaitOne(10000))
                        {
                            existing.ReleaseMutex();
                        }
                    }
                    catch (AbandonedMutexException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
            }
            finally
            {
                try
                {
                    existing.Dispose();
                }
                catch
                {
                }
            }
        }

        private static void ShowFatal(string message)
        {
            try
            {
                MessageBox.Show(message, "归位", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch
            {
            }
        }
    }
}
