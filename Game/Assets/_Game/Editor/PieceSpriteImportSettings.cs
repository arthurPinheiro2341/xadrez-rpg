using System;
using UnityEditor;
using UnityEngine;

namespace XadrezRpg.Editor
{
    public sealed class PieceSpritePostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!PieceSpriteImportSettings.IsPiecePng(assetPath)
                && assetPath != BoardSceneCreator.ArtworkPath
                && assetPath != "Assets/_Game/Sprites/Projectiles/Pedra_Catapulta.png")
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            PieceSpriteImportSettings.Apply(importer);
            if (assetPath == BoardSceneCreator.ArtworkPath) importer.filterMode = FilterMode.Point;
        }
    }

    public static class PieceSpriteImportSettings
    {
        private const string PieceRoot = "Assets/_Game/Sprites/Pieces/";

        public static bool IsPiecePng(string path)
        {
            return path.StartsWith(PieceRoot, StringComparison.Ordinal)
                && path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        }

        public static void Apply(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            // The Canvas often draws a 500 px piece in 30–60 px. Prefilter the
            // artwork at import and blend adjacent levels as the board rotates.
            bool piece = IsPiecePng(importer.assetPath);
            importer.mipmapEnabled = piece;
            if (piece)
            {
                importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                importer.mipMapBias = -0.2f;
            }
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = piece ? FilterMode.Trilinear : FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.crunchedCompression = false;
            importer.maxTextureSize = 2048;
        }

        [MenuItem("Xadrez RPG/Configure Piece Sprites")]
        public static void ConfigureAll()
        {
            string[] spriteGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { PieceRoot });
            foreach (string guid in spriteGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (IsPiecePng(path))
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }

            AssetDatabase.SaveAssets();
        }
    }
}
