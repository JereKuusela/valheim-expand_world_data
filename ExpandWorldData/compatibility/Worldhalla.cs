using System;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using HarmonyLib;
using Service;
using UnityEngine;

namespace ExpandWorldData.Compatibility;

// Worldhalla generators (like Riverheim) replace the terrain, so the vanilla base height no longer matches the world.
public class Worldhalla
{
  public const string GUID = "dev.gurebu.worldhalla";
  public static bool Active = false;
  private static bool Loaded = false;
  public static void UpdateActive() => Active = Loaded && Configuration.WorldhallaAltitude;
  private static Func<WorldGenerator, object?>? GetState;
  private static Func<object, float, float, float>? GetHeight;

  private sealed class StateCache(WorldGenerator wg, object? state)
  {
    public readonly WorldGenerator WG = wg;
    public readonly object? State = state;
  }
  // Single reference so that threads always see a matching generator and state.
  private static StateCache? Cache;

  public static void Apply()
  {
    if (!Chainloader.PluginInfos.TryGetValue(GUID, out var info)) return;
    var assembly = info.Instance.GetType().Assembly;
    var extension = assembly.GetType("Worldhalla.Plugin.Core.Extensions.WorldGeneratorExtension");
    var wrapper = assembly.GetType("Worldhalla.Plugin.Core.WorldStateWrapper");
    var getState = extension == null ? null : AccessTools.Method(extension, "GetState");
    var getHeight = wrapper == null ? null : AccessTools.Method(wrapper, "GetHeight");
    if (wrapper == null || getState == null || getHeight == null)
    {
      Log.Warning("Worldhalla found but its API has changed. Biome altitudes will use the vanilla height.");
      return;
    }
    var method = new DynamicMethod("EWD_WorldhallaHeight", typeof(float), [typeof(object), typeof(float), typeof(float)], typeof(Worldhalla), true);
    var il = method.GetILGenerator();
    var mask = il.DeclareLocal(typeof(Color));
    il.Emit(OpCodes.Ldarg_0);
    il.Emit(OpCodes.Castclass, wrapper);
    // Biome.None, the height is rendered from the generator's own biomes.
    il.Emit(OpCodes.Ldc_I4_0);
    il.Emit(OpCodes.Ldarg_1);
    il.Emit(OpCodes.Ldarg_2);
    il.Emit(OpCodes.Ldloca_S, mask);
    il.Emit(OpCodes.Callvirt, getHeight);
    il.Emit(OpCodes.Ret);
    GetHeight = (Func<object, float, float, float>)method.CreateDelegate(typeof(Func<object, float, float, float>));
    GetState = (Func<WorldGenerator, object?>)Delegate.CreateDelegate(typeof(Func<WorldGenerator, object?>), getState);
    Loaded = true;
    UpdateActive();
    Log.Info("Worldhalla found. Biome altitudes can use the Worldhalla terrain (setting Worldhalla altitude).");
  }

  // Only call when Active.
  public static bool TryGetAltitude(WorldGenerator wg, float wx, float wy, out float altitude)
  {
    altitude = 0f;
    var cache = Cache;
    if (cache == null || !ReferenceEquals(cache.WG, wg))
      Cache = cache = new(wg, GetState!(wg));
    if (cache.State == null) return false;
    altitude = GetHeight!(cache.State, wx, wy) - WorldInfo.WaterLevel;
    return true;
  }

  internal static void ResetCache() => Cache = null;
}

// Worldhalla sets the state in its Pregenerate prefix.
[HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.Pregenerate))]
public class WorldhallaResetCache
{
  static void Postfix() => Worldhalla.ResetCache();
}
