using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace ExpandWorldData.Compatibility;

public class BetterContinents
{
  public const string GUID = "BetterContinents";
  private static FieldInfo? SettingsField;
  private static FieldInfo? IsEnabledField;

  public static void Apply()
  {
    if (!Chainloader.PluginInfos.TryGetValue(GUID, out var info)) return;
    var assembly = info.Instance.GetType().Assembly;
    var type = assembly.GetType("BetterContinents.BetterContinents");
    if (type == null) return;
    SettingsField = AccessTools.Field(type, "Settings");
    var settingsType = assembly.GetType("BetterContinents.BetterContinents+BetterContinentsSettings");
    if (settingsType == null) return;
    IsEnabledField = AccessTools.Field(settingsType, "EnabledForThisWorld");
  }

  // Better Continents has its own world, so the ring of the shaders is left to it.
  public static bool IsEnabled()
  {
    if (SettingsField == null || IsEnabledField == null) return false;
    var settings = SettingsField.GetValue(null);
    if (settings == null) return false;
    return (bool)IsEnabledField.GetValue(settings);
  }
}
