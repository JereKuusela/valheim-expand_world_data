using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using Service;

namespace ExpandWorldData.Event;

// Stored as an extra field in the persistent event JSON. Vanilla ignores it and drops it on the next save.
public static class SavedEvents
{
  private const string Field = "\"ewdEvents\":\"";
  private static string? Pending;

  public static void CleanUp() => Pending = null;

  internal static IEnumerable<CodeInstruction> TranspileSave(IEnumerable<CodeInstruction> instructions) =>
    InsertAfter(instructions, "ToJson", nameof(Append));

  // Inserted after GetString, so vanilla has already validated and decompressed the data.
  internal static IEnumerable<CodeInstruction> TranspileLoad(IEnumerable<CodeInstruction> instructions) =>
    InsertAfter(instructions, nameof(Encoding.GetString), nameof(Read));

  private static IEnumerable<CodeInstruction> InsertAfter(IEnumerable<CodeInstruction> instructions, string target, string call) =>
    new CodeMatcher(instructions)
      .MatchStartForward(new CodeMatch(code => code.operand is MethodInfo method && method.Name == target))
      .Advance(1)
      .InsertAndAdvance(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SavedEvents), call)))
      .InstructionEnumeration();

  private static string Append(string json) => $"{json.Substring(0, json.Length - 1)},{Field}{Serialize()}\"}}";

  private static string Read(string json)
  {
    var index = json.LastIndexOf(Field, System.StringComparison.Ordinal);
    if (index < 0) Pending = null;
    else
    {
      index += Field.Length;
      Pending = json.Substring(index, json.IndexOf('"', index) - index);
    }
    return json;
  }

  // Called from the event update, because event data may not be loaded yet when the world is read.
  internal static void Restore(RandEventSystem system)
  {
    if (Pending == null) return;
    var data = Pending;
    Pending = null;
    MultipleEvents.Events.Clear();
    try
    {
      foreach (var entry in Deserialize(system, data))
        MultipleEvents.Events.Add(entry);
    }
    catch (System.Exception e)
    {
      Log.Warning($"Failed to restore saved events: {e.Message}");
    }
  }

  private static string Serialize()
  {
    ZPackage pkg = new();
    pkg.Write(MultipleEvents.Events.Count);
    foreach (var entry in MultipleEvents.Events)
    {
      pkg.Write(entry.Event.m_name);
      pkg.Write(entry.Event.m_time);
      pkg.Write(entry.Event.m_pos);
      pkg.Write(entry.Count);
    }
    return pkg.GetBase64();
  }

  private static IEnumerable<MultiEvent> Deserialize(RandEventSystem system, string data)
  {
    ZPackage pkg = new(data);
    var amount = pkg.ReadInt();
    for (var i = 0; i < amount; i++)
    {
      var name = pkg.ReadString();
      var time = pkg.ReadSingle();
      var pos = pkg.ReadVector3();
      var count = pkg.ReadInt();
      var template = system.GetEvent(name);
      if (template == null) continue;
      // OnStart is not called, so start commands don't run again.
      var randomEvent = template.Clone();
      randomEvent.m_time = time;
      randomEvent.m_pos = pos;
      yield return new(randomEvent, count);
    }
  }
}
