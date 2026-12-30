using UnityEditor;
using UnityEngine;

/// <summary>
/// 占卜图标导入设置：Assets/Resources/Textures/Divination/ 下的图片与背包许愿/占卜槽位图标（wish/divination）
/// 自动按 Sprite 导入，便于 Resources.Load&lt;Sprite&gt; 读取（工程默认 3D 模式会导成 Texture2D）。
/// </summary>
public class DivinationTexturePostprocessor : AssetPostprocessor
{
    private const string DivinationTextureDir = "Assets/Resources/Textures/Divination/";
    // 背包许愿/占卜槽位未选择时的图标（位于 Textures 根目录）
    private static readonly string[] SlotIconPaths =
    {
        "Assets/Resources/Textures/wish.png",
        "Assets/Resources/Textures/divination.png",
    };
    private const float PixelsPerUnit = 100f;

    private void OnPreprocessTexture()
    {
        bool isDivinationDir = assetPath.StartsWith(DivinationTextureDir);
        bool isSlotIcon = System.Array.IndexOf(SlotIconPaths, assetPath) >= 0;
        if (!isDivinationDir && !isSlotIcon)
            return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
    }
}
