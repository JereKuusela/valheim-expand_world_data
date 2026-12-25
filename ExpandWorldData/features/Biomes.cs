using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using ExpandWorldData.Biome;
using ExpandWorldData.Territory;
using ExpandWorldData.World;
using HarmonyLib;
using UnityEngine;

namespace ExpandWorldData.Features;

public class WorldAngle
{
  internal static bool CalculateAngle(float wx, float wy, ref float __result)
  {
    __result = Mathf.Sin(Mathf.Atan2(wx, wy) * Configuration.WiggleFrequency);
    return false;
  }
}

public class GetPixelColor
{
  internal static bool ApplyCustomColor(Heightmap.Biome biome, ref Color __result)
  {
    var territory = BiomeCalculator.GetTerritory(BiomeHeight.LastX, BiomeHeight.LastY);
    if (territory != null && territory.colorMap.HasValue)
    {
      __result = territory.colorMap.Value;
      return false;
    }
    if (BiomeManager.TryGetData(biome, out var data))
    {
      __result = data.colorMap;
      return false;
    }
    return true;
  }
}

public class GetBiomeHM
{
  public static bool Nature = false;
  internal static Heightmap.Biome ApplyNatureBiome(Heightmap.Biome biome)
  {
    if (Nature) return BiomeManager.GetNature(biome);
    return biome;
  }
}


public class HeightmapFindBiome
{
  public static bool Nature = false;
  internal static Heightmap.Biome ApplyNatureBiome(Heightmap.Biome biome)
  {
    if (Nature) return BiomeManager.GetNature(biome);
    return biome;
  }
}

[HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.Initialize))]
public class ResetBiomeOffsets
{
  static void Prefix()
  {
    BiomeCalculator.Offsets.Clear();
  }
}

public class GetMaskColor
{
  internal static void ApplyTerrain(ref Heightmap.Biome biome)
  {
    biome = BiomeManager.GetTerrain(biome);
  }
}

public class GenerateWorldMapHeight
{

  static float ModifyHeight(float height, Heightmap.Biome biome) => Api.GetMinimapHeight(height, biome);

  internal static IEnumerable<CodeInstruction> ApplyMapColorMultiplier(IEnumerable<CodeInstruction> instructions) =>
    new CodeMatcher(instructions).MatchForward(true, new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(Minimap), nameof(Minimap.GetMaskColor))))
    .InsertAndAdvance(new CodeInstruction(OpCodes.Ldloc_S, 13))
    .InsertAndAdvance(new CodeInstruction(OpCodes.Ldloc_S, 12))
    .InsertAndAdvance(new CodeInstruction(OpCodes.Call, Transpilers.EmitDelegate(ModifyHeight).operand))
    .InsertAndAdvance(new CodeInstruction(OpCodes.Stloc_S, 13))
    .InstructionEnumeration();

}

[HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.Pregenerate))]
public class SetBiomeOffsets
{
  [HarmonyPriority(Priority.VeryHigh)]
  static void Prefix(WorldGenerator __instance)
  {
    if (BiomeCalculator.Offsets.Count > 0) return;
    BiomeCalculator.Offsets[Heightmap.Biome.Swamp] = __instance.m_offset0;
    BiomeCalculator.Offsets[Heightmap.Biome.Plains] = __instance.m_offset1;
    BiomeCalculator.Offsets[Heightmap.Biome.BlackForest] = __instance.m_offset2;
    // Not used in the base game code but might as well reuse the value.
    BiomeCalculator.Offsets[Heightmap.Biome.Meadows] = __instance.m_offset3;
    BiomeCalculator.Offsets[Heightmap.Biome.Mistlands] = __instance.m_offset4;
    BiomeCalculator.Offsets[Heightmap.Biome.AshLands] = Random.Range(-10000, 10000);
    BiomeCalculator.Offsets[Heightmap.Biome.DeepNorth] = Random.Range(-10000, 10000);
    BiomeCalculator.Offsets[Heightmap.Biome.Mountain] = Random.Range(-10000, 10000);
    BiomeCalculator.Offsets[Heightmap.Biome.Ocean] = Random.Range(-10000, 10000);
  }
}
public class GetBiomeWG
{
  internal static bool CalculateBiome(WorldGenerator __instance, float wx, float wy, float oceanLevel, bool waterAlwaysOcean, ref Heightmap.Biome __result)
  {
    if (__instance.m_world.m_menu) return true;
    if (waterAlwaysOcean && __instance.GetHeight(wx, wy) <= oceanLevel)
    {
      __result = Heightmap.Biome.Ocean;
      return false;
    }
    __result = BiomeCalculator.Get(__instance, wx, wy);
    return false;
  }

