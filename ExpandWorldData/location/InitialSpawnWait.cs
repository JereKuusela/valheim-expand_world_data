using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Service;
using UnityEngine;

namespace ExpandWorldData.Locations;

internal static class InitialSpawnWait
{
  private enum Stage { Initial, Generating, SpawnArea, Delay, Finished }
  private static Stage Current;
  private static double Deadline;

  internal static bool Enabled => (Configuration.ExtraLoadingDelay > 0f || (Configuration.LocationPregenerationWait > 0f
      && LocationManager.Customized && LocationExtra.ExtraInfo.Values.Any(extra => extra.Data.pregenerate)))
    && Helper.IsServer() && !ZNet.instance.IsDedicated();

  internal static void Reset() => Current = Stage.Initial;

  internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
  {
    var codes = instructions.ToList();
    var ready = AccessTools.Method(typeof(ZNetScene), nameof(ZNetScene.IsAreaReady), [typeof(Vector3)]);
    var firstSpawn = AccessTools.Field(typeof(Game), nameof(Game.m_firstSpawn));
    if (ready == null || ready.IsStatic || ready.ReturnType != typeof(bool)
      || firstSpawn == null || firstSpawn.IsStatic || firstSpawn.FieldType != typeof(bool)
      || codes.Count(code => code.Calls(ready)) != 3)
    {
      Log.Warning("Skipping initial spawn wait. Spawn readiness checks changed.");
      return codes;
    }

    return Transpilers.MethodReplacer(codes, ready, AccessTools.Method(typeof(InitialSpawnWait), nameof(AreaReady)));
  }

  private static bool AreaReady(ZNetScene scene, Vector3 point)
  {
    if (!Game.instance.m_firstSpawn || Current == Stage.Finished) return scene.IsAreaReady(point);
    if (Current == Stage.Delay)
    {
      if (Time.realtimeSinceStartupAsDouble < Deadline) return false;
      Current = Stage.Finished;
      return scene.IsAreaReady(point);
    }

    if (WaitingForLocations() || !scene.IsAreaReady(point)) return false;
    var seconds = Configuration.ExtraLoadingDelay;
    if (seconds <= 0f)
    {
      Current = Stage.Finished;
      return true;
    }

    Deadline = Time.realtimeSinceStartupAsDouble + seconds;
    Current = Stage.Delay;
    ZLog.Log($"Waiting {seconds} more seconds before initial spawn.");
    return false;
  }

  private static bool WaitingForLocations()
  {
    if (Current == Stage.Initial)
    {
      var minutes = Configuration.LocationPregenerationWait;
      if (minutes > 0f && LocationManager.Customized && !CreateLocalZones.LocationsPregenerated)
      {
        var zones = ZoneSystem.instance;
        if (!zones.LocationsGenerated) return true;
        if (zones.m_locationInstances.Any(zone => !zones.IsZoneGenerated(zone.Key)
          && zone.Value.m_location is { } location && LocationExtra.TryGetData(location, out var data) && data.pregenerate))
        {
          Deadline = Time.realtimeSinceStartupAsDouble + minutes * 60d;
          Current = Stage.Generating;
          ZLog.Log($"Waiting up to {minutes} minutes for EWD location pregeneration.");
          return true;
        }
      }
      Current = Stage.SpawnArea;
      return false;
    }

    if (Current != Stage.Generating) return false;
    if (CreateLocalZones.LocationsPregenerated)
    {
      Current = Stage.SpawnArea;
      ZLog.Log("EWD location pregeneration ready before initial spawn.");
      return false;
    }

    if (Time.realtimeSinceStartupAsDouble < Deadline) return true;
    Current = Stage.SpawnArea;
    ZLog.LogWarning("EWD location pregeneration wait limit reached.");
    return false;
  }
}
