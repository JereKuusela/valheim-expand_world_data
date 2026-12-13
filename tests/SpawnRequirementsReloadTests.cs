using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Logging;
using global::Data;
using ExpandWorldData.Spawn;
using NUnit.Framework;
using Service;
using DataLoading = global::Data.DataLoading;
using SpawnConfig = ExpandWorldData.Spawn.Data;

namespace ExpandWorldData.Tests;

[TestFixture, NonParallelizable]
public class SpawnRequirementsReloadTests
{
  private const string Group = "ReloadTestSpawnGroup";
  private const string Inner = "ReloadTestSpawnInner";
  private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

  [Test]
  public void ExistingRequirementsResolveReloadedValueGroups()
  {
    var gamePath = typeof(DataLoading).GetField("GamePath", StaticPrivate)!;
    var profilePath = typeof(DataLoading).GetField("ProfilePath", StaticPrivate)!;
    var oldGamePath = gamePath.GetValue(null);
    var oldProfilePath = profilePath.GetValue(null);
    var oldBaseDirectory = Yaml.BaseDirectory;
    var oldData = DataLoading.Data;
    var oldRequirements = Loader.Requirements;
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
    var root = Path.Combine(Path.GetTempPath(), "EwdSpawnRequirementsTests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    using var logger = new ManualLogSource(nameof(SpawnRequirementsReloadTests));

    void Load(string? member)
    {
      File.WriteAllText(Path.Combine(root, "expand_data_spawn_test.yaml"), member == null ? "[]" :
        $"- valueGroup: {Group}\n  values: [\"<{Inner}>\"]\n- valueGroup: {Inner}\n  values: [{member}]\n");
      DataLoading.LoadEntries();
      // The managed host has no ZNetScene. Refill only the scene-name cache after the real data load.
      var cache = (Dictionary<string, int>)prefabs.GetValue(null)!;
      foreach (var name in new[] { "Boar", "Wolf", "Deer" })
        cache[name] = name.GetStableHashCode();
    }

    try
    {
      gamePath.SetValue(null, root);
      profilePath.SetValue(null, root);
      Yaml.BaseDirectory = root;
      DataLoading.Data = [];
      Loader.Requirements = [];
      groups.Clear();
      defaults.Clear();
      defaults[ValueGroups.Hash("ReloadTestDefault")] = ["Deer"];
      results.Clear();
      prefabs.SetValue(null, new Dictionary<string, int>());
      Log.Init(logger);

      Load("Boar");
      var required = Requirements.Create(new SpawnConfig
      {
        requiredObjects = new StringList([$"{Group}, 30", "Deer, 12", "Dee*, 20"]),
        requiredLocations = new StringList(["ReloadTestLocation, 50"]),
      }, "test", null, null);
      var forbidden = Requirements.Create(new SpawnConfig
      {
        forbiddenObjects = new StringList([$"{Group}, 40"]),
      }, "test", null, null);
      var requiredSpawn = new SpawnSystem.SpawnData();
      var forbiddenSpawn = new SpawnSystem.SpawnData();
      Loader.Requirements[requiredSpawn] = required;
      Loader.Requirements[forbiddenSpawn] = forbidden;
      var requiredGroup = required.Objects![0][0];
      var forbiddenGroup = forbidden.ForbiddenObjects![0][0];
      var location = required.Locations![0][0];
      var locationHashes = location.Hashes;

      void Check(string? member)
      {
        var expected = string.IsNullOrEmpty(member) ? Array.Empty<int>() : new[] { member!.GetStableHashCode() };
        Assert.That(Loader.Requirements[requiredSpawn], Is.SameAs(required));
        Assert.That(Loader.Requirements[forbiddenSpawn], Is.SameAs(forbidden));
        Assert.That(required.Objects![0][0], Is.SameAs(requiredGroup));
        Assert.That(forbidden.ForbiddenObjects![0][0], Is.SameAs(forbiddenGroup));
        Assert.That(requiredGroup.Hashes, Is.EquivalentTo(expected));
        Assert.That(forbiddenGroup.Hashes, Is.EquivalentTo(expected));
        Assert.That(requiredGroup.Names, Is.EqualTo(new[] { Group }));
        Assert.That(forbiddenGroup.Names, Is.EqualTo(new[] { Group }));
        Assert.That(requiredGroup.Distance, Is.EqualTo(30f));
        Assert.That(forbiddenGroup.Distance, Is.EqualTo(40f));
        Assert.That(required.Objects[1][0].Hashes, Is.EquivalentTo(new[] { "Deer".GetStableHashCode() }));
        Assert.That(required.Objects[2][0].Hashes, Is.EquivalentTo(new[] { "Deer".GetStableHashCode() }));
        Assert.That(required.Locations![0][0], Is.SameAs(location));
        Assert.That(location.Hashes, Is.SameAs(locationHashes));
        Assert.That(location.Distance, Is.EqualTo(50f));
      }

      Check("Boar");
      foreach (var member in new string?[] { "Wolf", "Wolf", "Boar", "", null, "Wolf" })
      {
        Load(member);
        // LoadEntries skips the scene-dependent refresh outside Valheim.
        // Exercise the same refresh with the managed prefab-name cache.
        Requirements.RefreshObjects();
        Check(member);
      }
    }
    finally
    {
      gamePath.SetValue(null, oldGamePath);
      profilePath.SetValue(null, oldProfilePath);
      Yaml.BaseDirectory = oldBaseDirectory;
      DataLoading.Data = oldData;
      Loader.Requirements = oldRequirements;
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
