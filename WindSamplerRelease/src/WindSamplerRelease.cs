using System;
using AwesomeTechnologies.VegetationSystem;
using HarmonyLib;
using Redux.ExtraModTypes;
using UnityEngine;

namespace WindSamplerRelease
{
    // 21 Dec 2026. Each plant model that sways in the wind keeps a list with one wind-sampler renderer per camera. When a camera
    // is added or removed, the samplers are destroyed and made again, and the new renderers are added after the destroyed ones.
    // The list is emptied just before it is refilled, so it holds only the current renderers, in camera order.
    public class WindSamplerReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("WindSamplerRelease"); h.PatchAll(typeof(WindSamplerReleasePlugin).Assembly); Debug.Log("[WindSamplerRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "WindSamplerRelease"); }
            catch (Exception e) { Debug.LogError("[WindSamplerRelease] not patched: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(VegetationItemModelInfo), nameof(VegetationItemModelInfo.CreateCameraWindSamplerItems))]
    static class BeforeSamplersMade
    {
        static int released;

        static void Prefix(VegetationItemModelInfo __instance)
        {
            var list = __instance.WindSamplerMeshRendererList;
            if (list == null || list.Count == 0) return;
            int before = released;
            released += list.Count;
            list.Clear();
            if (before == 0 || before / 100 != released / 100) Debug.Log("[WindSamplerRelease] renderers released: " + released);
        }
    }
}