  internal static bool CalculateLegacyBiome(WorldGenerator __instance, float wx, float wy, float oceanLevel, bool waterAlwaysOcean, ref Heightmap.Biome __result)
  {
    if (__instance.m_world.m_menu) return true;
    if (waterAlwaysOcean && __instance.GetHeight(wx, wy) <= oceanLevel)
    {
      __result = Heightmap.Biome.Ocean;
      return false;
    }
    __result = BiomeCalculator.GetLegacy(__instance, wx, wy);
    return false;
  }
}

public class GetAshlandsOceanGradient
{
  internal static bool CalculateGradient(float x, float y, ref float __result)
  {
    var wg = WorldGenerator.instance;
    if (wg.m_world.m_menu) return true;
    __result = BiomeCalculator.GetBoiling(wg, x, y);
    return false;
  }
}

public class BiomeCalculator
{
  public static List<WorldEntry> GetBiomeData() => BiomeData ?? WorldManager.DefaultEntries;
  public static List<WorldEntry>? BiomeData = null;
  public static List<WorldEntry>? TerritoryData = null;
  public static List<WorldEntry>? AltBiomeData = null;
  public static List<WorldEntry>? SnowData = null;
  public static bool HasSnowData => SnowData != null && SnowData.Count > 0;
  public static bool HasAltBiomeData => AltBiomeData != null && AltBiomeData.Count > 0;
  public static bool CheckAngles = false;
  public static Dictionary<Heightmap.Biome, float> Offsets = [];

  public static void SetData(List<WorldEntry> data)
  {
    BiomeData = [.. data.Where(item => item.biome != Heightmap.Biome.None)];
    TerritoryData = [.. data.Where(item => item.territory != "")];
    AltBiomeData = [.. data.Where(item => item.altBiomes.Length > 0)];
    SnowData = [.. data.Where(item => item.snow)];
  }

  private static float GetAltitude(WorldGenerator obj, float wx, float wy)
  {
    if (Compatibility.Worldhalla.Active && Compatibility.Worldhalla.TryGetAltitude(obj, wx, wy, out var altitude))
      return altitude;
    return Helper.BaseHeightToAltitude(obj.GetBaseHeight(wx, wy, false));
  }

  private static float GetOffset(WorldGenerator obj, Heightmap.Biome biome)
  {
    if (Offsets.TryGetValue(biome, out var value)) return value;
    return obj.m_offset0;
  }

