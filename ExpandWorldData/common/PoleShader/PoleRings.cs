// Shared code: keep identical in EWD and EWS (common/). Sync changes to both.
#nullable enable
using System.Globalization;

namespace Common;

// Real-world metres. The vanilla shaders test |(x, z -/+ Offset)| > Radius + Wobble * sin(20 * angle).
public readonly struct PoleRing
{
  public readonly double Radius;
  public readonly double Offset;
  public readonly double Wobble;

  public PoleRing(double radius, double offset, double wobble)
  {
    Radius = radius;
    Offset = offset;
    Wobble = wobble;
  }
}

// Ring numbers as fractions of the world radius.
public readonly struct PoleFraction
{
  public readonly float Radius;
  public readonly float Offset;
  public readonly float Wobble;

  public PoleFraction(float radius, float offset, float wobble)
  {
    Radius = radius;
    Offset = offset;
    Wobble = wobble;
  }
}

// Ring numbers compiled into the game's shaders. Each pole is separate so they can differ.
public sealed class PoleRings
{
  public const float VanillaWorldRadius = 10000f;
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

  private static PoleRing Flip(PoleRing ring) => new(ring.Radius, -ring.Offset, ring.Wobble);

  private static PoleRing Scale(float worldRadius, PoleFraction fraction) =>
    new(Exact(fraction.Radius) * Exact(worldRadius), Exact(fraction.Offset) * Exact(worldRadius), Exact(fraction.Wobble) * Exact(worldRadius));

  // Rounds the float to its decimal text so that 1.2f * 10000 is exactly 12000.
  private static double Exact(float value) => (double)(decimal)value;

  public bool IsVanilla => Key == Vanilla.Key;

  // Stable text for cache keys.
  public string Key => string.Join("_", Format(DeepNorth), Format(Ashlands));

  private static string Format(PoleRing ring) =>
    string.Join(",", ((float)ring.Radius).ToString("R", CultureInfo.InvariantCulture), ((float)ring.Offset).ToString("R", CultureInfo.InvariantCulture), ((float)ring.Wobble).ToString("R", CultureInfo.InvariantCulture));
}
