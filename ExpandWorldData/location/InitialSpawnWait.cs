using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ExpandWorldData.Locations;

internal static class InitialSpawnWait
{
  private enum Stage { Initial, Generating, SpawnArea, Delay, Finished }
  private static Stage Current;
  private static double Deadline;
  private static double? DelayStarted;
  private static (HashSet<Vector2s>? Pending, int Total) Pregeneration;
  private const string Label = "Pregenerating...";
  private static (LoadingIndicator? Bar, float? DelayStart, bool HadPregeneration, TMP_Text? Text, string? NativeText) Load;

  private static float? DelayProgress => DelayStarted is double start && Deadline > start
    ? Mathf.Clamp01((float)((Time.realtimeSinceStartupAsDouble - start) / (Deadline - start))) : null;

  internal static bool Enabled => (Configuration.ExtraLoadingDelay > 0f || (Configuration.LocationPregenerationWait > 0f
      && LocationManager.Customized && LocationExtra.ExtraInfo.Values.Any(extra => extra.Data.pregenerate)))
    && Helper.IsServer() && !ZNet.instance.IsDedicated();

  internal static void Reset()
  {
    ClearLoad();
    (Current, DelayStarted, Pregeneration) = (Stage.Initial, null, default);
  }

  private static void ClearLoad()
  {
    if (Load.Text is { } text && text && text.text == Label) text.text = Load.NativeText;
    Load = default;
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

  [HarmonyPatch]
  private static class LoadingProgress
  {
    [HarmonyPostfix, HarmonyPatch(typeof(Hud), nameof(Hud.UpdateProgressIndicator))]
    private static void Update(Hud __instance)
    {
      var game = Game.instance;
      if (!game || !game.m_firstSpawn || game.IsShuttingDown() || !Helper.IsServer())
      {
        if (Load.HadPregeneration || Load.DelayStart.HasValue) ClearLoad();
        return;
      }
      var bar = __instance.m_loadingIndicator;
      if (Load.Bar != bar) ClearLoad();
      if (!Load.DelayStart.HasValue && DelayProgress.HasValue)
        Load.DelayStart = Load.Bar == bar ? Progress() : 0f;
      Load.HadPregeneration |= !ZoneSystem.instance.LocationsGenerated || Current == Stage.Generating;
      if (Load.HadPregeneration || Load.DelayStart.HasValue) Load.Bar = bar;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.SetZoneGenerated), typeof(Vector2s))]
    private static void ZoneGenerated(Vector2s __0)
    {
      if (Current == Stage.Generating) Pregeneration.Pending?.Remove(__0);
    }

    private static float Progress()
    {
      if (Load.DelayStart is float start && DelayProgress is float delay) return Mathf.Lerp(start, 0.99f, delay);
      var zones = ZoneSystem.instance;
      if (zones && !zones.LocationsGenerated) return 0.8f * Mathf.Clamp01(zones.GenerateLocationsProgress);
      return Pregeneration.Pending is { } pending ? Mathf.Lerp(0.8f, 0.95f, 1f - (float)pending.Count / Pregeneration.Total) : 0.8f;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(LoadingIndicator), nameof(LoadingIndicator.LateUpdate))]
    private static void Draw(LoadingIndicator __instance, bool ___m_show, Image ___m_progressIndicator, Image ___m_background, TMP_Text ___m_text,
      Color ___m_progressIndicatorOriginalColor, Color ___m_backgroundOriginalColor, Color ___m_textOriginalColor, VisibilityFader ___m_progressVisibility)
    {
      if (Load.Bar != __instance) return;
      var game = Game.instance;
      var hud = Hud.instance;
      var show = ___m_show && game && game.m_firstSpawn && !game.IsShuttingDown() && hud && hud.m_loadingProgress.activeInHierarchy;
      if (show)
      {
        if (Load.HadPregeneration && ___m_text.text != Label)
        {
          Load.Text = ___m_text;
          Load.NativeText = ___m_text.text;
          __instance.SetText(Label, false);
        }
        ___m_progressIndicator.fillAmount = Progress();
      }
      else ClearLoad();
      ___m_progressIndicator.color = show ? ___m_progressIndicatorOriginalColor : ___m_progressVisibility.ModifyColorVisibility(___m_progressIndicatorOriginalColor);
      ___m_background.color = show ? ___m_backgroundOriginalColor : ___m_progressVisibility.ModifyColorVisibility(___m_backgroundOriginalColor);
      ___m_text.color = show ? ___m_textOriginalColor : ___m_progressVisibility.ModifyColorVisibility(___m_textOriginalColor);
    }
  }
}
