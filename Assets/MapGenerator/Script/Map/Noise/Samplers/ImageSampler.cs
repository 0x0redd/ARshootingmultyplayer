using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/ImageSampler")]
    public class ImageSampler : BaseNoiseSampler
    {
        public Texture2D source;

        public override float Sample(float x, float y)
        {
            if (source == null) return 0f;
            return source.GetPixelBilinear(x, y).grayscale;
        }
    }
}