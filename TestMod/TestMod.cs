using BepInEx;
using BepInEx.Unity.IL2CPP;
using HAModHelper.GamePlugin.Core;

namespace TestMod;

[BepInPlugin("com.erisws.testmod", "TestMod", "0.0.1")]
[BepInDependency(HAMHMod.Id)]
public sealed class TestMod : BasePlugin
{
    public override void Load() { }

    public ModInfo GetModInfo() => new("TestMod", "HAModHelper example plugin.", null, ModSide.Both);

    public void InitMod() { }
}
