namespace TF.EX.Common.Interop
{
    public interface IFortRiseBugfixesApi
    {
        bool AsymmetricalRayGridCheckFix { get; set; }

        bool DuckingFallingObjectFix { get; set; }
    }

    public class BugfixesApiData
    {
        public static string Name => "FortRise.Bugfixes";
    }
}
