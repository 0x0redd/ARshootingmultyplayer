// BiomeEvaluator.cs
using System.Collections.Generic;
using Benoitlagrange.MapGeneratorFramework.Map.Core;

namespace Benoitlagrange.MapGeneratorFramework.Map.Biomes
{
    public class BiomeEvaluator
    {
        private List<BiomeRule> biomeRules;

        public BiomeEvaluator()
        {
            biomeRules = new List<BiomeRule>();
        }


        public void AddRule(BiomeRule rule)
        {
            biomeRules.Add(rule);
        }

        public void ClearRules()
        {
            biomeRules.Clear();
        }

        public float Evaluate(float height, float x, float y)
        {
            float modifiedHeight = height;
            foreach (var rule in biomeRules)
            {
                if (rule.IsMatch(x, y))
                {
                    modifiedHeight = rule.ApplyBiomeRule(modifiedHeight, x, y);
                }
            }
            return modifiedHeight;
        }
    }
}