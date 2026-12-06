// Shared code: keep identical in EWD and EWS (common/). Sync changes to both.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BepInEx;
using Service;
using UnityEngine;
using UnityEngine.Rendering;

namespace Common;

// The ring of the pole snow is compiled into the game's shaders, so ring-patched copies of them are put on the game's materials.
// The patched bundles are built once in the background and then reused from the cache.
public static class PoleShaderSwap
{
  private const float SweepInterval = 30f;
  private const float RescanDelay = 0.5f;
  private static readonly int DepthId = Shader.PropertyToID("_depth");
  private static readonly int UseGlobalWindId = Shader.PropertyToID("_UseGlobalWind");
  private static readonly int IsLodId = Shader.PropertyToID("_IsLod");
  private static readonly string[] Names =
  [
    PoleShaderTargets.Heightmap,
    PoleShaderTargets.Vegetation,
    PoleShaderTargets.StaticRock,
    PoleShaderTargets.Piece,
    PoleShaderTargets.Water,
  ];

  private static PoleRings? Desired;
  private static bool Water;
  private static string Version = "";
  private static string? LoadedKey;
  private static volatile List<string>? Built;
  private static string? BuiltKey;
  private static Thread? Worker;
  private static float NextSweep;
  private static bool? Supported;
  private static int Platform;
  private static readonly ConcurrentQueue<(string Message, bool Warning)> Messages = new();
  private static readonly Dictionary<string, Shader> Copies = [];
  private static readonly HashSet<int> CopyIds = [];
  // Copies stay alive after an unload and materials can still hold them, so they are never forgotten.
  private static readonly HashSet<int> AllCopyIds = [];
  private static readonly Dictionary<string, Shader?> GameShaders = [];
  private static bool NeedsCleanup;
  private static readonly List<AssetBundle> Bundles = [];
  private static readonly Dictionary<int, (Material Material, Shader Original)> Swapped = [];
  private static readonly Dictionary<int, Shader?> Seen = [];

  public static bool IsActive => LoadedKey != null && Copies.Count > 0;

  // Null rings turns the swap off.
  public static void Configure(PoleRings? rings, bool water, string version)
  {
    Desired = rings != null && !rings.IsVanilla ? rings : null;
    Water = water;
    Version = version;
  }

  private static string? Key => Desired == null ? null : Desired.Key + (Water ? "w" : "");

  // Call every frame from the main thread. Without a world the materials are restored.
  public static void Tick(bool inWorld)
  {
    while (Messages.TryDequeue(out var message))
    {
      if (message.Warning) Log.Warning(message.Message);
      else Log.Info(message.Message);
    }
    var key = Key;
    if (key == null || !inWorld || !IsSupported())
    {
      Restore();
      if (key == null && LoadedKey != null) Unload();
      return;
    }
    if (LoadedKey != null && LoadedKey != key)
    {
      Restore();
      Unload();
    }
    if (LoadedKey == null)
    {
      if (Worker != null && Worker.IsAlive) return;
      if (Built != null && BuiltKey == key)
      {
        Load(Built);
        LoadedKey = key;
        NextSweep = 0f;
      }
      else StartBuild(key);
      return;
    }
    if (Copies.Count == 0 || Time.unscaledTime < NextSweep) return;
    NextSweep = Time.unscaledTime + SweepInterval;
    Sweep();
  }

  // For materials that are created from the game's materials (swapped before they are copied).
  public static void Swap(Material? material)
  {
    if (!IsActive || material == null) return;
    var shader = material.shader;
    if (shader == null || CopyIds.Contains(shader.GetInstanceID())) return;
    if (!Copies.TryGetValue(shader.name, out var copy)) return;
    var original = OriginalOf(shader);
    if (original != null) Replace(material, original, copy);
  }

  // New assets can bring materials that use the game's shaders.
  public static void Rescan() => NextSweep = Math.Min(NextSweep, Time.unscaledTime + RescanDelay);

  // A material that holds a copy of an earlier load is switched from the game's shader, not from the stale copy.
  private static Shader? OriginalOf(Shader shader) => AllCopyIds.Contains(shader.GetInstanceID()) ? GameShader(shader.name) : shader;

