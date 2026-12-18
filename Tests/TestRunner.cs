using System;
using System.IO;
using Guiwei;

public static class TestRunner
{
    public static int Main(string[] args)
    {
        string tempDir = Path.Combine(Path.GetTempPath(),
            "guiwei-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            Console.WriteLine("[StateTests] 状态存储与采样");
            int stateChecks = global::StateTests.Run(tempDir);
            Console.WriteLine("[StateTests] assertions=" + stateChecks.ToString());
            Console.WriteLine("[EngineTests] 布局引擎");
            int engineChecks = EngineTests.Run();
            Console.WriteLine("[EngineTests] assertions=" + engineChecks.ToString());
            Console.WriteLine("ALL TESTS PASSED: StateTests=" + stateChecks.ToString() +
                ", EngineTests=" + engineChecks.ToString() +
                ", Total=" + (stateChecks + engineChecks).ToString());
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("TEST FAILURE: " + ex.ToString());
            return 1;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
            catch
            {
            }
        }
    }
}