  // Remember to update the legacy version too.
  public static Heightmap.Biome Get(WorldGenerator obj, float wx, float wy)
  {
    return GetEntry(obj, GetBiomeData(), wx, wy, out _)?.biome ?? Heightmap.Biome.Ocean;
  }
  public static WorldEntry? GetTerritoryEntry(WorldGenerator wg, float wx, float wy)
  {
    if (TerritoryData == null || TerritoryData.Count == 0)
      return null;
    return GetEntry(wg, TerritoryData, wx, wy, out _);
  }
  public static WorldEntry? GetAltBiomeEntry(WorldGenerator wg, float wx, float wy)
  {
    if (AltBiomeData == null || AltBiomeData.Count == 0)
      return null;
    return GetEntry(wg, AltBiomeData, wx, wy, out _);
  }
  public static TerritoryData? GetTerritory(float wx, float wy)
  {
    var wg = WorldGenerator.instance;
    if (wg == null || wg.m_world.m_menu) return null;
    var entry = GetTerritoryEntry(wg, wx, wy);
    if (entry == null) return null;
    return TerritoryManager.TryGetData(entry.territory, out var territory) ? territory : null;
  }
  // Bit annoying to maintain two versions of the same code.
  // But biome generation is performance critical so trying to keep it simple.
  public static Heightmap.Biome GetLegacy(WorldGenerator obj, float wx, float wy)
  {
    var data = GetBiomeData();
    var sx = wx * WorldInfo.Stretch;
    var sy = wy * WorldInfo.Stretch;
    var magnitude = new Vector2(sx, sy).magnitude;
    if (magnitude > WorldInfo.TotalRadius)
      return Heightmap.Biome.Ocean;
    var worldAngle = Mathf.Atan2(wx, wy);
    // Height is the most expensive check so it's computed only when needed.
    var altitude = float.NaN;
    var baseAngle = 0f;
    if (CheckAngles)
      baseAngle = (worldAngle + Mathf.PI) / 2f / Mathf.PI;
    var radius = WorldInfo.Radius;
    var bx = wx / WorldInfo.BiomeStretch;
    var by = wy / WorldInfo.BiomeStretch;

    foreach (var item in data)
    {
      var mag = magnitude;
      var min = item.minDistance;
      if (min > 0 && item.wiggleDistanceWidth > 0f)
        min += Mathf.Sin(worldAngle * item.wiggleDistanceLength) * item.wiggleDistanceWidth;
      else if (min == 0f)
        min = -0.1f; // To handle the center (0,0) correctly.
      var max = item.maxDistance;
      if (item.centerX != 0f || item.centerY != 0f)
      {
        mag = new Vector2(sx - item.centerX, sy - item.centerY).magnitude;
      }
      var distOk = mag > min && (max >= radius || mag <= max);
      if (!distOk) continue;
      if (CheckAngles)
      {
        min = item.minSector;
        max = item.maxSector;
        if (min != 0f || max != 1f)
        {
          var angle = baseAngle;
          if (item.wiggleSectorWidth > 0f)
            angle += Mathf.Sin(magnitude / item.wiggleSectorLength) * item.wiggleSectorWidth;
          if (angle < 0f) angle += 1f;
          if (angle >= 1f) angle -= 1f;
          var angleOk = min > max ? (angle >= min || angle < max) : angle >= min && angle < max;
          if (!angleOk) continue;
        }
      }
      if (item.amount < 1f)
      {
        var seed = item.seed ?? GetOffset(obj, item.biomeSeed);
        if (Mathf.PerlinNoise((seed + bx / item.stretch) * 0.001f, (seed + by / item.stretch) * 0.001f) < 1 - item.amount) continue;
      }
      if (item.checkAltitude)
      {
        if (float.IsNaN(altitude)) altitude = GetAltitude(obj, wx, wy);
        if (item.minAltitude > altitude || item.maxAltitude < altitude) continue;
      }
      return item.biome;
    }
    return Heightmap.Biome.Ocean;
  }

  public static bool IsBoiling(WorldGenerator obj, float wx, float wy) =>
    GetEntry(obj, GetBiomeData(), wx, wy, out _)?.boiling > 0f;

  public static float GetBoiling(WorldGenerator obj, float wx, float wy)
  {
    var item = GetEntry(obj, GetBiomeData(), wx, wy, out var angle);
    if (item == null || item.boiling <= 0f) return -1f;
    var sx = wx * WorldInfo.Stretch;
    var sy = wy * WorldInfo.Stretch;
    var dist = DUtils.Length(sx - item.centerX, sy - item.centerY);
    var min = item.minDistance;
    if (min > 0 && item.wiggleDistanceWidth > 0f)
      min += Mathf.Sin(angle * item.wiggleDistanceLength) * item.wiggleDistanceWidth;
    else if (min == 0f)
      min = -0.1f; // To handle the center (0,0) correctly.
    var edge = dist - min;
    if (item.hasRectangle)
    {
      var rectEdge = RectangleEdge(item, sx, sy);
      edge = item.minDistance > 0f ? Mathf.Min(edge, rectEdge) : rectEdge;
    }
    return item.boiling * edge / 300f;
  }

