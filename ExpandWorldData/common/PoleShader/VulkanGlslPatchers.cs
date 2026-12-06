// Shared code: keep identical in EWD and EWS (common/). Sync changes to both.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Common;

// The ring literals of the vanilla shaders and what they become. The widths are not scaled because they are real meters.
internal static class PoleLiterals
{
  // BitConverter.SingleToInt32Bits is not available in .NET Framework.
  public static uint Bits(float value) => BitConverter.ToUInt32(BitConverter.GetBytes(value), 0);

  // The Ashlands shaders test this many meters inside the gameplay radius.
  public const double AshlandsShaderMargin = 12.5;

  public static readonly uint DeepNorthRadius = Bits(12000f);
  public static readonly uint AshlandsRadius = Bits(11987.5f);
  public static readonly uint DeepNorthOffset = Bits(4000f);
  public static readonly uint AshlandsOffset = Bits(-4000f);
  // The water shader also samples next to the center, so these are the offset plus or minus half a meter.
  public static readonly uint DeepNorthNeighbor = Bits(4000.5f);
  public static readonly uint DeepNorthNeighborLow = Bits(3999.5f);

  public static Dictionary<uint, uint> Map(PoleRings rings) => new()
  {
    [DeepNorthRadius] = Bits((float)rings.DeepNorth.Radius),
    [AshlandsRadius] = Bits((float)(rings.Ashlands.Radius - AshlandsShaderMargin)),
    [DeepNorthOffset] = Bits((float)rings.DeepNorth.Offset),
    [AshlandsOffset] = Bits((float)-rings.Ashlands.Offset),
    [DeepNorthNeighbor] = Bits((float)(rings.DeepNorth.Offset + Half(rings.DeepNorth))),
    [DeepNorthNeighborLow] = Bits((float)(rings.DeepNorth.Offset - Half(rings.DeepNorth))),
  };

  // Half a meter in the direction of the offset.
  public static double Half(PoleRing ring) => ring.Offset < 0 ? -0.5 : 0.5;

  public static bool IsRadius(uint value) => value == DeepNorthRadius || value == AshlandsRadius;
}

// Rewrites the ring literals in Vulkan shader programs (shader platform 18). The programs hold SPIR-V modules (compressed with SMOL-V),
// where the floats are stored as plain bytes. The wobble is a constant shared with other math, so only the water's is scaled.
public static class VulkanPatcher
{
  private const uint EntryMagic = 202012090;
  private const uint CodeFlags = 0x02000000;
  private const int HeaderSize = 176;
  private const int HashStart = 80;
  private const int HashSize = 16;
  private const int HashSlots = (HeaderSize - HashStart) / HashSize;
  private const int MaxRadii = 6;
  private const int MaxOffsets = 12;
  private const int MaxWobbles = 2;

  // Patches the programs of the (decompressed) platform data in place. Lengths stay the same.
  // The program header lists a hash for each module. Unity maps the programs to its pipelines with those, so a changed program needs new ones.
  public static DxbcPatchStats Patch(byte[] data, PoleRings rings, string key, bool water)
  {
    var stats = new DxbcPatchStats();
    var map = PoleLiterals.Map(rings);
    // The two rings share one constant here, so it is only scaled when they agree.
    var wobble = water && rings.DeepNorth.Wobble == rings.Ashlands.Wobble ? PoleLiterals.Bits((float)rings.DeepNorth.Wobble) : 0u;
    var wobbleMap = new Dictionary<uint, uint> { [PoleLiterals.Bits(100f)] = wobble };
    var count = ReadInt(data, 0);
    if (count < 0 || count > 100000 || 4 + 12L * count > data.Length) throw new PoleShaderException("Vulkan program table is invalid.");
    var salt = Encoding.UTF8.GetBytes(key);
    for (var i = 0; i < count; i++)
    {
      var start = ReadInt(data, 4 + 12 * i);
      var length = ReadInt(data, 8 + 12 * i);
      if (start < 0 || length < 32 || start + (long)length > data.Length || ReadUInt(data, start) != EntryMagic)
        throw new PoleShaderException("Vulkan program entry is invalid.");
      var code = FindCode(data, start, length, out var codeLength);
      if (code < 0) continue;
      var positions = Find(data, code + HeaderSize, code + codeLength, map);
      if (positions.Count == 0) continue;
      if ((ReadUInt(data, code) & 0xFFFFFF00) != CodeFlags || ReadInt(data, code + 12) != HeaderSize)
        throw new PoleShaderException($"Vulkan program header changed (program {i}, gpu {ReadUInt(data, start + 4)}, flags {ReadUInt(data, code):x}, header {ReadInt(data, code + 12)}, hits {positions.Count}).");
      var radii = 0;
      var offsets = 0;
      foreach (var position in positions)
      {
        var value = ReadUInt(data, position);
        if (PoleLiterals.IsRadius(value)) radii++;
        else offsets++;
      }
      if (radii == 0 || offsets == 0 || radii > MaxRadii || offsets > MaxOffsets)
        throw new PoleShaderException($"Vulkan program has an unexpected number of ring literals ({radii} radii, {offsets} offsets).");
      foreach (var position in positions) WriteUInt(data, position, map[ReadUInt(data, position)]);
      if (wobble != 0 && wobble != PoleLiterals.Bits(100f))
      {
        var wobbles = Find(data, code + HeaderSize, code + codeLength, wobbleMap);
        if (wobbles.Count > MaxWobbles)
          throw new PoleShaderException($"Vulkan program has an unexpected number of wobble literals ({wobbles.Count}).");
        foreach (var position in wobbles) WriteUInt(data, position, wobble);
        stats.Wobbles += wobbles.Count;
      }
      Retag(data, code, salt);
      stats.Containers++;
      stats.Radii += radii;
      stats.Offsets += offsets;
    }
    return stats;
  }