  private static Shader? GameShader(string name)
  {
    if (GameShaders.TryGetValue(name, out var cached)) return cached;
    Shader? found = null;
    foreach (var shader in Resources.FindObjectsOfTypeAll<Shader>())
    {
      if (shader == null || shader.name != name || AllCopyIds.Contains(shader.GetInstanceID())) continue;
      if (shader.isSupported)
      {
        found = shader;
        break;
      }
      found ??= shader;
    }
    GameShaders[name] = found;
    return found;
  }

  private static bool IsSupported()
  {
    if (Supported != null) return Supported.Value;
    var type = SystemInfo.graphicsDeviceType;
    Platform = type switch
    {
      GraphicsDeviceType.Direct3D11 or GraphicsDeviceType.Direct3D12 => ShaderBundlePatcher.Direct3D,
      GraphicsDeviceType.Vulkan => ShaderBundlePatcher.Vulkan,
      GraphicsDeviceType.OpenGLCore => ShaderBundlePatcher.OpenGLCore,
      _ => 0,
    };
    Supported = Platform != 0;
    if (!Supported.Value && type != GraphicsDeviceType.Null)
      Log.Warning($"Pole shaders: the graphics API {type} is not supported. The game's shaders are used.");
    return Supported.Value;
  }

  private static void StartBuild(string key)
  {
    var rings = Desired!;
    var water = Water;
    var platform = Platform;
    var version = Version;
    var bundles = Path.Combine(Application.streamingAssetsPath, "SoftRef", "Bundles");
    var cache = Path.Combine(Paths.CachePath, "ExpandWorld", "poleshaders");
    Built = null;
    Worker = new Thread(() =>
    {
      List<string> files;
      try
      {
        files = PoleShaderCache.Build(bundles, cache, rings, water, platform, version, (message, warning) => Messages.Enqueue((message, warning)));
      }
      catch (Exception e)
      {
        Messages.Enqueue(($"Pole shaders: {e.Message}", true));
        files = [];
      }
      BuiltKey = key;
      Built = files;
    })
    {
      IsBackground = true,
      Priority = System.Threading.ThreadPriority.BelowNormal,
      Name = "PoleShaderBuilder",
    };
    Worker.Start();
  }

  private static void Load(List<string> files)
  {
    foreach (var file in files)
    {
      var bundle = AssetBundle.LoadFromFile(file);
      if (bundle == null)
      {
        Log.Warning($"Pole shaders: failed to load {Path.GetFileName(file)}.");
        continue;
      }
      Bundles.Add(bundle);
      foreach (var shader in bundle.LoadAllAssets<Shader>())
      {
        if (Array.IndexOf(Names, shader.name) < 0) continue;
        if (!shader.isSupported)
        {
          Log.Warning($"Pole shaders: the patched {shader.name} is not supported by this graphics device. The game's shader is used.");
          continue;
        }
        Copies[shader.name] = shader;
        CopyIds.Add(shader.GetInstanceID());
        AllCopyIds.Add(shader.GetInstanceID());
      }
    }
    Log.Info($"Pole shaders: using {Copies.Count} patched shaders.");
  }

  private static void Sweep()
  {
    var count = 0;
    foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
    {
      if (material == null) continue;
      var shader = material.shader;
      if (shader == null) continue;
      var id = shader.GetInstanceID();
      if (!Seen.TryGetValue(id, out var copy))
      {
        copy = !CopyIds.Contains(id) && Copies.TryGetValue(shader.name, out var found) ? found : null;
        Seen[id] = copy;
      }
      if (copy == null) continue;
      var original = OriginalOf(shader);
      if (original == null) continue;
      Replace(material, original, copy);
      count++;
    }
    if (count > 0) Log.Info($"Pole shaders: swapped {count} materials.");
  }

  private static void Replace(Material material, Shader original, Shader copy)
  {
    // The game picks the cheap or the tessellated water by this.
    if (copy.maximumLOD != original.maximumLOD) copy.maximumLOD = original.maximumLOD;
    ChangeShader(material, copy);
    Swapped[material.GetInstanceID()] = (material, original);
    NeedsCleanup = true;
  }

