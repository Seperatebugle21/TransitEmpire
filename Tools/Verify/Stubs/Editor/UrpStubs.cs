// Signature stubs for URP 17 (Unity.RenderPipelines.Universal.Runtime), members used by the
// editor setup only. Compiled only by EditorCheck.
#pragma warning disable
namespace UnityEngine.Rendering.Universal
{
    public abstract class ScriptableRendererData : ScriptableObject { }
    public partial class Renderer2DData : ScriptableRendererData { }
    public partial class UniversalRenderPipelineAsset : RenderPipelineAsset
    {
        public static UniversalRenderPipelineAsset Create(ScriptableRendererData rendererData = null) => null;
        public bool supportsHDR { get; set; }
        public int msaaSampleCount { get; set; }
        public override RenderPipeline CreatePipeline() => null;
    }
}
