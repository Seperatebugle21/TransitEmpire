using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace TransitEmpire.Verify
{
    /// <summary>
    /// Tiny self-contained test runner (no external test framework needed).
    /// Usage: dotnet run -- [tests|balance|previews|all]
    /// </summary>
    public static class Program
    {
        public static string RepoRoot { get; private set; }

        public static int Main(string[] args)
        {
            RepoRoot = FindRepoRoot();
            string mode = args.Length > 0 ? args[0] : "tests";
            int failures = 0;
            if (mode == "tests" || mode == "all") failures += RunTests(args.Length > 1 ? args[1] : null);
            if (mode == "balance" || mode == "all") BalanceReport.Run();
            if (mode == "previews" || mode == "all") Previews.Run(mode == "previews" && args.Length > 1 ? args[1] : null);
            return failures == 0 ? 0 : 1;
        }

        private static int RunTests(string filter)
        {
            var tests = new List<(string, Action)>();
            SimulationTests.Register(tests);
            ArtTests.Register(tests);
            ProgressionTests.Register(tests);
            AtlasTests.Register(tests);
            OfflineTests.Register(tests);
            ContentTests.Register(tests);
            MomentumTests.Register(tests);
            if (!string.IsNullOrEmpty(filter)) tests.RemoveAll(t => t.Item1.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0);
            int failed = 0;
            foreach ((string name, Action test) in tests)
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    test();
                    Console.WriteLine($"  PASS  {name} ({sw.ElapsedMilliseconds} ms)");
                }
                catch (Exception e)
                {
                    failed++;
                    Console.WriteLine($"  FAIL  {name}: {e.Message}");
                    Console.WriteLine(e.StackTrace);
                }
            }
            Console.WriteLine(failed == 0 ? $"All {tests.Count} tests passed." : $"{failed} of {tests.Count} tests FAILED.");
            return failed;
        }

        private static string FindRepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir, "Assets", "TransitEmpire"))) return dir;
                dir = Path.GetDirectoryName(dir);
            }
            throw new DirectoryNotFoundException("Could not locate the Unity project root.");
        }
    }

    public static class Assert
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        public static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception($"{message} (expected {expected}, got {actual})");
        }
    }
}
