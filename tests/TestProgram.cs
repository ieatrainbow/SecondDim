using System;
using System.Collections.Generic;

namespace SecondDim.Tests
{
    internal static class TestProgram
    {
        static int failed;
        static int passed;

        static int Main()
        {
            Run("settings", SettingsTests.Run);
            Run("core", CoreTests.Run);

            Console.WriteLine();
            if (failed == 0)
            {
                Console.WriteLine("OK: " + passed + " checks");
                return 0;
            }
            Console.WriteLine("FAILED: " + failed + " failed, " + passed + " passed");
            return 1;
        }

        static void Run(string name, Action action)
        {
            int before = failed;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Fail(name + " crashed: " + ex.GetType().Name + ": " + ex.Message);
            }
            Console.WriteLine((failed == before ? "PASS " : "FAIL ") + name);
        }

        public static void Check(bool condition, string name)
        {
            if (condition)
            {
                passed++;
                return;
            }
            Fail(name);
        }

        public static void Equal<T>(T expected, T actual, string name)
        {
            bool same = EqualityComparer<T>.Default.Equals(expected, actual);
            Check(same, name + " (expected " + expected + ", got " + actual + ")");
        }

        public static void NotNull(object value, string name)
        {
            Check(value != null, name);
        }

        static void Fail(string message)
        {
            failed++;
            Console.WriteLine("  FAIL " + message);
        }
    }
}
