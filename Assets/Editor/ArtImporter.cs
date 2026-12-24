using UnityEditor;
using UnityEngine;

namespace XingXian.EditorTools
{
    // 资源导入设置：Resources/Art 下的 PNG 按 UI Sprite 导入且可读（运行时白化处理需要）
    public class ArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/Art/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.isReadable = true;
            importer.maxTextureSize = assetPath.Contains("Resources/Art/Spirits/") ? 512 : 256;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
