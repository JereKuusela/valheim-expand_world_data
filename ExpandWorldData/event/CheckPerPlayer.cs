using System.Collections.Generic;
using UnityEngine;

namespace ExpandWorldData.Event;

public class CheckPerPlayer
{
  internal static void UpdateEvents(RandEventSystem __instance, float dt)
  {
    if (Game.m_eventRate == 0f) return;
    if (RandEventSystem.s_randomEventNeedsRefresh) RandEventSystem.RefreshPlayerEventData();
    CheckGlobalEvent(__instance, dt);
    CheckStandaloneEvents(__instance, dt);
  }

  private static void CheckGlobalEvent(RandEventSystem system, float delta)
  {
    if (!TryResetTimer(ref system.m_eventTimer, system.m_eventIntervalMin * 60f, delta)) return;
    foreach (var player in RandEventSystem.s_playerEventDatas)
    {
      if (Random.Range(0f, 100f) > system.m_eventChance / Game.m_eventRate) continue;
      var events = GetPossibleRandomEvents(system, player);
      if (events.Count == 0) continue;
      var selected = events[Random.Range(0, events.Count)];
      system.SetRandomEvent(selected.Key, selected.Value);
    }
  }

  private static void CheckStandaloneEvents(RandEventSystem system, float delta)
  {
    foreach (var randomEvent in system.m_events)
    {
      if (!IsStandalone(system, randomEvent)) continue;
      if (!TryResetTimer(ref randomEvent.m_time, randomEvent.m_standaloneInterval, delta)) continue;
      foreach (var player in RandEventSystem.s_playerEventDatas)
      {
        List<RandEventSystem.PlayerEventData> players = [player];
        if (Random.Range(0f, 100f) > randomEvent.m_standaloneChance / Game.m_eventRate || !system.HaveGlobalKeys(randomEvent, players)) continue;
        var points = system.GetValidEventPoints(randomEvent, players);
        if (points.Count > 0) system.SetRandomEvent(randomEvent, points[Random.Range(0, points.Count)]);
      }
    }
  }

  private static bool IsStandalone(RandEventSystem system, RandomEvent ev) =>
    ev.m_enabled && ev.m_standaloneInterval > 0f && ev.m_standaloneChance > 0f && system.m_activeEvent != ev;

  private static bool TryResetTimer(ref float timer, float interval, float delta)
  {
    if (timer + delta <= interval * Game.m_eventRate) return false;
    // The original method still runs and adds delta back.
    timer = -delta;
    return true;
  }

  private static List<KeyValuePair<RandomEvent, Vector3>> GetPossibleRandomEvents(RandEventSystem system, RandEventSystem.PlayerEventData player)
  {
    system.m_lastPossibleEvents.Clear();
    foreach (var randomEvent in system.m_events)
    {
      List<RandEventSystem.PlayerEventData> players = [player];
      if (!randomEvent.m_enabled || !randomEvent.m_random || !system.HaveGlobalKeys(randomEvent, players)) continue;
      var points = system.GetValidEventPoints(randomEvent, players);
      if (points.Count > 0) system.m_lastPossibleEvents.Add(new(randomEvent, points[Random.Range(0, points.Count)]));
    }
    return system.m_lastPossibleEvents;
  }
}