  // Programs without code in the expected position (for example text programs) are not touched.
  private static int FindCode(byte[] data, int start, int length, out int codeLength)
  {
    codeLength = 0;
    var position = start + 24;
    var end = start + length;
    if (position + 4 > end) return -1;
    var keywords = ReadInt(data, position);
    position += 4;
    if (keywords < 0 || keywords > 256) return -1;
    for (var k = 0; k < keywords; k++)
    {
      if (position + 4 > end) return -1;
      var size = ReadInt(data, position);
      if (size < 0 || size > 4096) return -1;
      position += 4 + ((size + 3) & ~3);
    }
    if (position + 4 > end) return -1;
    codeLength = ReadInt(data, position);
    position += 4;
    if (codeLength < HeaderSize || position + (long)codeLength > end) return -1;
    return position;
  }

  private static List<int> Find(byte[] data, int from, int to, Dictionary<uint, uint> map)
  {
    var result = new List<int>();
    for (var x = from; x + 4 <= to; x++)
    {
      if (!map.ContainsKey(ReadUInt(data, x))) continue;
      result.Add(x);
      x += 3;
    }
    return result;
  }

  private static void Retag(byte[] data, int code, byte[] salt)
  {
    using var md5 = MD5.Create();
    for (var slot = 0; slot < HashSlots; slot++)
    {
      var position = code + HashStart + slot * HashSize;
      var empty = true;
      for (var b = 0; b < HashSize && empty; b++) empty = data[position + b] == 0;
      if (empty) continue;
      var input = new byte[HashSize + salt.Length];
      Buffer.BlockCopy(data, position, input, 0, HashSize);
      Buffer.BlockCopy(salt, 0, input, HashSize, salt.Length);
      Buffer.BlockCopy(md5.ComputeHash(input), 0, data, position, HashSize);
    }
  }

  private static int ReadInt(byte[] data, int position) => BitConverter.ToInt32(data, position);
  private static uint ReadUInt(byte[] data, int position) => BitConverter.ToUInt32(data, position);
  private static void WriteUInt(byte[] data, int position, uint value) => BitConverter.GetBytes(value).CopyTo(data, position);
}

// Rewrites the ring literals in OpenGL Core shader programs (shader platform 15). The programs are GLSL text, so every literal is
// replaced with text of the same width (fewer decimals or an exponent when needed). The wobble is not touched.
public static class GlslPatcher
{
  // Not a part of a longer number.
  private static readonly Regex Literal = new(@"(?<![\w.])-?(12000\.0|11987\.5|4000\.0|4000\.5|3999\.5)(?!\w)", RegexOptions.CultureInvariant);
  private static readonly Regex RadiusLiteral = new(@"(?<![\w.])(12000\.0|11987\.5)(?!\w)", RegexOptions.CultureInvariant);
  private static readonly Regex Wobble = new(@"(?<![\w.])100\.0(?!\w)", RegexOptions.CultureInvariant);
  // The end of a ring test: sin(...) * 100.0 + radius, as a scalar or as a pair.
  private static readonly Regex RingEnd = new(@"\* (?:100\.0 \+ (?:12000\.0|11987\.5)|vec2\(100\.0, 100\.0\) \+ vec2\(12000\.0, 12000\.0\));", RegexOptions.CultureInvariant);
  private static readonly Regex Offset = new(@"^\s*\S+ = \S+ \+ [^;]*;\s*$", RegexOptions.CultureInvariant);
  // How far the center offsets are from the ring test that uses them.
  private const int NearLines = 70;
  private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

