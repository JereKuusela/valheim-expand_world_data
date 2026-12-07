using Common;
using ExpandWorldData.Compatibility;
using SoftReferenceableAssets;

namespace ExpandWorldData.Features;

public static class PoleShaders
{
  private static (float, float, float, float, float, float, float, float, float, bool) Last = (-1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false);
  private static bool Enabled = false;
  private static bool Water = false;
  private static bool Blocked = false;

  // The ring numbers of the shaders are real meters, so they follow the radius and the settings.
  public static void Tick()
  {
    var inWorld = ZNetScene.instance != null;
    if (inWorld)
    {
      var blocked = BetterContinents.IsEnabled();
      var deepNorth = Configuration.DeepNorthFraction;
      var ashlands = Configuration.AshlandsFraction;
      var swap = Configuration.SwapPoles;
      var current = (WorldInfo.Radius, deepNorth.Radius, deepNorth.Offset, deepNorth.Wobble, deepNorth.Frequency, ashlands.Radius, ashlands.Offset, ashlands.Wobble, ashlands.Frequency, swap);
      if (Last != current || Enabled != Configuration.FixPoleShaders || Water != Configuration.FixPoleShadersWater || Blocked != blocked)
      {
        Last = current;
        Enabled = Configuration.FixPoleShaders;
        Water = Configuration.FixPoleShadersWater;
        Blocked = blocked;
        var rings = Enabled && !Blocked ? PoleRings.FromFractions(WorldInfo.Radius, deepNorth, ashlands, swap) : null;
        PoleShaderSwap.Configure(rings, Water, EWD.VERSION);
        Patches.Prefix(EWD.Harmony, rings != null, typeof(Heightmap), nameof(Heightmap.Initialize), typeof(PoleShaders), nameof(SwapHeightmapMaterial));
        Patches.Postfix(EWD.Harmony, rings != null, typeof(ZNetScene), nameof(ZNetScene.Awake), typeof(PoleShaders), nameof(Rescan));
        Patches.Postfix(EWD.Harmony, rings != null, typeof(AssetLoader), "InvokeCallbacks", typeof(PoleShaders), nameof(Rescan));
      }
    }
    PoleShaderSwap.Tick(inWorld);
  }

  private static void Rescan() => PoleShaderSwap.Rescan();

  // The terrain material is copied when a heightmap initializes, so the shared material must be swapped first.
  private static void SwapHeightmapMaterial(Heightmap __instance) => PoleShaderSwap.Swap(__instance.m_material);
}
