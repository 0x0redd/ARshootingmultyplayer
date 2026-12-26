using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/GaussianSampler")]
    public class GaussianSampler : BaseNoiseSampler
    {
        private System.Random rand = new System.Random();

        // Méthode pour générer un bruit gaussien via la méthode Box-Muller
        private float GaussianRandom()
        {
            float u1 = 1.0f - (float)rand.NextDouble(); // uniform(0,1] random doubles
            float u2 = 1.0f - (float)rand.NextDouble();
            float randStdNormal = Mathf.Sqrt(-2.0f * Mathf.Log(u1)) *
                                  Mathf.Sin(2.0f * Mathf.PI * u2); // random normal(0,1)
            return randStdNormal;
        }

        public override float Sample(float x, float y)
        {
            // Exemple: combine un bruit uniforme avec GaussianRandom (ou génère uniquement Gaussian)
            // Ici on normalise pour avoir 0..1 environ
            float g = GaussianRandom();
            return Mathf.Clamp01((g * 0.15f) + 0.5f); // Ajuste écart-type et moyenne
        }
    }
}