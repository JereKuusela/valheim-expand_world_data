using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using ExpandWorldData;
using ServerSync;

namespace Service;

internal class HiddenAttributes
{
  public bool? Browsable = false;
}

public enum DataMode
{
  On,
  Automatic,
  Off,
}

public class ConfigWrapper
{

  private readonly ConfigFile ConfigFile;
  private readonly ConfigSync ConfigSync;
  private readonly Action Regenerate;
  public ConfigWrapper(string command, ConfigFile configFile, ConfigSync configSync, Action regenerate)
  {
    ConfigFile = configFile;
    ConfigSync = configSync;
    Regenerate = regenerate;

    new Terminal.ConsoleCommand(command, "[key] [value] - Toggles or sets a config value.", (Terminal.ConsoleEventArgs args) =>
    {
      if (configSync.IsLocked && !configSync.IsAdmin)
      {
        args.Context.AddString("Error: Unable to edit locked config.");
        return;
      }
      if (args.Length < 2)
      {
        args.Context.AddString("Error: Missing the key.");
        return;
      }
      if (!SettingHandlers.TryGetValue(args[1].ToLowerInvariant(), out var handler))
      {
        args.Context.AddString("Error: Key not found.");
        return;
      }
      if (args.Length == 2)
        handler(args.Context, "");
      else
        handler(args.Context, string.Join(" ", args.Args.Skip(2)));
    }, optionsFetcher: () => SettingHandlers.Keys.ToList());
  }
  public CustomSyncedValue<string> AddValue(string identifier) => new(ConfigSync, identifier);
  // Internal state: not shown in config managers and not synced.
  public ConfigEntry<T> BindHidden<T>(string group, string name, T value) => ConfigFile.Bind(group, name, value, new ConfigDescription("Internal state, don't edit.", null, new HiddenAttributes()));
  public ConfigEntry<bool> BindLocking(string group, string name, bool value, ConfigDescription description)
  {
    var configEntry = ConfigFile.Bind(group, name, value, description);
    Register(configEntry);
    var syncedConfigEntry = ConfigSync.AddLockingConfigEntry(configEntry);
    syncedConfigEntry.SynchronizedConfig = true;
    return configEntry;
  }
  public ConfigEntry<bool> BindLocking(string group, string name, bool value, string description) => BindLocking(group, name, value, new ConfigDescription(description));
  public ConfigEntry<T> Bind<T>(string group, string name, T value, bool automaticRegenerate, ConfigDescription description, bool synchronizedSetting = true)
  {
    var configEntry = ConfigFile.Bind(group, name, value, description);
    if (automaticRegenerate)
      configEntry.SettingChanged += ForceRegen;
    if (configEntry is ConfigEntry<bool> boolEntry)
      Register(boolEntry);
    else if (configEntry is ConfigEntry<string> stringEntry)
      Register(stringEntry);
    else if (configEntry is ConfigEntry<DataMode> modeEntry)
      Register(modeEntry);
    else throw new NotImplementedException($"Config type not implemented for {name}.");
    var syncedConfigEntry = ConfigSync.AddConfigEntry(configEntry);
    syncedConfigEntry.SynchronizedConfig = synchronizedSetting;
    return configEntry;
  }
  public ConfigEntry<T> Bind<T>(string group, string name, T value, bool forceRegen, string description = "", bool synchronizedSetting = true) => Bind(group, name, value, forceRegen, new ConfigDescription(description), synchronizedSetting);
  // Auto: disabled until a data file is edited. Off: never enabled automatically.
  public ConfigEntry<DataMode> BindData(string group, string name, bool forceRegen, string description)
  {
    return Bind(group, name, DataMode.Automatic, forceRegen, description, false);
  }
  private void ForceRegen(object e, EventArgs s) => Regenerate();
  public static Dictionary<ConfigEntry<string>, float> Floats = [];
  public static Dictionary<ConfigEntry<string>, int?> Ints = [];
  public static Dictionary<ConfigEntry<int>, float> Amounts = [];