  // Distance to the nearest (wiggled) rectangle edge, positive inside.
  private static float RectangleEdge(WorldEntry item, float sx, float sy)
  {
    var dx = sx - item.centerX;
    var dy = sy - item.centerY;
    var lx = dx * item.rotationCos - dy * item.rotationSin;
    var ly = dx * item.rotationSin + dy * item.rotationCos;
    var limitX = item.halfSizeX;
    var limitY = item.halfSizeY;
    if (item.wiggleRectangleWidth > 0f)
    {
      limitX += Mathf.Sin(ly / item.wiggleRectangleLength) * item.wiggleRectangleWidth;
      limitY += Mathf.Sin(lx / item.wiggleRectangleLength) * item.wiggleRectangleWidth;
    }
    return Mathf.Min(limitX - Mathf.Abs(lx), limitY - Mathf.Abs(ly));
  }

  private static WorldEntry? GetEntry(WorldGenerator obj, List<WorldEntry> data, float wx, float wy, out float worldAngle)
  {
    var sx = wx * WorldInfo.Stretch;
    var sy = wy * WorldInfo.Stretch;
    var magnitude = new Vector2(sx, sy).magnitude;
    if (magnitude > WorldInfo.TotalRadius)
    {
      worldAngle = 0f;
      return null;
    }
    worldAngle = Mathf.Atan2(wx, wy);
    // Height is the most expensive check so it's computed only when needed.
    var altitude = float.NaN;
    var baseAngle = 0f;
    if (CheckAngles)
      baseAngle = (worldAngle + Mathf.PI) / 2f / Mathf.PI;
    var radius = WorldInfo.Radius;
    var bx = wx / WorldInfo.BiomeStretch;
    var by = wy / WorldInfo.BiomeStretch;

    foreach (var item in data)
    {
      var mag = magnitude;
      var min = item.minDistance;
      if (min > 0 && item.wiggleDistanceWidth > 0f)
        min += Mathf.Sin(worldAngle * item.wiggleDistanceLength) * item.wiggleDistanceWidth;
      else if (min == 0f)
        min = -0.1f; // To handle the center (0,0) correctly.
      var max = item.maxDistance;
      if (item.centerX != 0f || item.centerY != 0f)
      {
        mag = DUtils.Length(sx - item.centerX, sy - item.centerY);
      }
      var distOk = mag > min && (max >= radius || mag < max);
      if (!distOk) continue;
      if (item.hasRectangle && RectangleEdge(item, sx, sy) <= 0f) continue;
      if (CheckAngles)
      {
        min = item.minSector;
        max = item.maxSector;
        if (min != 0f || max != 1f)
        {
          var angle = baseAngle;
          if (item.wiggleSectorWidth > 0f)
            angle += Mathf.Sin(magnitude / item.wiggleSectorLength) * item.wiggleSectorWidth;
          if (angle < 0f) angle += 1f;
          if (angle >= 1f) angle -= 1f;
          var angleOk = min > max ? (angle >= min || angle < max) : angle >= min && angle < max;
          if (!angleOk) continue;
        }
      }
      if (item.amount < 1f)
      {
        var seed = item.seed ?? GetOffset(obj, item.biomeSeed);
        if (Mathf.PerlinNoise((seed + bx / item.stretch) * 0.001f, (seed + by / item.stretch) * 0.001f) <= 1 - item.amount) continue;
      }
      if (item.checkAltitude)
      {
        if (float.IsNaN(altitude)) altitude = GetAltitude(obj, wx, wy);
        if (item.minAltitude >= altitude || item.maxAltitude <= altitude) continue;
      }
      return item;
    }
    return null;
  }
}