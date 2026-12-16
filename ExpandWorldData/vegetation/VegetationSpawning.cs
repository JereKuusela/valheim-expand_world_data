using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Data;
using ExpandWorldData.Data;

namespace ExpandWorldData.Vegetation;

public class VegetationSpawning
{
  public static Dictionary<ZoneSystem.ZoneVegetation, VegetationExtra> Extra = [];
  public static Dictionary<ZoneSystem.ZoneVegetation, List<GameObject>> Prefabs = [];
  private static ZoneSystem.ZoneVegetation CurrentVegetation = new();
  private static ZoneSystem.SpawnMode Mode = ZoneSystem.SpawnMode.Client;
  private static List<GameObject> SpawnedObjects = [];
  // Vegetation terrain is applied once per zone, after all placements. Locations are placed before vegetation and apply theirs immediately.
  private static readonly List<PlannedTerrain> ZoneTerrains = [];
  internal static void InitializePlacement(ZoneSystem.SpawnMode mode, List<GameObject> spawnedObjects)
  {
    Mode = mode;
    SpawnedObjects = spawnedObjects;
    ZoneTerrains.Clear();
  }
  internal static void ApplyZoneTerrain(Vector3 zoneCenterPos, ZoneSystem.SpawnMode mode, List<GameObject> spawnedObjects)
  {
    if (ZoneTerrains.Count == 0) return;
    var (height, paint) = BlueprintPlan.GetTerrain(ZoneTerrains, zoneCenterPos, Quaternion.identity);
    ZoneTerrains.Clear();
    Terrain.ApplyBlueprint("vegetation", height, paint, zoneCenterPos, Quaternion.identity, mode, spawnedObjects);
    if (mode == ZoneSystem.SpawnMode.Ghost)
      Terrain.FinalizeGhostTerrain(zoneCenterPos, spawnedObjects, "vegetation");
  }
  static ZoneSystem.ZoneVegetation SetVeg(ZoneSystem.ZoneVegetation veg)
  {
    CurrentVegetation = veg;
    return veg;
  }

  private static DataEntry? DataOverride(DataEntry? data, string prefab)
  {
    if (!Extra.TryGetValue(CurrentVegetation, out var extra)) return data;
    return DataHelper.Merge(extra.data, data);
  }