  public ConfigEntry<string> BindFloat(string group, string name, float value, bool forceRegen, string description = "", bool synchronizedSetting = true)
  {
    var entry = Bind(group, name, value.ToString(NumberFormatInfo.InvariantInfo), forceRegen, description, synchronizedSetting);
    entry.SettingChanged += (s, e) => Floats[entry] = TryParseFloat(entry);
    Floats[entry] = TryParseFloat(entry);
    return entry;
  }
  public ConfigEntry<string> BindInt(string group, string name, int? value, bool forceRegen, string description = "", bool synchronizedSetting = true)
  {
    var entry = Bind(group, name, value.HasValue ? value.ToString() : "", forceRegen, description, synchronizedSetting);
    entry.SettingChanged += (s, e) => Ints[entry] = TryParseInt(entry);
    Ints[entry] = TryParseInt(entry);
    return entry;
  }
  private static void AddMessage(Terminal context, string message)
  {
    context.AddString(message);
    Player.m_localPlayer?.Message(MessageHud.MessageType.TopLeft, message);
  }
  private readonly Dictionary<string, Action<Terminal, string>> SettingHandlers = [];
  private string ToKey(string name) => name.ToLowerInvariant().Replace(' ', '_').Replace("(", "").Replace(")", "");
  private void Register(ConfigEntry<bool> setting)
  {
    var name = setting.Definition.Key;
    var key = ToKey(name);
    SettingHandlers.Add(key, (Terminal terminal, string value) => Toggle(terminal, setting, name, value));
  }
  private void Register(ConfigEntry<string> setting)
  {
    var name = setting.Definition.Key;
    var key = ToKey(name);
    SettingHandlers.Add(key, (Terminal terminal, string value) => SetValue(terminal, setting, name, value));
  }
  private void Register(ConfigEntry<DataMode> setting)
  {
    var name = setting.Definition.Key;
    var key = ToKey(name);
    SettingHandlers.Add(key, (Terminal terminal, string value) =>
    {
      var lower = value.ToLowerInvariant();
      if (value == "") setting.Value = setting.Value == DataMode.On ? DataMode.Off : DataMode.On;
      else if (lower == "automatic") setting.Value = DataMode.Automatic;
      else if (IsTruthy(lower)) setting.Value = DataMode.On;
      else if (IsFalsy(lower)) setting.Value = DataMode.Off;
      AddMessage(terminal, $"{name} {setting.Value}.");
    });
  }
  private static string State(bool value) => value ? "enabled" : "disabled";
  private static readonly HashSet<string> Truthies = [
    "1",
    "true",
    "yes",
    "on"
  ];
  private static bool IsTruthy(string value) => Truthies.Contains(value);
  private static readonly HashSet<string> Falsies = [
    "0",
    "false",
    "no",
    "off"
  ];
  private static bool IsFalsy(string value) => Falsies.Contains(value);
  private static void Toggle(Terminal context, ConfigEntry<bool> setting, string name, string value)
  {
    if (value == "") setting.Value = !setting.Value;
    else if (IsTruthy(value)) setting.Value = true;
    else if (IsFalsy(value)) setting.Value = false;
    AddMessage(context, $"{name} {State(setting.Value)}.");
  }
  private static int? TryParseInt(ConfigEntry<string> setting)
  {
    if (int.TryParse(setting.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)) return result;
    return null;
  }
  private static float TryParseFloat(string value, float defaultValue)
  {
    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)) return result;
    return defaultValue;
  }
  private static float TryParseFloat(ConfigEntry<string> setting)
  {
    if (float.TryParse(setting.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)) return result;
    return TryParseFloat((string)setting.DefaultValue, 0f);
  }
  private static void SetValue(Terminal context, ConfigEntry<string> setting, string name, string value)
  {
    if (value == "")
    {
      AddMessage(context, $"{name}: {setting.Value}.");
      return;
    }
    setting.Value = value;
    AddMessage(context, $"{name} set to {value}.");
  }
}
