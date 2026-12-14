// Shared code: keep identical in EWD and EWS (common/). Sync changes to both.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Service;

namespace Common;

// Gameplay side of the pole rings. The transpilers read the values set by Configure, the mods only decide which ones to register.
// The game coordinates are divided by the stretch, so the values here are the real meters divided by the stretch.
public static class PoleRingPatches
{
  private const double VanillaGap = 400.0;
  private const double VanillaWobble = 100.0;
  private const double GapFraction = 0.04;
  public const double DefaultWidthRestriction = 7500.0;
  public const double DefaultLengthRestriction = 1000.0;

  private static readonly MethodInfo WorldAngle = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.WorldAngle), [typeof(float), typeof(float)]);
  private static readonly FieldInfo AshlandsMinDistance = AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.ashlandsMinDistance));
  private static readonly FieldInfo AshlandsYOffset = AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.ashlandsYOffset));
  private static object? DefaultMinDistance;
  private static object? DefaultYOffset;

  private static PoleRing DeepNorth = PoleRings.Vanilla.DeepNorth;
  private static PoleRing Ashlands = PoleRings.Vanilla.Ashlands;
  private static double Gap = VanillaGap;
  private static double Width = DefaultWidthRestriction;
  private static double Length = DefaultLengthRestriction;

  public static bool DeepNorthChanged { get; private set; }
  public static bool AshlandsChanged { get; private set; }
  public static bool GapChanged { get; private set; }
  public static bool RestrictionsChanged { get; private set; }
  // Patch state for the registration, so the transpilers are re-applied when the values change.
  public static string Key { get; private set; } = "";

  public static void Configure(PoleRings rings, float worldRadius, float stretch, double width, double length)
  {
    DeepNorth = Scale(rings.DeepNorth, stretch);
    Ashlands = Scale(rings.Ashlands, stretch);
    Gap = GapFraction * (double)(decimal)worldRadius / stretch;
    Width = width;
    Length = length;
    DeepNorthChanged = !Same(DeepNorth, PoleRings.Vanilla.DeepNorth);
    AshlandsChanged = !Same(Ashlands, PoleRings.Vanilla.Ashlands);
    GapChanged = !Same(Gap, VanillaGap);
    RestrictionsChanged = !Same(width, DefaultWidthRestriction) || !Same(length, DefaultLengthRestriction);
    Key = string.Join("|", Text(DeepNorth), Text(Ashlands), Gap.ToString("R", CultureInfo.InvariantCulture), Width.ToString("R", CultureInfo.InvariantCulture), Length.ToString("R", CultureInfo.InvariantCulture));
  }

  private static PoleRing Scale(PoleRing ring, float stretch) => new(ring.Radius / stretch, ring.Offset / stretch, ring.Wobble / stretch, ring.Frequency);
  private static bool Same(double a, double b) => Math.Abs(a - b) < 1e-4;
  private static bool Same(PoleRing a, PoleRing b) => Same(a.Radius, b.Radius) && Same(a.Offset, b.Offset) && Same(a.Wobble, b.Wobble) && Same(a.Frequency, b.Frequency);
  private static string Text(PoleRing ring) => string.Join(",", ring.Radius.ToString("R", CultureInfo.InvariantCulture), ring.Offset.ToString("R", CultureInfo.InvariantCulture), ring.Wobble.ToString("R", CultureInfo.InvariantCulture), ring.Frequency.ToString("R", CultureInfo.InvariantCulture));

  // Same as the game's WorldAngle, but with the frequency of the pole.
  public static float AngleDeepNorth(float wx, float wy) => Angle(wx, wy, DeepNorth.Frequency);
  public static float AngleAshlands(float wx, float wy) => Angle(wx, wy, Ashlands.Frequency);
  private static float Angle(float wx, float wy, double frequency) => (float)Math.Sin((float)((double)(float)Math.Atan2(wx, wy) * frequency));
  private static readonly MethodInfo DeepNorthAngle = AccessTools.Method(typeof(PoleRingPatches), nameof(AngleDeepNorth));
  private static readonly MethodInfo AshlandsAngle = AccessTools.Method(typeof(PoleRingPatches), nameof(AngleAshlands));

  // The game reads these static fields (readonly, so reflection is needed) for the Ashlands ring.
  public static void UpdateAshlandsLimits(bool vanilla)
  {
    DefaultMinDistance ??= AshlandsMinDistance.GetValue(null);
    DefaultYOffset ??= AshlandsYOffset.GetValue(null);
    AshlandsMinDistance.SetValue(null, vanilla ? DefaultMinDistance : (float)Ashlands.Radius);
    AshlandsYOffset.SetValue(null, vanilla ? DefaultYOffset : (float)-Ashlands.Offset);
  }

  public static IEnumerable<CodeInstruction> IsDeepnorth(IEnumerable<CodeInstruction> instructions) =>
    Rewrite(instructions, "IsDeepnorth", DeepNorth, DeepNorthAngle,
      (OpCodes.Ldc_R8, 4000.0, DeepNorth.Offset),
      (OpCodes.Ldc_R8, 12000.0, DeepNorth.Radius));

  public static IEnumerable<CodeInstruction> DeepNorthWaveFade(IEnumerable<CodeInstruction> instructions) =>
    Rewrite(instructions, "DeepNorthWaveFade", DeepNorth, DeepNorthAngle,
      (OpCodes.Ldc_R4, 4000f, (float)DeepNorth.Offset),
      (OpCodes.Ldc_R8, 12000.0, DeepNorth.Radius));

  public static IEnumerable<CodeInstruction> CreateDeepNorthGap(IEnumerable<CodeInstruction> instructions) =>
    Rewrite(instructions, "CreateDeepNorthGap", DeepNorth, DeepNorthAngle,
      (OpCodes.Ldc_R4, 4000f, (float)DeepNorth.Offset),
      (OpCodes.Ldc_R8, 12000.0, DeepNorth.Radius),
      (OpCodes.Ldc_R8, VanillaGap, Gap));

  public static IEnumerable<CodeInstruction> CreateAshlandsGap(IEnumerable<CodeInstruction> instructions) =>
    Rewrite(instructions, "CreateAshlandsGap", Ashlands, AshlandsAngle,
      (OpCodes.Ldc_R8, VanillaGap, Gap));

  public static IEnumerable<CodeInstruction> AshlandsWobble(IEnumerable<CodeInstruction> instructions) =>
    Rewrite(instructions, "Ashlands ring", Ashlands, AshlandsAngle);

  // The game measures the wobble of the ocean from the ring center and the one of the biome from the world center, so the borders drift apart.
  // Used by the minimap, the heat of swimming and the ship damage.
  public static bool AshlandsOcean(float x, float y, ref float __result)
  {
    var wobble = AngleAshlands(x, y) * Ashlands.Wobble;
    var dy = y + (double)WorldGenerator.ashlandsYOffset;
    __result = (float)((Math.Sqrt((double)x * x + dy * dy) - (WorldGenerator.ashlandsMinDistance + wobble)) / 300.0);
    return false;
  }

  public static IEnumerable<CodeInstruction> GetAshlandsHeightRestrictions(IEnumerable<CodeInstruction> instructions) =>
    Rewrite(instructions, "GetAshlandsHeight", null, null,
      (OpCodes.Ldc_R8, DefaultLengthRestriction, Length),
      (OpCodes.Ldc_R8, DefaultWidthRestriction, Width));

  public static bool DisableGap(ref double __result)
  {
    __result = 1d;
    return false;
  }

  // Finds every constant first, so a new value can't be mistaken for a later search.
  private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, string name, PoleRing? ring, MethodInfo? angle, params (OpCode Code, object Old, object New)[] edits)
  {
    var matcher = new CodeMatcher(instructions);
    var found = new List<(int Position, object Value)>();
    foreach (var (code, old, replacement) in edits)
    {
      matcher.Start().MatchForward(false, new CodeMatch(code, old));
      if (matcher.IsInvalid) Log.Warning($"{name}: failed to find the constant {old}.");
      else found.Add((matcher.Pos, replacement));
    }
    var wobble = ring?.Wobble;
    var frequency = ring != null && angle != null && !Same(ring.Value.Frequency, PoleRings.VanillaFrequency);
    if ((wobble != null && !Same(wobble.Value, VanillaWobble)) || frequency)
    {
      matcher.Start().MatchForward(false, new CodeMatch(OpCodes.Call, WorldAngle));
      if (matcher.IsInvalid) Log.Warning($"{name}: failed to find the world angle.");
      else
      {
        var call = matcher.Pos;
        // The wobble is the 100 that scales the world angle.
        if (wobble != null && !Same(wobble.Value, VanillaWobble))
        {
          matcher.MatchForward(false, new CodeMatch(OpCodes.Ldc_R8, VanillaWobble));
          if (matcher.IsInvalid) Log.Warning($"{name}: failed to find the wobble constant.");
          else found.Add((matcher.Pos, wobble.Value));
        }
        if (frequency) found.Add((call, angle!));
      }
    }
    foreach (var (position, value) in found)
      matcher.Start().Advance(position).SetOperandAndAdvance(value);
    return matcher.InstructionEnumeration();
  }
}
