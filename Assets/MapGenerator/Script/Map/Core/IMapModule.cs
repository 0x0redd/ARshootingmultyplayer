namespace Benoitlagrange.MapGeneratorFramework.Map.Core
{
    public interface IMapModule
    {
        void Process(GenerationContext context);
        string GetModuleName(); // Used to log module
    }
}