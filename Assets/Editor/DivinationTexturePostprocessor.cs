using UnityEditor;
using UnityEngine;

/// <summary>
/// 占卜图标导入设置：Assets/Resources/Textures/Divination/ 下的图片、背包许愿/占卜槽位图标（wish/divination）
/// 以及占卜精锐士兵的布阵图标与游戏内贴图（bing1_elite/bing2_elite、sod1_elite/sod2_elite）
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
    // 占卜精锐士兵的布阵图标（Textures 根目录）与游戏内贴图/头像（UnitPic 目录）
    private static readonly string[] SoldierIconPaths =
    {
        "Assets/Resources/Textures/bing1_elite.png",
        "Assets/Resources/Textures/bing2_elite.png",
        "Assets/Resources/Textures/UnitPic/sod1_elite.jpg",
        "Assets/Resources/Textures/UnitPic/sod2_elite.jpg",
    };
    private const float PixelsPerUnit = 100f;

    private void OnPreprocessTexture()
    {
        bool isDivinationDir = assetPath.StartsWith(DivinationTextureDir);
        bool isSlotIcon = System.Array.IndexOf(SlotIconPaths, assetPath) >= 0;
        bool isSoldierIcon = System.Array.IndexOf(SoldierIconPaths, assetPath) >= 0;
        if (!isDivinationDir && !isSlotIcon && !isSoldierIcon)
            return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
    }
}
