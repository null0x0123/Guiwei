using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Guiwei
{
    /// <summary>
    /// 核心流程测试：仅使用演示模式 Controller 与 Preview 数据，离屏渲染安装/卸载窗口 Content。
    /// 不访问真实桌面，不执行安装/卸载，不启动产品程序，不写注册表。
    /// </summary>
    public class FlowTests
    {
        private static int assertions = 0;
        private static int cases = 0;
        private static string outputDir = "";

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if (args == null || args.Length < 1 || args[0] == null || args[0].Trim().Length == 0)
                {
                    Console.Error.WriteLine("用法: FlowTests <输出目录>");
                    return 2;
                }
                outputDir = Path.GetFullPath(args[0].Trim());
                Directory.CreateDirectory(outputDir);

                RunCase("基础演示样本完整性", TestSampleIntegrity);
                RunCase("空库只保存一次，跨屏复原、容量保护和专属覆盖", TestOneStandard);
                RunCase("命令注册、冲突、改名、停用、回滚与卸载", TestCommandFiles);
                RunCase("命令参数、当前用户通道与窗口输入", TestCommands);
                RunCase("深浅主题标题栏按钮反馈", TestCaptionStates);
                RunCase("断开外接屏单独保存后重连，校准空屏并跨屏恢复和撤销", TestReconnect);
                RunCase("还原使用专属布局且撤销可回退", TestRestoreAndUndo);
                RunCase("已符合标准时还原不覆盖撤销与标准", TestRestoreNoopKeepsState);
                RunCase("保存专属不覆盖通用与其它专属", TestSaveDedicated);
                RunCase("保存新组合不覆盖旧标准", TestSaveNewCombination);
                RunCase("手动保存每次立即记入历史并区分来源", TestManualSaveHistoryAlways);
                RunCase("选择历史更新当前生效标准并保留其它布局", TestUseHistoryCurrentProfile);
                RunCase("选择历史时为新组合单独保存", TestAdoptNewCombination);
                RunCase("删除专属后回到通用且可撤销", TestRemoveProfileFallback);
                RunCase("设置开关与非法输入校验", TestConfigureSwitches);
                RunCase("设置页复原动画与历史列表展示", TestSettingsMotionAndHistoryUi);
                RunCase("外观与强调色设置持久化、对比度与即时生效", TestAppearanceAndAccentUi);
                RunCase("概览预览默认聚焦单屏、屏幕切换与放大窗口", TestOverviewPreviewFocusAndSwitch);
                RunCase("自动排列开关阻止还原且不改状态", TestAutoArrangeGuard);
                RunCase("安装卸载窗口离屏渲染", TestSetupWindowsRender);
                RunCase("安装页无勾选框且路径可编辑", TestInstallPagePathControls);

                Console.WriteLine("FLOW TESTS PASSED: cases=" + cases.ToString(CultureInfo.InvariantCulture) +
                    ", assertions=" + assertions.ToString(CultureInfo.InvariantCulture) +
                    ", output=" + outputDir);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("TEST FAILURE: " + ex.ToString());
                return 1;
            }
        }

        private static void RunCase(string name, Action test)
        {
            if (test == null)
            {
                throw new ArgumentNullException("test");
            }
            int before = assertions;
            test();
            cases++;
            Console.WriteLine("[PASS] " + name + " (+" + (assertions - before).ToString(CultureInfo.InvariantCulture) + ")");
        }

        private static void Check(bool condition, string message)
        {
            assertions++;
            if (!condition)
            {
                throw new Exception("断言失败: " + (message == null ? "" : message));
            }
        }

        private static void CheckEqual(string expected, string actual, string label)
        {
            Check(string.Equals(expected, actual, StringComparison.Ordinal),
                label + " 期望=" + (expected ?? "<null>") + " 实际=" + (actual ?? "<null>"));
        }

        private static void CheckEqualBool(bool expected, bool actual, string label)
        {
            Check(expected == actual, label + " 期望=" + expected.ToString() + " 实际=" + actual.ToString());
        }

        private static void CheckEqualInt(int expected, int actual, string label)
        {
            Check(expected == actual, label + " 期望=" + expected.ToString(CultureInfo.InvariantCulture) +
                " 实际=" + actual.ToString(CultureInfo.InvariantCulture));
        }

        private static void CheckContains(string text, string part, string label)
        {
            string value = text == null ? "" : text;
            Check(value.IndexOf(part, StringComparison.Ordinal) >= 0,
                label + " 应包含「" + part + "」，实际=" + value);
        }

        private static T ExpectThrows<T>(Action action, string label) where T : Exception
        {
            Check(action != null, label + " 的待测操作不能为空");
            try
            {
                action();
            }
            catch (T ex)
            {
                assertions++;
                return ex;
            }
            catch (Exception ex)
            {
                throw new Exception("断言失败: " + label + " 期望抛出 " + typeof(T).FullName +
                    "，实际抛出 " + ex.GetType().FullName + ": " + ex.Message, ex);
            }
            throw new Exception("断言失败: " + label + " 期望抛出 " + typeof(T).FullName + "，但未抛出异常");
        }

        private static string Fp(Layout layout)
        {
            if (layout == null)
            {
                throw new Exception("断言辅助失败: 布局为空，无法计算指纹");
            }
            return State.Fingerprint(layout);
        }

        private static Profile FindProfile(Library lib, string key)
        {
            if (lib == null || lib.Profiles == null)
            {
                return null;
            }
            for (int i = 0; i < lib.Profiles.Count; i++)
            {
                Profile p = lib.Profiles[i];
                if (p != null && string.Equals(p.Key ?? "", key ?? "", StringComparison.Ordinal))
                {
                    return p;
                }
            }
            return null;
        }

        private static Profile ProfileAt(Library lib, int index)
        {
            if (lib == null || lib.Profiles == null || index < 0 || index >= lib.Profiles.Count)
            {
                throw new Exception("断言辅助失败: 找不到索引 " + index.ToString(CultureInfo.InvariantCulture) + " 的专属配置");
            }
            Profile p = lib.Profiles[index];
            if (p == null)
            {
                throw new Exception("断言辅助失败: 索引 " + index.ToString(CultureInfo.InvariantCulture) + " 的专属配置为空");
            }
            return p;
        }

        private static void TestSampleIntegrity()
        {
            Layout demo = Preview.Demo();
            Library sample = Preview.Sample();

            Check(demo != null, "Preview.Demo() 不能为空");
            Check(sample != null, "Preview.Sample() 不能为空");
            Check(demo.Screens != null && demo.Screens.Count == 1, "演示布局应只有 1 块屏幕");
            Check(demo.Icons != null && demo.Icons.Count == 72, "演示布局应有 72 个图标");
            CheckEqual("DEMO-MAIN", demo.Screens[0].Id, "演示主屏 Id");

            Check(sample.Settings != null, "样本设置不能为空");
            CheckEqualBool(true, sample.Settings.Startup, "样本默认开机启动开关");
            CheckEqualBool(false, sample.Settings.Paused, "样本默认暂停开关");
            CheckEqualInt(10, sample.Settings.Poll, "样本默认采样间隔");
            CheckEqualInt(60, sample.Settings.Stable, "样本默认稳定时长");
            CheckEqual("Ctrl+Alt+Shift+D", sample.Settings.Hotkey, "样本默认热键");
            CheckEqualInt(1, sample.Settings.Motion, "样本默认轻盈滑行");

            Check(sample.Common != null, "样本通用布局不能为空");
            Check(sample.Profiles != null && sample.Profiles.Count == 2, "样本应有 2 个专属方案");
            Check(sample.History != null && sample.History.Count == 5, "样本应有 5 条历史");
            CheckEqual("自动", State.HistorySourceLabel(sample.History[0].Source), "旧历史无来源标识应显示为自动");
            Check(sample.Undo != null, "样本撤销快照不能为空");

            string demoKey = State.Key(demo);
            Profile dedicated = ProfileAt(sample, 0);
            Profile dual = ProfileAt(sample, 1);
            CheckEqual(demoKey, dedicated.Key, "首个专属方案应对应演示主屏键");
            CheckEqual("演示主屏方案", dedicated.Title, "首个专属方案标题");
            Check(string.Equals(dedicated.Key, State.Key(dedicated.Saved), StringComparison.Ordinal),
                "专属方案键应与其保存布局的屏幕键一致");
            Check(string.Equals(dual.Key, State.Key(dual.Saved), StringComparison.Ordinal),
                "双屏专属方案键应与其保存布局的屏幕键一致");
            Check(!string.Equals(dedicated.Key, dual.Key, StringComparison.Ordinal), "两个专属方案键应不同");

            string demoFp = Fp(demo);
            string commonFp = Fp(sample.Common);
            string dedicatedFp = Fp(dedicated.Saved);
            string dualFp = Fp(dual.Saved);
            string undoFp = Fp(sample.Undo);
            Check(!string.Equals(demoFp, commonFp, StringComparison.Ordinal), "演示布局指纹应与通用布局不同");
            Check(!string.Equals(demoFp, dedicatedFp, StringComparison.Ordinal), "演示布局指纹应与专属布局不同");
            Check(!string.Equals(commonFp, dedicatedFp, StringComparison.Ordinal), "通用布局指纹应与专属布局不同");
            Check(!string.Equals(undoFp, demoFp, StringComparison.Ordinal), "样本撤销快照应与演示布局不同");

            Layout active = State.Active(sample, demo);
            Check(active != null, "当前演示屏幕组合应有生效标准");
            CheckEqual(dedicatedFp, Fp(active), "演示屏幕组合应优先匹配专属布局而不是通用布局");

            Layout unknown = sample.History[4];
            Check(FindProfile(sample, State.Key(unknown)) == null, "笔记本历史布局不应有专属方案");
            Layout activeCommon = State.Active(sample, unknown);
            Check(activeCommon != null && activeCommon.Icons.Count==sample.Common.Icons.Count, "新组合自动使用通用布局");
        }

        private static void TestCaptionStates()
        {
            // Check effective template values off screen without moving the user's cursor.
            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Public;
            var hover = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey",flags).GetValue(null);
            var pressed = (DependencyPropertyKey)typeof(ButtonBase).GetField("IsPressedPropertyKey",flags).GetValue(null);
            foreach (bool dark in new[]{false,true})
            {
                var window = new Window { ResizeMode = ResizeMode.CanResize };
                var grid = Caption.Frame(window,new Grid(),dark?Brushes.Black:Brushes.White,
                    dark?Brushes.White:Brushes.Black,false);
                var bar=(StackPanel)grid.Children[1];
                CheckEqualInt(3,bar.Children.Count,"三枚标题栏按钮");
                foreach (Button button in bar.Children)
                {
                    button.ApplyTemplate();
                    var cell=(Border)VisualTreeHelper.GetChild(button,0);
                    button.SetValue(hover,true);
                    var over=((SolidColorBrush)cell.Background).Color;
                    Check(over.A>0,"悬停填充可见");
                    if ((string)button.ToolTip=="关闭")
                        Check(over.R>over.G*2 && ((SolidColorBrush)button.Foreground).Color==Colors.White,"关闭按钮红底白字");
                    button.SetValue(pressed,true);
                    Check(((SolidColorBrush)cell.Background).Color!=over,"按下反馈");
                    button.SetValue(pressed,false);
                    button.SetValue(hover,false);
                    Check(((SolidColorBrush)cell.Background).Color.A==0,"移出后恢复透明");
                }
            }
        }

        private static void TestOneStandard()
        {
            // Two disjoint groups share one destination row when the grid shrinks.
            var source=new Layout { Size=48, Snap=true };
            source.Screens.Add(new Display { Id="one", Primary=true, W=1200,H=1000,
                Dpi=96,StepX=100,StepY=100,OriginX=10,OriginY=2 });
            for(int i=0; i<18; ++i)
                source.Icons.Add(new IconItem { Id="id"+i,Screen="one",X=10+i%3*100,Y=2+(i/3+(i>=9?4:0))*100 });
            var ctl=new Controller(new Library(),Codec.Copy<Layout>(source));
            var library=ctl.Data;
            var fingerprint=Fp(source);
            Check(State.Active(library,source)==null,"全新资料库无布局");
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Save,false).Result==0,"首次保存");
            Check(library.Profiles.Count==0 && library.History.Count==1 && library.History[0].Source==Layout.SourceManualCommon,
                "一次保存只有通用标准和手动通用历史");
            var compact=new Display { Id="two",Primary=true,W=1000,H=500,Dpi=144,
                StepX=100,StepY=100,OriginX=10,OriginY=2 };
            var extra=new Display {Id="one",X=-1200,W=1200,H=1000,Dpi=96,StepX=100,StepY=100,OriginX=10,OriginY=2};
            foreach (var screens in new[] {new[]{compact},new[]{extra,compact},new[]{compact,extra},new[]{source.Screens[0]}})
            {
                var live=Codec.Copy<Layout>(source);
                live.Screens=new List<Display>(screens);
                for(int i=0;i<live.Icons.Count;i++) {
                    var icon=live.Icons[i];
                    icon.Screen=screens[0].Id;
                    icon.X=10+(4+i%5)*100;icon.Y=2+(i/5)*100;
                }
                var original=Fp(live);
                ctl.Live=live;
                ctl.RestoreAsync().GetAwaiter().GetResult();
                var target=ctl.Live;
                var primary=screens[0].Primary?screens[0]:screens[1];
                var occupied=new HashSet<string>();
                for(int i=0;i<target.Icons.Count;i++) {
                    var icon=target.Icons[i];
                    var anchor=target.Icons[i/9*9];
                    Check(icon.Screen==primary.Id && occupied.Add(icon.X+","+icon.Y),"目标在主屏且不重叠");
                    Check(icon.X-anchor.X==100*(i%3) && icon.Y-anchor.Y==100*(i%9/3),"空间允许时整组平移");
                }
                Check(Engine.Build(State.Active(library,target),target).Moves==0,"再次复原不重复移动");
                CheckEqual(fingerprint,Fp(library.Common),"通用标准保持原始网格");
                Check(library.Profiles.Count==0 && library.History.Count==1,"跨屏复原不会另存为专属");
                if (primary.Id=="one") CheckEqual(fingerprint,Fp(target),"回原屏逐像素还原");
                ctl.UndoAsync().GetAwaiter().GetResult();
                CheckEqual(original,Fp(ctl.Live),"切换后可撤销");
            }
            var tooSmall=Codec.Copy<Layout>(ctl.Live);
            tooSmall.Screens[0].W=220;tooSmall.Screens[0].H=220;
            ctl.Live=tooSmall;
            string notMoved=Fp(tooSmall);
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Restore,false).Result==1,"空间不足拒绝部分复原");
            Check(ctl.Data.Undo==null && notMoved==Fp(ctl.Live) && Fp(library.Common)==fingerprint,"失败不修改桌面或存档");
            ctl.Live=Codec.Copy<Layout>(source);
            ctl.Live.Icons[0].X+=500;
            Check(RestoreCommand.Execute(ctl,LayoutCommand.SaveProfile,false).Result==0 &&
                Fp(library.Common)==fingerprint && library.History[0].Source==Layout.SourceManualDedicated,"命令明确保存专属");
            ctl.Live.Icons[0].X+=100;
            ctl.SaveCurrent();
            var dedicated=Fp(ctl.Live);
            CheckEqual(dedicated,Fp(State.Active(library,ctl.Live)),"已有专属时默认更新专属");
            ctl.Live.Icons[0].X+=100;
            Check(RestoreCommand.Execute(ctl,LayoutCommand.SaveGlobal,false).Result==0 &&
                Fp(library.Common)==Fp(ctl.Live) && Fp(State.Active(library,ctl.Live))==dedicated,
                "显式更新通用不改动生效的专属");
            ctl.RemoveProfile(State.Key(ctl.Live));
            CheckEqual(Fp(library.Common),Fp(State.Active(library,ctl.Live)),"移除专属后通用生效");
        }

        private static void TestReconnect()
        {
            Layout dual = new Layout {Size=46, Snap=true};
            dual.Screens.Add(new Display { Id="ext", Name="外接屏", Primary=true,
                W=2560,H=1392,Dpi=96,StepX=75,StepY=91,OriginX=14,OriginY=2 });
            dual.Screens.Add(new Display { Id="built", Name="内置屏", Y=-1600,
                W=2560,H=1528,Dpi=144,StepX=75,StepY=91,OriginX=14,OriginY=55 });
            for(int i=0;i<69;i++) dual.Icons.Add(new IconItem {Id="demo"+i,Screen="ext",
                X=14+75*(i%9),Y=2+91*(i/9)});
            Layout shuffled=Codec.Copy<Layout>(dual);
            shuffled.Screens[0].OriginX=27;
            shuffled.Screens[0].OriginY=40;
            shuffled.Screens[1].OriginX=27;
            shuffled.Screens[1].OriginY=2;
            for(int i=0;i<69;i++){
                var item=shuffled.Icons[i];
                item.Screen="built";item.X=27+75*(10+i%9);item.Y=2+91*(3+i/9);
            }
            Layout single=Codec.Copy<Layout>(shuffled);
            single.Screens.RemoveAt(0);
            single.Screens[0].Primary=true; single.Screens[0].Y=0;
            var ctl=new Controller(new Library(), Codec.Copy<Layout>(dual));
            ctl.SaveProfile();
            ctl.Live=Codec.Copy<Layout>(single);
            Check(State.Active(ctl.Data,ctl.Live)==null,"双屏布局不得自动用到单屏");
            ctl.SaveProfile();
            ctl.Live=Codec.Copy<Layout>(shuffled);
            var canonical=State.Active(ctl.Data,ctl.Live);
            CheckEqual(Fp(dual),Fp(canonical),"重新连接后使用双屏标准");
            CheckEqual(Fp(single),Fp(State.Active(ctl.Data,single)),"保留单屏标准");
            CheckEqualInt(2,ctl.Data.History.Count,"两次保存生成两条历史");
            var p=Engine.Build(canonical,ctl.Live);
            CheckEqualInt(69,p.Moves,"69 个图标跨屏回到外接屏");
            CheckEqualInt(27,ctl.Live.Screens[0].OriginX,"规划不修改原始桌面");
            CheckEqualInt(14,p.Target.Screens[0].OriginX,"空白外接屏采用保存的起点");
            for(int i=0;i<69;i++){
                var c=dual.Icons[i];var actual=p.Target.Icons.Find(x=>x.Id==c.Id);
                Check(actual.Screen==c.Screen && actual.X==c.X && actual.Y==c.Y,"跨屏目标必须逐像素匹配 "+i);
            }
            TestPrimarySwitch(dual,single,shuffled);
            int reads=0;
            string reason;
            var stable=Controller.ReadSettled(p.Target,delegate{
                reads++;if(reads==1)throw new InvalidOperationException("临时忙");
                return reads==2?shuffled:dual;
            },delegate{},out reason);
            Check(stable==dual && reads==3,"临时失败及旧帧不应导致回滚");
            var wrong=Codec.Copy<Layout>(dual);
            wrong.Icons[1].Y+=3;
            Check(Controller.ReadSettled(p.Target,delegate{return wrong;},delegate{},out reason)==null,"超过 2 像素的真实错误不可跳过");
            var changed=Codec.Copy<Layout>(dual);changed.Screens[0].Dpi=120;
            Check(Controller.ReadSettled(p.Target,delegate{return changed;},delegate{},out reason)==null,"真实 DPI 改变必须识别");
            var occupied=Codec.Copy<Layout>(shuffled);
            occupied.Icons[0].Screen="ext";occupied.Icons[0].X=27;occupied.Icons[0].Y=40;
            CheckEqualInt(27,Engine.Build(dual,occupied).Target.Screens[0].OriginX,"已有图标时按真实网格计算");
            var resized=Codec.Copy<Layout>(shuffled);resized.Size=52;
            CheckEqualInt(27,Engine.Build(dual,resized).Target.Screens[0].OriginX,"更改图标大小后不沿用旧起点");
            ctl.RestoreAsync().GetAwaiter().GetResult();
            CheckEqualInt(0,Engine.Build(dual,ctl.Live).Moves,"复原后再计算应无差异");
            var restored=ctl.Live;
            ctl.Live=Codec.Copy<Layout>(single);
            ExpectThrows<InvalidOperationException>(delegate{ctl.UndoAsync().GetAwaiter().GetResult();},"不能将双屏备份撤销到单屏");
            Check(ctl.Data.Undo!=null,"切回前保留撤销备份");
            ctl.Live=restored;
            ctl.UndoAsync().GetAwaiter().GetResult();
            CheckEqualInt(0,Engine.Build(shuffled,ctl.Live).Moves,"撤销将图标放回内置屏");
            ctl.UseHistoryAsync(single).GetAwaiter().GetResult();
            CheckEqual(State.Key(dual),State.Key(State.Active(ctl.Data,dual)),"手动跨屏采用历史仅保存本组合适配结果");
            CheckEqual(Fp(single),Fp(State.Active(ctl.Data,single)),"跨屏历史不改原组合");
        }

        private static void TestPrimarySwitch(Layout dual,Layout single,Layout shuffled)
        {
            var lib=new Library();
            State.SetActive(lib,dual,dual);
            State.SetActive(lib,single,single);
            var laptop=Codec.Copy<Layout>(shuffled);
            var ext=laptop.Screens[0];
            var built=laptop.Screens[1];
            ext.Primary=false; ext.Y=-1440;
            built.Primary=true; built.Y=0;
            foreach(var screen in laptop.Screens) {
                screen.StepX=115; screen.StepY=136; screen.OriginX=23; screen.OriginY=screen.Primary?2:82;
            }
            laptop.Screens.Reverse();
            for(int i=0;i<laptop.Icons.Count;i++) {
                laptop.Icons[i].X=23+115*(11+i%9);
                laptop.Icons[i].Y=2+136*(2+i/9);
            }
            var ctl=new Controller(lib,Codec.Copy<Layout>(laptop));
            var source=State.Active(lib,laptop);
            Check(source!=null && source.Screens.Find(d=>d.Primary).Id=="built","切换主屏仍有可用标准");
            CheckEqualInt(69,Engine.Build(source,laptop).Moves,"换主屏时不能将乱序判为一致");
            var win=new MainWindow(ctl);
            win.RefreshData();win.ShowPage(0);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            CheckContains(((TextBlock)typeof(MainWindow).GetField("_subtitleText",flags).GetValue(win)).Text,"跟随新主屏","概览标注适配来源");
            CheckContains(((TextBlock)typeof(MainWindow).GetField("_pageIndexText",flags).GetValue(win)).Text,"69 处不同","概览显示真实差异");
            ctl.RestoreAsync().GetAwaiter().GetResult();
            Check(ctl.Live.Icons.TrueForAll(i=>i.Screen=="built"),"图标跟随当前主屏");
            CheckEqualInt(0,Engine.Build(State.Active(ctl.Data,ctl.Live),ctl.Live).Moves,"换主屏复原后重复执行无变化");
            CheckEqualInt(2,ctl.Data.Profiles.Count,"适配不添加或覆盖存档");
            CheckEqual(Fp(dual),Fp(State.Active(lib,dual)),"原主屏标准未变");
            CheckEqual(Fp(single),Fp(State.Active(lib,single)),"单屏标准未变");
            var restored=ctl.Live;
            ctl.Live=Codec.Copy<Layout>(dual);
            ExpectThrows<InvalidOperationException>(delegate{ctl.UndoAsync().GetAwaiter().GetResult();},"主屏变化不能错误撤销");
            ctl.Live=restored;
            ctl.UndoAsync().GetAwaiter().GetResult();
            CheckEqual(Fp(laptop),Fp(ctl.Live),"在正确主屏可撤销");
            ctl.SaveCurrent();
            CheckEqual(Fp(laptop),Fp(State.Active(ctl.Data,laptop)),"新主屏单独保存后优先精确匹配");
            CheckEqual(Fp(dual),Fp(State.Active(ctl.Data,dual)),"切回原主屏仍优先匹配原标准");

            var three=Codec.Copy<Layout>(dual);
            three.Screens.Add(new Display {Id="third",X=2560,W=1280,H=720,Dpi=96});
            three.Icons[1].Screen="built";three.Icons[2].Screen="third";
            var other=Codec.Copy<Layout>(three);
            other.Screens[0].Primary=false; other.Screens[1].Primary=true;
            var legacy=new Library { Common=three };
            var mapped=State.Active(legacy,other);
            Check(mapped.Icons[0].Screen=="built" && mapped.Icons[1].Screen=="ext" && mapped.Icons[2].Screen=="third",
                "三屏只交换新旧主屏，旧版布局也适用");
            var recent=Codec.Copy<Layout>(three);
            recent.Utc=200;recent.Screens[0].Primary=false;recent.Screens[2].Primary=true;
            three.Utc=100;
            State.SetActive(legacy,recent,recent);State.SetActive(legacy,three,three);
            Check(State.Active(legacy,other).Utc==200,"没有精确匹配时选最近保存的同组布局");
            other.Screens[2].Id="different";
            Check(State.Active(legacy,other).Utc==100,"更换物理屏幕使用通用布局，不借用专属布局");
            other.Screens[2].Id="built";
            Check(State.Active(legacy,other)==null,"屏幕标识重复不得自动适配");
        }

        private static void TestRestoreAndUndo()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            CheckEqualBool(true, ctl.Demo, "演示构造的 Controller.Demo 开关");
            Check(ctl.Data != null && ctl.Live != null, "Controller 数据与当前布局不能为空");

            string demoKey = State.Key(Preview.Demo());
            string demoFp = Fp(Preview.Demo());
            string commonFp = Fp(ctl.Data.Common);
            Profile dedicated = FindProfile(ctl.Data, demoKey);
            Check(dedicated != null, "样本应包含演示主屏专属方案");
            string dedicatedFp = Fp(dedicated.Saved);
            string initialUndoFp = Fp(ctl.Data.Undo);

            ctl.RestoreAsync().GetAwaiter().GetResult();

            CheckEqual(dedicatedFp, Fp(ctl.Live), "还原应使用当前屏幕组合的专属布局而非通用布局");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "还原不应修改通用布局");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "还原不应修改专属布局标准");
            CheckEqualInt(2, ctl.Data.Profiles.Count, "还原不应改变专属方案数量");
            CheckEqualInt(5, ctl.Data.History.Count, "还原不应改变历史条数");
            Check(ctl.Data.Undo != null, "还原后应写入撤销快照");
            CheckEqual(demoFp, Fp(ctl.Data.Undo), "还原前当前布局应进入撤销快照");
            Check(!string.Equals(initialUndoFp, Fp(ctl.Data.Undo), StringComparison.Ordinal),
                "还原后的撤销快照应替换为还原前桌面布局");
            CheckContains(ctl.Status, "已恢复标准布局", "还原状态提示");

            ctl.UndoAsync().GetAwaiter().GetResult();

            CheckEqual(demoFp, Fp(ctl.Live), "撤销应恢复还原前的桌面布局");
            Check(ctl.Data.Undo == null, "撤销后撤销快照应清空");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "撤销不应修改通用布局");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "撤销不应改动已保存标准布局");
            CheckContains(ctl.Status, "上一次恢复前", "撤销状态提示");

            ExpectThrows<InvalidOperationException>(delegate { ctl.UndoAsync().GetAwaiter().GetResult(); }, "无可撤销快照时再次撤销");
            CheckEqual(demoFp, Fp(ctl.Live), "无撤销快照失败后当前布局应保持不变");
            Check(ctl.Data.Undo == null, "无撤销快照失败后撤销标志仍为空");
        }

        private static void TestRestoreNoopKeepsState()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            string demoKey = State.Key(Preview.Demo());
            Profile dedicated = FindProfile(ctl.Data, demoKey);
            Check(dedicated != null, "样本应包含演示主屏专属方案");
            string dedicatedFp = Fp(dedicated.Saved);
            string commonFp = Fp(ctl.Data.Common);
            string undoFp = Fp(ctl.Data.Undo);

            ctl.Live = Codec.Copy<Layout>(dedicated.Saved);
            CheckEqual(dedicatedFp, Fp(ctl.Live), "将当前布局准备为标准布局");

            ctl.RestoreAsync().GetAwaiter().GetResult();

            CheckEqual(dedicatedFp, Fp(ctl.Live), "已在标准位置时布局应保持不变");
            CheckContains(ctl.Status, "无需恢复", "无需恢复状态提示");
            Check(ctl.Data.Undo != null, "无需恢复不应清空撤销快照");
            CheckEqual(undoFp, Fp(ctl.Data.Undo), "无需恢复不应覆盖撤销快照");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "无需恢复不应修改通用布局");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "无需恢复不应修改专属标准");
        }

        private static void TestSaveDedicated()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            string demoKey = State.Key(Preview.Demo());
            Profile dedicatedBefore = FindProfile(ctl.Data, demoKey);
            Profile dualBefore = ProfileAt(ctl.Data, 1);
            Check(dedicatedBefore != null, "样本应包含演示主屏专属方案");
            Check(!string.Equals(dualBefore.Key, demoKey, StringComparison.Ordinal), "双屏方案键应与演示主屏不同");

            string commonFp = Fp(ctl.Data.Common);
            string dualFp = Fp(dualBefore.Saved);
            string undoFp = Fp(ctl.Data.Undo);
            string titleBefore = dedicatedBefore.Title;
            int historyBefore = ctl.Data.History.Count;
            string[] oldHistoryFps = new string[historyBefore];
            for (int i = 0; i < historyBefore; i++)
            {
                oldHistoryFps[i] = Fp(ctl.Data.History[i]);
            }

            Layout chosen = Codec.Copy<Layout>(ctl.Data.History[0]);
            Check(State.Key(chosen) == demoKey, "所选历史应仍属于演示主屏组合");
            string chosenFp = Fp(chosen);
            ctl.Live = chosen;
            long beforeSaveTicks = DateTime.UtcNow.Ticks;

            ctl.SaveCurrent();
            long afterSaveTicks = DateTime.UtcNow.Ticks;

            Profile dedicatedAfter = FindProfile(ctl.Data, demoKey);
            Check(dedicatedAfter != null, "保存专属后应仍存在当前组合专属方案");
            CheckEqual(chosenFp, Fp(dedicatedAfter.Saved), "保存专属应更新当前组合专属布局");
            CheckEqual(titleBefore, dedicatedAfter.Title, "更新已有专属方案不应改名");
            CheckEqualInt(2, ctl.Data.Profiles.Count, "保存专属不应新增重复组合");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "保存专属不应覆盖通用布局");
            CheckEqual(dualFp, Fp(FindProfile(ctl.Data, dualBefore.Key).Saved), "保存专属不应覆盖其它专属布局");
            CheckEqualInt(historyBefore + 1, ctl.Data.History.Count, "保存专属应立即记入历史");
            CheckEqual(Layout.SourceManualDedicated, ctl.Data.History[0].Source, "保存专属历史来源");
            CheckEqual("手动·专属", State.HistorySourceLabel(ctl.Data.History[0].Source), "保存专属历史来源文案");
            CheckEqual(chosenFp, Fp(ctl.Data.History[0]), "保存专属历史快照应为当前布局");
            Check(ctl.Data.History[0].Utc >= beforeSaveTicks && ctl.Data.History[0].Utc <= afterSaveTicks,
                "保存专属历史应使用真实UTC时间");
            for (int i = 0; i < historyBefore; i++)
            {
                CheckEqual(oldHistoryFps[i], Fp(ctl.Data.History[i + 1]),
                    "保存专属应保留旧历史顺序 " + i.ToString(CultureInfo.InvariantCulture));
            }
            CheckEqual(undoFp, Fp(ctl.Data.Undo), "保存专属不应修改撤销快照");
            CheckEqual(chosenFp, Fp(ctl.Live), "保存专属不应移动当前布局");
            CheckContains(ctl.Status, "单独保存标准布局", "保存专属状态提示");
            chosen.Size = 999;
            Check(ctl.Data.History[0].Size != 999, "保存专属历史快照应为深复制");
        }

        private static void TestSaveNewCombination()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            string demoKey = State.Key(Preview.Demo());
            Profile dedicatedBefore = FindProfile(ctl.Data, demoKey);
            Profile dualBefore = ProfileAt(ctl.Data, 1);
            Check(dedicatedBefore != null, "样本应包含演示主屏专属方案");

            string dedicatedFp = Fp(dedicatedBefore.Saved);
            string dualFp = Fp(dualBefore.Saved);
            string undoFp = Fp(ctl.Data.Undo);
            int historyBefore = ctl.Data.History.Count;
            string[] oldHistoryFps = new string[historyBefore];
            for (int i = 0; i < historyBefore; i++)
            {
                oldHistoryFps[i] = Fp(ctl.Data.History[i]);
            }

            Layout unknown = Codec.Copy<Layout>(ctl.Data.History[4]);
            string unknownKey = State.Key(unknown);
            Check(!string.Equals(unknownKey, demoKey, StringComparison.Ordinal), "新组合保存所用布局键应与演示主屏不同");
            Check(FindProfile(ctl.Data, unknownKey) == null, "新组合保存所用组合不应已有专属方案");
            string unknownFp = Fp(unknown);
            ctl.Live = unknown;
            long beforeSaveTicks = DateTime.UtcNow.Ticks;

            ctl.SaveProfile();
            long afterSaveTicks = DateTime.UtcNow.Ticks;

            CheckEqual(Fp(Preview.Sample().Common), Fp(ctl.Data.Common), "单屏保存后保留原通用布局");
            CheckEqualInt(3, ctl.Data.Profiles.Count, "为新组合新增一份方案");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "保存新组合不应覆盖主屏专属标准");
            CheckEqual(dualFp, Fp(FindProfile(ctl.Data, dualBefore.Key).Saved), "保存新组合不应覆盖双屏专属标准");
            CheckEqualInt(historyBefore + 1, ctl.Data.History.Count, "保存新组合应立即记入历史");
            CheckEqual(Layout.SourceManualDedicated, ctl.Data.History[0].Source, "保存新组合历史来源");
            CheckEqual("手动·专属", State.HistorySourceLabel(ctl.Data.History[0].Source), "保存新组合历史来源文案");
            CheckEqual(unknownFp, Fp(ctl.Data.History[0]), "保存新组合历史快照应为当前布局");
            Check(ctl.Data.History[0].Utc >= beforeSaveTicks && ctl.Data.History[0].Utc <= afterSaveTicks,
                "保存新组合历史应使用真实UTC时间");
            for (int i = 0; i < historyBefore; i++)
            {
                CheckEqual(oldHistoryFps[i], Fp(ctl.Data.History[i + 1]),
                    "保存新组合应保留旧历史顺序 " + i.ToString(CultureInfo.InvariantCulture));
            }
            CheckEqual(undoFp, Fp(ctl.Data.Undo), "保存新组合不应修改撤销快照");
            CheckEqual(unknownFp, Fp(ctl.Live), "保存新组合不应移动当前布局");
            CheckContains(ctl.Status, "单独保存", "按组合保存状态提示");

            CheckEqual(unknownFp, Fp(State.Active(ctl.Data, unknown)), "新保存组合的生效标准应为已保存布局");
            CheckEqual(dedicatedFp, Fp(State.Active(ctl.Data, Preview.Demo())), "主屏组合仍应使用未被覆盖的专属布局");
            unknown.Size = 999;
            Check(ctl.Data.History[0].Size != 999, "保存新组合历史快照应为深复制");
        }

        private static void TestManualSaveHistoryAlways()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            int initialCount = ctl.Data.History.Count;
            Layout commonLive = Codec.Copy<Layout>(ctl.Data.History[4]);
            string commonKey = State.Key(commonLive);
            Check(FindProfile(ctl.Data, commonKey) == null, "重复保存新组合所用组合不应已有专属方案");
            ctl.Live = commonLive;
            string commonFp = Fp(ctl.Live);

            long before1 = DateTime.UtcNow.Ticks;
            ctl.SaveProfile();
            long after1 = DateTime.UtcNow.Ticks;
            CheckEqualInt(initialCount + 1, ctl.Data.History.Count, "第一次手动保存新组合应立即记入历史");
            CheckEqual(Layout.SourceManualDedicated, ctl.Data.History[0].Source, "第一次手动组合来源");
            CheckEqual("手动·专属", State.HistorySourceLabel(ctl.Data.History[0].Source), "第一次手动组合来源文案");
            CheckEqual(commonFp, Fp(ctl.Data.History[0]), "第一次手动组合历史布局");
            Check(ctl.Data.History[0].Utc >= before1 && ctl.Data.History[0].Utc <= after1, "第一次手动保存使用真实UTC时间");

            long before2 = DateTime.UtcNow.Ticks;
            ctl.SaveProfile();
            long after2 = DateTime.UtcNow.Ticks;
            CheckEqualInt(initialCount + 2, ctl.Data.History.Count, "相同位置再次手动保存新组合仍应新增历史");
            CheckEqual(Layout.SourceManualDedicated, ctl.Data.History[0].Source, "再次手动组合来源");
            CheckEqual(commonFp, Fp(ctl.Data.History[0]), "再次手动组合历史布局");
            CheckEqual(commonFp, Fp(ctl.Data.History[1]), "前一次手动组合历史仍保留");
            CheckEqual(Layout.SourceManualDedicated, ctl.Data.History[1].Source, "前一次手动组合来源仍保留");
            Check(ctl.Data.History[0].Utc >= before2 && ctl.Data.History[0].Utc <= after2, "再次手动保存使用真实UTC时间");

            Layout dedicatedLive = Codec.Copy<Layout>(Preview.Demo());
            ctl.Live = dedicatedLive;
            string dedicatedFp = Fp(ctl.Live);
            long before3 = DateTime.UtcNow.Ticks;
            ctl.SaveCurrent();
            long after3 = DateTime.UtcNow.Ticks;
            CheckEqualInt(initialCount + 3, ctl.Data.History.Count, "相同位置手动保存专属仍应新增历史");
            CheckEqual(Layout.SourceManualDedicated, ctl.Data.History[0].Source, "手动专属来源");
            CheckEqual("手动·专属", State.HistorySourceLabel(ctl.Data.History[0].Source), "手动专属来源文案");
            CheckEqual(dedicatedFp, Fp(ctl.Data.History[0]), "手动专属历史布局");
            Check(ctl.Data.History[0].Utc >= before3 && ctl.Data.History[0].Utc <= after3, "手动保存专属使用真实UTC时间");
            CheckEqual(Layout.SourceManualDedicated, ctl.Data.History[1].Source, "手动专属不应覆盖前一次手动组合历史");
            CheckEqual(commonFp, Fp(ctl.Data.History[1]), "手动专属不应移除相同位置手动组合历史");
            CheckEqual(Layout.SourceManualDedicated, ctl.Data.History[2].Source, "第二次手动组合历史仍在");
            CheckEqual("自动", State.HistorySourceLabel(ctl.Data.History[3].Source), "旧历史保持自动来源兼容");

            dedicatedLive.Size = 888;
            Check(ctl.Data.History[0].Size != 888, "手动专属历史快照与当前布局隔离");
        }

        private static void TestUseHistoryCurrentProfile()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            string demoKey = State.Key(Preview.Demo());
            string demoFp = Fp(Preview.Demo());
            string commonFp = Fp(ctl.Data.Common);
            Profile dedicatedBefore = FindProfile(ctl.Data, demoKey);
            Profile dualBefore = ProfileAt(ctl.Data, 1);
            Check(dedicatedBefore != null, "样本应包含演示主屏专属方案");
            string dualFp = Fp(dualBefore.Saved);

            Layout history = ctl.Data.History[0];
            string historyFp = Fp(history);
            Check(!string.Equals(historyFp, demoFp, StringComparison.Ordinal), "所选历史布局应与当前布局不同");
            Check(State.Key(history) == demoKey, "所选历史布局应属于当前屏幕组合");

            ctl.UseHistoryAsync(history).GetAwaiter().GetResult();

            CheckEqual(historyFp, Fp(ctl.Live), "选择历史应把当前布局调整为历史坐标");
            CheckEqual(demoFp, Fp(ctl.Data.Undo), "选择历史应把调整前布局记入撤销快照");
            CheckEqual(historyFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "选择历史应更新当前组合的专属标准");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "选择历史不应覆盖通用布局");
            CheckEqual(dualFp, Fp(FindProfile(ctl.Data, dualBefore.Key).Saved), "选择历史不应覆盖其它专属布局");
            CheckEqualInt(5, ctl.Data.History.Count, "选择历史不应改变历史条数");
            CheckEqual(historyFp, Fp(ctl.Data.History[0]), "选择历史不应修改历史快照本身");
            CheckContains(ctl.Status, "设为当前标准", "选择历史状态提示");

            ctl.UndoAsync().GetAwaiter().GetResult();

            CheckEqual(demoFp, Fp(ctl.Live), "选择历史后撤销应回到调整前布局");
            Check(ctl.Data.Undo == null, "选择历史后撤销应清空撤销快照");
            CheckEqual(historyFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "撤销移动不应回退已设定的标准布局");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "撤销移动不应修改通用布局");
            CheckEqual(dualFp, Fp(FindProfile(ctl.Data, dualBefore.Key).Saved), "撤销移动不应修改其它专属布局");

            string liveBefore = Fp(ctl.Live);
            string commonBefore = Fp(ctl.Data.Common);
            string dedicatedBeforeFp = Fp(FindProfile(ctl.Data, demoKey).Saved);
            ExpectThrows<InvalidOperationException>(delegate { ctl.UseHistoryAsync(null).GetAwaiter().GetResult(); }, "选择空历史布局");
            CheckEqual(liveBefore, Fp(ctl.Live), "非法历史选择失败后当前布局应保持不变");
            CheckEqual(commonBefore, Fp(ctl.Data.Common), "非法历史选择失败后通用布局应保持不变");
            CheckEqual(dedicatedBeforeFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "非法历史选择失败后专属标准应保持不变");
        }

        private static void TestAdoptNewCombination()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            Profile dedicatedBefore = FindProfile(ctl.Data, State.Key(Preview.Demo()));
            Profile dualBefore = ProfileAt(ctl.Data, 1);
            Check(dedicatedBefore != null, "样本应包含演示主屏专属方案");

            string dedicatedFp = Fp(dedicatedBefore.Saved);
            string dualFp = Fp(dualBefore.Saved);

            Layout vertical = Codec.Copy<Layout>(ctl.Data.History[2]);
            string verticalKey = State.Key(vertical);
            Check(FindProfile(ctl.Data, verticalKey) == null, "竖屏历史布局组合不应已有专属方案");
            Check(!string.Equals(verticalKey, State.Key(Preview.Demo()), StringComparison.Ordinal),
                "竖屏历史布局键应与演示主屏不同");
            string verticalFp = Fp(vertical);
            ctl.Live = vertical;

            ctl.UseHistoryAsync(ctl.Data.History[2]).GetAwaiter().GetResult();

            CheckEqual(verticalFp, Fp(ctl.Live), "选择同布局历史后当前布局应保持为历史坐标");
            CheckEqual(Fp(Preview.Sample().Common), Fp(ctl.Data.Common), "新组合选择历史不影响旧版标准");
            CheckEqualInt(3, ctl.Data.Profiles.Count, "为选用历史的组合新增专属方案");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, State.Key(Preview.Demo())).Saved),
                "无专属组合选择历史不应覆盖主屏专属标准");
            CheckEqual(dualFp, Fp(FindProfile(ctl.Data, dualBefore.Key).Saved),
                "无专属组合选择历史不应覆盖双屏专属标准");
            CheckEqualInt(5, ctl.Data.History.Count, "选择历史不应改变历史条数");
            CheckEqual(verticalFp, Fp(ctl.Data.History[2]), "选择历史不应修改历史快照本身");
            CheckEqual(verticalFp, Fp(State.Active(ctl.Data, vertical)), "竖屏组合生效标准应更新为所选历史");
            CheckContains(ctl.Status, "设为当前标准", "无专属组合选择历史状态提示");
        }

        private static void TestRemoveProfileFallback()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            string demoKey = State.Key(Preview.Demo());
            string demoFp = Fp(Preview.Demo());
            string commonFp = Fp(ctl.Data.Common);
            Profile dedicatedBefore = FindProfile(ctl.Data, demoKey);
            Profile dualBefore = ProfileAt(ctl.Data, 1);
            Check(dedicatedBefore != null, "样本应包含演示主屏专属方案");
            string dualFp = Fp(dualBefore.Saved);

            ExpectThrows<InvalidOperationException>(delegate { ctl.RemoveProfile(null); }, "删除空键专属配置");
            CheckEqualInt(2, ctl.Data.Profiles.Count, "删除空键失败后专属数量不变");
            ExpectThrows<InvalidOperationException>(delegate { ctl.RemoveProfile(""); }, "删除空字符串键专属配置");
            CheckEqualInt(2, ctl.Data.Profiles.Count, "删除空字符串键失败后专属数量不变");
            ExpectThrows<InvalidOperationException>(delegate { ctl.RemoveProfile("不存在-组合键"); }, "删除不存在的专属配置");
            CheckEqualInt(2, ctl.Data.Profiles.Count, "删除不存在专属失败后专属数量不变");

            ctl.RemoveProfile(demoKey);

            CheckEqualInt(1, ctl.Data.Profiles.Count, "删除专属后应只剩 1 个专属方案");
            Check(FindProfile(ctl.Data, demoKey) == null, "被删除的专属方案不应存在");
            CheckEqual(dualFp, Fp(ProfileAt(ctl.Data, 0).Saved), "删除专属不应修改其它专属布局");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "删除专属不应修改通用布局");
            CheckEqualInt(5, ctl.Data.History.Count, "删除专属不应修改历史");
            CheckContains(ctl.Status, "已移除屏幕组合配置", "删除专属状态提示");

            ctl.RestoreAsync().GetAwaiter().GetResult();

            CheckEqual(commonFp, Fp(ctl.Live), "删除专属后还原应回退到通用布局");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "回退通用还原不应修改通用布局");
            CheckEqual(dualFp, Fp(ProfileAt(ctl.Data, 0).Saved), "回退通用还原不应修改其它专属布局");
            Check(ctl.Data.Undo != null, "回退通用还原应写入撤销快照");
            CheckEqual(demoFp, Fp(ctl.Data.Undo), "回退通用还原前布局应进入撤销快照");
            CheckContains(ctl.Status, "已恢复标准布局", "回退通用还原状态提示");

            ctl.UndoAsync().GetAwaiter().GetResult();

            CheckEqual(demoFp, Fp(ctl.Live), "回退通用还原后可撤销回原布局");
            Check(ctl.Data.Undo == null, "回退通用还原撤销后快照应清空");
            CheckEqualInt(1, ctl.Data.Profiles.Count, "撤销不应恢复已删除的专属方案");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "撤销不应修改通用布局");
        }

        private static void TestConfigureSwitches()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            string demoKey = State.Key(Preview.Demo());
            string commonFp = Fp(ctl.Data.Common);
            string dedicatedFp = Fp(FindProfile(ctl.Data, demoKey).Saved);
            Profile dual = ProfileAt(ctl.Data, 1);
            string dualFp = Fp(dual.Saved);
            string demoFp = Fp(Preview.Demo());
            string undoFp = Fp(ctl.Data.Undo);

            Options next = Codec.Copy<Options>(ctl.Data.Settings);
            next.Startup = false;
            next.Paused = true;
            next.Poll = 15;
            next.Stable = 0;
            next.Hotkey = " ctrl + alt + shift + x ";
            next.Motion = 3;
            next.Appearance = Options.AppearanceDark;
            next.Accent = Options.AccentAmber;

            ctl.Configure(next);

            CheckEqualBool(false, ctl.Data.Settings.Startup, "关闭开机启动开关");
            CheckEqualBool(true, ctl.Data.Settings.Paused, "开启暂停采样开关");
            CheckEqualInt(15, ctl.Data.Settings.Poll, "更新采样间隔");
            CheckEqualInt(0, ctl.Data.Settings.Stable, "更新稳定时长");
            CheckEqual("Ctrl+Alt+Shift+X", ctl.Data.Settings.Hotkey, "热键应规范化为标准写法");
            CheckEqualInt(3, ctl.Data.Settings.Motion, "更新复原动画选项");
            CheckEqualInt(Options.AppearanceDark, ctl.Data.Settings.Appearance, "更新外观选项");
            CheckEqualInt(Options.AccentAmber, ctl.Data.Settings.Accent, "更新强调色选项");
            CheckContains(ctl.Status, "设置已更新", "设置更新状态提示");

            CheckEqual(commonFp, Fp(ctl.Data.Common), "更新设置不应修改通用布局");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "更新设置不应修改专属布局");
            CheckEqual(dualFp, Fp(ProfileAt(ctl.Data, 1).Saved), "更新设置不应修改其它专属布局");
            CheckEqual(demoFp, Fp(ctl.Live), "更新设置不应移动当前布局");
            CheckEqual(undoFp, Fp(ctl.Data.Undo), "更新设置不应修改撤销快照");
            CheckEqualInt(5, ctl.Data.History.Count, "更新设置不应修改历史");

            Options badPollLow = Codec.Copy<Options>(ctl.Data.Settings);
            badPollLow.Poll = 0;
            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(badPollLow); }, "采样间隔为 0");
            CheckEqualInt(15, ctl.Data.Settings.Poll, "非法采样间隔不应覆盖原值");

            Options badPollHigh = Codec.Copy<Options>(ctl.Data.Settings);
            badPollHigh.Poll = 1441;
            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(badPollHigh); }, "采样间隔超过上限");
            CheckEqualInt(15, ctl.Data.Settings.Poll, "采样间隔超上限后原值不变");

            Options badStableLow = Codec.Copy<Options>(ctl.Data.Settings);
            badStableLow.Stable = -1;
            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(badStableLow); }, "稳定时长为负");
            CheckEqualInt(0, ctl.Data.Settings.Stable, "稳定时长为负后原值不变");

            Options badStableHigh = Codec.Copy<Options>(ctl.Data.Settings);
            badStableHigh.Stable = 10081;
            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(badStableHigh); }, "稳定时长超过上限");
            CheckEqualInt(0, ctl.Data.Settings.Stable, "稳定时长超上限后原值不变");

            Options badHotkeyKey = Codec.Copy<Options>(ctl.Data.Settings);
            badHotkeyKey.Hotkey = "Ctrl+Alt+NoSuchKey";
            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(badHotkeyKey); }, "不支持的热键按键");
            CheckEqual("Ctrl+Alt+Shift+X", ctl.Data.Settings.Hotkey, "非法热键按键后原热键不变");

            Options badHotkeyMissing = Codec.Copy<Options>(ctl.Data.Settings);
            badHotkeyMissing.Hotkey = "Ctrl+Alt+Shift";
            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(badHotkeyMissing); }, "热键缺少主按键");
            CheckEqual("Ctrl+Alt+Shift+X", ctl.Data.Settings.Hotkey, "热键缺主按键后原热键不变");

            Options badMotionLow = Codec.Copy<Options>(ctl.Data.Settings);
            badMotionLow.Motion = -1;
            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(badMotionLow); }, "复原动画小于下限");
            CheckEqualInt(3, ctl.Data.Settings.Motion, "复原动画过小后原值不变");

            Options badMotionHigh = Codec.Copy<Options>(ctl.Data.Settings);
            badMotionHigh.Motion = 7;
            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(badMotionHigh); }, "复原动画超过上限");
            CheckEqualInt(3, ctl.Data.Settings.Motion, "复原动画过大后原值不变");

            ExpectThrows<InvalidOperationException>(delegate { ctl.Configure(null); }, "传入空设置");
            CheckEqualBool(true, ctl.Data.Settings.Paused, "非法设置失败后暂停开关仍保持原值");
            CheckEqualBool(false, ctl.Data.Settings.Startup, "非法设置失败后启动开关仍保持原值");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "非法设置失败后通用布局仍不变");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "非法设置失败后专属布局仍不变");

            Options back = Codec.Copy<Options>(ctl.Data.Settings);
            back.Startup = true;
            back.Paused = false;
            back.Poll = 10;
            back.Stable = 60;
            back.Hotkey = "Ctrl+Alt+Shift+D";
            back.Motion = 0;
            back.Appearance = Options.AppearanceSystem;
            back.Accent = Options.AccentTeal;
            ctl.Configure(back);

            CheckEqualBool(true, ctl.Data.Settings.Startup, "恢复开启开机启动开关");
            CheckEqualBool(false, ctl.Data.Settings.Paused, "恢复关闭暂停采样开关");
            CheckEqualInt(10, ctl.Data.Settings.Poll, "恢复采样间隔");
            CheckEqualInt(60, ctl.Data.Settings.Stable, "恢复稳定时长");
            CheckEqual("Ctrl+Alt+Shift+D", ctl.Data.Settings.Hotkey, "恢复默认热键");
            CheckEqualInt(0, ctl.Data.Settings.Motion, "恢复默认复原动画");
            CheckEqualInt(Options.AppearanceSystem, ctl.Data.Settings.Appearance, "恢复默认外观选项");
            CheckEqualInt(Options.AccentTeal, ctl.Data.Settings.Accent, "恢复默认强调色选项");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "切换设置不应篡改通用布局");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "切换设置不应篡改专属布局");
        }

        private static void TestCommandFiles()
        {
            string folder=Path.Combine(outputDir,"commands-"+Guid.NewGuid().ToString("N"));
            string bin=Path.Combine(folder,"Commands");
            string target=Path.Combine(folder,"安装 目录","Guiwei.exe");
            string original=@"%USERPROFILE%\工具;C:\Apps;" + folder;
            string path=original;
            var alias=new CommandAlias(target,folder,()=>path,value=>path=value);
            Check(!alias.Load().Enabled && alias.Load().Name=="gw","默认不添加命令");
            foreach (var bad in new []{"","../name","gw.cmd",@"a\b","a:b","测试.exe","test|x","test&x","x y","%x%","NUL","lpt1","cmd","dir","a\n","9gw",new string('a',25)})
                Check(!CommandAlias.ValidName(bad),"应拒绝无效命令 "+bad);
            foreach(var good in new[]{"gw","归位","桌面_2","desk-reset"})
                Check(CommandAlias.ValidName(good),"有效命令 "+good);
            foreach(var bad in new[]{"ping","cd","dir","Ls","GCI","iex","Get-ChildItem","ipconfig","CMD","Get-Process"})
                Check(!CommandAlias.ValidName(bad),"保留系统命令 "+bad);
            alias.Set("回到桌面","","",false,true);
            Check(alias.Load().Instant && !alias.Load().Enabled && path==original,"未启用时只存偏好");
            alias.Set("回到桌面","","",true,false);
            string first=Path.Combine(bin,"回到桌面.exe");
            Check(File.Exists(first) && File.ReadAllBytes(first)[0]==77 && path==original+";"+bin,"写入启动器并只在末尾添加目录");
            alias.Set("回到桌面，桌面恢复,  gw19x","","",true,true);
            var extra=Path.Combine(bin,"gw19x.exe");
            Check(File.Exists(first) && File.Exists(extra) && File.Exists(Path.Combine(bin,"桌面恢复.exe")) && alias.Load().Names.Length==3,"一次添加多个中英文命令");
            ExpectThrows<ArgumentException>(delegate{alias.Set("其他, ls","","",true,false);},"内置命令冲突整组拒绝");
            ExpectThrows<ArgumentException>(delegate{alias.Set("gw19x, GW19X","","",true,false);},"忽略大小写的重复名称");
            Check(alias.Load().Names.Length==3 && File.Exists(first) && File.Exists(extra),"命令组校验失败不覆盖现有入口");
            alias.Set("回到桌面","","",true,true);
            Check(!File.Exists(extra) && !File.Exists(Path.Combine(bin,"桌面恢复.exe")),"删减别名移除对应入口");
            Check(alias.Load().Instant && path==original+";"+bin,"切换动画不重复注册");
            File.WriteAllText(Path.Combine(folder,"同名入口.cmd"),"already taken");
            ExpectThrows<InvalidOperationException>(delegate{alias.Set("同名入口","","",true,false);},"已有同名命令");
            Check(File.Exists(first) && alias.Load().Name=="回到桌面","失败保留旧名");
            ExpectThrows<InvalidOperationException>(delegate{alias.Set("新名字,同名入口","","",true,false);},"PATH 冲突整组拒绝");
            Check(!File.Exists(Path.Combine(bin,"新名字.exe")) && File.Exists(first),"不产生部分命令");
            var settings=Path.Combine(folder,"command.v1");
            var lines=File.ReadAllLines(settings);
            Array.Resize(ref lines,6);
            lines[0]="Guiwei1";
            byte[] legacy=Encoding.UTF8.GetBytes("old command");
            File.WriteAllBytes(first,legacy);
            using (var digest=System.Security.Cryptography.SHA256.Create()) lines[4]=BitConverter.ToString(digest.ComputeHash(legacy)).Replace("-","");
            File.WriteAllLines(settings,lines);
            alias.Upgrade((file,payload)=>File.WriteAllBytes(file,payload));
            Check(File.ReadAllBytes(first)[0]==77 && alias.Load().Instant && alias.Load().Name=="回到桌面","1.8 已启用入口原地更新");
            Check(alias.Load().Names.Length==1 && alias.Load().Undo=="" && alias.Load().Save=="","升级不额外注册任何名称");
            alias.Set("回到桌面,gw19x","撤销上次,回到之前","保存这个,记下布局",true,true);
            Check(alias.Load().Names.Length==6 && alias.Load().Save=="保存这个,记下布局" && alias.Load().Undo=="撤销上次,回到之前","三组独立保存");
            Check(File.Exists(Path.Combine(bin,"撤销上次.exe")) && File.Exists(Path.Combine(bin,"记下布局.exe")),"独立命令均可执行");
            ExpectThrows<ArgumentException>(delegate{alias.Set("回到桌面","gw19x","GW19X",true,false);},"跨组重复不区分大小写");
            ExpectThrows<ArgumentException>(delegate{alias.Set("回到桌面","撤销上次","dir",true,true);},"保存命令也受系统保留名保护");
            ExpectThrows<InvalidOperationException>(delegate{alias.Set("回到桌面","同名入口","记下布局",true,false);},"撤销指令 PATH 冲突");
            Check(alias.Load().Names.Length==6 && File.Exists(Path.Combine(bin,"撤销上次.exe")),"一组有冲突，三组均保持不变");
            alias.Set("","回到之前","记下布局",true,false);
            Check(!File.Exists(first) && alias.Load().Names.Length==2 && alias.Load().Name=="","可只启用撤销与保存组");
            ExpectThrows<ArgumentException>(delegate{alias.Set("","","",true,false);},"启用时不可全部留空");
            alias.Set("桌面_2","","",true,true);
            string next=Path.Combine(bin,"桌面_2.exe");
            Check(!File.Exists(first) && File.Exists(next) && alias.Load().Name=="桌面_2","改名清理旧入口");
            string other=Path.Combine(bin,"unknown.txt");
            File.WriteAllText(other,"unrelated");
            ExpectThrows<IOException>(delegate{alias.Set("新的命令","","",true,true);},"不使用有额外文件的目录");
            path+=";Other";
            alias.Set("桌面_2","","",false,false);
            Check(!File.Exists(next) && File.Exists(other) && path==original+";Other","停用保留其他文件和 PATH 变化");
            File.Delete(other);
            var broken=new CommandAlias(target,folder,()=>path,value=>{throw new IOException();});
            ExpectThrows<IOException>(delegate{broken.Set("回到桌面","","",true,false);},"PATH 写入失败");
            Check(!File.Exists(first) && !alias.Load().Enabled,"注册失败回滚");
            alias.Set("回到桌面","","",true,false);
            byte[] bytes=File.ReadAllBytes(first);
            File.WriteAllText(first,"edited");
            ExpectThrows<IOException>(delegate{alias.Uninstall();},"卸载不删除被替换的文件");
            Check(File.ReadAllText(first)=="edited","外部文件内容保留");
            File.WriteAllBytes(first,bytes);
            alias.Uninstall();
            Check(path==original+";Other" && !File.Exists(first) && !File.Exists(Path.Combine(folder,"command.v1")),"卸载清理");
        }

        private static void TestCommands()
        {
            LayoutCommand command;
            Check(RestoreCommand.Parse(new[]{"restore"},out command) && command==LayoutCommand.Restore,"默认复原");
            Check(RestoreCommand.Parse(new[]{"--restore","--instant"},out command) && command==LayoutCommand.Instant,"单次跳过动画");
            Check(RestoreCommand.Parse(new[]{"--save"},out command) && command==LayoutCommand.Save,"保存当前标准");
            Check(RestoreCommand.Parse(new[]{"--save","--profile"},out command) && command==LayoutCommand.SaveProfile,"保存专属");
            Check(RestoreCommand.Parse(new[]{"--save","--global"},out command) && command==LayoutCommand.SaveGlobal,"保存通用");
            Check(!RestoreCommand.Parse(new[]{"--save","--profile","--global"},out command),"拒绝混用通用和专属");
            Check(!RestoreCommand.Parse(new[]{"--save","--instant"},out command),"保存禁止混用参数");
            Check(RestoreCommand.Parse(new[]{"--undo"},out command) && command==LayoutCommand.Undo,"撤销");
            Check(RestoreCommand.Parse(new[]{"-z","-i"},out command) && command==LayoutCommand.UndoInstant,"立即撤销");
            foreach(var args in new[]{new string[0],new[]{"--instant"},new[]{"restore","--exit"},new[]{"--settings"},new[]{"restore","--instant","other"},new[]{"--undo","--exit"},new[]{"--undo","--restore"}})
                Check(!RestoreCommand.Parse(args,out command),"无效组合不触发复原");
            var dispatcher=Dispatcher.CurrentDispatcher;
            string key="Local\\GuiweiTest_"+Guid.NewGuid().ToString("N");
            int count=0;
            using (var server=new RestoreChannel(key,dispatcher,delegate(LayoutCommand op) {
                count++;
                return Task.FromResult(dispatcher.CheckAccess() ? (int)op : 99);
            }))
            {
                var replies=Task.Run(delegate {return new[]{RestoreChannel.Send(key,LayoutCommand.Restore),
                    RestoreChannel.Send(key,LayoutCommand.Instant),RestoreChannel.Send(key,LayoutCommand.Undo),
                    RestoreChannel.Send(key,LayoutCommand.UndoInstant),RestoreChannel.Send(key,LayoutCommand.Save),
                    RestoreChannel.Send(key,LayoutCommand.SaveProfile),RestoreChannel.Send(key,LayoutCommand.SaveGlobal)};});
                PumpUntil(replies,12000);
                Check(count==7 && replies.Result[5]==6 && replies.Result[6]==7 && replies.Result[4]==5 && replies.Result[0]==1 && replies.Result[1]==2 && replies.Result[2]==3 && replies.Result[3]==4,"传递七种不同操作");
            }
            var ctl = new Controller(Preview.Sample(),Preview.Demo());
            string before=Fp(ctl.Live);
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Undo,true).Result==5,"退出期间拒绝第二次操作");
            Check(RestoreCommand.Execute(ctl,(LayoutCommand)42,false).Result==2 && Fp(ctl.Live)==before,"未知操作不写入");
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Restore,false).Result==0 && Fp(ctl.Live)!=before,"命令复原");
            var after=Fp(ctl.Live);
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Instant,false).Result==0 && Fp(ctl.Data.Undo)==before,"无需复原保留撤销");
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Undo,false).Result==0 && Fp(ctl.Live)==before && ctl.Data.Undo==null,"撤销本次复原");
            Check(RestoreCommand.Execute(ctl,LayoutCommand.UndoInstant,false).Result==7 && Fp(ctl.Live)==before,"撤销只能执行一次");
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Instant,false).Result==0 && Fp(ctl.Live)==after,"再次复原");
            var restored=ctl.Live;
            ctl.Live=Codec.Copy<Layout>(ctl.Data.Profiles[1].Saved);
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Undo,false).Result==8 && Fp(ctl.Data.Undo)==before,"换屏时保留撤销");
            ctl.Live=restored;
            Check(RestoreCommand.Execute(ctl,LayoutCommand.UndoInstant,false).Result==0 && Fp(ctl.Live)==before,"切回原屏立即撤销");
            int historyCount=ctl.Data.History.Count;
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Save,true).Result==5 && ctl.Data.History.Count==historyCount,"忙碌时拒绝命令保存");
            Check(RestoreCommand.Execute(ctl,LayoutCommand.Save,false).Result==0 && Fp(State.Active(ctl.Data,ctl.Live))==before,"命令保存当前屏幕组合");
            Check(ctl.Data.History.Count==historyCount+1 && ctl.Data.History[0].Source==Layout.SourceManualDedicated,"命令保存添加手动历史");
            Check(Fp(ctl.Live)==before && ctl.Data.Undo==null,"保存不移动图标或创建撤销记录");
            using (var atlas=new Surface(new System.Drawing.Rectangle(-60,90,24,25)))
            {
                atlas.Clear();
                var testIcon=new Sprite{From=new Point(-58,90),Size=16};
                Check(PreviewIcons.FromPixels(atlas,testIcon)==null,"透明区使用占位图标");
                System.Runtime.InteropServices.Marshal.WriteInt32(atlas.Bits,4*(2+2*24),unchecked((int)0xff1855ba));
                var image=PreviewIcons.FromPixels(atlas,testIcon);
                Check(image!=null && image.IsFrozen && image.PixelWidth==16,"真实图标可跨线程使用");
                atlas.Clear();
                int[] sample=new int[256]; image.CopyPixels(sample,64,0);
                Check(sample[0]==unchecked((int)0xff1855ba) && sample[255]==0,"截取独立图标像素且保留透明度");
                testIcon.From=new Point(-1,90);
                Check(PreviewIcons.FromPixels(atlas,testIcon)==null,"超出边界时回退");
            }
            using (var input=new ManualResetEvent(false))
            {
                var worker=Controller.OnLayoutThread(delegate {
                    return Thread.CurrentThread.GetApartmentState()==ApartmentState.STA &&
                           !dispatcher.CheckAccess() && input.WaitOne(3000);
                });
                dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{input.Set();}));
                PumpUntil(worker,5000);
                Check(worker.Result,"工作线程在等候时仍可处理 WPF 输入");
            }
            var failed=Controller.OnLayoutThread<int>(delegate{throw new InvalidOperationException("worker");});
            ExpectThrows<InvalidOperationException>(delegate{failed.GetAwaiter().GetResult();},"异常返回调用方");
        }

        private static void PumpUntil(Task task, int limit)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while (!task.IsCompleted && timer.ElapsedMilliseconds<limit)
            {
                FlushSelections();
                Thread.Sleep(5);
            }
            Check(task.IsCompleted,"超时前完成");
        }

        private static void FlushSelections()
        {
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(
                System.Windows.Threading.DispatcherPriority.Background,new Action(delegate{}));
        }

        private static void TestSettingsMotionAndHistoryUi()
        {
            if (Application.Current == null)
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            MainWindow win = new MainWindow(ctl);
            win.RefreshData();
            win.ShowPage(3);
            DependencyObject root = win.Content as DependencyObject;
            Check(root != null, "主窗口应包含界面内容");

            List<ComboBox> combos = new List<ComboBox>();
            CollectLogical(root, combos);
            CheckEqualInt(3, combos.Count, "设置页应包含外观、强调色与复原动画下拉框");
            ComboBox motion = FindComboByFirstItem(combos, "关闭");
            Check(motion != null, "设置页应包含复原动画下拉框");
            CheckEqualInt(7, motion.Items.Count, "复原动画下拉应有 7 个选项");
            CheckEqual("关闭", motion.Items[0] as string, "复原动画选项 0");
            CheckEqual("轻盈滑行", motion.Items[1] as string, "复原动画选项 1");
            CheckEqual("星轨回旋", motion.Items[2] as string, "复原动画选项 2");
            CheckEqual("丝带波浪", motion.Items[3] as string, "复原动画选项 3");
            CheckEqualInt(1, motion.SelectedIndex, "复原动画默认选中轻盈滑行");

            motion.SelectedIndex = 2;
            List<Button> buttons = new List<Button>();
            CollectLogical(root, buttons);
            Check(FindButtonByContent(buttons,"保存")==null,"取消设置保存按钮");
            var copy=FindButtonByContent(buttons,"gw");
            Check(copy!=null && !copy.IsEnabled,"短命令默认关闭");
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var toggle=(CheckBox)typeof(MainWindow).GetField("_commandSwitch",flags).GetValue(win);
            var alias=(TextBox)typeof(MainWindow).GetField("_commandName",flags).GetValue(win);
            var fast=(CheckBox)typeof(MainWindow).GetField("_instantSwitch",flags).GetValue(win);
            Check(alias.Text=="gw" && fast.IsChecked==false,"默认命令及动画选项");
            alias.Text="归位";
            toggle.IsChecked=true;
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            buttons.Clear(); CollectLogical(root,buttons);
            Check(FindButtonByContent(buttons,"归位").IsEnabled && alias.Text=="归位","启用自定义中文命令");
            Check(FindButtonByContent(buttons,"归位 -z").IsEnabled,"撤销命令跟随自定义名称");
            var undoName=(TextBox)typeof(MainWindow).GetField("_undoName",flags).GetValue(win);
            var saveName=(TextBox)typeof(MainWindow).GetField("_saveName",flags).GetValue(win);
            Check(undoName.Text=="" && saveName.Text=="" && FindButtonByContent(buttons,"归位 -s").IsEnabled,"新安装只配置默认复原入口");
            undoName.Text="撤销, 回退";
            saveName.Text="保存, 记住";
            win.ShowPage(0); win.ShowPage(3);
            buttons.Clear(); CollectLogical(root,buttons);
            Check(FindButtonByContent(buttons,"撤销").IsEnabled && FindButtonByContent(buttons,"回退").IsEnabled,"撤销独立短命令");
            Check(FindButtonByContent(buttons,"记住").IsEnabled && FindButtonByContent(buttons,"保存").IsEnabled,"保存独立短命令");
            alias.Text="../cmd";
            fast.IsChecked=true;
            fast.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(alias.Text=="归位" && fast.IsChecked==false,"无效命令不覆盖");
            fast.IsChecked=true;
            fast.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(fast.IsChecked==true && motion.SelectedIndex==2,"命令动画开关与主动画独立");
            FlushSelections();
            CheckEqualInt(2, ctl.Data.Settings.Motion, "设置页保存应写入复原动画选项");
            CheckEqualInt(2, motion.SelectedIndex, "设置页保存后下拉保持选中");

            ctl.Data.Settings.Motion = 3;
            win.RefreshData();
            win.ShowPage(3);
            CheckEqualInt(3, motion.SelectedIndex, "设置页应读取已保存的复原动画选项");

            List<TextBox> inputs=new List<TextBox>();
            CollectLogical(root,inputs);
            TextBox interval=inputs.Find(delegate(TextBox box){return box.Text=="10";});
            Check(interval!=null,"检查间隔输入框");
            interval.Text="32";
            win.ShowPage(0);
            CheckEqualInt(32,ctl.Data.Settings.Poll,"离开设置时立即保存");
            win.ShowPage(3);
            interval.Text="0";
            win.ShowPage(0);
            CheckEqualInt(32,ctl.Data.Settings.Poll,"无效间隔不会覆盖已有值");
            win.ShowPage(3);
            Layout manualLive = Codec.Copy<Layout>(ctl.Data.History[4]);
            ctl.Live = manualLive;
            State.RecordManualHistory(ctl.Data,manualLive,false,DateTime.UtcNow.Ticks); // Legacy common entry
            ctl.Live = Codec.Copy<Layout>(Preview.Demo());
            ctl.SaveCurrent();
            win.RefreshData();
            win.ShowPage(1);

            List<TextBlock> texts = new List<TextBlock>();
            CollectLogical(root, texts);
            bool hasManualCommon = false;
            bool hasManualDedicated = false;
            bool hasAuto = false;
            bool hasSecondsTime = false;
            string expectedTime = new DateTime(ctl.Data.History[0].Utc, DateTimeKind.Utc)
                .ToLocalTime()
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            for (int i = 0; i < texts.Count; i++)
            {
                string text = texts[i].Text ?? "";
                if (text.IndexOf("手动·通用", StringComparison.Ordinal) >= 0) hasManualCommon = true;
                if (text.IndexOf("手动·专属", StringComparison.Ordinal) >= 0) hasManualDedicated = true;
                if (string.Equals(text, "自动", StringComparison.Ordinal)) hasAuto = true;
                if (string.Equals(text, expectedTime, StringComparison.Ordinal)) hasSecondsTime = true;
            }
            Check(hasManualCommon, "历史列表应展示手动·通用来源");
            Check(hasManualDedicated, "历史列表应展示手动·专属来源");
            Check(hasAuto, "历史列表应展示自动来源");
            Check(hasSecondsTime, "历史列表应展示 yyyy-MM-dd HH:mm:ss 本地时间");

            Layout fullHistory = ctl.Data.History[ctl.Data.History.Count - 1];
            Check(fullHistory != null, "完整历史应包含最早一条记录");
        }

        private static void TestAppearanceAndAccentUi()
        {
            if (Application.Current == null)
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            // 兼容旧数据：缺少外观字段时回落到跟随系统与青绿。
            string oldJson = "{\"Hotkey\":\"Ctrl+Alt+Shift+D\",\"Motion\":0,\"Paused\":false,\"Poll\":10,\"Stable\":60,\"Startup\":true}";
            Options oldOpt = Codec.Decode<Options>(Encoding.UTF8.GetBytes(oldJson));
            Check(oldOpt != null, "旧版设置 JSON 应可解码");
            CheckEqualInt(0,oldOpt.Motion,"明确关闭动画的用户升级后保持关闭");
            CheckEqualInt(1,Codec.Decode<Options>(Encoding.UTF8.GetBytes("{}")).Motion,"没有该字段的新配置默认滑行");
            CheckEqualInt(Options.AppearanceDark, oldOpt.Appearance, "旧数据外观默认深色");
            CheckEqualInt(Options.AccentViolet, oldOpt.Accent, "旧数据强调色默认星云紫");
            CheckEqual("Ctrl+Alt+Shift+D", oldOpt.Hotkey, "旧数据热键应兼容保留");
            CheckEqualBool(true, oldOpt.Startup, "旧数据开机启动应兼容保留");

            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            ctl.Data.Settings.Appearance = Options.AppearanceLight;
            ctl.Data.Settings.Accent = Options.AccentViolet;
            string liveFp = Fp(ctl.Live);
            string commonFp = Fp(ctl.Data.Common);
            string dedicatedFp = Fp(FindProfile(ctl.Data, State.Key(Preview.Demo())).Saved);
            int historyCount = ctl.Data.History.Count;

            Options roundtrip = Codec.Decode<Options>(Codec.Encode<Options>(ctl.Data.Settings));
            CheckEqualInt(Options.AppearanceLight, roundtrip.Appearance, "设置编码往返保留外观");
            CheckEqualInt(Options.AccentViolet, roundtrip.Accent, "设置编码往返保留强调色");

            MainWindow win = new MainWindow(ctl);
            CheckEqualBool(false, win.IsDarkTheme, "浅色外观设置应在新窗口生效");
            CheckEqualInt(Options.AccentViolet, win.AccentIndex, "紫罗兰强调色应在新窗口生效");
            CheckEqualColor("#7C3AED", win.ThemePalette.Accent.Color, "浅色紫罗兰强调色色值");

            win.RefreshData();
            win.ShowPage(3);
            DependencyObject root = win.Content as DependencyObject;
            Check(root != null, "主窗口应包含界面内容");
            List<ComboBox> combos = new List<ComboBox>();
            CollectLogical(root, combos);
            CheckEqualInt(3, combos.Count, "设置页应包含外观、强调色与复原动画下拉框");
            ComboBox appearance = FindComboByFirstItem(combos, "跟随系统");
            ComboBox accent = FindComboByFirstItem(combos, "青绿");
            ComboBox motion = FindComboByFirstItem(combos, "关闭");
            Check(appearance != null, "设置页应包含主题外观下拉框");
            Check(accent != null, "设置页应包含强调色下拉框");
            Check(motion != null, "设置页应包含复原动画下拉框");
            CheckEqualInt(3, appearance.Items.Count, "主题外观下拉应有 3 个选项");
            CheckEqual("跟随系统", appearance.Items[0] as string, "主题外观选项 0");
            CheckEqual("浅色", appearance.Items[1] as string, "主题外观选项 1");
            CheckEqual("深色", appearance.Items[2] as string, "主题外观选项 2");
            CheckEqualInt(5, accent.Items.Count, "强调色下拉应有 5 个选项");
            CheckEqual("青绿", accent.Items[0] as string, "强调色选项 0");
            CheckEqual("靛蓝", accent.Items[1] as string, "强调色选项 1");
            CheckEqual("紫罗兰", accent.Items[2] as string, "强调色选项 2");
            CheckEqual("琥珀", accent.Items[3] as string, "强调色选项 3");
            CheckEqual("玫红", accent.Items[4] as string, "强调色选项 4");
            CheckEqualInt(Options.AppearanceLight, appearance.SelectedIndex, "设置页应读取已保存外观");
            CheckEqualInt(Options.AccentViolet, accent.SelectedIndex, "设置页应读取已保存强调色");

            appearance.SelectedIndex = Options.AppearanceDark;
            accent.SelectedIndex = Options.AccentRose;
            motion.SelectedIndex = 1;
            List<Button> buttons = new List<Button>();
            CollectLogical(root, buttons);
            Check(FindButtonByContent(buttons,"保存")==null,"无需手动保存");
            FlushSelections();
            CheckEqualInt(Options.AppearanceDark, ctl.Data.Settings.Appearance, "保存应写入深色外观");
            CheckEqualInt(Options.AccentRose, ctl.Data.Settings.Accent, "保存应写入玫红强调色");
            CheckEqualInt(1, ctl.Data.Settings.Motion, "保存外观时不应丢失复原动画设置");
            CheckEqualBool(true, win.IsDarkTheme, "保存深色外观后应即时生效");
            CheckEqualInt(Options.AccentRose, win.AccentIndex, "保存玫红强调色后应即时生效");
            CheckEqualColor("#BE185D", win.ThemePalette.Accent.Color, "深色玫红强调色色值");
            Check(!object.ReferenceEquals(root, win.Content), "外观变化后应重建界面以即时应用");

            root = win.Content as DependencyObject;
            combos.Clear();
            CollectLogical(root, combos);
            CheckEqualInt(3, combos.Count, "重建后设置页仍应包含三个下拉框");
            appearance = FindComboByFirstItem(combos, "跟随系统");
            accent = FindComboByFirstItem(combos, "青绿");
            motion = FindComboByFirstItem(combos, "关闭");
            CheckEqualInt(Options.AppearanceDark, appearance.SelectedIndex, "重建后外观下拉保持深色");
            CheckEqualInt(Options.AccentRose, accent.SelectedIndex, "重建后强调色下拉保持玫红");
            CheckEqualInt(1, motion.SelectedIndex, "重建后复原动画下拉保持已保存值");

            for (int a = Options.AccentTeal; a <= Options.AccentRose; a++)
            {
                MainWindow.Palette darkPalette = MainWindow.Palette.Create(true, a);
                Check(ContrastRatio(darkPalette.TextPrimary.Color, darkPalette.Bg.Color) >= 4.5,
                    "深色模式主文字对比度不足 accent=" + a.ToString(CultureInfo.InvariantCulture));
                Check(ContrastRatio(darkPalette.TextSecondary.Color, darkPalette.CardBg.Color) >= 4.5,
                    "深色模式次文字对比度不足 accent=" + a.ToString(CultureInfo.InvariantCulture));
                Check(ContrastRatio(darkPalette.TextMuted.Color, darkPalette.CardBg.Color) >= 4.5,
                    "深色模式辅助文字对比度不足 accent=" + a.ToString(CultureInfo.InvariantCulture));
                Check(ContrastRatio(darkPalette.AccentDeep.Color, darkPalette.CardBg.Color) >= 4.5,
                    "深色模式强调文字在卡片上的对比度不足 accent=" + a.ToString(CultureInfo.InvariantCulture));
                Check(ContrastRatio(darkPalette.AccentDeep.Color, darkPalette.Bg.Color) >= 4.5,
                    "深色模式强调文字在背景上的对比度不足 accent=" + a.ToString(CultureInfo.InvariantCulture));
                Check(ContrastRatio(Colors.White, darkPalette.Accent.Color) >= 4.5,
                    "深色模式主按钮文字对比度不足 accent=" + a.ToString(CultureInfo.InvariantCulture));
            }

            // 模拟重启：从编码后的设置重新构造窗口，应沿用已持久化的外观与强调色。
            ctl.Data.Settings = Codec.Decode<Options>(Codec.Encode<Options>(ctl.Data.Settings));
            MainWindow restarted = new MainWindow(ctl);
            CheckEqualBool(true, restarted.IsDarkTheme, "重启后应沿用深色外观");
            CheckEqualInt(Options.AccentRose, restarted.AccentIndex, "重启后应沿用玫红强调色");
            CheckEqualColor("#BE185D", restarted.ThemePalette.Accent.Color, "重启后强调色色值");
            CheckEqual(liveFp, Fp(ctl.Live), "调整外观不应修改当前桌面布局副本");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "调整外观不应修改通用布局");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, State.Key(Preview.Demo())).Saved), "调整外观不应修改专属布局");
            CheckEqualInt(historyCount, ctl.Data.History.Count, "调整外观不应修改历史记录");
        }

        private static void TestOverviewPreviewFocusAndSwitch()
        {
            if (Application.Current == null)
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            Layout primaryEmpty = MakePreviewDualLayout(0, 5);
            CheckEqual("PREV-S", LayoutView.DefaultFocusScreenId(primaryEmpty), "主屏无图标时应聚焦图标最多的屏幕");
            CheckEqualInt(2, LayoutView.ScreenNumber(primaryEmpty, "PREV-S"), "屏幕编号应从 1 开始");
            CheckEqualInt(5, LayoutView.CountIconsForScreen(primaryEmpty, "PREV-S"), "副屏图标数");
            CheckEqualInt(0, LayoutView.CountIconsForScreen(primaryEmpty, "PREV-P"), "主屏图标数");

            Layout primaryHasIcons = MakePreviewDualLayout(2, 5);
            CheckEqual("PREV-P", LayoutView.DefaultFocusScreenId(primaryHasIcons), "主屏有图标时应默认聚焦主屏");
            Layout bothEmpty = MakePreviewDualLayout(0, 0);
            CheckEqual("PREV-P", LayoutView.DefaultFocusScreenId(bothEmpty), "都没有图标时默认聚焦主屏");

            string sourceFp = Fp(primaryEmpty);
            LayoutView singleView = new LayoutView(primaryEmpty, false, "PREV-S", true);
            Check(!object.ReferenceEquals(singleView.Data, primaryEmpty), "LayoutView 应使用布局副本");
            CheckEqual("PREV-S", singleView.FocusScreenId, "单屏视图应记录聚焦屏幕");
            CheckEqualBool(true, singleView.ShowScreenLabels, "单屏视图应显示屏幕标签");
            singleView.Data.Screens[0].Name = "副本内改名";
            CheckEqual("上方主屏", primaryEmpty.Screens[0].Name, "修改预览副本不应影响原始布局");
            CheckEqual(sourceFp, Fp(primaryEmpty), "预览副本不应改动原始布局指纹");
            CheckEqual(null, new LayoutView(primaryEmpty, false, "NO-SUCH-SCREEN", false).FocusScreenId,
                "不存在的聚焦屏幕应回退到总览");

            RenderElementOnWhite(singleView, 560.0, 300.0);
            RenderElementOnWhite(new LayoutView(primaryEmpty, true, null, true), 560.0, 300.0);

            Controller ctl = new Controller(Preview.Sample(), primaryEmpty);
            string liveFp = Fp(ctl.Live);
            string commonFp = Fp(ctl.Data.Common);
            int historyCount = ctl.Data.History.Count;
            MainWindow win = new MainWindow(ctl);
            win.RefreshData();
            win.ShowPage(0);
            DependencyObject root = win.Content as DependencyObject;
            Check(root != null, "主窗口应包含界面内容");

            LayoutView overview = FindOverviewLayoutView(root);
            Check(overview != null, "概览页应包含桌面预览");
            CheckEqual("PREV-S", overview.FocusScreenId, "概览预览默认聚焦图标最多的屏幕");
            Check(!object.ReferenceEquals(overview.Data, ctl.Live), "概览预览应使用当前桌面数据副本");
            CheckEqualInt(2, overview.Data.Screens.Count, "预览副本应保留全部屏幕用于切换");

            List<Button> buttons = new List<Button>();
            CollectLogical(root, buttons);
            Button allButton = FindButtonByPrefix(buttons, "总览");
            Button screen1Button = FindButtonByPrefix(buttons, "屏幕 1");
            Button screen2Button = FindButtonByPrefix(buttons, "屏幕 2");
            Button enlargeButton = FindButtonByContent(buttons, "放大");
            Check(allButton != null, "概览页应包含总览切换按钮");
            Check(screen1Button != null, "概览页应包含屏幕 1 切换按钮");
            Check(screen2Button != null, "概览页应包含屏幕 2 切换按钮");
            Check(enlargeButton != null, "概览页应包含放大按钮");
            CheckContains(screen1Button.Content as string, "0 图标", "屏幕 1 按钮应显示图标个数");
            CheckContains(screen2Button.Content as string, "5 图标", "屏幕 2 按钮应显示图标个数");
            CheckContains(allButton.Content as string, "2 屏", "总览按钮应显示屏幕总数");
            List<TextBlock> texts = new List<TextBlock>();
            CollectLogical(root, texts);
            Check(HasTextContaining(texts, "当前聚焦：屏幕 2"), "概览应显示当前聚焦屏幕编号");
            Check(HasTextContaining(texts, "5 个图标"), "概览应显示聚焦屏幕图标个数");

            screen1Button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            overview = FindOverviewLayoutView(root);
            CheckEqual("PREV-P", overview.FocusScreenId, "点击屏幕 1 应切换到主屏聚焦");
            texts.Clear();
            CollectLogical(root, texts);
            Check(HasTextContaining(texts, "当前聚焦：屏幕 1"), "切换后应显示屏幕 1 信息");

            buttons.Clear();
            CollectLogical(root, buttons);
            allButton = FindButtonByPrefix(buttons, "总览");
            allButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            overview = FindOverviewLayoutView(root);
            CheckEqual(null, overview.FocusScreenId, "点击总览应显示全部屏幕");
            CheckEqualInt(2, overview.Data.Screens.Count, "总览应包含两块屏幕");
            texts.Clear();
            CollectLogical(root, texts);
            Check(HasTextContaining(texts, "总览：共 2 块屏幕"), "总览应显示屏幕数与图标统计");

            buttons.Clear();
            CollectLogical(root, buttons);
            screen2Button = FindButtonByPrefix(buttons, "屏幕 2");
            screen2Button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            overview = FindOverviewLayoutView(root);
            CheckEqual("PREV-S", overview.FocusScreenId, "应可切换回屏幕 2");

            Window large = win.CreateLargePreviewWindow(false, "PREV-S");
            Check(large != null, "放大按钮应能创建预览大窗");
            CheckEqual("CanResize", large.ResizeMode.ToString(), "预览大窗应可调整大小并支持最大化");
            Check(large.MinWidth >= 480.0 && large.MinHeight >= 320.0, "预览大窗应有合理最小尺寸");
            CheckContains(large.Title, "预览", "预览大窗标题");
            DependencyObject largeRoot = large.Content as DependencyObject;
            Check(largeRoot != null, "预览大窗应包含内容");
            List<LayoutView> largeViews = new List<LayoutView>();
            CollectLogical(largeRoot, largeViews);
            LayoutView largeView = null;
            for (int i = 0; i < largeViews.Count; i++)
            {
                if (largeViews[i].ShowScreenLabels)
                {
                    largeView = largeViews[i];
                    break;
                }
            }
            Check(largeView != null, "预览大窗应包含布局预览");
            CheckEqual("PREV-S", largeView.FocusScreenId, "预览大窗应沿用当前聚焦屏幕");
            Check(!object.ReferenceEquals(largeView.Data, ctl.Live), "预览大窗应使用当前桌面数据副本");
            List<Button> largeButtons = new List<Button>();
            CollectLogical(largeRoot, largeButtons);
            Check(FindButtonByContent(largeButtons, "最大化") != null, "预览大窗应提供最大化按钮");
            Check(FindButtonByPrefix(largeButtons, "总览") != null, "预览大窗应支持切换总览");
            Check(FindButtonByPrefix(largeButtons, "屏幕 1") != null, "预览大窗应支持切换屏幕");
            RenderWindowContent(large, 900.0, 640.0, Path.Combine(outputDir, "preview-large.png"));

            CheckEqual(liveFp, Fp(ctl.Live), "预览切换与放大不应修改当前桌面布局");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "预览切换与放大不应修改通用布局");
            CheckEqualInt(historyCount, ctl.Data.History.Count, "预览切换与放大不应修改历史记录");
        }

        private static void TestAutoArrangeGuard()
        {
            Controller ctl = new Controller(Preview.Sample(), Preview.Demo());
            string demoKey = State.Key(Preview.Demo());
            string commonFp = Fp(ctl.Data.Common);
            string dedicatedFp = Fp(FindProfile(ctl.Data, demoKey).Saved);
            string undoFp = Fp(ctl.Data.Undo);

            ctl.Live.Auto = true;
            string autoFp = Fp(ctl.Live);

            InvalidOperationException ex = ExpectThrows<InvalidOperationException>(
                delegate { ctl.RestoreAsync().GetAwaiter().GetResult(); }, "自动排列图标开启时还原");
            CheckContains(ex.Message, "自动排列图标", "自动排列阻止还原的错误信息");
            CheckEqualBool(true, ctl.Live.Auto, "自动排列阻止还原后开关状态应保留");
            CheckEqual(autoFp, Fp(ctl.Live), "自动排列阻止还原后当前布局不应移动");
            CheckEqual(commonFp, Fp(ctl.Data.Common), "自动排列阻止还原后通用布局不应改变");
            CheckEqual(dedicatedFp, Fp(FindProfile(ctl.Data, demoKey).Saved), "自动排列阻止还原后专属标准不应改变");
            CheckEqual(undoFp, Fp(ctl.Data.Undo), "自动排列阻止还原后撤销快照不应被覆盖");
            CheckEqualBool(true, ctl.Demo, "自动排列失败后仍为演示模式");

            ctl.Refresh();
            CheckContains(ctl.Status, "数据已刷新", "失败后控制器仍可继续执行操作");
        }

        private static void TestSetupWindowsRender()
        {
            if (Application.Current == null)
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            // 已确认 SetupWindow(false) 构造仅只读探测安装状态/快捷方式/启动项，不写文件与注册表；
            // SetupWindow(true) 只构建界面。两者均不调用 Show，不触发任何安装或卸载按钮事件。
            GuiweiSetup.SetupWindow installWindow = new GuiweiSetup.SetupWindow(false);
            GuiweiSetup.SetupWindow uninstallWindow = new GuiweiSetup.SetupWindow(true);

            Check(installWindow != null, "安装窗口应成功构造");
            Check(uninstallWindow != null, "卸载窗口应成功构造");
            Check(installWindow.Content is UIElement, "安装窗口 Content 应为可渲染元素");
            Check(uninstallWindow.Content is UIElement, "卸载窗口 Content 应为可渲染元素");
            CheckEqual("安装归位", installWindow.Title, "安装窗口标题");
            CheckEqual("卸载归位", uninstallWindow.Title, "卸载窗口标题");
            Check(installWindow != uninstallWindow, "安装与卸载窗口应为不同实例");

            double width = 800.0;
            double height = 640.0;
            if (!double.IsNaN(installWindow.Width) && !double.IsInfinity(installWindow.Width) && installWindow.Width >= 200.0)
            {
                width = installWindow.Width;
            }
            if (!double.IsNaN(installWindow.Height) && !double.IsInfinity(installWindow.Height) && installWindow.Height >= 200.0)
            {
                height = installWindow.Height;
            }

            string setupPath = Path.Combine(outputDir, "setup.png");
            string uninstallPath = Path.Combine(outputDir, "uninstall.png");

            RenderWindowContent(installWindow, width, height, setupPath);
            RenderWindowContent(uninstallWindow, width, height, uninstallPath);

            AssertPng(setupPath, width, height);
            AssertPng(uninstallPath, width, height);
            Console.WriteLine("已输出 " + setupPath);
            Console.WriteLine("已输出 " + uninstallPath);
        }

        private static void CollectLogical<T>(DependencyObject node, List<T> results) where T : DependencyObject
        {
            if (node == null)
            {
                return;
            }
            T typed = node as T;
            if (typed != null)
            {
                results.Add(typed);
            }
            foreach (object child in LogicalTreeHelper.GetChildren(node))
            {
                DependencyObject childNode = child as DependencyObject;
                if (childNode != null)
                {
                    CollectLogical(childNode, results);
                }
            }
        }

        private static ComboBox FindComboByFirstItem(List<ComboBox> combos, string firstItem)
        {
            if (combos == null)
            {
                return null;
            }
            for (int i = 0; i < combos.Count; i++)
            {
                ComboBox combo = combos[i];
                if (combo != null && combo.Items.Count > 0 &&
                    string.Equals(combo.Items[0] as string, firstItem, StringComparison.Ordinal))
                {
                    return combo;
                }
            }
            return null;
        }

        private static Button FindButtonByContent(List<Button> buttons, string content)
        {
            if (buttons == null)
            {
                return null;
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                Button button = buttons[i];
                if (button != null && string.Equals(button.Content as string, content, StringComparison.Ordinal))
                {
                    return button;
                }
            }
            return null;
        }

        private static Button FindButtonByPrefix(List<Button> buttons, string prefix)
        {
            if (buttons == null)
            {
                return null;
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                Button button = buttons[i];
                if (button == null)
                {
                    continue;
                }
                string text = button.Content as string;
                if (text != null && text.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return button;
                }
            }
            return null;
        }

        private static LayoutView FindOverviewLayoutView(DependencyObject root)
        {
            List<LayoutView> views = new List<LayoutView>();
            CollectLogical(root, views);
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i] != null && views[i].ShowScreenLabels)
                {
                    return views[i];
                }
            }
            return null;
        }

        private static bool HasTextContaining(List<TextBlock> texts, string part)
        {
            for (int i = 0; i < texts.Count; i++)
            {
                string value = texts[i].Text ?? "";
                if (value.IndexOf(part, StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static Color HexColor(string hex)
        {
            string text = (hex ?? "").TrimStart('#');
            byte r = byte.Parse(text.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte g = byte.Parse(text.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte b = byte.Parse(text.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return Color.FromRgb(r, g, b);
        }

        private static void CheckEqualColor(string expectedHex, Color actual, string label)
        {
            Color expected = HexColor(expectedHex);
            Check(expected.R == actual.R && expected.G == actual.G && expected.B == actual.B,
                label + " 期望=" + expectedHex + " 实际=#" + actual.R.ToString("X2", CultureInfo.InvariantCulture) +
                actual.G.ToString("X2", CultureInfo.InvariantCulture) +
                actual.B.ToString("X2", CultureInfo.InvariantCulture));
        }

        private static double ContrastRatio(Color a, Color b)
        {
            double la = RelativeLuminance(a);
            double lb = RelativeLuminance(b);
            double high = Math.Max(la, lb);
            double low = Math.Min(la, lb);
            return (high + 0.05) / (low + 0.05);
        }

        private static double RelativeLuminance(Color c)
        {
            double r = ChannelLuminance(c.R / 255.0);
            double g = ChannelLuminance(c.G / 255.0);
            double b = ChannelLuminance(c.B / 255.0);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        private static double ChannelLuminance(double value)
        {
            if (value <= 0.03928)
            {
                return value / 12.92;
            }
            return Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        private static void RenderElementOnWhite(UIElement element, double width, double height)
        {
            Check(element != null, "待渲染控件不能为空");
            ApplyTemplatesDeep(element);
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
            RenderTargetBitmap bitmap = new RenderTargetBitmap(pixelW, pixelH, 96.0, 96.0, PixelFormats.Pbgra32);
            DrawingVisual backgroundVisual = new DrawingVisual();
            using (DrawingContext dc = backgroundVisual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0.0, 0.0, width, height));
            }
            bitmap.Render(backgroundVisual);
            bitmap.Render(element);
            bool hasVisible;
            int different;
            AnalyzeBitmap(bitmap, out hasVisible, out different);
            Check(hasVisible, "布局预览离屏渲染应有可见内容");
            Check(different >= 32, "布局预览离屏渲染应有足够颜色变化");
        }

        private static Layout MakePreviewDualLayout(int primaryIcons, int secondaryIcons)
        {
            Layout layout = new Layout();
            layout.Utc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
            layout.Size = 48;
            layout.Snap = true;
            layout.Source = Layout.SourceManualCommon;
            Display primary = MakePreviewDisplay("PREV-P", "上方主屏", true, 0, 0, 1920, 1080);
            Display secondary = MakePreviewDisplay("PREV-S", "下方副屏", false, 0, 1080, 1280, 1024);
            layout.Screens = new List<Display>();
            layout.Screens.Add(primary);
            layout.Screens.Add(secondary);
            layout.Icons = new List<IconItem>();
            AddPreviewIcons(layout, primary, primaryIcons, "P");
            AddPreviewIcons(layout, secondary, secondaryIcons, "S");
            return layout;
        }

        private static Display MakePreviewDisplay(string id, string name, bool primary,
            int x, int y, int w, int h)
        {
            Display d = new Display();
            d.Id = id;
            d.Name = name;
            d.Primary = primary;
            d.X = x;
            d.Y = y;
            d.W = w;
            d.H = h;
            d.Dpi = 96;
            d.StepX = 75;
            d.StepY = 84;
            d.OriginX = 10;
            d.OriginY = 8;
            return d;
        }

        private static void AddPreviewIcons(Layout layout, Display d, int count, string prefix)
        {
            if (count <= 0)
            {
                return;
            }
            int cols = Math.Max(1, (d.W - d.OriginX) / d.StepX);
            for (int i = 0; i < count; i++)
            {
                IconItem icon = new IconItem();
                icon.Id = prefix + "-ICON-" + i.ToString(CultureInfo.InvariantCulture);
                icon.Path = "C:\\演示\\" + prefix + "-" + i.ToString(CultureInfo.InvariantCulture);
                icon.Label = "演示图标 " + prefix + " " + i.ToString(CultureInfo.InvariantCulture);
                icon.Screen = d.Id;
                icon.X = d.OriginX + (i % cols) * d.StepX;
                icon.Y = d.OriginY + (i / cols) * d.StepY;
                layout.Icons.Add(icon);
            }
        }

        private static void TestInstallPagePathControls()
        {
            if (Application.Current == null)
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            GuiweiSetup.SetupWindow installWindow = new GuiweiSetup.SetupWindow(false);
            DependencyObject root = installWindow.Content as DependencyObject;
            Check(root != null, "安装窗口应包含界面内容");

            List<CheckBox> checkBoxes = new List<CheckBox>();
            List<TextBox> textBoxes = new List<TextBox>();
            List<Button> buttons = new List<Button>();
            CollectLogical(root, checkBoxes);
            CollectLogical(root, textBoxes);
            CollectLogical(root, buttons);

            CheckEqualInt(0, checkBoxes.Count, "安装页不应包含任何勾选框");
            CheckEqualInt(1, textBoxes.Count, "安装页应包含安装路径输入框");
            TextBox pathBox = textBoxes[0];
            Check(pathBox.IsEnabled, "安装路径输入框应可用");
            Check(!pathBox.IsReadOnly, "安装路径输入框应可直接编辑");
            CheckEqual(GuiweiSetup.InstallPath.Current, pathBox.Text, "安装路径输入框默认显示当前安装目录");

            string customPath = "D:\\归位 测试 路径";
            pathBox.Text = customPath;
            CheckEqual(customPath, pathBox.Text, "安装路径输入框应可修改");

            Button browse = null;
            Button restoreDefault = null;
            for (int i = 0; i < buttons.Count; i++)
            {
                string label = buttons[i].Content as string;
                if (string.Equals(label, "浏览…", StringComparison.Ordinal))
                {
                    browse = buttons[i];
                }
                else if (string.Equals(label, "恢复默认", StringComparison.Ordinal))
                {
                    restoreDefault = buttons[i];
                }
            }
            Check(browse != null, "安装页应保留浏览按钮");
            Check(restoreDefault != null, "安装页应保留恢复默认按钮");
            Check(browse.IsEnabled, "浏览按钮应可用");

            restoreDefault.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CheckEqual(GuiweiSetup.InstallPath.Default, pathBox.Text, "点击恢复默认应恢复默认安装路径");
        }

        private static void RenderWindowContent(Window window, double width, double height, string path)
        {
            if (window == null)
            {
                throw new Exception("断言失败: 待渲染窗口为空");
            }
            UIElement content = window.Content as UIElement;
            if (content == null)
            {
                throw new Exception("断言失败: 窗口 Content 不是 UIElement");
            }
            if (width < 1.0)
            {
                width = 1.0;
            }
            if (height < 1.0)
            {
                height = 1.0;
            }

            ApplyTemplatesDeep(content);
            content.Measure(new Size(width, height));
            content.Arrange(new Rect(0.0, 0.0, width, height));
            content.UpdateLayout();
            ApplyTemplatesDeep(content);
            content.InvalidateMeasure();
            content.InvalidateArrange();
            content.Measure(new Size(width, height));
            content.Arrange(new Rect(0.0, 0.0, width, height));
            content.UpdateLayout();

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

            Brush background = window.Background;
            if (background == null)
            {
                background = Brushes.White;
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(pixelW, pixelH, 96.0, 96.0, PixelFormats.Pbgra32);
            DrawingVisual backgroundVisual = new DrawingVisual();
            using (DrawingContext dc = backgroundVisual.RenderOpen())
            {
                dc.DrawRectangle(background, null, new Rect(0.0, 0.0, width, height));
            }
            bitmap.Render(backgroundVisual);
            bitmap.Render(content);

            bool hasVisible;
            int different;
            AnalyzeBitmap(bitmap, out hasVisible, out different);
            Check(hasVisible, "离屏渲染结果应有不透明内容: " + path);
            Check(different >= 32, "离屏渲染结果应有足够颜色变化: " + path + " different=" +
                different.ToString(CultureInfo.InvariantCulture));

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                encoder.Save(stream);
            }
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
                fe.ApplyTemplate();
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
                DependencyObject child = VisualTreeHelper.GetChild(node, i);
                if (child != null)
                {
                    ApplyTemplatesDeep(child);
                }
            }
        }

        private static void AnalyzeBitmap(RenderTargetBitmap bitmap, out bool hasVisible, out int different)
        {
            int w = bitmap.PixelWidth;
            int h = bitmap.PixelHeight;
            hasVisible = false;
            different = 0;
            if (w <= 0 || h <= 0)
            {
                return;
            }
            int stride = w * 4;
            byte[] pixels = new byte[stride * h];
            bitmap.CopyPixels(pixels, stride, 0);
            int total = w * h;
            int opaque = 0;
            bool hasFirst = false;
            byte b0 = 0;
            byte g0 = 0;
            byte r0 = 0;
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
            hasVisible = opaque >= (total * 3) / 4;
        }

        private static void AssertPng(string path, double width, double height)
        {
            Check(File.Exists(path), "应生成截图文件: " + path);
            FileInfo info = new FileInfo(path);
            Check(info.Length > 1024, "截图文件不应为空: " + path + " bytes=" + info.Length.ToString(CultureInfo.InvariantCulture));
            byte[] bytes = File.ReadAllBytes(path);
            byte[] signature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            Check(bytes.Length >= 8, "PNG 文件头长度不足: " + path);
            for (int i = 0; i < signature.Length; i++)
            {
                Check(bytes[i] == signature[i], "PNG 文件头无效: " + path + " index=" + i.ToString(CultureInfo.InvariantCulture));
            }
            int expectedW = (int)Math.Ceiling(width);
            int expectedH = (int)Math.Ceiling(height);
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                PngBitmapDecoder decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                Check(decoder.Frames != null && decoder.Frames.Count > 0, "PNG 应可解码: " + path);
                BitmapFrame frame = decoder.Frames[0];
                CheckEqualInt(expectedW, frame.PixelWidth, "截图宽度: " + path);
                CheckEqualInt(expectedH, frame.PixelHeight, "截图高度: " + path);
            }
        }
    }
}
