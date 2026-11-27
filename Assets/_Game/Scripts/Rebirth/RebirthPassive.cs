namespace CucumberClicker
{
    /// <summary>Milestone passives from gamerule 3.9. The value is the rebirth level that unlocks it.</summary>
    public enum RebirthPassive
    {
        DoubleDip = 5,
        StarterBrine = 10,
        DilligentWorkers = 15,
        GoldenPickleMagnet = 20,
        SourSurge = 25,
        BulkBrining = 30,
        GarlicInfusion = 35,
        AutoClickJar = 40,
        FermentationInterest = 45,
        HalfSourMastery = 50,
        CriticalCrunch = 55,
        VinegarOverflow = 60,
        RelishRecycling = 65,
        KosherSynergy = 70,
        OfflineCuring = 75,
        SpicyBrine = 80,
        PickleJarEcho = 85,
        DillDynasty = 90,
        InfiniteJar = 95,
        MotherBrine = 100,
    }

    public static class RebirthPassives
    {
        /// <summary>Every passive, lowest level first.</summary>
        public static readonly RebirthPassive[] All =
        {
            RebirthPassive.DoubleDip, RebirthPassive.StarterBrine, RebirthPassive.DilligentWorkers,
            RebirthPassive.GoldenPickleMagnet, RebirthPassive.SourSurge, RebirthPassive.BulkBrining,
            RebirthPassive.GarlicInfusion, RebirthPassive.AutoClickJar, RebirthPassive.FermentationInterest,
            RebirthPassive.HalfSourMastery, RebirthPassive.CriticalCrunch, RebirthPassive.VinegarOverflow,
            RebirthPassive.RelishRecycling, RebirthPassive.KosherSynergy, RebirthPassive.OfflineCuring,
            RebirthPassive.SpicyBrine, RebirthPassive.PickleJarEcho, RebirthPassive.DillDynasty,
            RebirthPassive.InfiniteJar, RebirthPassive.MotherBrine,
        };

        public static int Level(this RebirthPassive passive) => (int)passive;

        /// <summary>
        /// False for passives whose system doesn't exist yet (Golden Pickles, selling producers).
        /// They are still listed, but do nothing until that system lands.
        /// </summary>
        public static bool IsActiveInGame(this RebirthPassive passive)
        {
            switch (passive)
            {
                case RebirthPassive.GoldenPickleMagnet:
                case RebirthPassive.VinegarOverflow:
                case RebirthPassive.RelishRecycling:
                case RebirthPassive.SpicyBrine:
                    return false;
                default:
                    return true;
            }
        }
    }
}
