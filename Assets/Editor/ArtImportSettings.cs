using UnityEditor;
using UnityEngine;

namespace ToyArmy.EditorTools
{
    /// <summary>Keeps the art pack's sheets pixel for pixel: Unity would otherwise shrink them to 2048 and to powers of two.</summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        /// <summary>Raise this when the settings below change, so that Unity imports the art again.</summary>
        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/toy_army/") && !assetPath.StartsWith(SoldierLook.Waiting + "/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 8192;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            // A browser holds the whole art pack in memory, so the web version uses a format a quarter of the size.
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "WebGL",
                overridden = true,
                maxTextureSize = 8192,
                format = TextureImporterFormat.DXT5
            });
        }
    }
}
