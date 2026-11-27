// PodFit: what DupeGeneration.FitScale sees for the open pod.
using UnityEngine;

namespace ToolkitTests
{
    public static class PodFit
    {
        public static string Run(string arg)
        {
            var c = ImmigrantScreen.instance;
            var parent = c.containerParent.transform as RectTransform;
            var card = c.containerPrefab != null ? c.containerPrefab.transform as RectTransform : null;
            var canvas = c.containerParent.GetComponentInParent<Canvas>();
            return "parent=" + (parent != null) + " card=" + (card != null) + (card != null ? " w=" + card.rect.width : "") + " canvas=" + (canvas != null)
                + " fit=" + GravitasToolkit.Features.DupeGeneration.DupeGenerationFeature.FitScale(c, int.Parse(arg)) + "\nRESULT PASS 1/1";
        }
    }
}