  private static string PrefabOverride(string prefab)
  {
    return prefab;
  }
  private static float GetOffsetJitter(Vector3 position, float amount)
  {
    var hash = unchecked((uint)Mathf.FloorToInt(position.x * 100f) * 0x9e3779b1u ^
                         (uint)Mathf.FloorToInt(position.z * 100f) * 0x85ebca77u);
    hash = unchecked((hash ^ (hash >> 16)) * 0x7feb352du);
    hash ^= hash >> 15;
    return amount * ((hash & 0xffffu) * (2f / 65535f) - 1f);
  }
  static GameObject Instantiate(GameObject prefab, Vector3 pos, Quaternion rot, List<ZoneSystem.ClearArea> clearAreas)
  {
    if (Extra.TryGetValue(CurrentVegetation, out var extra) && extra.clearArea)
      clearAreas.Add(new(pos, extra.clearRadius));
    if (Prefabs.TryGetValue(CurrentVegetation, out var prefabs))
      prefab = prefabs[Random.Range(0, prefabs.Count)];
    if (extra is { groundOffsetJitter: > 0f })
      pos.y += GetOffsetJitter(pos, extra.groundOffsetJitter);
    return DataManager.Instantiate(prefab, pos, rot, extra?.data);
  }
  static GameObject InstantiateBlueprint(GameObject prefab, Vector3 position, Quaternion rotation, List<ZoneSystem.ClearArea> clearAreas)
  {
    var scale = Vector3.one;
    if (Extra.TryGetValue(CurrentVegetation, out var extra) && extra.scale != null)
      scale = Helper.RandomValue(extra.scale);
    if (extra is { groundOffsetJitter: > 0f })
      position.y += GetOffsetJitter(position, extra.groundOffsetJitter);
    if (BlueprintManager.TryGet(prefab.name, out var blueprint))
    {
      var plan = Create.Plan(blueprint, position, rotation, scale, DataOverride, PrefabOverride);
      ZoneTerrains.AddRange(plan.Terrains);
      if (Mode == ZoneSystem.SpawnMode.Ghost)
        ZNetView.StartGhostInit();
      Create.Spawn(plan, 0, SpawnedObjects);
      if (Mode == ZoneSystem.SpawnMode.Ghost)
        ZNetView.FinishGhostInit();
    }
    // Blueprints spawn a dummy non-ZNetView object, so no extra stuff is needed.
    return Object.Instantiate(prefab, position, rotation);
  }
  static void SetScale(ZNetView view, Vector3 scale)
  {
    if (Extra.TryGetValue(CurrentVegetation, out var extra) && extra.scale != null)
      scale = Helper.RandomValue(extra.scale);
    view.SetLocalScale(scale);
  }
  public static bool InsideClearArea(List<ZoneSystem.ClearArea> areas, Vector3 point)
  {
    var size = 0f;
    if (Extra.TryGetValue(CurrentVegetation, out var extra))
    {
      // Bit hacky to check this here but works.
      if (!extra.IsDistanceOk(point)) return true;
      size = extra.clearRadius;
    }
    foreach (var clearArea in areas)
    {
      var distance = Utils.DistanceXZ(point, clearArea.m_center);
      if (distance < clearArea.m_radius + size) return true;
    }
    return false;
  }
  internal static IEnumerable<CodeInstruction> ReplacePlacementOperations(IEnumerable<CodeInstruction> instructions)
  {
    var instantiator = AccessTools.FirstMethod(typeof(Object), info => info.Name == nameof(Object.Instantiate) && info.IsGenericMethodDefinition &&
            info.GetParameters().Length == 3 &&
            info.GetParameters()[1].ParameterType == typeof(Vector3) &&
            info.GetParameters()[2].ParameterType == typeof(Quaternion))
      .MakeGenericMethod(typeof(GameObject));
    return new CodeMatcher(instructions)
      .MatchForward(false, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(ZoneSystem.ZoneVegetation), nameof(ZoneSystem.ZoneVegetation.m_enable))))
      .Insert(new CodeInstruction(OpCodes.Call, Transpilers.EmitDelegate(SetVeg).operand))
      .MatchForward(false, new CodeMatch(OpCodes.Call, instantiator))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_S, 5))
      .Set(OpCodes.Call, Transpilers.EmitDelegate(Instantiate).operand)
      .MatchForward(false, new CodeMatch(OpCodes.Callvirt, AccessTools.Method(typeof(ZNetView), nameof(ZNetView.SetLocalScale))))
      .Set(OpCodes.Call, Transpilers.EmitDelegate(SetScale).operand)
      .MatchForward(false, new CodeMatch(OpCodes.Call, instantiator))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_S, 5))
      .Set(OpCodes.Call, Transpilers.EmitDelegate(InstantiateBlueprint).operand)
      .InstructionEnumeration();
  }
  internal static void UpdateGlobalKeyState(ZoneSystem __instance)
  {
    var vegs = __instance.m_vegetation;
    foreach (var veg in vegs)
    {
      if (!Extra.TryGetValue(veg, out var extra)) continue;
      if (extra.forbiddenGlobalKeys == null && extra.requiredGlobalKeys == null) continue;
      // Spawn condition only for enabled vegs.
      veg.m_enable = true;
      if (Service.StringList.Forbids(extra.forbiddenGlobalKeys, ZoneSystem.instance.GetGlobalKey)) veg.m_enable = false;
      if (extra.requiredGlobalKeys != null && !Service.StringList.Pass(extra.requiredGlobalKeys, ZoneSystem.instance.GetGlobalKey)) veg.m_enable = false;
    }
  }

  // Prefix so that original method is called for other mods to patch.
  internal static bool OverrideClearAreaCheck(ref bool __result, List<ZoneSystem.ClearArea> areas, Vector3 point)
  {
    __result = InsideClearArea(areas, point);
    return false;
  }

  internal static bool SkipVanillaValidation() => false;
}