  // Changing the shader resets some material values. The water's depth array and global wind are set by the game without being declared.
  private static void ChangeShader(Material material, Shader shader)
  {
    var water = shader.name == PoleShaderTargets.Water;
    var queue = material.renderQueue;
    var keywords = material.shaderKeywords;
    var instancing = material.enableInstancing;
    var doubleSided = material.doubleSidedGI;
    var lighting = material.globalIlluminationFlags;
    var depth = material.GetFloatArray(DepthId);
    var held = water ? Held.Capture(material) : null;
    material.shader = shader;
    material.renderQueue = queue;
    material.shaderKeywords = keywords;
    material.enableInstancing = instancing;
    material.doubleSidedGI = doubleSided;
    material.globalIlluminationFlags = lighting;
    if (depth != null && depth.Length > 0) material.SetFloatArray(DepthId, depth);
    if (held == null) return;
    held.Restore(material);
    // The far sea (_IsLod 1) does not use the global wind.
    if (material.HasProperty(IsLodId) && material.GetFloat(IsLodId) < 0.5f) material.SetFloat(UseGlobalWindId, 1f);
  }

  private sealed class Held
  {
    private readonly List<(int Id, float Value)> Floats = [];
    private readonly List<(int Id, Vector4 Value)> Vectors = [];
    private readonly List<(int Id, Texture? Value)> Textures = [];

    public static Held Capture(Material material)
    {
      var held = new Held();
      var shader = material.shader;
      for (int i = 0, count = shader.GetPropertyCount(); i < count; i++)
      {
        var id = shader.GetPropertyNameId(i);
        switch (shader.GetPropertyType(i))
        {
          case ShaderPropertyType.Float:
          case ShaderPropertyType.Range:
            held.Floats.Add((id, material.GetFloat(id)));
            break;
          case ShaderPropertyType.Color:
          case ShaderPropertyType.Vector:
            held.Vectors.Add((id, material.GetVector(id)));
            break;
          case ShaderPropertyType.Texture:
            held.Textures.Add((id, material.GetTexture(id)));
            break;
        }
      }
      return held;
    }

    public void Restore(Material material)
    {
      foreach (var (id, value) in Floats)
        if (material.HasProperty(id) && material.GetFloat(id) != value) material.SetFloat(id, value);
      foreach (var (id, value) in Vectors)
        if (material.HasProperty(id) && material.GetVector(id) != value) material.SetVector(id, value);
      foreach (var (id, value) in Textures)
        if (material.HasProperty(id) && material.GetTexture(id) != value) material.SetTexture(id, value);
    }
  }

  private static void Restore()
  {
    if (Swapped.Count == 0 && !NeedsCleanup) return;
    foreach (var pair in Swapped.Values)
    {
      if (pair.Material == null || pair.Original == null) continue;
      ChangeShader(pair.Material, pair.Original);
    }
    Swapped.Clear();
    Seen.Clear();
    if (NeedsCleanup) RestoreClones();
    NeedsCleanup = false;
    GameShaders.Clear();
  }

  // Materials created from swapped ones (the terrain's per-chunk copies) hold a copy without having been swapped.
  private static void RestoreClones()
  {
    var count = 0;
    foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
    {
      if (material == null) continue;
      var shader = material.shader;
      if (shader == null || !AllCopyIds.Contains(shader.GetInstanceID())) continue;
      var original = GameShader(shader.name);
      if (original == null) continue;
      ChangeShader(material, original);
      count++;
    }
    if (count > 0) Log.Info($"Pole shaders: restored {count} cloned materials.");
  }

  // The loaded copies stay alive, because materials created from the swapped ones can still hold them.
  private static void Unload()
  {
    foreach (var bundle in Bundles)
      if (bundle != null) bundle.Unload(false);
    Bundles.Clear();
    Copies.Clear();
    CopyIds.Clear();
    Seen.Clear();
    LoadedKey = null;
    Built = null;
    BuiltKey = null;
  }
}
