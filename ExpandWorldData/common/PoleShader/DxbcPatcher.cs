// Shared code: keep identical in EWD and EWS (common/). Sync changes to both.
#nullable enable
using System;
using System.Collections.Generic;

namespace Common;

public sealed class PoleShaderException(string message) : Exception(message);

public sealed class DxbcPatchStats
{
  public int Containers;
  public int Radii;
  public int Offsets;
  public int Wobbles;
}

// Rewrites the ring literals in Direct3D 11/12 shader programs (shader platform 4).
public static class DxbcPatcher
{
  private const uint ImmediateScalar = 0x4001;
  private const uint ImmediateVector = 0x4002;
  private const int MaxRadii = 16;
  private const int MaxOffsets = 32;
  private static readonly uint Wobble = PoleLiterals.Bits(100f);

  private static uint Bits(float value) => PoleLiterals.Bits(value);

  // Patches every container in the (decompressed) platform data in place. Lengths stay the same.
  public static DxbcPatchStats Patch(byte[] data, PoleRings rings)
  {
    var stats = new DxbcPatchStats();
    var map = PoleLiterals.Map(rings);
    var wobbles = new Dictionary<uint, uint>
    {
      [PoleLiterals.DeepNorthRadius] = Bits((float)rings.DeepNorth.Wobble),
      [PoleLiterals.AshlandsRadius] = Bits((float)rings.Ashlands.Wobble),
    };
    for (var i = 0; i + 36 <= data.Length; i++)
    {
      if (data[i] != 'D' || data[i + 1] != 'X' || data[i + 2] != 'B' || data[i + 3] != 'C') continue;
      var total = ReadInt(data, i + 24);
      var chunks = ReadInt(data, i + 28);
      if (total < 36 || i + total > data.Length || chunks < 1 || chunks > 64 || 32 + 4 * chunks > total) continue;
      var expected = Checksum(data, i, total);
      if (!Matches(data, i + 4, expected))
        throw new PoleShaderException($"DXBC checksum mismatch at {i}; the shader format changed.");
      var changed = false;
      int seenRadii = 0, seenOffsets = 0;
      for (var c = 0; c < chunks; c++)
      {
        var offset = ReadInt(data, i + 32 + 4 * c);
        if (offset < 32 + 4 * chunks || offset + 8 > total) throw new PoleShaderException("DXBC chunk offset out of range.");
        var size = ReadInt(data, i + offset + 4);
        if (size < 0 || offset + 8 + size > total) throw new PoleShaderException("DXBC chunk size out of range.");
        var fourCc = ReadInt(data, i + offset);
        // "SHDR" and "SHEX".
        if (fourCc != 0x52444853 && fourCc != 0x58454853) continue;
        changed |= PatchTokens(data, i + offset + 8, size / 4, map, wobbles, stats, ref seenRadii, ref seenOffsets);
      }
      // The offsets only occur next to a radius; a lone one means the shader changed.
      if (seenOffsets > 0 && seenRadii == 0)
        throw new PoleShaderException($"DXBC container at {i} has ring offsets without a radius; the shader format changed.");
      if (seenRadii > MaxRadii || seenOffsets > MaxOffsets)
        throw new PoleShaderException($"DXBC container at {i} has too many ring literals ({seenRadii} radii, {seenOffsets} offsets); the shader format changed.");
      if (changed)
      {
        Array.Copy(Checksum(data, i, total), 0, data, i + 4, 16);
        stats.Containers++;
      }
      i += total - 1;
    }
    return stats;
  }

  // Every aligned occurrence in the token stream is a ring literal. The wobble is only touched when it directly precedes a radius.
  private static bool PatchTokens(byte[] data, int start, int count, Dictionary<uint, uint> map, Dictionary<uint, uint> wobbles, DxbcPatchStats stats, ref int seenRadii, ref int seenOffsets)
  {
    var changed = false;
    for (var t = 0; t < count; t++)
    {
      var position = start + 4 * t;
      var value = ReadUInt(data, position);
      if (!map.TryGetValue(value, out var replacement)) continue;
      var isRadius = PoleLiterals.IsRadius(value);
      if (isRadius)
      {
        seenRadii++;
        var newWobble = wobbles[value];
        if (newWobble != Wobble && t >= 3 && ReadUInt(data, position - 4) == ImmediateScalar && ReadUInt(data, position - 8) == Wobble && ReadUInt(data, position - 12) == ImmediateScalar)
        {
          WriteUInt(data, position - 8, newWobble);
          stats.Wobbles++;
          changed = true;
        }
        // Vector form: two wobble lanes five tokens before the first of two equal radius lanes.
        else if (newWobble != Wobble && t >= 5 && t + 1 < count && ReadUInt(data, position - 12) == ImmediateVector && ReadUInt(data, position - 16) == Wobble && ReadUInt(data, position - 20) == Wobble && ReadUInt(data, position + 4) == value)
        {
          WriteUInt(data, position - 16, newWobble);
          WriteUInt(data, position - 20, newWobble);
          stats.Wobbles++;
          changed = true;
        }
      }
      else seenOffsets++;
      if (isRadius) stats.Radii++;
      else stats.Offsets++;
      if (replacement == value) continue;
      WriteUInt(data, position, replacement);
      changed = true;
    }
    return changed;
  }

