// INoiseSampler.cs
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    public interface INoiseSampler
    {
        float Sample(float x, float y);
    }
}