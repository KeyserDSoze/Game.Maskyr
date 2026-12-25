using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// The map matches are played on. It takes over a second to build and never changes, so matches share it.
internal static class LiveDistrict
{
    private static readonly Lazy<VerticalDistrict> district=new(VerticalDistrict.CreatePiazza);
    internal static VerticalDistrict Current=>district.Value;
}
