using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ExpandWorldData.Locations;

internal static class InitialSpawnWait
{
  private enum Stage { Initial, Generating, SpawnArea, Delay, Finished }
  private static Stage Current;
  private static double Deadline;
  private static double? DelayStarted;
  private static (HashSet<Vector2s>? Pending, int Total) Pregeneration;

  internal static bool Pregenerating => Current == Stage.Generating;
  internal static float PregenerationProgress =>
    Pregeneration.Pending is { } pending ? 1f - (float)pending.Count / Pregeneration.Total : 0f;
  internal static float? DelayProgress => DelayStarted is double start && Deadline > start
    ? Mathf.Clamp01((float)((Time.realtimeSinceStartupAsDouble - start) / (Deadline - start))) : null;

  internal static bool Enabled => (Configuration.ExtraLoadingDelay > 0f || (Configuration.LocationPregenerationWait > 0f
      && LocationManager.Customized && LocationExtra.ExtraInfo.Values.Any(extra => extra.Data.pregenerate)))
    && Helper.IsServer() && !ZNet.instance.IsDedicated();

  internal static void Reset() => (Current, DelayStarted, Pregeneration) = (Stage.Initial, null, default);
  internal static void ZoneGenerated(Vector2s zone)
  {
    if (Pregenerating) Pregeneration.Pending?.Remove(zone);
  }

  internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
    Transpilers.MethodReplacer(instructions,
      AccessTools.Method(typeof(ZNetScene), nameof(ZNetScene.IsAreaReady), [typeof(Vector3)]),
      AccessTools.Method(typeof(InitialSpawnWait), nameof(AreaReady)));

  private static bool AreaReady(ZNetScene scene, Vector3 point)
  {
    if (!Game.instance.m_firstSpawn || Current == Stage.Finished) return scene.IsAreaReady(point);
    if (Current == Stage.Delay)
    {
      if (Time.realtimeSinceStartupAsDouble < Deadline) return false;
      (Current, Pregeneration) = (Stage.Finished, default);
      return scene.IsAreaReady(point);
    }

    if (WaitingForLocations() || !scene.IsAreaReady(point)) return false;
    var seconds = Configuration.ExtraLoadingDelay;
    if (seconds <= 0f)
    {
      (Current, Pregeneration) = (Stage.Finished, default);
      return true;
    }

    var start = Time.realtimeSinceStartupAsDouble;
    DelayStarted = start;
    Deadline = start + seconds;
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
        var pending = new HashSet<Vector2s>();
        foreach (var zone in zones.m_locationInstances)
          if (!zones.IsZoneGenerated(zone.Key) && LocationExtra.TryGet(zone.Value.m_location, out var extra) && extra.Data.pregenerate)
            pending.Add(zone.Key);
        if (pending.Count > 0)
        {
          Pregeneration = (pending, pending.Count);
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
