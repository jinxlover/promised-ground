using System.Runtime.CompilerServices;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.5: the sim tests run several classes side by side (xunit.runner.json), so each war keeps to two threads. A war's threads spin while they wait; a dozen wars
/// of ten threads each took turns for minutes. A test that asks for one thread still gets one.</summary>
internal static class TestSetup
{
    [ModuleInitializer]
    internal static void FewThreads() => BattleSim.MostThreads = 2;
}
