using UnityEngine;
using UnityEngine.Rendering;

namespace VRFps.Core
{
    /// <summary>
    /// Picks shaders and colour properties for whichever render pipeline is active, so code that creates
    /// materials at runtime or in editor tools works in both project configurations:
    ///   - HDRP: PC / desktop development (Book of the Dead quality)
    ///   - URP : Quest / VR testing (see Docs/Quest_URP_Rules.md)
    /// Uses shader names only, so it compiles whether or not the HDRP package is installed.
    /// </summary>
    public static class RenderPipelineShaders
    {
        public const string HdrpLit = "HDRP/Lit";
        public const string HdrpUnlit = "HDRP/Unlit";
        public const string UrpLit = "Universal Render Pipeline/Lit";
        public const string UrpUnlit = "Universal Render Pipeline/Unlit";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int UnlitColorId = Shader.PropertyToID("_UnlitColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>True when the active pipeline asset (quality override or default) is HDRP.</summary>
        public static bool IsHdrp
        {
            get
            {
                RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
                return rp != null && rp.GetType().Name == "HDRenderPipelineAsset";
            }
        }

        public static Shader LitShader =>
            Shader.Find(IsHdrp ? HdrpLit : UrpLit) ?? Shader.Find("Standard");

        public static Shader UnlitShader =>
            Shader.Find(IsHdrp ? HdrpUnlit : UrpUnlit) ?? Shader.Find("Sprites/Default");

        /// <summary>Creates an opaque unlit material in the active pipeline (tracers, lasers, debug markers).</summary>
        public static Material CreateUnlit(Color color)
        {
            var mat = new Material(UnlitShader);
            SetColor(mat, color);
            return mat;
        }

        /// <summary>Sets the main colour on Lit or Unlit materials of either pipeline (and Built-in fallbacks).</summary>
        public static void SetColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty(UnlitColorId)) mat.SetColor(UnlitColorId, color);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
        }
    }
}
