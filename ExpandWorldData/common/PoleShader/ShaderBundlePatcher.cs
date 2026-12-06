// Shared code: keep identical in EWD and EWS (common/). Sync changes to both.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using LZ4ps;

namespace Common;

// A shader inside a game bundle, found through the bundle's asset container.
public sealed class ShaderTarget
{
  public readonly string Bundle;
  public readonly string ContainerPath;
  public readonly string Name;
  public readonly bool Optional;

  public ShaderTarget(string bundle, string containerPath, string name, bool optional = false)
  {
    Bundle = bundle;
    ContainerPath = containerPath;
    Name = name;
    Optional = optional;
  }
}

// Shaders with the pole ring compiled in (SoftRef bundles of the game).
public static class PoleShaderTargets
{
  public const string Heightmap = "Custom/Heightmap";
  public const string Vegetation = "Custom/Vegetation";
  public const string StaticRock = "Custom/StaticRock";
  public const string Piece = "Custom/Piece";
  public const string Water = "Custom/Water";

  public static readonly ShaderTarget[] All =
  [
    new("b7b69eaf", "Assets/Shaders/Heightmap.shader", Heightmap),
    new("c4210710", "Assets/Shaders/Vegetation.shader", Vegetation),
    new("c4210710", "Assets/Shaders/StaticRock.shader", StaticRock),
    new("c4210710", "Assets/Shaders/Piece.shader", Piece),
    new("eb7a4308", "Assets/Shaders/Water.shader", Water, true),
  ];
}

// Writes a small bundle with ring-patched copies of the given shaders.
// Only the shaders and the bundle's asset table are kept, so the output stays small even for the huge game bundles.
public static class ShaderBundlePatcher
{
  // Shader platform numbers of the compiled programs.
  public const int Direct3D = 4;
  public const int OpenGLCore = 15;
  public const int Vulkan = 18;
  // Written to the cache file names, bump when the output changes.
  public const int Format = 2;

  public sealed class Result
  {
    public readonly Dictionary<string, DxbcPatchStats> Shaders = [];
    public string Cab = "";
  }

  public static Result Patch(string sourcePath, string outputPath, PoleRings rings, IReadOnlyList<ShaderTarget> targets, int platform)
  {
    var result = new Result();
    var temp = outputPath + ".unpacked";
    var packed = outputPath + ".part";
    var manager = new AssetsManager();
    try
    {
      var bundle = manager.LoadBundleFile(sourcePath, false);
      var fileInstance = manager.LoadAssetsFileFromBundle(bundle, 0, false);
      var file = fileInstance.file;
      var oldCab = bundle.file.BlockAndDirInfo.DirectoryInfos[0].Name;
      var key = "|pole|" + rings.Key + "|" + Format + "|p" + platform;
      var cab = "CAB-" + Hex(Md5(oldCab + key));

      var tables = file.GetAssetsOfType(AssetClassID.AssetBundle);
      if (tables.Count != 1) throw new PoleShaderException("The bundle has no unique asset table.");
      var table = tables[0];
      var assetBundle = manager.GetBaseField(fileInstance, table);
      var container = assetBundle["m_Container"]["Array"].Children;
      var preload = assetBundle["m_PreloadTable"]["Array"].Children;

      var keptEntries = new List<AssetTypeValueField>();
      var keptIds = new Dictionary<long, ShaderTarget>();
      foreach (var target in targets)
      {
        var entry = container.FirstOrDefault(e => string.Equals(e[0].AsString, target.ContainerPath, StringComparison.OrdinalIgnoreCase));
        if (entry == null)
        {
          if (target.Optional) continue;
          throw new PoleShaderException($"{target.ContainerPath} is not in the bundle.");
        }
        keptEntries.Add(entry);
        keptIds[entry[1]["asset"]["m_PathID"].AsLong] = target;
      }
      if (keptIds.Count == 0) throw new PoleShaderException("None of the shaders were found.");

      foreach (var pair in keptIds)
      {
        var info = file.GetAssetInfo(pair.Key) ?? throw new PoleShaderException($"Missing object for {pair.Value.Name}.");
        var shader = manager.GetBaseField(fileInstance, info);
        var name = ShaderName(shader);
        if (name != pair.Value.Name) throw new PoleShaderException($"Expected shader {pair.Value.Name} but found {name}.");
        result.Shaders[name] = PatchShader(shader, rings, platform, key + "|" + name, name == PoleShaderTargets.Water);
        Rederive(shader["m_AssetGUID"], key + "|" + name);
        info.SetNewData(shader);
      }

      foreach (var info in file.AssetInfos.ToList())
        if (info.PathId != table.PathId && !keptIds.ContainsKey(info.PathId)) info.SetRemoved();

      // The asset table keeps only the kept shaders and the dependencies listed for them.
      var newPreload = new List<AssetTypeValueField>();
      foreach (var entry in keptEntries)
      {
        var index = entry[1]["preloadIndex"].AsInt;
        var size = entry[1]["preloadSize"].AsInt;
        var start = newPreload.Count;
        for (var i = index; i < index + size && i < preload.Count; i++)
        {
          var pointer = preload[i];
          var local = pointer["m_FileID"].AsInt == 0;
          if (local && !keptIds.ContainsKey(pointer["m_PathID"].AsLong)) continue;
          newPreload.Add(pointer);
        }
        entry[1]["preloadIndex"].AsInt = start;
        entry[1]["preloadSize"].AsInt = newPreload.Count - start;
      }
      assetBundle["m_PreloadTable"]["Array"].Children = newPreload;
      assetBundle["m_Container"]["Array"].Children = keptEntries;
      assetBundle["m_Name"].AsString = cab;
      assetBundle["m_AssetBundleName"].AsString = cab;
      table.SetNewData(assetBundle);

      var directory = bundle.file.BlockAndDirInfo.DirectoryInfos[0];
      directory.Name = cab;
      directory.SetNewData(file);
      // Stream data of the dropped objects (textures, meshes) would make the copy as big as the game bundle.
      foreach (var other in bundle.file.BlockAndDirInfo.DirectoryInfos.Skip(1)) other.SetRemoved();
      result.Cab = cab;

      Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
      using (var writer = new AssetsFileWriter(temp)) bundle.file.Write(writer);
      manager.UnloadAll();

      var plain = new AssetBundleFile();
      using (var stream = File.OpenRead(temp))
      {
        plain.Read(new AssetsFileReader(stream));
        using var output = new AssetsFileWriter(packed);
        plain.Pack(output, AssetBundleCompressionType.LZ4);
        plain.Close();
      }
      if (File.Exists(outputPath)) File.Delete(outputPath);
      File.Move(packed, outputPath);
      return result;
    }
    finally
    {
      manager.UnloadAll();
      TryDelete(temp);
      TryDelete(packed);
    }
  }