  // Only literals of known statement shapes are changed. A ring literal anywhere else means the shader changed.
  public static DxbcPatchStats Patch(byte[] data, PoleRings rings)
  {
    var stats = new DxbcPatchStats();
    var lines = Latin1.GetString(data).Split('\n');
    var ends = new List<int>();
    for (var i = 0; i < lines.Length; i++)
      if (RingEnd.IsMatch(lines[i])) ends.Add(i);
    if (ends.Count == 0)
    {
      if (Array.Exists(lines, l => RadiusLiteral.IsMatch(l))) throw new PoleShaderException("A ring radius is in a GLSL program without a known ring statement.");
      return stats;
    }
    var changed = false;
    for (var i = 0; i < lines.Length; i++)
    {
      var line = lines[i];
      if (!Literal.IsMatch(line)) continue;
      var radiusLine = RadiusLiteral.IsMatch(line);
      if (radiusLine && !RingEnd.IsMatch(line)) throw new PoleShaderException($"A ring radius is in an unknown GLSL statement: {line.Trim()}");
      if (!radiusLine && !(ends.Exists(e => Math.Abs(e - i) <= NearLines) && Offset.IsMatch(line)))
        throw new PoleShaderException($"A ring offset is in an unknown GLSL statement: {line.Trim()}");
      var result = Literal.Replace(line, m =>
      {
        var negative = m.Value[0] == '-';
        var value = Value(m.Value.TrimStart('-'), negative, rings, out var radius);
        if (radius) stats.Radii++;
        else stats.Offsets++;
        return Fit(value, m.Length);
      });
      if (radiusLine)
      {
        var wobble = line.Contains("12000.0") ? rings.DeepNorth.Wobble : rings.Ashlands.Wobble;
        result = Wobble.Replace(result, _ =>
        {
          stats.Wobbles++;
          return Fit(wobble, 5);
        });
      }
      lines[i] = result;
      changed = true;
    }
    if (!changed) return stats;
    var bytes = Latin1.GetBytes(string.Join("\n", lines));
    if (bytes.Length != data.Length) throw new PoleShaderException("The GLSL program length changed.");
    bytes.CopyTo(data, 0);
    stats.Containers = 1;
    return stats;
  }

  private static double Value(string literal, bool negative, PoleRings rings, out bool radius)
  {
    radius = literal == "12000.0" || literal == "11987.5";
    switch (literal)
    {
      case "12000.0": return rings.DeepNorth.Radius;
      case "11987.5": return rings.Ashlands.Radius - PoleLiterals.AshlandsShaderMargin;
      case "4000.0": return negative ? -rings.Ashlands.Offset : rings.DeepNorth.Offset;
      case "4000.5": return rings.DeepNorth.Offset + PoleLiterals.Half(rings.DeepNorth);
      default: return rings.DeepNorth.Offset - PoleLiterals.Half(rings.DeepNorth);
    }
  }

  // The most precise float literal that fits the width, padded with spaces.
  internal static string Fit(double value, int width)
  {
    var digits = (int)Math.Floor(Math.Log10(Math.Abs(value))) + 1;
    for (var decimals = Math.Min(6, width - digits - 1); decimals >= 1; decimals--)
    {
      var text = value.ToString("F" + decimals, CultureInfo.InvariantCulture);
      if (text.Length <= width) return text.PadRight(width);
    }
    // A trailing dot is a valid float literal and saves a character.
    var whole = value.ToString("F0", CultureInfo.InvariantCulture) + ".";
    if (whole.Length <= width) return whole.PadRight(width);
    var exponent = digits - 1;
    var mantissa = value / Math.Pow(10, exponent);
    for (var decimals = 3; decimals >= 0; decimals--)
    {
      var text = mantissa.ToString("F" + decimals, CultureInfo.InvariantCulture) + "e" + exponent;
      if (text.Length <= width) return text.PadRight(width);
    }
    throw new PoleShaderException($"Ring value {value} does not fit {width} characters.");
  }
}
