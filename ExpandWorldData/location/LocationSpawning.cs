using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Data;
using Common;
using ExpandWorldData.Biome;
using ExpandWorldData.Data;
using ExpandWorldData.World;

namespace ExpandWorldData.Locations;

public class LocationSpawning
{
  public static ZoneSystem.ZoneLocation? CurrentLocation = null;
  public static DataEntry? DataOverride(DataEntry? pkg, string prefab)
  {
    return LocationExtra.MergeData(CurrentLocation, pkg, prefab);
  }
  public static DataEntry? DungeonDataOverride(string prefab)
  {
    return LocationExtra.GetData(CurrentLocation, prefab, true);
  }
  public static string PrefabOverride(string prefab)
  {
    return LocationExtra.GetPrefabOverride(CurrentLocation, prefab);
  }
  public static string DungeonPrefabOverride(string prefab)
  {
    return LocationExtra.GetPrefabOverride(CurrentLocation, prefab, true);
  }
  static readonly string DummyObj = "vfx_auto_pickup";
  public static GameObject DummySpawn => UnityEngine.Object.Instantiate(ZNetScene.instance.GetPrefab(DummyObj), Vector3.zero, Quaternion.identity);
  public static GameObject Object(GameObject prefab, Vector3 pos, Quaternion rot, int seed, List<GameObject> spawnedGhostObjects)
  {
    BlueprintObject bpo = new(Utils.GetPrefabName(prefab), pos, rot, prefab.transform.localScale, null, 1f);
    var obj = Create.BPO(bpo, seed, DataOverride, PrefabOverride, spawnedGhostObjects);
    return obj ?? DummySpawn;
  }


  public static void CustomObjects(ZoneSystem.ZoneLocation location, Vector3 pos, Quaternion rot, Vector3 scale, int seed, List<GameObject> spawnedGhostObjects)
  {
    if (!LocationExtra.TryGet(location, out var extra) || extra?.Objects == null) return;
    var objects = extra.Objects;
    //ExpandWorldData.Log.Debug($"Spawning {objects.Count} custom objects in {location.m_prefab.name}");
    foreach (var obj in objects)
    {
      if (obj.Chance < 1f && Random.value > obj.Chance) continue;
      Create.BPO(obj, pos, rot, scale, seed, DataOverride, PrefabOverride, spawnedGhostObjects);
    }
  }


}
public class PrepareTerrainBeforeZoneContents
{
  internal static void Prefix(Heightmap hmap, ZoneSystem.SpawnMode mode, List<GameObject> spawnedObjects)
  {
    Terrain.PrepareZoneTerrain(hmap, mode, spawnedObjects);
  }
}
public class LocationZDO
{
  internal static void Prefix(ZoneSystem __instance, ZoneSystem.ZoneLocation location, Vector3 pos, Quaternion rotation)
  {
    if (!LocationExtra.TryGet(location, out var extra)) return;
    var data = extra.ZDOData;
    if (data != null) DataHelper.Init(__instance.m_locationProxyPrefab, pos, rotation, null, data);
  }
}
[HarmonyPatch(typeof(LocationProxy), nameof(LocationProxy.SetLocation))]
public class FixGhostInit
{
  public static readonly int ReferenceHash = "locationreference".GetStableHashCode();
  static void Prefix(LocationProxy __instance, ref string location, ref bool spawnNow)
  {
    // Original saved so that other mods can reference clones and blueprints properly.
    var hash = location.GetStableHashCode();
    __instance.m_nview.GetZDO().Set(ReferenceHash, hash);

    location = Parse.Name(location);
    if (ZNetView.m_ghostInit)
    {
      spawnNow = false;
      DataManager.CleanGhostInit(__instance.m_nview);
    }
  }
}


[HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.SpawnLocation))]
public class LocationObjectDataAndSwap
{
  static bool Prefix(ZoneSystem.ZoneLocation location, ZoneSystem.SpawnMode mode, ref Vector3 pos, ref int seed, List<GameObject> spawnedGhostObjects, ref Quaternion rot)
  {
    if (mode != ZoneSystem.SpawnMode.Client)
    {
      LocationSpawning.CurrentLocation = location;
      if (LocationExtra.TryGetData(location, out var data))
      {
        Create.IgnoreHealth = data.randomDamage == "all";
        pos.y += data.offset ?? data.groundOffset;
        if (Configuration.RandomLocations || data.randomSeed) seed = System.DateTime.Now.Ticks.GetHashCode();

        if (data.randomCardinal)
        {
          Random.State previousState = Random.state;
          Random.InitState(seed);
          int directionMultiplier = Random.Range(0, 4);
          rot = Quaternion.Euler(0f, directionMultiplier * 90f, 0f);
          Random.state = previousState;
        }
      }
    }
    // Blueprints won't have any znetviews to spawn or other logic to handle.
    if (location.m_prefab.IsValid)
      return true;
    // But still spawn proxy so that other mods can refer to it.
    CreateBlueprintProxy(location, pos, mode, spawnedGhostObjects);
    return false;
  }
  // Unfortunately bit code duplication but still bit too different to use original method.
  private static void CreateBlueprintProxy(ZoneSystem.ZoneLocation location, Vector3 pos, ZoneSystem.SpawnMode mode, List<GameObject> spawnedGhostObjects)
  {
    if (mode == ZoneSystem.SpawnMode.Client) return;
    if (mode == ZoneSystem.SpawnMode.Ghost)
      ZNetView.StartGhostInit();

    var go = Object.Instantiate(ZoneSystem.instance.m_locationProxyPrefab, pos, Quaternion.identity);
    var loc = go.GetComponent<LocationProxy>();
    var view = loc.m_nview;
    var hash = location.m_prefab.name.GetStableHashCode();
    view.GetZDO().Set(FixGhostInit.ReferenceHash, hash);
    if (mode == ZoneSystem.SpawnMode.Full)
      loc.SpawnLocation();
    if (mode == ZoneSystem.SpawnMode.Ghost)
    {
      spawnedGhostObjects.Add(go);
      ZNetView.FinishGhostInit();
    }
  }

  static void Customize(ZoneSystem.ZoneLocation location)
  {
    if (LocationExtra.TryGetData(location, out var data))
      WearNTear.m_randomInitialDamage = data.randomDamage == "true" || data.randomDamage == "all";
  }
  static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
  {
    var instantiator = AccessTools.FirstMethod(typeof(Object), info => info.Name == nameof(Object.Instantiate) && info.IsGenericMethodDefinition &&
            info.GetParameters().Length == 3 &&
            info.GetParameters()[1].ParameterType == typeof(Vector3) &&
            info.GetParameters()[2].ParameterType == typeof(Quaternion))
      .MakeGenericMethod(typeof(GameObject));
    return new CodeMatcher(instructions)
      .MatchForward(true, new CodeMatch(OpCodes.Stsfld, AccessTools.Field(typeof(WearNTear), nameof(WearNTear.m_randomInitialDamage))))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_1))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Call, Transpilers.EmitDelegate(Customize).operand))
      .MatchForward(false, new CodeMatch(OpCodes.Call, instantiator))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_2))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_S, 6))
      .Set(OpCodes.Call, Transpilers.EmitDelegate(LocationSpawning.Object).operand)
      .InstructionEnumeration();
  }


  static void Postfix(ZoneSystem.ZoneLocation location, int seed, Vector3 pos, Quaternion rot, ZoneSystem.SpawnMode mode, List<GameObject> spawnedGhostObjects)
  {
    // Previously client mode cleared CurrentLocation which caused issued on single player.
    // If the player teleports to the location, location placement would also run the client spawning.
    if (mode == ZoneSystem.SpawnMode.Client) return;

    var blueprint = BlueprintCache.GetLoaded(Parse.Name(location.m_prefab.name));
    // Paint-only snapshots still need the existing implicit blueprint level.
    // Only captured height data replaces that default terrain operation.
    var useDefaultBlueprintLeveling = blueprint != null && blueprint.TerrainHeight?.HasValues != true;
    if (LocationExtra.TryGetData(location, out var data))
    {
      WearNTear.m_randomInitialDamage = data.randomDamage == "true" || data.randomDamage == "all";
      // Remove the applied offset.
      var surface = pos with { y = pos.y - (data.offset ?? data.groundOffset) };
      HandleTerrain(surface, location.m_exteriorRadius, useDefaultBlueprintLeveling, data);
    }
    var scale = LocationExtra.GetScale(location);
    BlueprintPlan? plan = null;
    if (blueprint != null)
    {
      // Chance and swaps are rolled before the terrain, so terrain of nested blueprints matches what spawns.
      Random.InitState(seed);
      plan = Create.Plan(blueprint, pos, rot, scale, LocationSpawning.DataOverride, LocationSpawning.PrefabOverride);
      var (height, paint) = plan.GetTerrain(pos, rot);
      Terrain.ApplyBlueprint(blueprint.Name, height, paint, pos, rot, mode, spawnedGhostObjects);
    }
    if (mode == ZoneSystem.SpawnMode.Ghost)
      Terrain.FinalizeGhostTerrain(pos, spawnedGhostObjects, location.m_prefab.name);
    Random.InitState(seed);
    if (mode == ZoneSystem.SpawnMode.Ghost)
      ZNetView.StartGhostInit();
    if (plan != null)
      Create.Spawn(plan, seed, spawnedGhostObjects);
    LocationSpawning.CustomObjects(location, pos, rot, scale, seed, spawnedGhostObjects);

    WearNTear.m_randomInitialDamage = false;
    SnapToGround.SnappAll();
    if (mode == ZoneSystem.SpawnMode.Ghost)
      ZNetView.FinishGhostInit();
    Create.IgnoreHealth = false;
    LocationExtra.RunCommand(location, pos, rot);
    LocationSpawning.CurrentLocation = null;
  }

  static void HandleTerrain(Vector3 pos, float radius, bool isBlueprint, LocationYaml data)
  {
    var level = false;
    if (data.levelArea == "") level = isBlueprint;
    else if (data.levelArea == "false") level = false;
    else level = true;
    if (!level && data.paint == "") return;

    Terrain.ChangeTerrain(pos, (hm, terrain) =>
    {
      if (level)
      {
        var levelRadius = data.levelRadius;
        var levelBorder = data.levelBorder;
        if (levelRadius == 0f && levelBorder == 0f)
        {
          var multiplier = Parse.Float(data.levelArea, 0.5f);
          levelRadius = multiplier * radius;
          levelBorder = (1 - multiplier) * radius;
        }
        Terrain.Level(hm, terrain, pos, levelRadius, levelBorder);
      }
      if (data.paint != "")
      {
        var paintRadius = data.paintRadius ?? radius;
        var paintBorder = data.paintBorder ?? 5f;
        Terrain.Paint(hm, terrain, pos, data.paint, paintRadius, paintBorder);
      }
    });
  }
  [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.PokeCanSpawnLocation))]
  public class PokeCanSpawnLocation
  {
    static bool Prefix(ZoneSystem.ZoneLocation location, ref bool __result)
    {
      if (BlueprintManager.Has(location.m_prefab.name))
      {
        __result = true;
        return false;
      }
      return true;
    }
  }
}

