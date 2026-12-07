using System.Collections.Generic;
using ExpandWorldData.World;
using UnityEngine;

namespace ExpandWorldData.Features;

// Appends world data circles to the vanilla persistent event shader buffer, so they get the snow effect without being events.
public static class SnowCircles
{
  private const int Stride = 32;
  private const int SnowEffect = (int)PersistentEventSystem.EventGraphicalEffects.Snow;

  private static ComputeBuffer? Buffer;
  private static (int, float, List<WorldEntry>?)? Last;
  private static float StartTime;
  private static List<WorldEntry>? StartFor;

  internal static void Merge(PersistentEventSystem __instance) => Apply(__instance, BiomeCalculator.SnowData);

  internal static void Restore()
  {
    var system = PersistentEventSystem.instance;
    if (system != null) Apply(system, null);
  }

  internal static void Release()
  {
    Buffer?.Release();
    Buffer = null;
    Last = null;
  }

  private static int VanillaHash(PersistentEventSystem system)
  {
    var hash = 17;
    foreach (var item in system.m_computeData)
      hash = unchecked((hash * 31 + item.eventId) * 31 + item.fadeTime.GetHashCode());
    return hash;
  }

  private static void Apply(PersistentEventSystem system, List<WorldEntry>? circles)
  {
    var stretch = WorldInfo.Stretch;
    var key = (VanillaHash(system), stretch, circles);
    if (Last == key) return;
    Last = key;
    var count = circles?.Count ?? 0;
    if (count == 0)
    {
      if (Buffer == null) return;
      Release();
      var vanilla = system.m_eventComputeBuffer;
      if (vanilla != null) Shader.SetGlobalBuffer(PersistentEventSystem.s_persistentEventData, vanilla);
      Shader.SetGlobalInteger(PersistentEventSystem.s_persistentEventDataLength, vanilla == null ? 0 : system.m_computeData.Count);
      return;
    }
    // Keeps the fade-in from restarting when vanilla events change.
    if (StartFor != circles)
    {
      StartFor = circles;
      StartTime = Time.time;
    }
    var data = new List<PersistentEventSystem.PersistentEventComputeData>(system.m_computeData);
    for (var i = 0; i < count; i++)
    {
      var entry = circles![i];
      data.Add(new()
      {
        position = new(entry.centerX / stretch, 0f, entry.centerY / stretch),
        radius = entry.maxDistance / stretch,
        startTime = StartTime,
        fadeTime = -1f,
        eventId = -1 - i,
        eventEffect = SnowEffect,
      });
    }
    Buffer?.Release();
    Buffer = new ComputeBuffer(data.Count, Stride, ComputeBufferType.Structured);
    Buffer.SetData(data);
    Shader.EnableKeyword("PERSISTENTEVENTS_DATASET");
    Shader.SetGlobalBuffer(PersistentEventSystem.s_persistentEventData, Buffer);
    Shader.SetGlobalInteger(PersistentEventSystem.s_persistentEventDataLength, data.Count);
  }
}
