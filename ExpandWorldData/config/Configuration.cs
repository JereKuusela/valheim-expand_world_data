using System.IO;
using BepInEx;
using BepInEx.Configuration;
using ServerSync;
using Service;
using Common;
using ExpandWorldData.Biome;
using ExpandWorldData.AltBiomes;
using ExpandWorldData.Clutter;
using ExpandWorldData.Environment;
using ExpandWorldData.Territory;
using ExpandWorldData.World;
using ExpandWorldData.Data;
using ExpandWorldData.Locations;
using ExpandWorldData.Vegetation;
using ExpandWorldData.Dungeon;
using ExpandWorldData.Event;
using ExpandWorldData.Spawn;
using ExpandWorldData.Drop;

namespace ExpandWorldData;

public partial class Configuration
{
#nullable disable
  public static ConfigEntry<bool> configServerOnly;
  public static bool ServerOnly => configServerOnly.Value;
  public static ConfigEntry<bool> configSplitDataPerMod;
  public static bool SplitDataPerMod => configSplitDataPerMod.Value;
  public static ConfigEntry<bool> configLegacyGeneration;
  public static bool LegacyGeneration => configLegacyGeneration.Value;
  public static ConfigEntry<bool> configWorldhallaAltitude;
  public static bool WorldhallaAltitude => configWorldhallaAltitude.Value;
  public static ConfigEntry<bool> configCustomWaterColor;
  public static bool CustomWaterColor => configCustomWaterColor.Value;
  public static ConfigEntry<DataMode> configDataEvents;
  public static bool DataEvents => configDataEvents.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataPersistentEvents;
  public static bool DataPersistentEvents => configDataPersistentEvents.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataSpawns;
  public static bool DataSpawns => configDataSpawns.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataDrops;
  public static bool DataDrops => configDataDrops.Value == DataMode.On;
  public static ConfigEntry<bool> configMultipleEvents;
  public static bool MultipleEvents => configMultipleEvents.Value;
  public static ConfigEntry<bool> configCheckPerPlayer;
  public static bool CheckPerPlayer => configCheckPerPlayer.Value;
  public static ConfigEntry<string> configEventMinimumDistance;
  public static float EventMinimumDistance => ConfigWrapper.Floats[configEventMinimumDistance];
  public static ConfigEntry<string> configEventChance;
  public static float EventChance => ConfigWrapper.Floats[configEventChance];
  public static ConfigEntry<string> configEventInterval;
  public static float EventInterval => ConfigWrapper.Floats[configEventInterval];

  public static ConfigEntry<bool> configZoneSpawners;
  public static bool ZoneSpawners => configZoneSpawners.Value;
  public static ConfigEntry<bool> configRandomLocations;
  public static bool RandomLocations => configRandomLocations.Value;
  public static ConfigEntry<bool> configScaleLocationAltitudeRequirement;
  public static bool ScaleLocationAltitudeRequirement => configScaleLocationAltitudeRequirement.Value;
  private static ConfigEntry<string> configLocationPregenerationWait;
  private static ConfigEntry<string> configExtraLoadingDelay;
  public static float LocationPregenerationWait => ReadDuration(configLocationPregenerationWait);
  internal static float ExtraLoadingDelay => ReadDuration(configExtraLoadingDelay);
  private static float ReadDuration(ConfigEntry<string> entry)
  {
    var duration = ConfigWrapper.Floats[entry];
    return duration > 0f && !float.IsInfinity(duration) ? duration : 0f;
  }

  public static ConfigEntry<string> configDistanceWiggleLength;
  public static float DistanceWiggleLength => ConfigWrapper.Floats[configDistanceWiggleLength];
  public static ConfigEntry<string> configDistanceWiggleWidth;
  public static float DistanceWiggleWidth => ConfigWrapper.Floats[configDistanceWiggleWidth];
  public static ConfigEntry<string> configWiggleFrequency;
  public static float WiggleFrequency => ConfigWrapper.Floats[configWiggleFrequency];
  public static ConfigEntry<string> configWiggleWidth;
  public static float WiggleWidth => ConfigWrapper.Floats[configWiggleWidth];
  public static ConfigEntry<string> configAshlandsWidthRestriction;
  public static double AshlandsWidthRestriction => RestrictAshlands ? ConfigWrapper.Floats[configAshlandsWidthRestriction] : double.PositiveInfinity;
  public static ConfigEntry<string> configAshlandsLengthRestriction;
  public static double AshlandsLengthRestriction => RestrictAshlands ? ConfigWrapper.Floats[configAshlandsLengthRestriction] : double.PositiveInfinity;

