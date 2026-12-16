using UnityEditor;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Apply import defaults to audio only on first import (no .meta yet), so manual changes survive.
    public class AudioImportPostprocessor : AssetPostprocessor
    {
        const uint Version = 1;
        const float VorbisQuality = 0.7f;

        public override uint GetVersion() => Version;

        void OnPreprocessAudio()
        {
            if (!assetImporter.importSettingsMissing)
                return;

            var importer = (AudioImporter)assetImporter;
            if (assetPath.StartsWith(ArtPaths.SfxFolder + "/"))
                Apply(importer, AudioClipLoadType.DecompressOnLoad, mono: true, preload: true);
            else if (assetPath.StartsWith(ArtPaths.MusicFolder + "/"))
                Apply(importer, AudioClipLoadType.Streaming, mono: false, preload: false);
        }

        static void Apply(AudioImporter importer, AudioClipLoadType loadType, bool mono, bool preload)
        {
            importer.forceToMono = mono;

            var settings = importer.defaultSampleSettings;
            settings.loadType = loadType;
            settings.preloadAudioData = preload;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = VorbisQuality;
            importer.defaultSampleSettings = settings;
        }
    }
}
