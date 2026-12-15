using UnityEditor;
using UnityEngine;

namespace AnimalHomes.EditorTools
{
    /// <summary>Import rules for everything under Assets/Art: sprites, compression by importance, 9-slice borders.</summary>
    public class ArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.spritePixelsPerUnit = 100;

            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteAlignment = (int)SpriteAlignment.Center;
            ti.SetTextureSettings(s);

            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            // compression by importance (design doc)
            int quality = 90; int max = 512;
            var compression = TextureImporterCompression.CompressedHQ;
            if (assetPath.Contains("/Backgrounds/")) { quality = 60; max = 2048; compression = TextureImporterCompression.Compressed; }
            else if (file.StartsWith("panel") || file.StartsWith("card")) { quality = 75; max = 256; }
            else if (file.StartsWith("rack_")) max = 1024;
            else if (file == "logo_nest_rest" || file == "loading_island") max = 1024;   // large hero art on screen at 720-960 px (coin pile stays 512: shown at ~520)
            else if (assetPath.Contains("/AppIcon/")) { max = 512; compression = TextureImporterCompression.Uncompressed; }
            ti.maxTextureSize = max;
            ti.textureCompression = compression;
            ti.crunchedCompression = !assetPath.Contains("/AppIcon/");
            ti.compressionQuality = quality;

            // 9-slice borders (L, B, R, T)
            if (file.StartsWith("gs8_")) { ti.spriteBorder = GsBorder(file); }
            else if (file.StartsWith("gsx_pill_")) ti.spriteBorder = new Vector4(105, 80, 105, 80);   // Grill Sort S08 pill, same border as its own import
            else if (file.StartsWith("rack_")) ti.spriteBorder = new Vector4(90, 0, 90, 0);   // AI pole: ends keep their shape, middle stretches
            else if (file == "card_round") ti.spriteBorder = new Vector4(44, 44, 44, 44);
            else if (file.StartsWith("btn_")) ti.spriteBorder = new Vector4(40, 40, 40, 40);   // AI buttons: rounded corners ~25% of 160 px
            else if (file.StartsWith("panel") || file == "card") ti.spriteBorder = new Vector4(56, 56, 56, 56);
            else if (file == "pill") ti.spriteBorder = new Vector4(32, 31, 32, 31);
            else if (file == "gsx_load_frame") ti.spriteBorder = new Vector4(38, 38, 38, 38);   // Grill Sort loading_frame 660x76
            else if (file == "gsx_win_green" || file == "gsx_win_gold" || file == "gsx_win_orange") ti.spriteBorder = new Vector4(52, 40, 52, 34);   // Grill Sort V2 btn (L,B,R,T)
            else if (file == "gsx_load_fill") ti.spriteBorder = new Vector4(24, 24, 24, 24);    // Grill Sort bar_fill_green 60x48
            else if (file == "glow") ti.spriteBorder = new Vector4(48, 48, 48, 48);
            else ti.spriteBorder = Vector4.zero;

            if (file.StartsWith("rope") || file == "wood" || file == "paper") ti.wrapMode = TextureWrapMode.Repeat;
        }

        // Grill Sort UI pieces: borders copied from its borders.json into Editor/gs_borders.txt (name L B R T)
        static Vector4 GsBorder(string file)
        {
            var path = System.IO.Path.Combine(Application.dataPath, "Editor/gs_borders.txt");
            if (!System.IO.File.Exists(path)) return Vector4.zero;
            foreach (var line in System.IO.File.ReadAllLines(path))
            {
                var p = line.Split(' ');
                if (p.Length == 5 && p[0] == file)
                    return new Vector4(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]));
            }
            return Vector4.zero;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Audio/")) return;
            var ai = (AudioImporter)assetImporter;
            bool music = assetPath.Contains("music");
            ai.forceToMono = true;   // mono everywhere: half the size, no difference on phones
            ai.loadInBackground = music;
            var st = ai.defaultSampleSettings;
            st.compressionFormat = AudioCompressionFormat.Vorbis;
            st.quality = music ? 0.25f : 0.4f;
            st.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            st.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            st.sampleRateOverride = 22050;
            ai.defaultSampleSettings = st;
        }
    }
}
