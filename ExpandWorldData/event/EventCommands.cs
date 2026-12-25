using Service;
using UnityEngine;

namespace ExpandWorldData.Event;

public class Commands
{
  internal static void RunStartCommands(RandomEvent __instance)
  {
    var data = GetData(__instance);
    if (data?.StartCommands != null)
      CommandManager.RunCommand(data.StartCommands, __instance.m_pos, Quaternion.identity.eulerAngles);
  }

  internal static void RunEndCommands(RandomEvent __instance)
  {
    var data = GetData(__instance);
    if (data?.EndCommands != null)
      CommandManager.RunCommand(data.EndCommands, __instance.m_pos, Quaternion.identity.eulerAngles);
  }

  private static ExtraData? GetData(RandomEvent ev)
  {
    // Boss and zone events only exist on clients, so dedicated servers couldn't run their commands.
    if (ev == RandEventSystem.instance.m_forcedEvent) return null;
    // Null when the running event has been removed or disabled by a reload.
    var baseEvent = RandEventSystem.instance.GetEvent(ev.m_name);
    return baseEvent != null && Loader.ExtraData.TryGetValue(baseEvent, out var data) ? data : null;
  }
}
