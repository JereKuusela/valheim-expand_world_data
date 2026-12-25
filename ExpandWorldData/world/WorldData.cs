using System.ComponentModel;
using Common;
using ExpandWorldData.Biome;
using ExpandWorldData.Data;

namespace ExpandWorldData.World;

public class WorldYaml
{
  [DefaultValue("")]
  public string biome = "";
  [DefaultValue("")]
  public string territory = "";
  [DefaultValue("")]
  public string altBiome = "";
  [DefaultValue(10000f)]
  public float maxAltitude = 10000f;
  [DefaultValue(-1000f)]
  public float minAltitude = -1000f;
  [DefaultValue(1f)]
  public float maxDistance = 1f;
  [DefaultValue(0f)]
  public float minDistance = 0f;
  [DefaultValue(1f)]
  public float maxSector = 1f;
  [DefaultValue(0f)]
  public float minSector = 0f;
  [DefaultValue(0f)]
  public float centerX = 0f;
  [DefaultValue(0f)]
  public float centerY = 0f;
  [DefaultValue(null)]
  public float? sizeX;
  [DefaultValue(null)]
  public float? sizeY;
  [DefaultValue(0f)]
  public float rotation = 0f;
  [DefaultValue(1f)]
  public float amount = 1f;
  [DefaultValue(1f)]
  public float stretch = 1f;
  [DefaultValue("")]
  public string seed = "";
  [DefaultValue(true)]
  public bool wiggleDistance = true;
  [DefaultValue(true)]
  public bool wiggleSector = true;

  [DefaultValue(null)]
  public float? wiggleDistanceLength;
  [DefaultValue(null)]
  public float? wiggleDistanceWidth;
  [DefaultValue(null)]
  public float? wiggleSectorLength;
  [DefaultValue(null)]
  public float? wiggleSectorWidth;
  [DefaultValue(true)]
  public bool wiggleRectangle = true;
  [DefaultValue(null)]
  public float? wiggleRectangleLength;
  [DefaultValue(null)]
  public float? wiggleRectangleWidth;
  [DefaultValue("")]
  public string boiling = "";
  [DefaultValue(false)]
  public bool snow = false;
}


public class WorldEntry
{
  public static float ConvertDist(float percent) => percent * WorldInfo.Radius;
  public WorldEntry(WorldYaml data, string fileName)
  {
    territory = data.territory;
    altBiomes = Parse.Split(data.altBiome);
    if (data.biome != "")
      biome = DataManager.ToBiomes(data.biome, fileName);
    biomeSeed = BiomeManager.GetTerrain(biome);
    if (Parse.TryInt(data.seed, out var s))
      seed = s;
    else if (BiomeManager.TryGetBiome(data.seed, out var biome))
      biomeSeed = biome;

    if (data.boiling == "" && (biome & BiomeManager.LavaBiomes) != 0)
      boiling = 1f;
    if (data.boiling == "true")
      boiling = 1f;
    if (Parse.TryFloat(data.boiling, out var b))
      boiling = b;

    maxAltitude = data.maxAltitude;
    minAltitude = data.minAltitude;
    checkAltitude = minAltitude > -1000f || maxAltitude < 10000f;
    maxDistance = ConvertDist(data.maxDistance);
    minDistance = ConvertDist(data.minDistance);
    maxSector = data.maxSector;
    minSector = data.minSector;
    centerX = ConvertDist(data.centerX);
    centerY = ConvertDist(data.centerY);
    amount = data.amount;
    stretch = data.stretch;
    wiggleDistanceLength = Configuration.WiggleFrequency;
    wiggleDistanceWidth = Configuration.WiggleWidth;
    wiggleSectorLength = Configuration.DistanceWiggleLength;
    wiggleSectorWidth = Configuration.DistanceWiggleWidth;
    if (!data.wiggleDistance)
      wiggleDistanceWidth = 0f;
    if (!data.wiggleSector)
      wiggleSectorWidth = 0f;
    if (data.wiggleDistanceLength.HasValue)
      wiggleDistanceLength = data.wiggleDistanceLength.Value;
    if (data.wiggleDistanceWidth.HasValue)
      wiggleDistanceWidth = data.wiggleDistanceWidth.Value;
    if (data.wiggleSectorLength.HasValue)
      wiggleSectorLength = data.wiggleSectorLength.Value;
    if (data.wiggleSectorWidth.HasValue)
      wiggleSectorWidth = data.wiggleSectorWidth.Value;

    hasRectangle = data.sizeX.HasValue || data.sizeY.HasValue;
    if (data.sizeX.HasValue)
      halfSizeX = ConvertDist(data.sizeX.Value) / 2f;
    if (data.sizeY.HasValue)
      halfSizeY = ConvertDist(data.sizeY.Value) / 2f;
    var radians = data.rotation * UnityEngine.Mathf.Deg2Rad;
    rotationCos = UnityEngine.Mathf.Cos(radians);
    rotationSin = UnityEngine.Mathf.Sin(radians);
    wiggleRectangleLength = data.wiggleRectangleLength ?? Configuration.DistanceWiggleLength;
    wiggleRectangleWidth = data.wiggleRectangle ? data.wiggleRectangleWidth ?? Configuration.WiggleWidth : 0f;

    snow = data.snow;

    if (minSector < 0f) minSector += 1f;
    if (maxSector > 1f) maxSector -= 1f;
  }
  public Heightmap.Biome biome = Heightmap.Biome.None;
  public string territory = "";
  public string[] altBiomes = [];
  public float maxAltitude = 10000f;
  public float minAltitude = -1000f;
  // Default range covers every possible height.
  public bool checkAltitude = false;
  public float maxDistance = 1f;
  public float minDistance = 0f;
  public float maxSector = 1f;
  public float minSector = 0f;
  public float centerX = 0f;
  public float centerY = 0f;
  public float amount = 1f;
  public float stretch = 1f;
  public Heightmap.Biome biomeSeed = Heightmap.Biome.None;
  public int? seed = null;
  public float wiggleDistanceLength = 20f;
  public float wiggleDistanceWidth = 100f;
  public float wiggleSectorLength = 500f;
  public float wiggleSectorWidth = 0.01f;
  public bool hasRectangle = false;
  public float halfSizeX = float.PositiveInfinity;
  public float halfSizeY = float.PositiveInfinity;
  public float rotationCos = 1f;
  public float rotationSin = 0f;
  public float wiggleRectangleLength = 500f;
  public float wiggleRectangleWidth = 100f;
  public float boiling = 0f;
  public bool snow = false;
}