  public static ConfigEntry<bool> configRestrictAshlands;
  public static bool RestrictAshlands => configRestrictAshlands.Value;
  public static ConfigEntry<bool> configAshlandsGap;
  public static bool AshlandsGap => configAshlandsGap.Value;
  public static ConfigEntry<bool> configDeepNorthGap;
  public static bool DeepNorthGap => configDeepNorthGap.Value;
  public static ConfigEntry<bool> configSwapPoles;
  public static bool SwapPoles => configSwapPoles.Value;
  public static ConfigEntry<bool> configFixPoleShaders;
  public static bool FixPoleShaders => configFixPoleShaders.Value;
  public static ConfigEntry<bool> configFixPoleShadersWater;
  public static bool FixPoleShadersWater => configFixPoleShadersWater.Value;
  public static ConfigEntry<string> configDeepNorthRadius;
  public static ConfigEntry<string> configDeepNorthOffset;
  public static ConfigEntry<string> configDeepNorthWobble;
  public static ConfigEntry<string> configDeepNorthFrequency;
  public static ConfigEntry<string> configAshlandsRadius;
  public static ConfigEntry<string> configAshlandsOffset;
  public static ConfigEntry<string> configAshlandsWobble;
  public static ConfigEntry<string> configAshlandsFrequency;
  public static Common.PoleFraction DeepNorthFraction => new(ConfigWrapper.Floats[configDeepNorthRadius], ConfigWrapper.Floats[configDeepNorthOffset], ConfigWrapper.Floats[configDeepNorthWobble], ConfigWrapper.Floats[configDeepNorthFrequency]);
  public static Common.PoleFraction AshlandsFraction => new(ConfigWrapper.Floats[configAshlandsRadius], ConfigWrapper.Floats[configAshlandsOffset], ConfigWrapper.Floats[configAshlandsWobble], ConfigWrapper.Floats[configAshlandsFrequency]);


  public static CustomSyncedValue<string> valueBiomeData;
  public static CustomSyncedValue<string> valueTerritoryData;
  public static CustomSyncedValue<string> valueWorldData;
  public static CustomSyncedValue<string> valueClutterData;
  public static CustomSyncedValue<string> valueEnvironmentData;
  public static CustomSyncedValue<string> valueNoBuildData;
  public static CustomSyncedValue<string> valueLocationClientData;
  public static CustomSyncedValue<string> valueSpawnData;
  public static CustomSyncedValue<string> valueAltBiomeData;
  public static CustomSyncedValue<string> valueEventData;
  public static CustomSyncedValue<string> valuePersistentEventData;
  public static CustomSyncedValue<string> valueDropData;
  public static ConfigEntry<DataMode> configDataEnvironments;
  public static bool DataEnvironments => configDataEnvironments.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataVegetation;
  public static bool DataVegetation => configDataVegetation.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataAltBiomes;
  public static bool DataAltBiomes => configDataAltBiomes.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataClutter;
  public static bool DataClutter => configDataClutter.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataDungeons;
  public static bool DataDungeons => configDataDungeons.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataRooms;
  public static bool DataRooms => configDataRooms.Value == DataMode.On;

  public static ConfigEntry<DataMode> configDataLocation;
  public static bool DataLocation => configDataLocation.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataBiome;
  public static bool DataBiome => configDataBiome.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataTerritory;
  public static bool DataTerritory => configDataTerritory.Value == DataMode.On;
  public static ConfigEntry<DataMode> configDataWorld;
  public static bool DataWorld => configDataWorld.Value == DataMode.On;
  public static ConfigEntry<bool> configDataMigration;
  public static bool DataMigration => configDataMigration.Value;
  public static ConfigEntry<int> configDataRevision;
  public static ConfigEntry<bool> configDataReload;
  public static bool DataReload => configDataReload.Value;

  public static ConfigEntry<string> configBlueprintFolder;
  public static string BlueprintGlobalFolder => Path.Combine("BepInEx", "config", configBlueprintFolder.Value);
  public static string BlueprintLocalFolder => Path.Combine(Paths.ConfigPath, configBlueprintFolder.Value);
#nullable enable

