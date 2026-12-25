using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ExpandWorldData.Event;

public class MultiEvent(RandomEvent ev, int count)
{
  public RandomEvent Event = ev;
  public int Count = count;
}

public class MultipleEvents
{
  public static readonly List<MultiEvent> Events = [];

  internal static bool UpdateEvents(RandEventSystem __instance)
  {
    var delta = Time.fixedDeltaTime;
    SavedEvents.Restore(__instance);
    __instance.UpdateForcedEvents(delta);
    __instance.UpdateRandomEvent(delta);
    __instance.m_forcedEvent?.Update(true, true, true, delta);
    var expired = Events.Where(entry => entry.Event.Update(true, true, __instance.IsAnyPlayerInEventArea(entry.Event), delta)).ToList();
    Stop(__instance, expired);
    if (__instance.m_forcedEvent != null) __instance.SetActiveEvent(__instance.m_forcedEvent);
    else if (Player.m_localPlayer)
    {
      var randomEvent = Events.OrderBy(entry => Utils.DistanceXZ(entry.Event.m_pos, Player.m_localPlayer.transform.position)).FirstOrDefault()?.Event;
      __instance.m_randomEvent = randomEvent;
      __instance.SetActiveEvent(randomEvent != null && __instance.IsInsideRandomEventArea(randomEvent, Player.m_localPlayer.transform.position) ? randomEvent : null);
    }
    else __instance.SetActiveEvent(null);
    return false;
  }

  internal static bool SetEvent(RandEventSystem __instance, RandomEvent ev, Vector3 pos)
  {
    if (ev == null)
    {
      // Copied to support events stopping other events.
      Stop(__instance, [.. Events]);
      return false;
    }
    var nearby = Events.Where(entry => Utils.DistanceXZ(entry.Event.m_pos, pos) < Configuration.EventMinimumDistance).ToList();
    Stop(__instance, nearby);
    var randomEvent = ev.Clone();
    randomEvent.m_pos = pos;
    randomEvent.OnStart();
    Events.Add(new(randomEvent, nearby.Sum(entry => entry.Count) + 1));
    __instance.SendCurrentRandomEvent();
    return false;
  }

  private static void Stop(RandEventSystem system, List<MultiEvent> entries)
  {
    entries.ForEach(entry =>
    {
      if (entry.Event == system.m_activeEvent) system.SetActiveEvent(null, true);
      entry.Event.OnStop();
    });
    Events.RemoveAll(entries.Contains);
  }

  internal static bool SendEvent()
  {
    if (Events.Count == 0) return true;
    if (Events.Count == 1)
    {
      var randomEvent = Events[0].Event;
      ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, "SetEvent", [randomEvent.m_name, randomEvent.m_time, randomEvent.m_pos]);
      return false;
    }
    ZNet.instance.GetPeers().ForEach(peer =>
    {
      if (peer.m_rpc == null) return;
      var randomEvent = Events.OrderBy(entry => Utils.DistanceXZ(entry.Event.m_pos, peer.m_refPos)).First().Event;
      ZRoutedRpc.instance.InvokeRoutedRPC(peer.m_uid, "SetEvent", [randomEvent.m_name, randomEvent.m_time, randomEvent.m_pos]);
    });
    return false;
  }
}