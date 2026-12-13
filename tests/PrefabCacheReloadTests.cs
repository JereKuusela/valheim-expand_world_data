using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Logging;
using global::Data;
using NUnit.Framework;
using Service;
using DataLoading = global::Data.DataLoading;

namespace ExpandWorldData.Tests;

[TestFixture, NonParallelizable]
public class PrefabCacheReloadTests
{
  private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
  private const string Group = "ReloadTestGroup";
  private const string Entry = "ReloadTestEntry";

  private static int StableHash(string value) => new ConstantHashValue(value).Get(null!).GetValueOrDefault();

  [Test]
  public void DataReloadResolvesItemPrefabsUsingCurrentValueGroups()
  {
    var gamePath = typeof(DataLoading).GetField("GamePath", StaticPrivate)!;
    var profilePath = typeof(DataLoading).GetField("ProfilePath", StaticPrivate)!;
    var oldGamePath = gamePath.GetValue(null);
    var oldProfilePath = profilePath.GetValue(null);
    var oldBaseDirectory = Yaml.BaseDirectory;
    var oldData = DataLoading.Data;
    var groups = (Dictionary<int, List<string>>)typeof(ValueGroups).GetField("Groups", StaticPrivate)!.GetValue(null)!;
    var defaults = (Dictionary<int, List<string>>)typeof(ValueGroups).GetField("DefaultGroups", StaticPrivate)!.GetValue(null)!;
    var results = (Dictionary<(string, string), List<int>>)typeof(PrefabHelper).GetField("ResultCache", StaticPrivate)!.GetValue(null)!;
    var prefabs = typeof(PrefabHelper).GetField("PrefabCache", StaticPrivate)!;
    var oldPrefabs = prefabs.GetValue(null);
    var oldGroups = new Dictionary<int, List<string>>(groups);
    var oldDefaults = new Dictionary<int, List<string>>(defaults);
    var oldResults = new Dictionary<(string, string), List<int>>(results);
    var loggerField = typeof(Log).GetField("Logger", StaticPrivate)!;
    var oldLogger = loggerField.GetValue(null);
    var root = Path.Combine(Path.GetTempPath(), "EwdPrefabCacheTests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    using var logger = new ManualLogSource(nameof(PrefabCacheReloadTests));

    void SeedScenePrefabs()
    {
      var cache = (Dictionary<string, int>)prefabs.GetValue(null)!;
      foreach (var name in new[] { "Boar", "Wolf", "Deer" })
        cache[name] = StableHash(name);
    }

    // The managed host has no Unity scene. Refill only the scene-name cache immediately
    // before loading the item entry; the real result cache remains under LoadEntries' control.
    logger.LogEvent += (_, args) =>
    {
      if (args.Level == LogLevel.Warning && args.Data.ToString() == $"Duplicate data entry: {Entry}")
        SeedScenePrefabs();
    };

    try
    {
      gamePath.SetValue(null, root);
      profilePath.SetValue(null, root);
      Yaml.BaseDirectory = root;
      DataLoading.Data = [];
      groups.Clear();
      defaults.Clear();
      defaults[ValueGroups.Hash("ReloadTestDefault")] = ["Deer"];
      results.Clear();
      prefabs.SetValue(null, new Dictionary<string, int>());
      Log.Init(logger);

      var file = Path.Combine(root, "expand_data_reload_test.yaml");
      DataEntry? previous = null;
      foreach (var member in new[] { "Boar", "Wolf", "Wolf", "Boar" })
      {
        File.WriteAllText(file,
          $"- valueGroup: {Group}\n  values: [{member}]\n" +
          $"- name: {Entry}\n- name: {Entry}\n  item:\n    prefab: {Group}\n" +
          "- name: ReloadTestUnchanged\n  item:\n    prefab: Deer\n");
        DataLoading.LoadEntries();

        var entry = DataLoading.Data[StableHash(Entry)];
        if (previous != null)
          Assert.That(entry, Is.SameAs(previous));
        Assert.That(entry.Item!.Prefab.Get(null!), Is.EqualTo(StableHash(member)), $"Reloaded item prefab for {member}");
        Assert.That(DataLoading.Data[StableHash("ReloadTestUnchanged")].Item!.Prefab.Get(null!), Is.EqualTo(StableHash("Deer")));
        previous = entry;

        // Warm the actual result cache before the next data-only reload.
        SeedScenePrefabs();
        Assert.That(PrefabHelper.GetPrefabs(Group, ""), Is.EqualTo(new[] { StableHash(member) }));
      }
    }
    finally
    {
      gamePath.SetValue(null, oldGamePath);
      profilePath.SetValue(null, oldProfilePath);
      Yaml.BaseDirectory = oldBaseDirectory;
      DataLoading.Data = oldData;
      groups.Clear();
      foreach (var pair in oldGroups) groups.Add(pair.Key, pair.Value);
      defaults.Clear();
      foreach (var pair in oldDefaults) defaults.Add(pair.Key, pair.Value);
      results.Clear();
      foreach (var pair in oldResults) results.Add(pair.Key, pair.Value);
      prefabs.SetValue(null, oldPrefabs);
      loggerField.SetValue(null, oldLogger);
      Directory.Delete(root, true);
    }
  }
}
