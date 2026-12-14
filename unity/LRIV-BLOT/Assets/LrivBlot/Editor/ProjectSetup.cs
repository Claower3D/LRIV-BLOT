using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LrivBlot.EditorTools
{
    /// <summary>
    /// Один раз при первом открытии проекта: создаёт сцену и настраивает сборку
    /// под Android и iOS. Повторить можно через меню «LRIV BLOT → Настроить проект».
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string Marker = "ProjectSettings/LrivBlotSetup.txt";
        const string AppId = "com.lrivblot.game";

        static ProjectSetup()
        {
            if (File.Exists(Marker)) return;
            EditorApplication.delayCall += () =>
            {
                Apply();
                File.WriteAllText(Marker, "Настройки LRIV BLOT применены. Удалите файл, чтобы применить их заново.\n");
            };
        }

        [MenuItem("LRIV BLOT/Настроить проект (сцена, Android, iOS)")]
        public static void Apply()
        {
            EnsureScene();

            PlayerSettings.companyName = "LRIV BLOT";
            PlayerSettings.productName = "LRIV BLOT";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.iOS.buildNumber = "1";

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, AppId);

            // Только альбомная ориентация
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Android: IL2CPP + 64 бита (обязательно для Google Play), интернет для игры
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.forceInternetPermission = true;
            // http:// (локальный сервер на компьютере) разрешён только в Development-сборках
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;

            PlayerSettings.SplashScreen.backgroundColor = new Color32(0x16, 0x01, 0x04, 0xff);

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Images/app-icon.png");
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            AssetDatabase.SaveAssets();
            Debug.Log("LRIV BLOT: проект настроен — сцена Main, Android/iOS, альбомная ориентация, " + AppId);
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                var cam = Camera.main;
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color32(0x16, 0x01, 0x04, 0xff);
                }
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath);
        }
    }

    /// Картинки из Resources/Images — без мип-карт и сильного сжатия (это фон и макеты).
    public class LrivImageImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/Images")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.alphaIsTransparency = true;
        }
    }
}