  private static int ReadInt(byte[] data, int position) => BitConverter.ToInt32(data, position);
  private static uint ReadUInt(byte[] data, int position) => BitConverter.ToUInt32(data, position);
  private static void WriteUInt(byte[] data, int position, uint value) => BitConverter.GetBytes(value).CopyTo(data, position);

  private static bool Matches(byte[] data, int position, byte[] expected)
  {
    for (var i = 0; i < 16; i++)
      if (data[position + i] != expected[i]) return false;
    return true;
  }

  private static readonly int[] Shifts =
  [
    7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22,
    5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20,
    4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23,
    6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21,
  ];
  private static readonly uint[] Constants = BuildConstants();

  private static uint[] BuildConstants()
  {
    var result = new uint[64];
    for (var i = 0; i < 64; i++) result[i] = (uint)(long)Math.Floor(4294967296.0 * Math.Abs(Math.Sin(i + 1)));
    return result;
  }

  // The hash of the bytes after the checksum field: MD5 rounds with the retail padding of the DXBC compiler.
  public static byte[] Checksum(byte[] data, int start, int total)
  {
    var from = start + 20;
    var n = total - 20;
    var state = new uint[] { 0x67452301, 0xEFCDAB89, 0x98BADCFE, 0x10325476 };
    var full = n / 64;
    for (var b = 0; b < full; b++) Transform(state, data, from + 64 * b);
    var left = n & 63;
    var tail = new byte[128];
    var lowBits = unchecked((uint)n * 8);
    var highBits = unchecked((uint)n * 2) | 1;
    if (left < 56)
    {
      BitConverter.GetBytes(lowBits).CopyTo(tail, 0);
      Array.Copy(data, from + 64 * full, tail, 4, left);
      tail[4 + left] = 0x80;
      BitConverter.GetBytes(highBits).CopyTo(tail, 60);
      Transform(state, tail, 0);
    }
    else
    {
      Array.Copy(data, from + 64 * full, tail, 0, left);
      tail[left] = 0x80;
      BitConverter.GetBytes(lowBits).CopyTo(tail, 64);
      BitConverter.GetBytes(highBits).CopyTo(tail, 124);
      Transform(state, tail, 0);
      Transform(state, tail, 64);
    }
    var result = new byte[16];
    for (var i = 0; i < 4; i++) BitConverter.GetBytes(state[i]).CopyTo(result, 4 * i);
    return result;
  }

  private static uint RotateLeft(uint value, int bits) => (value << bits) | (value >> (32 - bits));

  private static void Transform(uint[] state, byte[] data, int position)
  {
    var m = new uint[16];
    for (var i = 0; i < 16; i++) m[i] = BitConverter.ToUInt32(data, position + 4 * i);
    uint a = state[0], b = state[1], c = state[2], d = state[3];
    for (var i = 0; i < 64; i++)
    {
      uint f;
      int g;
      if (i < 16) { f = (b & c) | (~b & d); g = i; }
      else if (i < 32) { f = (d & b) | (~d & c); g = (5 * i + 1) & 15; }
      else if (i < 48) { f = b ^ c ^ d; g = (3 * i + 5) & 15; }
      else { f = c ^ (b | ~d); g = (7 * i) & 15; }
      f = unchecked(f + a + Constants[i] + m[g]);
      a = d;
      d = c;
      c = b;
      b = unchecked(b + RotateLeft(f, Shifts[i]));
    }
    state[0] = unchecked(state[0] + a);
    state[1] = unchecked(state[1] + b);
    state[2] = unchecked(state[2] + c);
    state[3] = unchecked(state[3] + d);
  }
}
