// Deliberately overflows the main thread's stack inside try/catch, to check whether a caught StackOverflowException is
// survivable in this game. EXPECTED TO KILL THE GAME (2026-11-18: it does, ntdll+0x40672). Do not run in normal testing.
// arg: "go"
using System;

namespace ToolkitTests
{
    public static class StackOverflowProbe
    {
        static int depth;

        static int Recurse(int n) { depth = n; return Recurse(n + 1) + 1; }

        public static string Run(string arg)
        {
            if (arg != "go") return "pass arg 'go' to really overflow the stack\nRESULT FAIL 1/1 failed";
            try { Recurse(0); }
            catch (Exception e) { return "caught " + e.GetType().Name + " at depth " + depth + "\nRESULT PASS 1/1"; }
            return "no overflow?\nRESULT FAIL 1/1 failed";
        }
    }
}