public class ScaleLocationHeightRequirement
{
  static float ScaleHeight(float height, Heightmap.Biome biome)
  {
    if (!BiomeManager.TryGetData(biome, out var data))
      return height;

    height *= data.altitudeMultiplier;
    height += data.altitudeDelta;
    if (height < 0f)
      height *= data.waterDepthMultiplier;
    return height;
  }

  internal static IEnumerable<CodeInstruction> TranspileMoveNext(IEnumerable<CodeInstruction> instructions) =>
      new CodeMatcher(instructions)
        .MatchForward(useEnd: false, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(ZoneSystem.ZoneLocation), nameof(ZoneSystem.ZoneLocation.m_minAltitude))))
        .Advance(1)
        .InsertAndAdvance(new CodeInstruction(OpCodes.Ldloc_S, 11))
        .InsertAndAdvance(new CodeInstruction(OpCodes.Call, Transpilers.EmitDelegate(ScaleHeight).operand))
        .MatchForward(useEnd: false, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(ZoneSystem.ZoneLocation), nameof(ZoneSystem.ZoneLocation.m_maxAltitude))))
        .Advance(1)
        .InsertAndAdvance(new CodeInstruction(OpCodes.Ldloc_S, 11))
        .InsertAndAdvance(new CodeInstruction(OpCodes.Call, Transpilers.EmitDelegate(ScaleHeight).operand))
        .InstructionEnumeration();

}

public class CreateLocalZones
{
  public static bool LocationsPregenerated = false;
  internal static bool Postfix(bool result, ZoneSystem __instance)
  {
    // If vanilla zone generated, wait until next attempt.
    if (result) return result;
    if (LocationsPregenerated) return result;

    foreach (var kvp in __instance.m_locationInstances)
    {
      if (!LocationExtra.TryGet(kvp.Value.m_location, out var extra) || !extra.Data.pregenerate) continue;
      // Vanilla returns true if poke is successful (doesn't fully make sense but it is what it is).
      if (__instance.PokeLocalZone(kvp.Key))
        return true;
      // Poke can return false when generation is not done yet, so have to manually check this.
      if (!__instance.IsZoneGenerated(kvp.Key))
        return false;
    }

    LocationsPregenerated = true;
    return result;
  }
}

// TODO: Could look into optimizing like how vanilla now works.
public class HaveLocationInRange
{
  internal static bool Prefix(ref bool __result, ZoneSystem __instance, SoftReferenceableAssets.AssetID assetID, string group, Vector3 p, float radius)
  {
    var isVirtual = LocationExtra.IsVirtualGroupId(group);
    if (isVirtual)
    {
      var rules = LocationExtra.GetDistanceRules(group);
      __result = InRange(__instance, p, rules);
    }
    else
    {
      __result = InRange(__instance, p, assetID, group, radius);
    }
    return false;
  }

