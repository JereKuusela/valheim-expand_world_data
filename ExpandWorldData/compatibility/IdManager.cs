using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace ExpandWorldData.Compatibility;


// Base game has a way to execute commands on the server, but there is no admin check on it.
[HarmonyPatch]
public class IdManager
{
  public static string RPC_RequestIds = "EW_RequestIds";
  public static string RPC_SyncLocationIds = "EW_SyncLocationIds";
  public static string RPC_SyncVegetationIds = "EW_SyncVegetationIds";
  private static bool IsAllowed(ZRpc rpc)
  {
    var zNet = ZNet.instance;
    if (!zNet || !zNet.enabled)
      return false;
    return rpc != null && zNet.IsAdmin(rpc.GetSocket().GetHostName());
  }
  private static readonly List<ZRpc> RegisteredIdClients = [];
  private static bool TryRegisterIdSyncing(ZRpc rpc)
  {
    if (!IsAllowed(rpc)) return false;
    if (RegisteredIdClients.Contains(rpc)) return true;
    RegisteredIdClients.Add(rpc);
    rpc.Invoke(RPC_SyncLocationIds, [LocationIds()]);
    rpc.Invoke(RPC_SyncVegetationIds, [VegetationIds()]);
    return true;
  }
  public static void SendLocationIds() => SendIds(RPC_SyncLocationIds, LocationIds());
  public static void SendVegetationIds() => SendIds(RPC_SyncVegetationIds, VegetationIds());
  private static void SendIds(string method, string ids)
  {
    RegisteredIdClients.RemoveAll(rpc => !rpc.IsConnected());
    foreach (var rpc in RegisteredIdClients)
    {
      if (IsAllowed(rpc)) rpc.Invoke(method, [ids]);
    }
  }

  private static string LocationIds() => string.Join("|", [.. ZoneSystem.instance.m_locations.Where(IsValid).Select(l => l.m_prefab.name).Distinct()]);
  private static bool IsValid(ZoneSystem.ZoneLocation loc) => loc != null && (loc.m_prefab.IsValid || !string.IsNullOrEmpty(loc.m_prefab.m_name));

  private static string VegetationIds() => string.Join("|", [.. ZoneSystem.instance.m_vegetation.Where(IsValid).Select(v => v.m_name).Distinct()]);
  private static bool IsValid(ZoneSystem.ZoneVegetation veg) => veg != null && veg.m_prefab != null;

  [HarmonyPatch(typeof(ZNet), nameof(ZNet.RPC_PeerInfo)), HarmonyPostfix, HarmonyAfter("server_devcommands")]
  static void RegisterRPC(ZNet __instance, ZRpc rpc)
  {
    if (!__instance.IsServer()) return;
    var previous = Chainloader.PluginInfos.ContainsKey("server_devcommands") &&
      rpc.m_functions.TryGetValue(RPC_RequestIds.GetStableHashCode(), out var handler) ? handler : null;
    rpc.Register(RPC_RequestIds, peer =>
    {
      if (!TryRegisterIdSyncing(peer)) previous?.Invoke(peer, new());
    });
  }

  [HarmonyPatch(typeof(ZNet), nameof(ZNet.OnDestroy)), HarmonyPrefix]
  static void ClearClients(ZNet __instance)
  {
    if (__instance == ZNet.instance) RegisteredIdClients.Clear();
  }
}
