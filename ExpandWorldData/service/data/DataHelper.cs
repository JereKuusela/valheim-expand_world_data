using System.Collections.Generic;
using System.Linq;
using Service;
using UnityEngine;

namespace Data;

public class DataHelper
{
  // Creates the init ZDO and applies the data prefab override, so prefab may be replaced.
  public static ZDO? Init(ref GameObject prefab, Vector3 pos, Quaternion rot, Vector3? scale, DataEntry? data)
    => Init(ref prefab, pos, rot, scale, data, true);

  // For prefabs that are instantiated by the game, so the prefab can't be replaced.
  public static ZDO? Init(GameObject obj, Vector3 pos, Quaternion rot, Vector3? scale, DataEntry? data)
    => Init(ref obj, pos, rot, scale, data, false);

  private static ZDO? Init(ref GameObject obj, Vector3 pos, Quaternion rot, Vector3? scale, DataEntry? data, bool allowSwap)
  {
    if (data == null && scale == null) return null;
    if (!obj || !obj.TryGetComponent<ZNetView>(out var view)) return null;
    var prefab = Utils.GetPrefabName(obj).GetStableHashCode();
    ZNetView.m_initZDO = ZDOMan.instance.CreateNewZDO(pos, prefab);
    // View defaults are applied first so a resolved entry can selectively override them.
    ApplyView(ZNetView.m_initZDO, view, rot, prefab);
    if (data != null)
    {
      ObjectFunctions f = new([], ZNetView.m_initZDO);
      if (allowSwap && data.Prefab != null)
      {
        var replacement = data.GetPrefabOverride(f, prefab);
        if (replacement.HasValue)
        {
          obj = ZNetScene.instance.GetPrefab(replacement.Value);
          view = obj.GetComponent<ZNetView>();
          prefab = replacement.Value;
          ApplyView(ZNetView.m_initZDO, view, rot, prefab);
        }
      }

      ResolvedDataEntry resolved = new();
      resolved.Load(data, f, ZNetView.m_initZDO);
      resolved.Write(ZNetView.m_initZDO);
    }

    if (view.m_syncInitialScale && scale != null)
      ZNetView.m_initZDO.Set(ZDOVars.s_scaleHash, scale.Value);
    ZNetView.m_initZDO.DataRevision = 0;
    // This is needed to trigger the ZDO sync.
    ZNetView.m_initZDO.IncreaseDataRevision();
    return ZNetView.m_initZDO;
  }
  private static void ApplyView(ZDO zdo, ZNetView view, Quaternion rot, int prefab)
  {
    zdo.m_rotation = rot.eulerAngles;
    zdo.Type = view.m_type;
    zdo.Distant = view.m_distant;
    zdo.Persistent = view.m_persistent;
    zdo.SetPrefab(prefab);
  }
  public static void CleanUp()
  {
    ZNetView.m_initZDO = null;
  }
  public static DataEntry? Merge(DataEntry? first, DataEntry? second)
  {
    if (first == null) return second;
    if (second == null) return first;
    DataEntry result = new();
    result.Load(first);
    result.Load(second);
    return result;
  }

  // Needed for EW spawns and events until they start using the new function.
  public static DataEntry? Merge(params DataEntry?[] datas)
  {
    var nonNull = datas.Where(d => d != null).ToArray();
    if (nonNull.Length == 0) return null;
    if (nonNull.Length == 1) return nonNull[0];
    DataEntry result = new();
    foreach (var data in nonNull)
      result.Load(data!);
    return result;
  }
  public static bool Exists(int hash) => DataLoading.Data.ContainsKey(hash);

  public static bool Match(int hash, ZDO zdo, Functions f)
  {
    if (DataLoading.Data.TryGetValue(hash, out var data))
    {
      return data.Match(f, zdo);
    }
    return false;
  }
  public static DataEntry? Get(string name, string fileName) => name == "" ? null : DataLoading.Get(name, fileName);
  public static DataEntry? Get(DataField? field, string fileName)
  {
    if (field == null) return null;
    if (field.Inline != null) return new DataEntry(field.Inline);
    return Get(field.Name ?? "", fileName);
  }

  // This is mainly used to simplify code.
  // Not very efficient because usually only a single prefab is used.
  // So only use when the result is cached.
  public static List<string> ResolvePrefabs(string values)
  {
    HashSet<string> prefabs = [];
    ResolvePrefabsSub(prefabs, values);
    return [.. prefabs];
  }
  private static void ResolvePrefabsSub(HashSet<string> prefabs, string value)
  {
    // Components are added directly, as they are handled separately.
    if (value == "all" || ValueGroups.IsComponentGroup(value))
    {
      prefabs.Add(value.ToLowerInvariant());
      return;
    }
    if (ZNetScene.instance.m_namedPrefabs.ContainsKey(value.GetStableHashCode()))
    {
      prefabs.Add(value);
      return;
    }
    if (ValueGroups.TryGet(value, out var values))
    {
      foreach (var v in values)
        ResolvePrefabsSub(prefabs, v);
      return;
    }
    Log.Warning($"Failed to resolve prefab: {value}");
  }

  public static string GetGlobalKey(string key)
  {
    var lower = key.ToLowerInvariant();
    foreach (var kvp in ZoneSystem.instance.m_globalKeysValues)
      if (kvp.Key.ToLowerInvariant() == lower)
        return kvp.Value ?? "0";
    return "0";
  }
}