  private static List<System.Tuple<string, float>> ParseLegacyRules(string prefabName, string group, float radius)
  {
    List<System.Tuple<string, float>> rules = [new(prefabName, radius)];
    if (!string.IsNullOrEmpty(group))
      rules.Add(new(group, radius));
    return rules;
  }

  private static bool InRange(ZoneSystem zs, Vector3 p, List<List<System.Tuple<string, float>>>? rules)
  {
    if (rules == null || rules.Count == 0) return false;
    var locations = zs.m_locationInstances;
    var maxDistance = float.NegativeInfinity;
    foreach (var row in rules)
      foreach (var rule in row)
        maxDistance = System.Math.Max(maxDistance, rule.Item2);
    var zonesPerSide = 2 * maxDistance / ZoneSystem.c_ZoneSize + 2;
    var checkDistanceFirst = zonesPerSide * zonesPerSide < locations.Count / 2f;
    // Keep zone probes local even when the world has many registered locations.
    var span = maxDistance > 0f && maxDistance <= 16 * ZoneSystem.c_ZoneSize ? Mathf.CeilToInt(maxDistance / ZoneSystem.c_ZoneSize) + 1 : 0;
    var side = 2 * span + 1;
    const float edge = ZoneSystem.c_ZoneSize * (short.MaxValue - 2);
    if (span == 0 || side * side > locations.Count / 8
      || !(Mathf.Abs(p.x) + maxDistance < edge && Mathf.Abs(p.z) + maxDistance < edge && Mathf.Abs(p.y) <= float.MaxValue))
      return Matches(locations.Values.GetEnumerator(), p, rules, checkDistanceFirst, maxDistance);
    using var nearby = CandidatesInZones(locations, ZoneSystem.GetZone(p), span);
    return Matches(nearby, p, rules, checkDistanceFirst, maxDistance);
  }

  private static IEnumerator<ZoneSystem.LocationInstance> CandidatesInZones(Dictionary<Vector2s, ZoneSystem.LocationInstance> locations, Vector2s center, int span)
  {
    for (var x = center.x - span; x <= center.x + span; x++)
      for (var y = center.y - span; y <= center.y + span; y++)
        if (locations.TryGetValue(new(x, y), out var location))
          yield return location;
  }

  private static bool Matches<T>(T locations, Vector3 p, List<List<System.Tuple<string, float>>> rules, bool checkDistanceFirst, float maxDistance) where T : IEnumerator<ZoneSystem.LocationInstance>
  {
    var remaining = rules.Count;
    var matched = remaining > 1 ? new bool[remaining] : null;
    while (locations.MoveNext())
    {
      var locationInstance = locations.Current;
      var loc = locationInstance.m_location;
      if (loc == null)
        continue;
      float? distance = checkDistanceFirst ? Vector3.Distance(locationInstance.m_position, p) : null;
      if (distance >= maxDistance) continue;

      var name = loc.m_prefab.name;
      HashSet<string>? groups = null;
      var checkedGroups = false;
      for (var i = 0; i < rules.Count; i++)
      {
        if (matched != null && matched[i]) continue;
        foreach (var rule in rules[i])
        {
          if (name != rule.Item1)
          {
            if (!checkedGroups)
            {
              checkedGroups = true;
              groups = LocationExtra.TryGet(loc, out var extra) ? extra.Groups : null;
            }
            if (groups?.Contains(rule.Item1) != true) continue;
          }
          if ((distance ??= Vector3.Distance(locationInstance.m_position, p)) >= rule.Item2) continue;
          if (matched == null || --remaining == 0) return true;
          matched[i] = true;
          break;
        }
      }
    }
    return false;
  }


  private static bool InRange(ZoneSystem zs, Vector3 p, SoftReferenceableAssets.AssetID assetID, string group, float radius)
  {
    bool MatchesLocation(ZoneSystem.LocationInstance location) =>
      LocationExtra.MatchesTarget(location.m_location, assetID, group) &&
      Vector3.Distance(location.m_position, p) < radius;

    var locations = zs.m_locationInstances;
    var span = radius > 0f && radius <= 16 * ZoneSystem.c_ZoneSize ? Mathf.CeilToInt(radius / ZoneSystem.c_ZoneSize) + 1 : 0;
    var side = 2 * span + 1;
    const float edge = ZoneSystem.c_ZoneSize * (short.MaxValue - 2);
    if (span > 0 && side * side <= locations.Count / 8
      && Mathf.Abs(p.x) + radius < edge && Mathf.Abs(p.z) + radius < edge && Mathf.Abs(p.y) <= float.MaxValue)
    {
      using var nearby = CandidatesInZones(locations, ZoneSystem.GetZone(p), span);
      while (nearby.MoveNext())
        if (MatchesLocation(nearby.Current)) return true;
      return false;
    }
    foreach (var location in locations.Values)
      if (MatchesLocation(location)) return true;
    return false;
  }
}