  private static string DataDescription(string what) => $"Use {what}. On: enabled. Automatic: enabled automatically when the data file is edited. Off: never enabled automatically.";

  public static void Init(ConfigWrapper wrapper, int initialRevision)
  {
    var section = "1. General";
    configServerOnly = wrapper.Bind(section, "Server only", false, false, "Allow clients without EWD. Clients with EWD ignore their local configs.");
    configLegacyGeneration = wrapper.Bind(section, "Legacy generation", false, true, "Old Expand World had a bug that cause incorrect generation near biome borders. Set this true for older worlds.");
    configLegacyGeneration.SettingChanged += (s, e) => Refresh.Request(Regen.Patches);
    configWorldhallaAltitude = wrapper.Bind(section, "Worldhalla altitude", true, true, "World data altitude checks use the Worldhalla (Riverheim) terrain.");
    configWorldhallaAltitude.SettingChanged += (s, e) =>
    {
      Compatibility.Worldhalla.UpdateActive();
      Refresh.Request(Regen.World);
    };
    configZoneSpawners = wrapper.Bind(section, "Zone spawners", true, false, "If disabled, zone spawners are not generated.");
    configZoneSpawners.SettingChanged += (s, e) => Refresh.Request(Regen.Patches);
    configRandomLocations = wrapper.Bind(section, "Random locations", false, false, "When enabled, all locations have a random generation instead of depending on the location coordinates.");

    section = "2. Features";
    configDistanceWiggleLength = wrapper.BindFloat(section, "Distance wiggle length", 500f, false);
    configDistanceWiggleLength.SettingChanged += (s, e) => WorldManager.Reload();
    configDistanceWiggleWidth = wrapper.BindFloat(section, "Distance wiggle width", 0.01f, false);
    configDistanceWiggleWidth.SettingChanged += (s, e) => WorldManager.Reload();
    configWiggleFrequency = wrapper.BindFloat(section, "Wiggle frequency", 20f, false, "How many wiggles are per each circle.");
    configWiggleFrequency.SettingChanged += (s, e) =>
    {
      WorldManager.Reload();
      Refresh.Request(Regen.Patches);
    };
    configWiggleWidth = wrapper.BindFloat(section, "Wiggle width", 100f, false, "How many meters are the wiggles.");
    configWiggleWidth.SettingChanged += (s, e) => WorldManager.Reload();
    configScaleLocationAltitudeRequirement = wrapper.Bind(section, "Scale location altitude requirement", false, false, "When enabled, location requirements are scaled based on the biome altitude delta and multiplier.");
    configScaleLocationAltitudeRequirement.SettingChanged += (s, e) => Refresh.Request(Regen.Patches);
    configLocationPregenerationWait = wrapper.BindFloat(section, "Location pregeneration wait (minutes)", 0f, false, "Wait up to this many minutes for pregenerated entries in expand_locations.yaml to finish before character creation.", synchronizedSetting: false);
    configExtraLoadingDelay = wrapper.BindFloat(section, "Extra loading delay (seconds)", 0f, false, "Keep the loading screen open for this many extra seconds after location placement completes.", synchronizedSetting: false);
    configCustomWaterColor = wrapper.Bind(section, "Custom water color", false, false, "When enabled, custom water color system is enabled.");
    configCustomWaterColor.SettingChanged += (s, e) => Refresh.Request(Regen.Patches | Regen.Water);

    section = "3. Data";
    configDataReload = wrapper.Bind(section, "Automatic data reload", true, false, "Data is loaded automatically on file changes. Requires restart to take effect.", synchronizedSetting: false);
    configSplitDataPerMod = wrapper.Bind(section, "Split data per mod", true, false, "When enabled, created data is saved to multiple files. If false, all data is saved in one file.", synchronizedSetting: false);
    configDataMigration = wrapper.Bind(section, "Automatic data migration", true, false, "Automatically add missing location, rooms and vegetation entries.", synchronizedSetting: false);
    configDataRevision = wrapper.BindHidden(section, "Data revision", initialRevision);
    configDataEnvironments = wrapper.BindData(section, "Environment data", false, DataDescription("environment data"));
    configDataEnvironments.SettingChanged += (s, e) => EnvironmentManager.ReadConfigs();
    configDataBiome = wrapper.BindData(section, "Biome data", true, DataDescription("biome data"));
    configDataBiome.SettingChanged += (s, e) => BiomeManager.ReadConfigs();
    configDataTerritory = wrapper.BindData(section, "Territory data", true, DataDescription("territory data"));
    configDataTerritory.SettingChanged += (s, e) => TerritoryManager.ReadConfigs();
    configDataClutter = wrapper.BindData(section, "Clutter data", false, DataDescription("clutter data"));
    configDataClutter.SettingChanged += (s, e) => ClutterManager.ReadConfigs();
    configDataDungeons = wrapper.BindData(section, "Dungeon data", false, DataDescription("dungeon data"));
    configDataDungeons.SettingChanged += (s, e) => DungeonManager.ReadConfigs();
    configDataRooms = wrapper.BindData(section, "Room data", false, DataDescription("dungeon room data"));
    configDataRooms.SettingChanged += (s, e) => RoomManager.ReadConfigs();
    configDataWorld = wrapper.BindData(section, "World data", true, DataDescription("world data"));
    configDataWorld.SettingChanged += (s, e) => WorldManager.ReadConfigs();
    configDataLocation = wrapper.BindData(section, "Location data", false, DataDescription("location data"));
    configDataLocation.SettingChanged += (s, e) => LocationManager.ReadConfigs();
    configDataVegetation = wrapper.BindData(section, "Vegetation data", false, DataDescription("vegetation data"));
    configDataVegetation.SettingChanged += (s, e) => VegetationManager.ReadConfigs();
    configDataAltBiomes = wrapper.BindData(section, "Alt biome data", false, DataDescription("alternative biome data"));
    configDataAltBiomes.SettingChanged += (s, e) => AltBiomeManager.ReadConfigs();
    configDataEvents = wrapper.BindData(section, "Event data", false, DataDescription("event data"));
    configDataEvents.SettingChanged += (s, e) => EventManager.ReadConfigs();
    configDataPersistentEvents = wrapper.BindData(section, "Persistent event data", false, DataDescription("persistent event data"));
    configDataPersistentEvents.SettingChanged += (s, e) => PersistentEvents.PersistentEventManager.ReadConfigs();
    configDataSpawns = wrapper.BindData(section, "Spawn data", false, DataDescription("spawn data"));
    configDataSpawns.SettingChanged += (s, e) => SpawnManager.ReadConfigs();
    configDataDrops = wrapper.BindData(section, "Drop data", false, DataDescription("drop data"));
    configDataDrops.SettingChanged += (s, e) => DropManager.ReadConfigs();
    configBlueprintFolder = wrapper.Bind(section, "Blueprint folder", "PlanBuild", false, "Folder relative to the config folder.");

    valueNoBuildData = wrapper.AddValue("no_build_data");
    valueNoBuildData.ValueChanged += () => NoBuildManager.Apply(valueNoBuildData.Value);
    valueLocationClientData = wrapper.AddValue("location_client_data");
    valueLocationClientData.ValueChanged += () => LocationClientData.Apply(valueLocationClientData.Value);
    valueEnvironmentData = wrapper.AddValue("environment_data");
    valueEnvironmentData.ValueChanged += () => EnvironmentManager.FromSetting(valueEnvironmentData.Value);
    valueBiomeData = wrapper.AddValue("biome_data");
    valueBiomeData.ValueChanged += () => BiomeManager.FromSetting(valueBiomeData.Value);
    valueTerritoryData = wrapper.AddValue("territory_data");
    valueTerritoryData.ValueChanged += () => TerritoryManager.FromSetting(valueTerritoryData.Value);
    valueClutterData = wrapper.AddValue("clutter_data");
    valueClutterData.ValueChanged += () => ClutterManager.FromSetting(valueClutterData.Value);
    valueWorldData = wrapper.AddValue("world_data");
    valueWorldData.ValueChanged += () => WorldManager.FromSetting(valueWorldData.Value);
    valueSpawnData = wrapper.AddValue("spawn_data");
    valueSpawnData.ValueChanged += () => SpawnManager.FromSetting(valueSpawnData.Value);
    valueAltBiomeData = wrapper.AddValue("altbiome_data");
    valueAltBiomeData.ValueChanged += () => AltBiomeManager.FromSetting(valueAltBiomeData.Value);
    valueEventData = wrapper.AddValue("event_data");
    valueEventData.ValueChanged += () => EventManager.FromSetting(valueEventData.Value);
    valuePersistentEventData = wrapper.AddValue("persistent_event_data");
    valuePersistentEventData.ValueChanged += () => PersistentEvents.PersistentEventManager.FromSetting(valuePersistentEventData.Value);
    valueDropData = wrapper.AddValue("drop_data");
    valueDropData.ValueChanged += () => DropManager.FromSetting(valueDropData.Value);

    section = "4. Poles";
    configRestrictAshlands = wrapper.Bind(section, "Restrict Ashlands position", true, true, "When enabled, restricts Ashlands biome position.");
    configAshlandsWidthRestriction = wrapper.BindFloat(section, "Ashlands width restriction", 7500f, true, "How wide is the Ashlands biome (meters).");
    configAshlandsLengthRestriction = wrapper.BindFloat(section, "Ashlands length restriction", 1000f, true, "How long/deep is the Ashlands biome (meters).");
    configAshlandsGap = wrapper.Bind(section, "Ashlands gap", true, true, "When enabled, Ashlands biome has an Ocean gap above it.");
    configDeepNorthGap = wrapper.Bind(section, "Deep North gap", true, true, "When enabled, Deep North biome has an Ocean gap below it.");
    configSwapPoles = wrapper.Bind(section, "Swap poles", false, true, "When enabled, Ashlands and Deep North swap places.");
    configFixPoleShaders = wrapper.Bind(section, "Fix pole shaders", true, false, "When enabled, the snow and other effects follow the pole rings.");
    configFixPoleShadersWater = wrapper.Bind(section, "Fix pole shaders (water)", false, false, "When enabled, the water shader is also patched. Experimental.");
    const string ringInfo = " Multiplied by the world radius.";
    const string frequencyInfo = "How many times the border wiggles around the world. Rounded to a whole number. The shaders only follow this on Direct3D.";
    configDeepNorthRadius = wrapper.BindFloat(section, "Deep North radius", 1.2f, true, "Distance from the ring center to the Deep North border." + ringInfo);
    configDeepNorthOffset = wrapper.BindFloat(section, "Deep North offset", 0.4f, true, "Distance from the world center to the ring center (south)." + ringInfo);
    configDeepNorthWobble = wrapper.BindFloat(section, "Deep North wobble", 0.01f, true, "How much the Deep North border wiggles." + ringInfo);
    configDeepNorthFrequency = wrapper.BindFloat(section, "Deep North wobble frequency", 20f, true, frequencyInfo);
    configAshlandsRadius = wrapper.BindFloat(section, "Ashlands radius", 1.2f, true, "Distance from the ring center to the Ashlands border. The shaders use 12.5 meters less." + ringInfo);
    configAshlandsOffset = wrapper.BindFloat(section, "Ashlands offset", 0.4f, true, "Distance from the world center to the ring center (north)." + ringInfo);
    configAshlandsWobble = wrapper.BindFloat(section, "Ashlands wobble", 0.01f, true, "How much the Ashlands border wiggles." + ringInfo);
    configAshlandsFrequency = wrapper.BindFloat(section, "Ashlands wobble frequency", 20f, true, frequencyInfo);

    section = ConfigMoves.EventSection;
    configMultipleEvents = wrapper.Bind(section, "Multiple events", false, false, "If enabled, multiple events can be active at the same time.");
    configMultipleEvents.SettingChanged += (s, e) => Refresh.Request(Regen.Patches);
    configCheckPerPlayer = wrapper.Bind(section, "Check per player", false, false, "If enabled, the event check is done separately for each player.");
    configCheckPerPlayer.SettingChanged += (s, e) => Refresh.Request(Regen.Patches);
    configEventMinimumDistance = wrapper.BindFloat(section, "Minimum distance between events", 100f, false, "The minimum distance between events.");
    configEventChance = wrapper.BindFloat(section, "Random event chance", 20f, false, "The chance to try starting a random event.");
    configEventInterval = wrapper.BindFloat(section, "Random event interval", 46f, false, "How often the random events are checked (minutes).");
    configEventChance.SettingChanged += (s, e) => EventManager.ApplyTiming(RandEventSystem.instance);
    configEventInterval.SettingChanged += (s, e) => EventManager.ApplyTiming(RandEventSystem.instance);
  }
}
