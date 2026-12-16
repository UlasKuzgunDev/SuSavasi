namespace WaterWar.Art.Editor
{
    public static class ArtPaths
    {
        public const string ArtRoot = "Assets/_Project/Art";
        public const string CharactersFolder = ArtRoot + "/Characters";
        public const string MaterialsFolder = ArtRoot + "/Materials";
        public const string TeamMaterialsFolder = MaterialsFolder + "/Team";
        public const string AudioRoot = "Assets/_Project/Audio";
        public const string SfxFolder = AudioRoot + "/SFX";
        public const string MusicFolder = AudioRoot + "/Music";
        public const string StoneBreakClipPrefix = "SFX_StoneBreak_";
        public const string TeamColorSlot = "M_TeamColor";

        public static string MaterialPath(string slotName) => MaterialsFolder + "/" + slotName + ".mat";
    }
}
