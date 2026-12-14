using System;
using Common;
using ExpandWorldData.AltBiomes;
using ExpandWorldData.Biome;
using ExpandWorldData.Territory;
using ExpandWorldData.World;
using HarmonyLib;

namespace ExpandWorldData.Features;

public static class Patcher
{
  private const float DefaultWiggleFrequency = 20f;

  public static void Patch(Harmony harmony)
  {
    var worldData = WorldManager.HasData;
    PatchPoles(harmony);
    Patches.Prefix(harmony, !Configuration.ZoneSpawners, typeof(ZoneSystem), nameof(ZoneSystem.PlaceZoneCtrl), typeof(PlaceZoneCtrl), nameof(PlaceZoneCtrl.SkipZoneControlPlacement));
    Patches.Prefix(harmony, worldData && !Configuration.LegacyGeneration, typeof(WorldGenerator), nameof(WorldGenerator.GetBiome), typeof(GetBiomeWG), nameof(GetBiomeWG.CalculateBiome), argumentTypes: [typeof(float), typeof(float), typeof(float), typeof(bool)]);
    Patches.Prefix(harmony, worldData && Configuration.LegacyGeneration, typeof(WorldGenerator), nameof(WorldGenerator.GetBiome), typeof(GetBiomeWG), nameof(GetBiomeWG.CalculateLegacyBiome), argumentTypes: [typeof(float), typeof(float), typeof(float), typeof(bool)]);
    Patches.Prefix(harmony, worldData, typeof(WorldGenerator), nameof(WorldGenerator.GetAshlandsOceanGradient), typeof(GetAshlandsOceanGradient), nameof(GetAshlandsOceanGradient.CalculateGradient), argumentTypes: [typeof(float), typeof(float)]);
    Patches.Prefix(harmony, worldData, typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), typeof(BiomeHeat), nameof(BiomeHeat.IsAshlands));
    Patches.Prefix(harmony, Configuration.WiggleFrequency != DefaultWiggleFrequency, typeof(WorldGenerator), nameof(WorldGenerator.WorldAngle), typeof(WorldAngle), nameof(WorldAngle.CalculateAngle), argumentTypes: [typeof(float), typeof(float)]);
    PatchAltBiomes(harmony, worldData);
    PatchNature(harmony);
    PatchLava(harmony);
    PatchTerrain(harmony);
    PatchWaterColor(harmony);
  }

  public static WorldGenerator? WG;
  private static readonly Type[] FloatArgs = [typeof(float), typeof(float)];

  // Without a world (or in the menu) the rings stay vanilla.
  public static void PatchPoles(Harmony harmony)
  {
    var menu = WG == null || WG.m_world.m_menu;
    var radius = WorldInfo.Radius;
    var rings = PoleRings.FromFractions(radius, Configuration.DeepNorthFraction, Configuration.AshlandsFraction, Configuration.SwapPoles);
    PoleRingPatches.Configure(rings, radius, WorldInfo.Stretch, Configuration.AshlandsWidthRestriction, Configuration.AshlandsLengthRestriction);
    PoleRingPatches.UpdateAshlandsLimits(menu);
    var deepNorth = !menu && PoleRingPatches.DeepNorthChanged;
    var ashlands = !menu && PoleRingPatches.AshlandsChanged;
    var gap = !menu && PoleRingPatches.GapChanged;
    var state = PoleRingPatches.Key;
    var wg = typeof(WorldGenerator);
    var patches = typeof(PoleRingPatches);
    Patches.Transpiler(harmony, PoleRingPatches.RestrictionsChanged, wg, nameof(WorldGenerator.GetAshlandsHeight), patches, nameof(PoleRingPatches.GetAshlandsHeightRestrictions), state: state);
    Patches.Transpiler(harmony, ashlands, wg, nameof(WorldGenerator.GetAshlandsHeight), patches, nameof(PoleRingPatches.AshlandsWobble), state: state);
    Patches.Transpiler(harmony, ashlands, wg, nameof(WorldGenerator.IsAshlands), patches, nameof(PoleRingPatches.AshlandsWobble), state: state);
    // With world data, the gradient comes from the boiling values of the world rules.
    Patches.Prefix(harmony, ashlands && !WorldManager.HasData, wg, nameof(WorldGenerator.GetAshlandsOceanGradient), patches, nameof(PoleRingPatches.AshlandsOcean), argumentTypes: FloatArgs);
    Patches.Transpiler(harmony, deepNorth, wg, nameof(WorldGenerator.IsDeepnorth), patches, nameof(PoleRingPatches.IsDeepnorth), state: state);
    Patches.Transpiler(harmony, deepNorth, wg, nameof(WorldGenerator.DeepNorthWaveFade), patches, nameof(PoleRingPatches.DeepNorthWaveFade), state: state);
    Patches.Transpiler(harmony, ashlands || gap, wg, nameof(WorldGenerator.CreateAshlandsGap), patches, nameof(PoleRingPatches.CreateAshlandsGap), state: state);
    Patches.Transpiler(harmony, deepNorth || gap, wg, nameof(WorldGenerator.CreateDeepNorthGap), patches, nameof(PoleRingPatches.CreateDeepNorthGap), state: state);
    Patches.Prefix(harmony, !Configuration.AshlandsGap, wg, nameof(WorldGenerator.CreateAshlandsGap), patches, nameof(PoleRingPatches.DisableGap));
    Patches.Prefix(harmony, !Configuration.DeepNorthGap, wg, nameof(WorldGenerator.CreateDeepNorthGap), patches, nameof(PoleRingPatches.DisableGap));
  }

  private static void PatchAltBiomes(Harmony harmony, bool worldData)
  {
    var shouldPatch = worldData && BiomeCalculator.HasAltBiomeData;
    Patches.Prefix(harmony, shouldPatch, typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.GenerateAltBiomes), typeof(AltBiomePlacement), nameof(AltBiomePlacement.PrepareWorldAltBiomes));
    Patches.Postfix(harmony, shouldPatch, typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.GenerateAltBiomes), typeof(AltBiomePlacement), nameof(AltBiomePlacement.ApplyWorldAltBiomes));
    Patches.Prefix(harmony, shouldPatch, typeof(BiomeSector), nameof(BiomeSector.CanAddModifier), typeof(AltBiomePlacement), nameof(AltBiomePlacement.BlockForcedSectors));
  }

  private static void PatchNature(Harmony harmony)
  {
    var shouldPatch = BiomeManager.HasData && BiomeManager.HasNatureOverrides;
    Patches.Prefix(harmony, shouldPatch, typeof(Beehive), nameof(Beehive.CheckBiome), typeof(BeehiveCheckBiome), nameof(BeehiveCheckBiome.BeginNatureBiomeCheck));
    Patches.Finalizer(harmony, shouldPatch, typeof(Beehive), nameof(Beehive.CheckBiome), typeof(BeehiveCheckBiome), nameof(BeehiveCheckBiome.EndNatureBiomeCheck));
    Patches.Prefix(harmony, shouldPatch, typeof(Player), nameof(Player.UpdatePlacementGhost), typeof(PlayerUpdatePlacementGhost), nameof(PlayerUpdatePlacementGhost.BeginNatureBiomeCheck));
    Patches.Finalizer(harmony, shouldPatch, typeof(Player), nameof(Player.UpdatePlacementGhost), typeof(PlayerUpdatePlacementGhost), nameof(PlayerUpdatePlacementGhost.EndNatureBiomeCheck));
    Patches.Prefix(harmony, shouldPatch, typeof(Plant), nameof(Plant.UpdateHealth), typeof(PlantUpdateHealth), nameof(PlantUpdateHealth.BeginNatureBiomeCheck));
    Patches.Finalizer(harmony, shouldPatch, typeof(Plant), nameof(Plant.UpdateHealth), typeof(PlantUpdateHealth), nameof(PlantUpdateHealth.EndNatureBiomeCheck));
    Patches.Prefix(harmony, shouldPatch, typeof(Heightmap), nameof(Heightmap.GetGroundMaterial), typeof(HeightmapGetGroundMaterial), nameof(HeightmapGetGroundMaterial.BeginNatureBiomeCheck));
    Patches.Finalizer(harmony, shouldPatch, typeof(Heightmap), nameof(Heightmap.GetGroundMaterial), typeof(HeightmapGetGroundMaterial), nameof(HeightmapGetGroundMaterial.EndNatureBiomeCheck));
    Patches.Postfix(harmony, shouldPatch, typeof(Heightmap), nameof(Heightmap.GetBiome), typeof(GetBiomeHM), nameof(GetBiomeHM.ApplyNatureBiome));
    Patches.Postfix(harmony, shouldPatch, typeof(Heightmap), nameof(Heightmap.FindBiome), typeof(HeightmapFindBiome), nameof(HeightmapFindBiome.ApplyNatureBiome));
  }

  private static void PatchLava(Harmony harmony)
  {
    // Always applied (vanilla bug fix), tracked so it is not repatched.
    Patches.Transpiler(harmony, true, typeof(Character), nameof(Character.UpdateLava), typeof(BiomeHeat), nameof(BiomeHeat.FixLavaHeatReset));
    var shouldPatch = BiomeManager.HasLavaOverrides;
    Patches.Transpiler(harmony, shouldPatch, typeof(Character), nameof(Character.UpdateLava), typeof(BiomeHeat), nameof(BiomeHeat.UpdateLava));
    Patches.Prefix(harmony, shouldPatch, typeof(Heightmap), nameof(Heightmap.GetLava), typeof(BiomeHeat), nameof(BiomeHeat.ReplaceGetLava));
    Patches.Prefix(harmony, shouldPatch, typeof(Heightmap), nameof(Heightmap.IsLava), typeof(BiomeHeat), nameof(BiomeHeat.ReplaceIsLava));
    Patches.Transpiler(harmony, shouldPatch, typeof(Heightmap), nameof(Heightmap.GetHeightOffset), typeof(BiomeHeat), nameof(BiomeHeat.GetHeightOffset));
    Patches.Transpiler(harmony, shouldPatch, typeof(AudioMan), nameof(AudioMan.ScanForLava), typeof(BiomeHeat), nameof(BiomeHeat.ScanForLava));
    Patches.Transpiler(harmony, shouldPatch, typeof(AudioMan), nameof(AudioMan.UpdateLavaAmbient), typeof(BiomeHeat), nameof(BiomeHeat.UpdateLavaAmbient));
    Patches.Transpiler(harmony, shouldPatch, typeof(AudioMan), nameof(AudioMan.UpdateLavaAmbientLoops), typeof(BiomeHeat), nameof(BiomeHeat.UpdateLavaAmbientLoops));
    Patches.Transpiler(harmony, shouldPatch, typeof(ZoneSystem), nameof(ZoneSystem.IsLavaPreHeightmap), typeof(BiomeHeat), nameof(BiomeHeat.IsLavaPreHeightmap));
  }

  private static void PatchTerrain(Harmony harmony)
  {
    var biomeData = BiomeManager.HasData;
    var territoryData = TerritoryManager.HasData;
    var anyData = biomeData || territoryData;
    Patches.Prefix(harmony, anyData, typeof(WorldGenerator), nameof(WorldGenerator.GetBiomeHeight), typeof(BiomeHeight), nameof(BiomeHeight.ReplaceTerrain));
    Patches.Postfix(harmony, anyData, typeof(WorldGenerator), nameof(WorldGenerator.GetBiomeHeight), typeof(BiomeHeight), nameof(BiomeHeight.ModifyHeight));
    Patches.Prefix(harmony, anyData, typeof(Minimap), nameof(Minimap.GetPixelColor), typeof(GetPixelColor), nameof(GetPixelColor.ApplyCustomColor));
    Patches.Prefix(harmony, biomeData, typeof(Minimap), nameof(Minimap.GetMaskColor), typeof(GetMaskColor), nameof(GetMaskColor.ApplyTerrain));
    Patches.Transpiler(harmony, biomeData, typeof(Minimap), nameof(Minimap.GenerateWorldMap), typeof(GenerateWorldMapHeight), nameof(GenerateWorldMapHeight.ApplyMapColorMultiplier));
    Patches.Prefix(harmony, biomeData, typeof(Heightmap), nameof(Heightmap.GetBiomeColor), typeof(HeightmapPatches), nameof(HeightmapPatches.GetBiomeColor), argumentTypes: [typeof(Heightmap.Biome)]);
    Patches.Prefix(harmony, territoryData, typeof(Heightmap), nameof(Heightmap.GetBiomeColor), typeof(HeightmapPatches), nameof(HeightmapPatches.CustomGetBiomeColor), argumentTypes: [typeof(float), typeof(float)]);
    Patches.Postfix(harmony, territoryData, typeof(Heightmap), nameof(Heightmap.OnDestroy), typeof(HeightmapPatches), nameof(HeightmapPatches.RemoveCornerTerritories), onUnpatch: HeightmapPatches.ClearCornerTerritories);
  }

  private static void PatchWaterColor(Harmony harmony)
  {
    var shouldPatch = Configuration.CustomWaterColor;
    Patches.Postfix(harmony, shouldPatch, typeof(Player), nameof(Player.AddKnownBiome), typeof(WaterColor), nameof(WaterColor.StartBiomeTransition), onUnpatch: WaterColor.StopTransition);
    Patches.Postfix(harmony, shouldPatch, typeof(Player), nameof(Player.OnSpawned), typeof(WaterColor), nameof(WaterColor.ResetTransition));
  }
}