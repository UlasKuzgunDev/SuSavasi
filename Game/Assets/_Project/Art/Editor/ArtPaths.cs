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
        public const string LookDevRoot = ArtRoot + "/LookDev";
        public const string LookDevMaterialsFolder = LookDevRoot + "/Materials";
        public const string LookDevVolumesFolder = LookDevRoot + "/Volumes";
        public const string LookDevMoodsFolder = LookDevRoot + "/Moods";
        public const string LookDevShaderPath = LookDevRoot + "/Shaders/LookDevToon.shader";
        public const string LookDevTexturesFolder = LookDevRoot + "/Textures";
        public const string LookDevStylizedShaderPath = LookDevRoot + "/Shaders/LookDevStylized.shader";
        public const string LookDevSkyShaderPath = LookDevRoot + "/Shaders/LookDevSky.shader";

        public static string MaterialPath(string slotName) => MaterialsFolder + "/" + slotName + ".mat";
    }
}
