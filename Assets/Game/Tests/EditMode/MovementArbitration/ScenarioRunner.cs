#nullable enable
using System;
using System.Collections.Generic;
using System.IO;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>场景运行器：逐个运行场景，输出 PASS/FAIL，并以退出码表示整体结果。</summary>
    public static class ScenarioRunner
    {
        public static IReadOnlyList<Scenario> CreateAll() => new List<Scenario>
        {
            new S01PositionOwnership(),
            new S02PathIndexMerge(),
            new S03PathReplan(),
            new S04IndexBeforePath(),
            new S05AtomicLockPending(),
            new S06SkillWithinThreshold(),
            new S07SkillBeyondThreshold(),
            new S08SkillWhileLocked(),
            new S09VisualPositionIsCurrent(),
            new S10BulletDestroy(),
            new S11TerrainHeight(),
            new S12PoolReset(),
            new S13StrongSync(),
            new S14StalePath(),
            new S15NoView(),
            new S16ReplanBehind(),
            new S17ReplanBendDuplicate(),
            new S18SuffixPath(),
            new S19ReplanLoop()
        };

        public static int Run(IReadOnlyList<Scenario> scenarios, bool showTrace, TextWriter output)
        {
            int failed = 0;
            for (int i = 0; i < scenarios.Count; i++)
            {
                Scenario scenario = scenarios[i];
                var context = new ScenarioContext();
                try
                {
                    scenario.Run(context);
                }
                catch (Exception exception)
                {
                    context.Checks.True(false, $"场景抛出异常：{exception.GetType().Name} {exception.Message}");
                }

                if (context.Checks.Passed)
                {
                    output.WriteLine($"PASS {scenario.Name}");
                }
                else
                {
                    failed++;
                    output.WriteLine($"FAIL {scenario.Name} {string.Join("; ", context.Checks.Failures)}");
                }

                if (showTrace)
                {
                    output.WriteLine($"  -- {scenario.Name}：{scenario.Requirement}");
                    foreach (string line in context.Trace.FormatLines())
                    {
                        output.WriteLine(line);
                    }
                }
            }

            output.WriteLine($"---- {scenarios.Count} scenarios: {scenarios.Count - failed} passed, {failed} failed ----");
            return failed == 0 ? 0 : 1;
        }
    }
}
