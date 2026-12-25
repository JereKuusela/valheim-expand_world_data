using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace ExpandWorldData.Biome;

[HarmonyPatch(typeof(MessageHud), nameof(MessageHud.UpdateBiomeFound))]
internal static class BiomeDiscoveryTrim
{
  private static bool Prepare() => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

  private static void Prefix(MessageHud __instance, out GameObject __state) => __state = __instance.m_biomeMsgInstance;

  private static void Postfix(MessageHud __instance, GameObject __state)
  {
    var banner = __instance.m_biomeMsgInstance;
    if (!banner || banner == __state) return;

    var title = Utils.FindChild(banner.transform, "Title").GetComponent<TMP_Text>();
    var frame = title.transform.parent;
    if (frame.Find("braid") is not RectTransform top || frame.Find("braid (1)") is not RectTransform bottom) return;

    title.ForceMeshUpdate();
    if (title.textInfo.lineCount < 2) return;
    var bounds = title.bounds;
    var center = title.rectTransform.anchoredPosition.y;
    top.anchoredPosition = new(top.anchoredPosition.x, Mathf.Max(top.anchoredPosition.y, center + bounds.max.y + top.rect.height / 2f));
    bottom.anchoredPosition = new(bottom.anchoredPosition.x, Mathf.Min(bottom.anchoredPosition.y, center + bounds.min.y - bottom.rect.height / 2f));
  }
}