  private static string ShaderName(AssetTypeValueField shader)
  {
    var name = shader["m_ParsedForm"]["m_Name"];
    return (name.IsDummy ? shader["m_Name"] : name).AsString;
  }

  // Patches the programs of the platform and updates the blob tables. Programs of other platforms are kept as is.
  private static DxbcPatchStats PatchShader(AssetTypeValueField shader, PoleRings rings, int platform, string key, bool water)
  {
    var platforms = shader["platforms"]["Array"].Children.Select(c => c.AsUInt).ToList();
    var offsets = shader["offsets"]["Array"];
    var compressed = shader["compressedLengths"]["Array"];
    var decompressed = shader["decompressedLengths"]["Array"];
    var blob = shader["compressedBlob"]["Array"].AsByteArray;
    var output = new MemoryStream();
    var total = new DxbcPatchStats();
    for (var p = 0; p < platforms.Count; p++)
    {
      var count = offsets[p]["Array"].Children.Count;
      for (var k = 0; k < count; k++)
      {
        var offset = offsets[p]["Array"][k].AsUInt;
        var length = compressed[p]["Array"][k].AsUInt;
        var size = decompressed[p]["Array"][k].AsUInt;
        var stored = new byte[length];
        Array.Copy(blob, offset, stored, 0, length);
        if (platforms[p] == platform)
        {
          // A chunk can be stored without compression.
          var data = length == size ? stored : LZ4Codec.Decode32(stored, 0, stored.Length, (int)size);
          var stats = platform switch
          {
            Direct3D => DxbcPatcher.Patch(data, rings),
            Vulkan => VulkanPatcher.Patch(data, rings, key, water),
            OpenGLCore => GlslPatcher.Patch(data, rings),
            _ => throw new PoleShaderException($"Shader platform {platform} is not supported."),
          };
          total.Containers += stats.Containers;
          total.Radii += stats.Radii;
          total.Offsets += stats.Offsets;
          total.Wobbles += stats.Wobbles;
          if (stats.Containers > 0) stored = length == size ? data : LZ4Codec.Encode32HC(data, 0, data.Length);
        }
        offsets[p]["Array"][k].AsUInt = (uint)output.Length;
        compressed[p]["Array"][k].AsUInt = (uint)stored.Length;
        output.Write(stored, 0, stored.Length);
      }
    }
    if (total.Radii == 0 || total.Offsets == 0)
      throw new PoleShaderException("The shader has no ring to patch for this graphics API.");
    shader["compressedBlob"]["Array"].AsByteArray = output.ToArray();
    return total;
  }

  // Unity keys its program caches with the shader identity, so the copy must not share the identity of the game's shader.
  private static void Rederive(AssetTypeValueField guid, string key)
  {
    if (guid.IsDummy) return;
    var leaves = new List<AssetTypeValueField>();
    Leaves(guid, leaves);
    var hash = Md5(key);
    for (var i = 0; i < leaves.Count; i++)
    {
      var leaf = leaves[i];
      var value = hash[i % hash.Length];
      switch (leaf.TemplateField.ValueType)
      {
        case AssetValueType.UInt8: leaf.AsByte = value; break;
        case AssetValueType.UInt32: leaf.AsUInt = BitConverter.ToUInt32(hash, 4 * (i % 4)); break;
        case AssetValueType.Int32: leaf.AsInt = BitConverter.ToInt32(hash, 4 * (i % 4)); break;
      }
    }
  }

  private static void Leaves(AssetTypeValueField field, List<AssetTypeValueField> leaves)
  {
    if (field.Children.Count == 0)
    {
      leaves.Add(field);
      return;
    }
    foreach (var child in field.Children) Leaves(child, leaves);
  }

  private static byte[] Md5(string text)
  {
    using var md5 = MD5.Create();
    return md5.ComputeHash(Encoding.UTF8.GetBytes(text));
  }

  private static string Hex(byte[] bytes) => string.Concat(bytes.Select(b => b.ToString("x2")));

  private static void TryDelete(string path)
  {
    try
    {
      if (File.Exists(path)) File.Delete(path);
    }
    catch (IOException)
    {
    }
  }
}
