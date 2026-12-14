// Shared code: keep identical in EWD and EWS (common/). Sync changes to both.
#nullable enable
using System;
using System.Globalization;

namespace Common;

// Real-world metres. The vanilla shaders test |(x, z -/+ Offset)| > Radius + Wobble * sin(Frequency * angle).
public readonly struct PoleRing(double radius, double offset, double wobble, double frequency = PoleRings.VanillaFrequency)
{
  public readonly double Radius = radius;
  public readonly double Offset = offset;
  public readonly double Wobble = wobble;
  public readonly double Frequency = frequency;
}

// Ring numbers as fractions of the world radius. The frequency is not scaled.
public readonly struct PoleFraction(float radius, float offset, float wobble, float frequency = (float)PoleRings.VanillaFrequency)
{
  public readonly float Radius = radius;
  public readonly float Offset = offset;
  public readonly float Wobble = wobble;
  public readonly float Frequency = frequency;
}

// Ring numbers compiled into the game's shaders. Each pole is separate so they can differ.
public sealed class PoleRings
{
  public const float VanillaWorldRadius = 10000f;
  public const double VanillaFrequency = 20;
  // The vanilla shaders have the Ashlands radius slightly smaller (see PoleLiterals.AshlandsShaderMargin).
  public static readonly PoleRings Vanilla = new(new(12000, 4000, 100), new(12000, 4000, 100));
  public static readonly PoleFraction DefaultFraction = new(1.2f, 0.4f, 0.01f);

  public readonly PoleRing DeepNorth;
  public readonly PoleRing Ashlands;

  public PoleRings(PoleRing deepNorth, PoleRing ashlands)
  {
    DeepNorth = deepNorth;
    Ashlands = ashlands;
  }

  // Swapping the poles moves each ring center to the other side of the world (negative offset).
  public static PoleRings FromFractions(float worldRadius, PoleFraction deepNorth, PoleFraction ashlands, bool swap = false)
  {
    var rings = new PoleRings(Scale(worldRadius, deepNorth), Scale(worldRadius, ashlands));
    return swap ? new(Flip(rings.DeepNorth), Flip(rings.Ashlands)) : rings;
  }

  private static PoleRing Flip(PoleRing ring) => new(ring.Radius, -ring.Offset, ring.Wobble, ring.Frequency);

  // The wobble in real meters for both poles.
  public PoleRings WithWobble(double wobble) =>
    new(new(DeepNorth.Radius, DeepNorth.Offset, wobble, DeepNorth.Frequency), new(Ashlands.Radius, Ashlands.Offset, wobble, Ashlands.Frequency));

  // A whole frequency keeps the border continuous where the angle wraps around.
  private static PoleRing Scale(float worldRadius, PoleFraction fraction) =>
    new(Exact(fraction.Radius) * Exact(worldRadius), Exact(fraction.Offset) * Exact(worldRadius), Exact(fraction.Wobble) * Exact(worldRadius), Math.Round((double)fraction.Frequency));

  // Rounds the float to its decimal text so that 1.2f * 10000 is exactly 12000.
  private static double Exact(float value) => (double)(decimal)value;

  public bool IsVanilla => Key == Vanilla.Key;

  // Stable text for cache keys.
  public string Key => string.Join("_", Format(DeepNorth), Format(Ashlands));

  private static string Format(PoleRing ring) =>
    string.Join(",", ((float)ring.Radius).ToString("R", CultureInfo.InvariantCulture), ((float)ring.Offset).ToString("R", CultureInfo.InvariantCulture), ((float)ring.Wobble).ToString("R", CultureInfo.InvariantCulture))
    // Left out for the vanilla frequency so existing cache files stay valid.
    + (ring.Frequency == VanillaFrequency ? "" : ",f" + ring.Frequency.ToString("R", CultureInfo.InvariantCulture));
}
