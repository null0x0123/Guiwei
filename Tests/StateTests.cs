using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Guiwei;

public static class StateTests
{
    private static int checks;
    private static long baseTicks;

    private static void Check(bool ok, string name)
    {
        checks++;
        if (!ok)
        {
            throw new Exception("FAIL: " + name);
        }
    }

    public static int Run(string tempDir)
    {
        if (tempDir == null || tempDir.Trim().Length == 0)
        {
            throw new ArgumentException("tempDir is required", "tempDir");
        }
        checks = 0;
        baseTicks = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
        string root = Path.Combine(Path.GetFullPath(tempDir), "state-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            TestFreshLoad(root);
            TestKeys(root);
            TestActiveAndSetActive(root);
            TestGenericLayoutMatching(root);
            TestFingerprint(root);
            TestStorage(root);
            TestSamplerDefaultAndNoRepeat(root);
            TestSamplerGapAndBoundary(root);
            TestSamplerChangePauseBackwardReset(root);
            TestSamplerCustomOptions(root);
            TestSamplerHistoryLimitAndDuplicates(root);
            TestHistorySourcesAndLimits(root);
            TestMotionDefaultsAndRoundTrip(root);
        }
        finally
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch
            {
            }
        }
        return checks;
    }

    private static void TestFreshLoad(string root)
    {
        string dir = Path.Combine(root, "fresh");
        Library lib = State.Load(dir);
        Check(lib != null, "fresh load returns library");
        Check(lib.Settings != null && lib.Settings.Poll == 10 && lib.Settings.Stable == 60, "fresh defaults poll/stable");
        Check(lib.Settings.Hotkey == "Ctrl+Alt+Shift+D" && !lib.Settings.Paused, "fresh defaults hotkey/paused");
        Check(lib.Settings.Motion == 1, "fresh defaults motion");
        Check(lib.Common == null && lib.Undo == null, "fresh common/undo null");
        Check(lib.Profiles != null && lib.Profiles.Count == 0, "fresh profiles empty");
        Check(lib.History != null && lib.History.Count == 0, "fresh history empty");
    }

    private static void TestKeys(string root)
    {
        Layout a = new Layout();
        a.Screens.Add(MakeDisplay("B", false, 0, 0, 1920, 1080, 96, 100, 100, 10, 10));
        a.Screens.Add(MakeDisplay("A", true, 1920, 0, 2560, 1440, 144, 120, 110, 20, 30));

        Layout b = new Layout();
        b.Screens.Add(MakeDisplay("A", true, -500, 77, 800, 600, 96, 33, 44, 55, 66));
        b.Screens.Add(MakeDisplay("B", false, 10, 20, 640, 480, 120, 70, 80, 90, 100));
        b.Screens[0].Name = "临时名称";
        b.Screens[1].Name = "另一个名称";

        Check(State.Key(a) == State.Key(b), "key ignores order, resolution, dpi, name and offsets");

        Layout c = new Layout();
        c.Screens.Add(MakeDisplay("A", false, 0, 0, 100, 100, 96, 10, 10, 0, 0));
        c.Screens.Add(MakeDisplay("B", true, 0, 0, 100, 100, 96, 10, 10, 0, 0));
        Check(State.Key(a) != State.Key(c), "key changes when primary screen changes");

        Layout d = new Layout();
        d.Screens.Add(MakeDisplay("A", true, 0, 0, 100, 100, 96, 10, 10, 0, 0));
        d.Screens.Add(MakeDisplay("B", false, 0, 0, 100, 100, 96, 10, 10, 0, 0));
        d.Screens.Add(MakeDisplay("C", false, 0, 0, 100, 100, 96, 10, 10, 0, 0));
        Check(State.Key(a) != State.Key(d), "key changes when screen id set changes");

        Layout e = new Layout();
        e.Screens.Add(MakeDisplay("A", true, 0, 0, 100, 100, 96, 10, 10, 0, 0));
        Check(State.Key(a) != State.Key(e), "key changes when a screen is removed");
        Check(State.Key(null) == State.Key(new Layout()), "key null layout deterministic");
        Check(State.Key(a) == State.Key(a), "key repeatable");
    }

    private static void TestActiveAndSetActive(string root)
    {
        Layout currentA = new Layout();
        currentA.Screens.Add(MakeDisplay("S1", true, 0, 0, 1920, 1080, 96, 100, 100, 10, 10));
        string keyA = State.Key(currentA);

        Layout currentB = new Layout();
        currentB.Screens.Add(MakeDisplay("S2", true, 0, 0, 1920, 1080, 96, 100, 100, 10, 10));

        Layout common = MakeLayout("common", 11);
        common.Screens[0].Id = common.Icons[0].Screen = "S1";
        Layout savedA = Codec.Copy<Layout>(common);
        savedA.Size = 22;
        Library lib = new Library();
        lib.Common = common;
        lib.Undo = MakeLayout("undo", 44);
        lib.Profiles.Add(new Profile { Key = "unrelated", Title = "其它", Saved = MakeLayout("other", 33) });
        Check(State.Active(lib, currentA) == common, "legacy standard matches original display");
        Layout mappedB = State.Active(lib, currentB);
        Check(mappedB != null && mappedB.Screens.Count == 1 && mappedB.Icons[0].Screen == "S2",
            "legacy common maps to different monitor with same dimensions");
        State.SetActive(lib, currentA, savedA);
        savedA.Size = 999;
        Check(State.Active(lib, currentA).Size == 22, "profile is a deep copy and overrides legacy common");
        Check(lib.Profiles.Count == 2 && lib.Profiles[1].Key == keyA, "new profile keyed by current display");
        Layout newA = Codec.Copy<Layout>(common);
        newA.Size = 55;
        State.SetActive(lib, currentA, newA);
        Check(lib.Profiles.Count == 2 && State.Active(lib,currentA).Size == 55, "re-save updates without duplication");
        Layout newB = MakeLayout("newB", 66);
        newB.Screens[0].Id = newB.Icons[0].Screen = "S2";
        State.SetActive(lib, currentB, newB);
        Check(lib.Common.Size == 11 && lib.Common.Icons[0].Id == "common", "legacy default preserved");
        Check(lib.Profiles[0].Saved.Size == 33, "other saved standards preserved");
        Check(lib.Undo.Size == 44 && lib.Undo.Icons[0].Id == "undo", "undo preserved");
        Check(State.Active(lib, currentB).Size == 66 && State.Active(lib,currentA).Size == 55, "independent standards");
        bool rejected=false;
        try { State.SetActive(lib,currentB,newA); } catch(InvalidOperationException) { rejected=true; }
        Check(rejected && State.Active(lib,currentB).Size == 66, "reject accidental cross-display save");
        var dual=Codec.Copy<Layout>(newB);
        dual.Screens.Add(MakeDisplay("S1", false, -2560,0,2560,1440,144,100,100,18,2));
        Layout mappedDual = State.Active(lib, dual);
        Check(mappedDual != null && mappedDual.Screens.Count == 1 && mappedDual.Icons[0].Screen == "S2",
            "single common maps to primary of dual screens");
        State.SetActive(lib,dual,dual);
        var roundTrip=Path.Combine(root,"per-display");
        State.Save(roundTrip,lib);
        Library loaded=State.Load(roundTrip);
        Check(loaded.Profiles.Count==4 && State.Active(loaded,dual).Screens.Count==2,"persisted dual layout");
        Check(State.Active(loaded,currentA).Size==55 && State.Active(loaded,currentB).Size==66,"both single-screen standards survive reload");
        Check(loaded.Common.Size==11 && loaded.Undo.Size==44,"legacy standard and undo survive reload");
        dual.Screens.Reverse();
        dual.Screens[0].Dpi=168;
        dual.Screens[0].W=1920;
        Check(State.Active(lib,dual)!=null, "same monitor set across reorder, resolution and DPI");
        string dualKeyBefore=State.Key(dual);
        Profile dualProfile=lib.Profiles.Find(x=>x!=null && x.Key==dualKeyBefore);
        Layout savedDual=dualProfile.Saved;
        string savedDualFp=State.Fingerprint(savedDual);
        dual.Screens[0].Primary=true; dual.Screens[1].Primary=false;
        Layout adapted=State.Active(lib,dual);
        Check(adapted!=null && State.Key(adapted)==State.Key(dual), "different primary adapts to current monitors");
        Check(!object.ReferenceEquals(adapted,savedDual) && State.Fingerprint(savedDual)==savedDualFp,
            "different primary leaves saved standard unchanged");
        Library fallback = new Library();
        fallback.Common = common;
        fallback.Profiles.Add(new Profile { Key = keyA, Title = "空", Saved = null });
        Check(object.ReferenceEquals(State.Active(fallback, currentA), common), "matching legacy fallback");
    }

    private static void TestGenericLayoutMatching(string root)
    {
        Layout common = PairLayout("OLD-MAIN", "OLD-SEC", 48);
        string commonFp = State.Fingerprint(common);
        Library lib = new Library();
        lib.Common = common;
        Layout current = PairLayout("NEW-MAIN", "NEW-SEC", 48);

        Layout mapped = State.Active(lib, current);
        Check(mapped != null && !object.ReferenceEquals(mapped, common) && mapped.Screens.Count == 2,
            "generic mapping copies common and keeps source screen count");
        Check(IconScreen(mapped, "main") == "NEW-MAIN", "new primary inherits old primary");
        Check(IconScreen(mapped,"sec")=="NEW-SEC" && ProjectedScreen(mapped,current,"sec")=="NEW-SEC",
            "a replacement screen takes the matching secondary role");
        Check(State.Fingerprint(common) == commonFp && lib.Profiles.Count == 0 && lib.History.Count == 0,
            "generic mapping leaves saved data unchanged");
        mapped.Size = 999;
        mapped.Screens[0].Id = "CHANGED";
        Layout mappedAgain = State.Active(lib, current);
        Check(mappedAgain != null && mappedAgain.Size == 48 &&
              IconScreen(mappedAgain, "main") == "NEW-MAIN" &&
              State.Fingerprint(common) == commonFp,
            "mutating active layout does not pollute common");

        string storeDir = Path.Combine(root, "generic");
        State.Save(storeDir, lib);
        Library stored = State.Load(storeDir);
        Check(stored.Common != null && State.Fingerprint(stored.Common) == commonFp &&
              stored.Profiles.Count == 0,
            "generic mapping does not pollute persisted library");
        Layout storedMapped = State.Active(stored, current);
        Check(storedMapped != null && IconScreen(storedMapped, "main") == "NEW-MAIN",
            "loaded common still maps across devices");

        Layout savedStandard = PairLayout("NEW-MAIN", "NEW-SEC", 55);
        State.SetActive(lib, current, savedStandard);
        Check(lib.Common != null && State.Fingerprint(lib.Common) == commonFp &&
              lib.Profiles.Count == 1 && lib.Profiles[0].Key == State.Key(current),
            "SetActive still saves only dedicated and leaves common unchanged");
        Check(State.Fingerprint(State.Active(lib, current)) == State.Fingerprint(savedStandard),
            "saved dedicated beats common for exact current screens");

        Layout singleCommon = new Layout();
        singleCommon.Size = 48;
        singleCommon.Snap = true;
        singleCommon.Screens.Add(TestScreen("ONE-OLD", true));
        singleCommon.Icons.Add(MakeIcon("only", "ONE-OLD", 40, 50));
        Library singleLib = new Library();
        singleLib.Common = singleCommon;
        Layout pairCurrent = PairLayout("PAIR-MAIN", "PAIR-SEC", 48);
        Layout expanded = State.Active(singleLib, pairCurrent);
        Check(expanded != null && expanded.Screens.Count == 1 &&
              IconScreen(expanded, "only") == "PAIR-MAIN",
            "single common keeps one screen when current has more screens");

        Layout threeCommon = new Layout();
        threeCommon.Size = 48;
        threeCommon.Snap = true;
        threeCommon.Screens.Add(TestScreen("T-MAIN", true));
        threeCommon.Screens.Add(TestScreen("T-KNOWN", false));
        threeCommon.Screens.Add(TestScreen("T-LOST", false));
        threeCommon.Icons.Add(MakeIcon("tp", "T-MAIN", 40, 50));
        threeCommon.Icons.Add(MakeIcon("tk", "T-KNOWN", 40, 50));
        threeCommon.Icons.Add(MakeIcon("tl", "T-LOST", 40, 50));
        Library threeLib = new Library();
        threeLib.Common = threeCommon;

        Layout solo = new Layout();
        solo.Size = 48;
        solo.Snap = true;
        solo.Screens.Add(TestScreen("SOLO-MAIN", true));
        solo.Icons.Add(MakeIcon("tp", "SOLO-MAIN", 40, 50));
        solo.Icons.Add(MakeIcon("tk", "SOLO-MAIN", 140, 50));
        solo.Icons.Add(MakeIcon("tl", "SOLO-MAIN", 240, 50));
        Layout reduced = State.Active(threeLib, solo);
        Check(reduced != null && reduced.Screens.Count == 3 &&
              IconScreen(reduced, "tp") == "SOLO-MAIN",
            "multi-screen common keeps source screen count on fewer screens");
        string ph1 = IconScreen(reduced, "tk");
        string ph2 = IconScreen(reduced, "tl");
        Check(ph1 != null && ph2 != null && ph1 != ph2 &&
              ph1 != "SOLO-MAIN" && ph2 != "SOLO-MAIN" &&
              HasScreenId(reduced, ph1) && HasScreenId(reduced, ph2),
            "multiple unmatched old secondaries keep independent placeholders");
        Check(ProjectedScreen(reduced, solo, "tk") == "SOLO-MAIN" &&
              ProjectedScreen(reduced, solo, "tl") == "SOLO-MAIN",
            "unmatched old secondaries merge into current primary");

        Layout swapCommon = PairLayout("OLD-P", "OLD-S", 48);
        Library swapLib = new Library();
        swapLib.Common = swapCommon;
        Layout swapCurrent = new Layout();
        swapCurrent.Size = 48;
        swapCurrent.Snap = true;
        swapCurrent.Screens.Add(TestScreen("OLD-P", false));
        swapCurrent.Screens.Add(TestScreen("OLD-S", true));
        swapCurrent.Icons.Add(MakeIcon("main", "OLD-P", 40, 50));
        swapCurrent.Icons.Add(MakeIcon("sec", "OLD-S", 40, 50));
        Layout swapped = State.Active(swapLib, swapCurrent);
        Check(swapped != null && swapped.Screens.Count == 2 &&
              IconScreen(swapped, "main") == "OLD-S" &&
              IconScreen(swapped, "sec") == "OLD-P",
            "old primary becomes secondary and new primary inherits old primary");
        Check(ProjectedScreen(swapped, swapCurrent, "main") == "OLD-S" &&
              ProjectedScreen(swapped, swapCurrent, "sec") == "OLD-P",
            "role swap projects onto matching current screens");

        Layout orderCommon = PairLayout("ORD-P", "ORD-S", 48);
        orderCommon.Screens.Reverse();
        Library orderLib = new Library();
        orderLib.Common = orderCommon;
        Layout orderCurrent1 = new Layout();
        orderCurrent1.Size = 48;
        orderCurrent1.Snap = true;
        orderCurrent1.Screens.Add(TestScreen("ORD-NEW", true));
        orderCurrent1.Screens.Add(TestScreen("ORD-S", false));
        orderCurrent1.Icons.Add(MakeIcon("main", "ORD-NEW", 40, 50));
        orderCurrent1.Icons.Add(MakeIcon("sec", "ORD-S", 40, 50));
        Layout orderCurrent2 = new Layout();
        orderCurrent2.Size = 48;
        orderCurrent2.Snap = true;
        orderCurrent2.Screens.Add(TestScreen("ORD-S", false));
        orderCurrent2.Screens.Add(TestScreen("ORD-NEW", true));
        orderCurrent2.Icons.Add(MakeIcon("main", "ORD-NEW", 40, 50));
        orderCurrent2.Icons.Add(MakeIcon("sec", "ORD-S", 40, 50));
        Layout order1 = State.Active(orderLib, orderCurrent1);
        Layout order2 = State.Active(orderLib, orderCurrent2);
        Check(order1 != null && order2 != null &&
              State.Fingerprint(order1) == State.Fingerprint(order2) &&
              IconScreen(order1, "main") == "ORD-NEW" &&
              IconScreen(order1, "sec") == "ORD-S" &&
              IconScreen(order2, "main") == "ORD-NEW" &&
              IconScreen(order2, "sec") == "ORD-S",
            "generic mapping ignores screen enumeration order");

        Layout currentPriority = PairLayout("P-A", "P-B", 48);
        Layout exactDedicated = PairLayout("P-A", "P-B", 31);
        Layout adaptedDedicated = PairLayout("P-B", "P-A", 32);
        string adaptedFp = State.Fingerprint(adaptedDedicated);
        Layout commonPriority = PairLayout("P-A", "P-B", 33);
        Library priorityLib = new Library();
        priorityLib.Common = commonPriority;
        priorityLib.Profiles.Add(new Profile { Key = State.Key(adaptedDedicated), Title = "adapt", Saved = adaptedDedicated });
        priorityLib.Profiles.Add(new Profile { Key = State.Key(exactDedicated), Title = "exact", Saved = exactDedicated });
        Layout exactChosen = State.Active(priorityLib, currentPriority);
        Check(exactChosen != null && exactChosen.Size == 31 &&
              IconScreen(exactChosen, "main") == "P-A" &&
              IconScreen(exactChosen, "sec") == "P-B",
            "exact dedicated beats primary adaptation and common");
        Library adaptLib = new Library();
        adaptLib.Common = commonPriority;
        adaptLib.Profiles.Add(new Profile { Key = State.Key(adaptedDedicated), Title = "adapt", Saved = adaptedDedicated });
        Layout adaptedChosen = State.Active(adaptLib, currentPriority);
        Check(adaptedChosen != null && adaptedChosen.Size == 32 &&
              State.Key(adaptedChosen) == State.Key(currentPriority) &&
              IconScreen(adaptedChosen, "main") == "P-A" &&
              IconScreen(adaptedChosen, "sec") == "P-B",
            "dedicated primary adaptation beats common");
        Check(State.Fingerprint(adaptedDedicated) == adaptedFp,
            "dedicated adaptation leaves saved profile unchanged");
        Library dedicatedOnly = new Library();
        dedicatedOnly.Profiles.Add(new Profile { Key = State.Key(exactDedicated), Title = "only", Saved = exactDedicated });
        Layout otherDevice = PairLayout("OTHER-A", "OTHER-B", 48);
        Check(State.Active(dedicatedOnly, otherDevice) == null,
            "dedicated without common never applies across devices");

        Layout knownCurrent = new Layout();
        knownCurrent.Size = 48;
        knownCurrent.Snap = true;
        knownCurrent.Screens.Add(TestScreen("N-MAIN", true));
        knownCurrent.Screens.Add(TestScreen("T-KNOWN", false));
        knownCurrent.Screens.Add(TestScreen("N-EXTRA", false));
        knownCurrent.Icons.Add(MakeIcon("tp", "N-MAIN", 40, 50));
        knownCurrent.Icons.Add(MakeIcon("tk", "T-KNOWN", 40, 50));
        knownCurrent.Icons.Add(MakeIcon("tl", "N-EXTRA", 40, 50));
        Layout knownMapped = State.Active(threeLib, knownCurrent);
        Check(knownMapped != null && knownMapped.Screens.Count == 3 &&
              IconScreen(knownMapped, "tp") == "N-MAIN" &&
              IconScreen(knownMapped, "tk") == "T-KNOWN",
            "three-screen mapping recognizes known secondary id");
        Check(ProjectedScreen(knownMapped, knownCurrent, "tp") == "N-MAIN" &&
              ProjectedScreen(knownMapped, knownCurrent, "tk") == "T-KNOWN" &&
              ProjectedScreen(knownMapped, knownCurrent, "tl") == "N-EXTRA",
            "three-screen projection keeps known secondary and uses the remaining replacement");

        Layout duplicateCurrent = new Layout();
        duplicateCurrent.Size = 48;
        duplicateCurrent.Snap = true;
        duplicateCurrent.Screens.Add(TestScreen("DUP", true));
        duplicateCurrent.Screens.Add(TestScreen("DUP", false));
        duplicateCurrent.Icons.Add(MakeIcon("main", "DUP", 40, 50));
        Library duplicateLib = new Library();
        duplicateLib.Common = singleCommon;
        Check(State.Active(duplicateLib, duplicateCurrent) == null,
            "duplicate current screen ids rejected");
        Layout duplicateCommon = new Layout();
        duplicateCommon.Size = 48;
        duplicateCommon.Snap = true;
        duplicateCommon.Screens.Add(TestScreen("SRC", true));
        duplicateCommon.Screens.Add(TestScreen("SRC", false));
        duplicateCommon.Icons.Add(MakeIcon("main", "SRC", 40, 50));
        Library duplicateSourceLib = new Library();
        duplicateSourceLib.Common = duplicateCommon;
        Check(State.Active(duplicateSourceLib, current) == null,
            "duplicate source screen ids rejected");
    }

    private static void TestFingerprint(string root)
    {
        Layout a = MakeLayout("base", 48);
        a.Screens.Clear();
        a.Screens.Add(MakeDisplay("D1", true, 0, 0, 1920, 1080, 96, 100, 100, 10, 20));
        a.Screens.Add(MakeDisplay("D2", false, 1920, 0, 1280, 1024, 120, 110, 120, 30, 40));
        a.Icons.Clear();
        a.Icons.Add(MakeIcon("i1", "D1", 10, 20));
        a.Icons.Add(MakeIcon("i2", "D2", 30, 40));
        a.Utc = 12345;
        a.Screens[0].Name = "办公屏";
        a.Screens[1].Name = "副屏";
        a.Icons[0].Path = "C:\\a";
        a.Icons[0].Label = "标签A";

        Layout b = Codec.Copy<Layout>(a);
        b.Utc = 99999;
        b.Screens[0].Name = "临时一";
        b.Screens[1].Name = "临时二";
        b.Icons[0].Path = "D:\\changed";
        b.Icons[0].Label = "标签B";
        b.Screens.Reverse();
        b.Icons.Reverse();
        Check(State.Fingerprint(a) == State.Fingerprint(b), "fingerprint ignores utc, names, path/label and order");
        Check(State.Fingerprint(a).Length == 64, "fingerprint is sha256 hex");
        Check(State.Fingerprint(a) == State.Fingerprint(Codec.Copy<Layout>(a)), "fingerprint deterministic");
        Layout sourceCopy = Codec.Copy<Layout>(a);
        sourceCopy.Source = Layout.SourceManualCommon;
        Check(State.Fingerprint(a) == State.Fingerprint(sourceCopy), "fingerprint ignores history source");
        sourceCopy.Source = Layout.SourceManualDedicated;
        Check(State.Fingerprint(a) == State.Fingerprint(sourceCopy), "fingerprint ignores dedicated source");

        Layout t = Codec.Copy<Layout>(a);
        t.Icons[0].Id = "changed";
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes icon id");
        t = Codec.Copy<Layout>(a);
        t.Icons[0].Screen = "D2";
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes icon screen");
        t = Codec.Copy<Layout>(a);
        t.Icons[0].X++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes icon x");
        t = Codec.Copy<Layout>(a);
        t.Icons[0].Y++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes icon y");

        t = Codec.Copy<Layout>(a);
        t.Size++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes icon size");
        t = Codec.Copy<Layout>(a);
        t.Auto = !t.Auto;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes auto");
        t = Codec.Copy<Layout>(a);
        t.Snap = !t.Snap;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes snap");

        t = Codec.Copy<Layout>(a);
        t.Screens[0].Id = "DX";
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes display id");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].Primary = false;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes display primary");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].X++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes display x");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].Y++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes display y");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].W++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes display width");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].H++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes display height");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].Dpi++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes display dpi");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].StepX++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes step x");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].StepY++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes step y");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].OriginX++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes origin x");
        t = Codec.Copy<Layout>(a);
        t.Screens[0].OriginY++;
        Check(State.Fingerprint(a) != State.Fingerprint(t), "fingerprint includes origin y");

        Check(State.Fingerprint(null) == State.Fingerprint(new Layout()), "fingerprint null layout deterministic");
    }

    private static void TestStorage(string root)
    {
        string dir = Path.Combine(root, "store");
        Library lib1 = MakeLibrary("v1", 10);
        Library lib2 = MakeLibrary("v2", 20);
        Library lib3 = MakeLibrary("v3", 30);
        lib1.Settings.Motion = 2;
        lib1.History[0].Source = Layout.SourceManualDedicated;

        State.Save(dir, lib1);
        string primary = Path.Combine(dir, "guiwei.dat");
        string backup = Path.Combine(dir, "guiwei.bak");
        Check(File.Exists(primary), "save creates primary file");
        Check(File.Exists(backup), "save creates backup file");
        Check(Directory.GetFiles(dir).Length == 2, "save leaves no temporary files");
        Library loaded = State.Load(dir);
        Check(loaded.Common != null && loaded.Common.Icons[0].Id == "v1" && loaded.Common.Size == 10, "roundtrip v1");
        Check(loaded.Settings.Hotkey == "Ctrl+Alt+Shift+D" && loaded.Settings.Poll == 3, "roundtrip options");
        Check(loaded.Settings.Motion == 2, "roundtrip motion option");
        Check(loaded.Profiles.Count == 1 && loaded.Profiles[0].Saved.Icons[0].Id == "v1", "roundtrip profile");
        Check(loaded.History.Count == 1 && loaded.History[0].Icons[0].Id == "v1", "roundtrip history");
        Check(loaded.History[0].Source == Layout.SourceManualDedicated, "roundtrip history source");
        Check(loaded.Undo != null && loaded.Undo.Icons[0].Id == "v1", "roundtrip undo");

        State.Save(dir, lib2);
        Library loaded2 = State.Load(dir);
        Check(loaded2.Common.Icons[0].Id == "v2" && loaded2.Common.Size == 20, "roundtrip v2");

        File.WriteAllBytes(primary, new byte[] { 1, 2, 3, 4 });
        Library recovered = State.Load(dir);
        Check(recovered.Common.Icons[0].Id == "v1" && recovered.Common.Size == 10, "corrupt primary loads previous backup");

        State.Save(dir, lib2);
        Library recoveredAgain = State.Load(dir);
        Check(recoveredAgain.Common.Icons[0].Id == "v2", "save replaces corrupt primary when backup is valid");
        Library preserved = State.Load(dir);
        File.WriteAllBytes(primary, Encoding.UTF8.GetBytes("broken primary data"));
        preserved = State.Load(dir);
        Check(preserved.Common.Icons[0].Id == "v1", "corrupt primary save preserved old valid backup");

        byte[] badPrimary = Encoding.UTF8.GetBytes("bad-primary");
        byte[] badBackup = Encoding.UTF8.GetBytes("bad-backup");
        File.WriteAllBytes(primary, badPrimary);
        File.WriteAllBytes(backup, badBackup);
        bool loadThrew = false;
        try
        {
            State.Load(dir);
        }
        catch (InvalidDataException)
        {
            loadThrew = true;
        }
        Check(loadThrew, "load throws when both files corrupt");

        bool saveThrew = false;
        try
        {
            State.Save(dir, lib3);
        }
        catch (InvalidDataException)
        {
            saveThrew = true;
        }
        Check(saveThrew, "save refuses to overwrite when both files corrupt");
        Check(BytesEqual(File.ReadAllBytes(primary), badPrimary), "refused save leaves corrupt primary untouched");
        Check(BytesEqual(File.ReadAllBytes(backup), badBackup), "refused save leaves corrupt backup untouched");

        string dir2 = Path.Combine(root, "tamper");
        State.Save(dir2, lib1);
        State.Save(dir2, lib2);
        string p2 = Path.Combine(dir2, "guiwei.dat");
        string b2 = Path.Combine(dir2, "guiwei.bak");
        byte[] p2bytes = File.ReadAllBytes(p2);
        p2bytes[p2bytes.Length - 1] ^= 0x5A;
        File.WriteAllBytes(p2, p2bytes);
        Library tamperRecovered = State.Load(dir2);
        Check(tamperRecovered.Common.Icons[0].Id == "v1", "checksum rejects flipped byte and uses backup");

        File.WriteAllBytes(p2, p2bytes);
        byte[] b2bytes = File.ReadAllBytes(b2);
        byte[] truncated = new byte[b2bytes.Length - 1];
        Buffer.BlockCopy(b2bytes, 0, truncated, 0, truncated.Length);
        File.WriteAllBytes(b2, truncated);
        bool bothBad = false;
        try
        {
            State.Load(dir2);
        }
        catch (InvalidDataException)
        {
            bothBad = true;
        }
        Check(bothBad, "truncated backup plus corrupt primary throws");

        string dir3 = Path.Combine(root, "missingprimary");
        State.Save(dir3, lib1);
        State.Save(dir3, lib2);
        File.Delete(Path.Combine(dir3, "guiwei.dat"));
        Library fromBackup = State.Load(dir3);
        Check(fromBackup.Common.Icons[0].Id == "v1", "load falls back when primary missing");
        State.Save(dir3, lib3);
        Library afterMissingPrimarySave = State.Load(dir3);
        Check(afterMissingPrimarySave.Common.Icons[0].Id == "v3", "save works when primary missing and backup valid");
        File.Delete(Path.Combine(dir3, "guiwei.dat"));
        Library stillOldBackup = State.Load(dir3);
        Check(stillOldBackup.Common.Icons[0].Id == "v1", "missing-primary save preserves old backup");

        bool nullThrew = false;
        try
        {
            State.Save(dir, null);
        }
        catch (ArgumentNullException)
        {
            nullThrew = true;
        }
        Check(nullThrew, "save rejects null library");

        Library invalid = new Library();
        invalid.History = null;
        bool invalidThrew = false;
        try
        {
            State.Save(Path.Combine(root, "invalid"), invalid);
        }
        catch (InvalidDataException)
        {
            invalidThrew = true;
        }
        Check(invalidThrew, "save rejects invalid library");
    }

    private static void TestSamplerDefaultAndNoRepeat(string root)
    {
        Library lib = new Library();
        Layout undo = MakeLayout("undo", 44);
        Layout common = MakeLayout("common", 33);
        Layout saved = MakeLayout("saved", 22);
        lib.Undo = undo;
        lib.Common = common;
        lib.Profiles.Add(new Profile { Key = "pkey", Title = "P", Saved = saved });
        Layout live = MakeLayout("live", 48);
        live.Utc = T(0);

        string undoBefore = State.Fingerprint(lib.Undo);
        string commonBefore = State.Fingerprint(lib.Common);
        string savedBefore = State.Fingerprint(lib.Profiles[0].Saved);
        Options settingsRef = lib.Settings;

        Sampler sampler = new Sampler();
        for (int minute = 0; minute <= 50; minute += 10)
        {
            Check(!sampler.Observe(lib, live, T(minute)), "default no record before minute " + minute);
        }
        Check(lib.History.Count == 0, "default history empty at minute 50");
        Check(sampler.Observe(lib, live, T(60)), "default records on 7th sample at minute 60");
        Check(lib.History.Count == 1, "default history has one record");
        Check(lib.History[0].Utc == T(60), "history timestamp is observation time");
        Check(lib.History[0].Source == Layout.SourceAuto, "auto history has auto source");
        Check(State.Fingerprint(lib.History[0]) == State.Fingerprint(live), "history stores live layout");
        Check(!object.ReferenceEquals(lib.History[0], live), "history stores deep copy");

        Check(!sampler.Observe(lib, live, T(70)), "stable layout does not write again");
        Check(lib.History.Count == 1 && lib.History[0].Utc == T(60), "history unchanged on stable repeat");
        Check(object.ReferenceEquals(lib.Undo, undo) && State.Fingerprint(lib.Undo) == undoBefore, "sampler leaves undo untouched");
        Check(object.ReferenceEquals(lib.Common, common) && State.Fingerprint(lib.Common) == commonBefore, "sampler leaves common untouched");
        Check(object.ReferenceEquals(lib.Profiles[0].Saved, saved) && State.Fingerprint(saved) == savedBefore, "sampler leaves profiles untouched");
        Check(object.ReferenceEquals(lib.Settings, settingsRef), "sampler leaves settings untouched");

        live.Size = 777;
        Check(lib.History[0].Size != 777, "history snapshot independent of live mutations");
    }

    private static void TestSamplerGapAndBoundary(string root)
    {
        Library lib = new Library();
        Layout live = MakeLayout("gap", 48);
        Sampler sampler = new Sampler();
        Check(!sampler.Observe(lib, live, T(0)), "gap sample 0");
        Check(!sampler.Observe(lib, live, T(10)), "gap sample 10");
        Check(!sampler.Observe(lib, live, T(26)), "gap over 1.5x restarts timer");
        Check(!sampler.Observe(lib, live, T(36)), "gap restart sample 36");
        Check(!sampler.Observe(lib, live, T(46)), "gap restart sample 46");
        Check(!sampler.Observe(lib, live, T(56)), "gap restart sample 56");
        Check(!sampler.Observe(lib, live, T(66)), "gap restart sample 66");
        Check(!sampler.Observe(lib, live, T(76)), "gap restart sample 76");
        Check(sampler.Observe(lib, live, T(86)), "gap restart stable at 86");
        Check(lib.History.Count == 1 && lib.History[0].Utc == T(86), "gap restart timestamp");

        Library lib2 = new Library();
        Layout live2 = MakeLayout("edge", 48);
        Sampler edge = new Sampler();
        Check(!edge.Observe(lib2, live2, T(0)), "edge sample 0");
        Check(!edge.Observe(lib2, live2, T(15)), "edge exact 1.5x interval accepted");
        Check(!edge.Observe(lib2, live2, T(25)), "edge sample 25");
        Check(!edge.Observe(lib2, live2, T(35)), "edge sample 35");
        Check(!edge.Observe(lib2, live2, T(45)), "edge sample 45");
        Check(!edge.Observe(lib2, live2, T(55)), "edge sample 55 needs 7 samples");
        Check(edge.Observe(lib2, live2, T(65)), "edge records after 7th sample at 65");
    }

    private static void TestSamplerChangePauseBackwardReset(string root)
    {
        Library lib = new Library();
        Layout a = MakeLayout("changeA", 48);
        Layout b = MakeLayout("changeB", 48);
        Sampler sampler = new Sampler();
        Check(!sampler.Observe(lib, a, T(0)), "change A 0");
        Check(!sampler.Observe(lib, a, T(10)), "change A 10");
        Check(!sampler.Observe(lib, b, T(20)), "change to B restarts");
        Check(!sampler.Observe(lib, b, T(30)), "change B 30");
        Check(!sampler.Observe(lib, b, T(40)), "change B 40");
        Check(!sampler.Observe(lib, b, T(50)), "change B 50");
        Check(!sampler.Observe(lib, b, T(60)), "change B 60 not yet 7 samples");
        Check(!sampler.Observe(lib, b, T(70)), "change B 70 not yet stable");
        Check(sampler.Observe(lib, b, T(80)), "change B stable at 80");
        Check(lib.History.Count == 1 && State.Fingerprint(lib.History[0]) == State.Fingerprint(b), "change history stores B");

        Library libPause = new Library();
        Layout p = MakeLayout("pause", 48);
        Sampler paused = new Sampler();
        Check(!paused.Observe(libPause, p, T(0)), "pause 0");
        Check(!paused.Observe(libPause, p, T(10)), "pause 10");
        libPause.Settings.Paused = true;
        Check(!paused.Observe(libPause, p, T(20)), "paused observe resets");
        Check(libPause.History.Count == 0, "paused observe does not record");
        libPause.Settings.Paused = false;
        Check(!paused.Observe(libPause, p, T(30)), "resume starts new timer at 30");
        Check(!paused.Observe(libPause, p, T(40)), "resumed 40");
        Check(!paused.Observe(libPause, p, T(50)), "resumed 50");
        Check(!paused.Observe(libPause, p, T(60)), "resumed 60");
        Check(!paused.Observe(libPause, p, T(70)), "resumed 70");
        Check(!paused.Observe(libPause, p, T(80)), "resumed 80");
        Check(paused.Observe(libPause, p, T(90)), "resumed stable at 90");
        Check(libPause.History.Count == 1 && libPause.History[0].Utc == T(90), "resumed timestamp 90");

        Library libBack = new Library();
        Layout back = MakeLayout("back", 48);
        Sampler backSampler = new Sampler();
        Check(!backSampler.Observe(libBack, back, T(0)), "backward 0");
        Check(!backSampler.Observe(libBack, back, T(10)), "backward 10");
        Check(!backSampler.Observe(libBack, back, T(20)), "backward 20");
        Check(!backSampler.Observe(libBack, back, T(5)), "backward clock restarts");
        Check(!backSampler.Observe(libBack, back, T(15)), "backward restart 15");
        Check(!backSampler.Observe(libBack, back, T(25)), "backward restart 25");
        Check(!backSampler.Observe(libBack, back, T(35)), "backward restart 35");
        Check(!backSampler.Observe(libBack, back, T(45)), "backward restart 45");
        Check(!backSampler.Observe(libBack, back, T(55)), "backward restart 55");
        Check(backSampler.Observe(libBack, back, T(65)), "backward restart stable at 65");
        Check(libBack.History[0].Utc == T(65), "backward restart timestamp 65");

        Library libReset = new Library();
        Layout resetLive = MakeLayout("reset", 48);
        Sampler resetSampler = new Sampler();
        Check(!resetSampler.Observe(libReset, resetLive, T(0)), "reset 0");
        Check(!resetSampler.Observe(libReset, resetLive, T(10)), "reset 10");
        Check(!resetSampler.Observe(libReset, resetLive, T(20)), "reset 20");
        resetSampler.Reset();
        Check(!resetSampler.Observe(libReset, resetLive, T(30)), "reset starts over at 30");
        Check(!resetSampler.Observe(libReset, resetLive, T(40)), "reset 40");
        Check(!resetSampler.Observe(libReset, resetLive, T(50)), "reset 50");
        Check(!resetSampler.Observe(libReset, resetLive, T(60)), "reset 60");
        Check(!resetSampler.Observe(libReset, resetLive, T(70)), "reset 70");
        Check(!resetSampler.Observe(libReset, resetLive, T(80)), "reset 80");
        Check(resetSampler.Observe(libReset, resetLive, T(90)), "reset stable at 90");
        Check(libReset.History[0].Utc == T(90), "reset timestamp 90");
    }

    private static void TestSamplerCustomOptions(string root)
    {
        Library lib = new Library();
        lib.Settings.Poll = 5;
        lib.Settings.Stable = 20;
        Layout live = MakeLayout("custom", 48);
        Sampler sampler = new Sampler();
        Check(!sampler.Observe(lib, live, T(0)), "custom 0");
        Check(!sampler.Observe(lib, live, T(5)), "custom 5");
        Check(!sampler.Observe(lib, live, T(10)), "custom 10");
        Check(!sampler.Observe(lib, live, T(15)), "custom 15");
        Check(sampler.Observe(lib, live, T(20)), "custom poll 5 stable 20 records at 20");

        Library libDynamic = new Library();
        Layout dynamicLive = MakeLayout("dynamic", 48);
        Sampler dynamicSampler = new Sampler();
        Check(!dynamicSampler.Observe(libDynamic, dynamicLive, T(0)), "dynamic 0");
        Check(!dynamicSampler.Observe(libDynamic, dynamicLive, T(10)), "dynamic 10");
        Check(!dynamicSampler.Observe(libDynamic, dynamicLive, T(20)), "dynamic 20");
        Check(!dynamicSampler.Observe(libDynamic, dynamicLive, T(30)), "dynamic 30");
        libDynamic.Settings.Stable = 30;
        Check(dynamicSampler.Observe(libDynamic, dynamicLive, T(40)), "changed stable threshold applies");

        Library libMin = new Library();
        libMin.Settings.Poll = 10;
        libMin.Settings.Stable = 0;
        Layout minLive = MakeLayout("min", 48);
        Sampler minSampler = new Sampler();
        Check(minSampler.Observe(libMin, minLive, T(0)), "zero stable records on first sample");
    }

    private static void TestSamplerHistoryLimitAndDuplicates(string root)
    {
        Library lib = new Library();
        lib.Undo = MakeLayout("undo", 48);
        lib.Common = MakeLayout("common", 48);
        lib.Profiles.Add(new Profile { Key = "pk", Title = "P", Saved = MakeLayout("saved", 48) });
        string undoFp = State.Fingerprint(lib.Undo);
        string commonFp = State.Fingerprint(lib.Common);
        string savedFp = State.Fingerprint(lib.Profiles[0].Saved);

        Sampler sampler = new Sampler();
        Layout[] layouts = new Layout[12];
        string[] fps = new string[12];
        for (int i = 0; i < layouts.Length; i++)
        {
            layouts[i] = MakeLayout("item" + i, 48);
            fps[i] = State.Fingerprint(layouts[i]);
        }

        int start = 0;
        for (int i = 0; i < layouts.Length; i++)
        {
            bool result = StabilizeEpisode(sampler, lib, layouts[i], start);
            Check(result, "episode " + i + " stabilizes");
            if (i < 10)
            {
                Check(lib.History.Count == i + 1, "history grows to " + (i + 1));
            }
            else
            {
                Check(lib.History.Count == 10, "history capped at 10 after episode " + i);
            }
            Check(State.Fingerprint(lib.History[0]) == fps[i], "most recent episode first at " + i);
            start += 70;
        }

        Check(lib.History.Count == 10, "history remains 10 after 12 episodes");
        Check(State.Fingerprint(lib.History[0]) == fps[11], "history front is item 11");
        Check(State.Fingerprint(lib.History[1]) == fps[10], "history order item 10");
        Check(State.Fingerprint(lib.History[2]) == fps[9], "history order item 9");
        Check(State.Fingerprint(lib.History[3]) == fps[8], "history order item 8");
        Check(State.Fingerprint(lib.History[4]) == fps[7], "history order item 7");

        int duplicateStart = start;
        bool duplicateResult = StabilizeEpisode(sampler, lib, layouts[2], duplicateStart);
        Check(duplicateResult, "duplicate episode stabilizes and reports save");
        Check(lib.History.Count == 10, "duplicate does not increase history size");
        Check(State.Fingerprint(lib.History[0]) == fps[2], "duplicate moves to front");
        Check(lib.History[0].Utc == T(duplicateStart + 60), "duplicate gets latest timestamp");
        Check(State.Fingerprint(lib.History[1]) == fps[11], "duplicate shifts previous front");
        Check(State.Fingerprint(lib.History[2]) == fps[10], "duplicate order item 10");
        Check(State.Fingerprint(lib.History[3]) == fps[9], "duplicate order item 9");
        Check(State.Fingerprint(lib.History[4]) == fps[8], "duplicate order item 8");
        int occurrences = 0;
        for (int i = 0; i < lib.History.Count; i++)
        {
            if (State.Fingerprint(lib.History[i]) == fps[2])
            {
                occurrences++;
            }
        }
        Check(occurrences == 1, "duplicate appears exactly once");
        Check(lib.History[0].Source == Layout.SourceAuto, "duplicate auto record keeps auto source");
        Check(!sampler.Observe(lib, layouts[2], T(duplicateStart + 70)), "duplicate stable no extra write");

        Check(object.ReferenceEquals(lib.Undo, lib.Undo) && State.Fingerprint(lib.Undo) == undoFp, "history episodes leave undo untouched");
        Check(State.Fingerprint(lib.Common) == commonFp, "history episodes leave common untouched");
        Check(State.Fingerprint(lib.Profiles[0].Saved) == savedFp, "history episodes leave profiles untouched");
    }

    private static void TestHistorySourcesAndLimits(string root)
    {
        Library lib = new Library();
        for (int i = 0; i < 5; i++)
        {
            Layout legacy = MakeLayout("legacy" + i, 48);
            legacy.Source = i == 0 ? null : "";
            lib.History.Add(legacy);
        }

        Layout live = MakeLayout("manual", 48);
        live.Source = Layout.SourceAuto;
        State.RecordManualHistory(lib, live, false, T(1000));
        Check(lib.History.Count == 6, "manual record inserted without dropping legacy auto");
        Check(lib.History[0].Source == Layout.SourceManualCommon, "manual common source");
        Check(State.HistorySourceLabel(lib.History[0].Source) == "手动·通用", "manual common label");
        Check(lib.History[0].Utc == T(1000), "manual history stores supplied utc");
        Check(State.Fingerprint(lib.History[0]) == State.Fingerprint(live), "manual history layout fingerprint");
        Check(!object.ReferenceEquals(lib.History[0], live), "manual history deep copy");
        Check(State.HistorySourceLabel(lib.History[1].Source) == "自动", "legacy null source is auto label");
        Check(State.HistorySourceLabel(lib.History[2].Source) == "自动", "legacy empty source is auto label");
        live.Size = 777;
        Check(lib.History[0].Size == 48, "manual history independent of live mutation");

        Layout same = MakeLayout("manual", 48);
        State.RecordManualHistory(lib, same, true, T(1001));
        State.RecordManualHistory(lib, same, true, T(1002));
        Check(lib.History.Count == 8, "manual saves never dedupe equal layouts");
        Check(lib.History[0].Source == Layout.SourceManualDedicated, "manual dedicated source");
        Check(State.HistorySourceLabel(lib.History[0].Source) == "手动·专属", "manual dedicated label");
        Check(State.Fingerprint(lib.History[0]) == State.Fingerprint(lib.History[1]),
            "manual duplicate entries both kept");
        Check(lib.History[0].Utc == T(1002) && lib.History[1].Utc == T(1001), "manual entries keep latest timestamps");

        Library capLib = new Library();
        for (int i = 0; i < 5; i++)
        {
            Layout auto = MakeLayout("auto" + i, 48);
            auto.Source = Layout.SourceAuto;
            capLib.History.Add(auto);
        }
        for (int i = 0; i < 35; i++)
        {
            Layout manual = MakeLayout("m" + i, 48);
            State.RecordManualHistory(capLib, manual, (i % 2) == 0, T(2000 + i));
        }
        int capManual = 0;
        int capAuto = 0;
        bool hasM24 = false;
        bool hasM25 = false;
        for (int i = 0; i < capLib.History.Count; i++)
        {
            Layout item = capLib.History[i];
            if (State.IsManualHistorySource(item.Source))
            {
                capManual++;
            }
            else
            {
                capAuto++;
            }
            string fp = State.Fingerprint(item);
            if (fp == State.Fingerprint(MakeLayout("m24", 48))) hasM24 = true;
            if (fp == State.Fingerprint(MakeLayout("m25", 48))) hasM25 = true;
        }
        Check(capManual == 10, "manual history capped at 10");
        Check(capAuto == 0, "old auto entries expire");
        Check(capLib.History.Count == 10, "history total is 10");
        Check(State.Fingerprint(capLib.History[0]) == State.Fingerprint(MakeLayout("m34", 48)),
            "newest manual history is first");
        Check(hasM25 && !hasM24, "oldest manual entries trimmed first");

        Library mixed = new Library();
        Layout manualA = MakeLayout("manualKeepA", 48);
        Layout manualB = MakeLayout("manualKeepB", 48);
        State.RecordManualHistory(mixed, manualA, false, T(3000));
        State.RecordManualHistory(mixed, manualB, true, T(3001));
        Sampler mixedSampler = new Sampler();
        Layout[] autos = new Layout[7];
        for (int i = 0; i < autos.Length; i++)
        {
            autos[i] = MakeLayout("autoEpisode" + i, 48);
        }
        int start = 10;
        for (int i = 0; i < autos.Length; i++)
        {
            Check(StabilizeEpisode(mixedSampler, mixed, autos[i], start), "mixed auto episode " + i + " records");
            start += 70;
        }
        int mixedManual = 0;
        int mixedAuto = 0;
        for (int i = 0; i < mixed.History.Count; i++)
        {
            if (State.IsManualHistorySource(mixed.History[i].Source)) mixedManual++;
            else mixedAuto++;
        }
        Check(mixedManual == 2, "auto history does not evict manual entries");
        Check(mixedAuto == 7, "all 7 auto records fit");
        Check(mixed.History.Count == 9, "mixed history keeps 2 manual plus 7 auto");
        Check(State.Fingerprint(mixed.History[0]) == State.Fingerprint(autos[6]), "newest auto first in mixed history");
        Check(State.Fingerprint(mixed.History[4]) == State.Fingerprint(autos[2]), "mixed auto cap keeps newest auto entries");
        Check(State.Fingerprint(mixed.History[8]) == State.Fingerprint(manualA) ||
              State.Fingerprint(mixed.History[8]) == State.Fingerprint(manualB),
            "oldest manual remains in mixed history");

        Layout dupManual = Codec.Copy<Layout>(autos[2]);
        dupManual.Source = "";
        State.RecordManualHistory(mixed, dupManual, false, T(9000));
        Check(StabilizeEpisode(mixedSampler, mixed, autos[2], start), "auto repeat with manual same layout records");
        int dupAuto = 0;
        int dupManualCount = 0;
        for (int i = 0; i < mixed.History.Count; i++)
        {
            if (State.Fingerprint(mixed.History[i]) == State.Fingerprint(autos[2]))
            {
                if (State.IsManualHistorySource(mixed.History[i].Source)) dupManualCount++;
                else dupAuto++;
            }
        }
        Check(dupManualCount == 1, "manual matching auto layout is preserved");
        Check(dupAuto == 1, "auto dedupe only replaces matching auto entry");
        Check(mixed.History.Count == 10, "mixed history 3 manual plus 7 auto");
        Check(StabilizeEpisode(mixedSampler, mixed, MakeLayout("a-new",48), start+90), "new automatic layout");
        Check(mixed.History.Count == 10 && State.Fingerprint(mixed.History[9]) == State.Fingerprint(manualB), "only oldest entry evicted");
        mixed.History.Add(manualA);
        string migrationDir = Path.Combine(root,"migration");
        State.Save(migrationDir,mixed);
        Check(State.Load(migrationDir).History.Count == 10,"load caps legacy history");

        Library legacyLib = new Library();
        Layout legacyAuto = MakeLayout("legacyAuto", 48);
        legacyAuto.Source = "";
        legacyLib.History.Add(legacyAuto);
        Layout legacyLive = Codec.Copy<Layout>(legacyAuto);
        Sampler legacySampler = new Sampler();
        Check(StabilizeEpisode(legacySampler, legacyLib, legacyLive, 0), "legacy auto duplicate episode records");
        Check(legacyLib.History.Count == 1, "legacy history treated as auto for dedupe");
        Check(legacyLib.History[0].Source == Layout.SourceAuto, "new auto entry has auto source");
        Check(legacyLib.History[0].Utc == T(60), "new auto entry keeps observation timestamp");
    }

    private static void TestMotionDefaultsAndRoundTrip(string root)
    {
        string dir = Path.Combine(root, "motion");
        Library lib = new Library();
        Check(lib.Settings.Motion == 1, "first motion enabled by default");
        lib.Settings.Motion = 3;
        State.Save(dir, lib);
        Library loaded = State.Load(dir);
        Check(loaded.Settings.Motion == 3, "motion roundtrip value 3");
        for (int value = 0; value <= 3; value++)
        {
            lib.Settings.Motion = value;
            State.Save(dir, lib);
            Check(State.Load(dir).Settings.Motion == value, "motion roundtrip value " + value);
        }
    }

    private static bool StabilizeEpisode(Sampler sampler, Library lib, Layout live, int startMinute)
    {
        for (int i = 0; i < 6; i++)
        {
            if (sampler.Observe(lib, live, T(startMinute + i * 10)))
            {
                throw new Exception("unexpected early record in episode");
            }
        }
        return sampler.Observe(lib, live, T(startMinute + 60));
    }

    private static long T(int minutes)
    {
        return baseTicks + (long)minutes * TimeSpan.TicksPerMinute;
    }

    private static Display MakeDisplay(
        string id,
        bool primary,
        int x,
        int y,
        int w,
        int h,
        int dpi,
        int stepX,
        int stepY,
        int originX,
        int originY)
    {
        Display d = new Display();
        d.Id = id;
        d.Name = "Display-" + id;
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

    private static Display TestScreen(string id, bool primary)
    {
        return MakeDisplay(id, primary, primary ? 0 : 1920, 0,
            1920, 1080, 96, 100, 100, 10, 10);
    }

    private static Layout PairLayout(string primaryId, string secondaryId, int size)
    {
        Layout layout = new Layout();
        layout.Utc = T(999);
        layout.Size = size;
        layout.Auto = true;
        layout.Snap = true;
        layout.Screens.Add(TestScreen(primaryId, true));
        layout.Screens.Add(TestScreen(secondaryId, false));
        layout.Icons.Add(MakeIcon("main", primaryId, 40, 50));
        layout.Icons.Add(MakeIcon("sec", secondaryId, 40, 50));
        return layout;
    }

    private static string IconScreen(Layout layout, string iconId)
    {
        if (layout == null || layout.Icons == null) return null;
        for (int i = 0; i < layout.Icons.Count; i++)
        {
            IconItem icon = layout.Icons[i];
            if (icon != null && icon.Id == iconId) return icon.Screen;
        }
        return null;
    }

    private static bool HasScreenId(Layout layout, string id)
    {
        if (layout == null || layout.Screens == null || id == null) return false;
        for (int i = 0; i < layout.Screens.Count; i++)
        {
            Display display = layout.Screens[i];
            if (display != null && display.Id == id) return true;
        }
        return false;
    }

    private static string ProjectedScreen(Layout saved, Layout live, string iconId)
    {
        Plan plan = Engine.Build(saved, live);
        if (plan == null || plan.Target == null || !string.IsNullOrEmpty(plan.Error)) return null;
        return IconScreen(plan.Target, iconId);
    }

    private static IconItem MakeIcon(string id, string screen, int x, int y)
    {
        IconItem icon = new IconItem();
        icon.Id = id;
        icon.Path = "C:\\test\\" + id + ".lnk";
        icon.Label = "Icon-" + id;
        icon.Screen = screen;
        icon.X = x;
        icon.Y = y;
        return icon;
    }

    private static Layout MakeLayout(string id, int size)
    {
        Layout layout = new Layout();
        layout.Utc = T(999);
        layout.Size = size;
        layout.Auto = true;
        layout.Snap = false;
        layout.Screens.Add(MakeDisplay("S-" + id, true, 0, 0, 1920, 1080, 96, 100, 100, 20, 20));
        layout.Icons.Add(MakeIcon(id, "S-" + id, 40, 50));
        return layout;
    }

    private static Library MakeLibrary(string id, int size)
    {
        Library lib = new Library();
        lib.Settings.Poll = 3;
        lib.Settings.Stable = 30;
        lib.Common = MakeLayout(id, size);
        Profile profile = new Profile();
        profile.Key = "pk-" + id;
        profile.Title = "Profile-" + id;
        profile.Saved = MakeLayout(id, size);
        lib.Profiles.Add(profile);
        lib.History.Add(MakeLayout(id, size));
        lib.Undo = MakeLayout(id, size);
        return lib;
    }

    private static bool BytesEqual(byte[] a, byte[] b)
    {
        if (a == null || b == null || a.Length != b.Length)
        {
            return false;
        }
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }
        return true;
    }
}
