// Shared code: keep identical in EWD and EWS (common/). Sync changes to both.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Common;

// Builds and finds the ring-patched shader bundles in a cache folder shared by the mods (the file name is the whole identity).
public static class PoleShaderCache
{
  private const int KeepPerBundle = 4;
  private const string Failed = ".failed";

  public static string FilePath(string cacheFolder, string bundle, string sourcePath, PoleRings rings, bool water, int platform)
  {
    var info = new FileInfo(sourcePath);
    // The game bundle can change with a game update.
    var key = string.Join("|", info.Length, info.LastWriteTimeUtc.Ticks, rings.Key, ShaderBundlePatcher.Format, platform, water ? "w" : "");
    return Path.Combine(cacheFolder, $"{bundle}-{Hash(key)}.bundle");
  }

  // Returns the bundles that are ready to be loaded. Failures are remembered per mod version so they are not retried every time.
  public static List<string> Build(string bundlesFolder, string cacheFolder, PoleRings rings, bool water, int platform, string version, Action<string, bool> log)
  {
    var files = new List<string>();
    var targets = PoleShaderTargets.All.Where(t => water || !t.Optional);
    foreach (var group in targets.GroupBy(t => t.Bundle))
    {
      var source = Path.Combine(bundlesFolder, group.Key);
      if (!File.Exists(source))
      {
        log($"Pole shaders: bundle {group.Key} not found.", true);
        continue;
      }
      var output = FilePath(cacheFolder, group.Key, source, rings, water, platform);
      if (File.Exists(output))
      {
        files.Add(output);
        continue;
      }
      var marker = output + Failed;
      if (File.Exists(marker) && File.ReadAllText(marker).StartsWith(version + "\n", StringComparison.Ordinal)) continue;
      try
      {
        var started = DateTime.UtcNow;
        var result = ShaderBundlePatcher.Patch(source, output, rings, group.ToList(), platform);
        var names = string.Join(", ", result.Shaders.Select(s => s.Key));
        log($"Pole shaders: patched {names} in {(DateTime.UtcNow - started).TotalSeconds:0.0} s.", false);
        files.Add(output);
        Prune(cacheFolder, group.Key, output);
      }
      catch (Exception e)
      {
        log($"Pole shaders: failed to patch bundle {group.Key} ({e.Message}). The game's shaders are used.", true);
        try
        {
          Directory.CreateDirectory(cacheFolder);
          File.WriteAllText(marker, version + "\n" + e.Message);
        }
        catch (IOException)
        {
        }
      }
    }
    return files;
  }

  private static void Prune(string cacheFolder, string bundle, string current)
  {
    try
    {
      var old = new DirectoryInfo(cacheFolder).GetFiles(bundle + "-*.bundle")
        .Where(f => f.FullName != current)
        .OrderByDescending(f => f.LastWriteTimeUtc)
        .Skip(KeepPerBundle - 1);
      foreach (var file in old) file.Delete();
    }
    catch (IOException)
    {
    }
  }

  private static string Hash(string text)
  {
    using var md5 = MD5.Create();
    return string.Concat(md5.ComputeHash(Encoding.UTF8.GetBytes(text)).Take(6).Select(b => b.ToString("x2")));
  }
}
