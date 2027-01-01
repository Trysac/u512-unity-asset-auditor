// Unity editor script. It is NOT compiled by dotnet: copy it to Assets/Editor/ of a NEW Unity project
// and run it either from the menu (Tools > Unity Asset Auditor > Seed Defects) or in batch mode:
//   Unity -batchmode -projectPath <new project> -executeMethod Trysac.UnityAssetAuditor.Bench.SeedDefects.Run -quit
// It creates Assets/SeededDefects/ with five seeded cases that bench/expected.json describes.
// The duplicate GUID is made by copying files on disk, so do not let the editor refresh the project
// afterwards: Unity would assign a new GUID to the copy. In batch mode the script exits by itself;
// from the menu, close the editor without reimporting.
#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Trysac.UnityAssetAuditor.Bench
{
    public static class SeedDefects
    {
        private const string Folder = "Assets/SeededDefects";
        private const string BrokenGuid = "deadbeefdeadbeefdeadbeefdeadbeef";
        private const string PackageAsset = "Packages/com.unity.ugui/Runtime/UGUI/UI/Core/Image.cs";

        [MenuItem("Tools/Unity Asset Auditor/Seed Defects")]
        public static void Run()
        {
            Directory.CreateDirectory(Folder);

            // 1. Oversized texture: the Standalone platform is overridden with a 8192 pixel limit.
            CreateTexture("OversizedTexture", importer =>
            {
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = "Standalone",
                    overridden = true,
                    maxTextureSize = 8192,
                    textureCompression = TextureImporterCompression.Compressed,
                });
            });

            // 2. Uncompressed texture: the default platform has textureCompression 0.
            CreateTexture("UncompressedTexture", importer =>
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            });

            // 3. A texture that is copied later to make a duplicate GUID.
            CreateTexture("DuplicateA", importer => { });
            AssetDatabase.SaveAssets();

            // 4. Broken reference: a material whose shader GUID is declared by no .meta file.
            WriteMaterial("BrokenReference", "10000000000000000000000000000004", BrokenGuid);

            // 5. Official package reference: a material that points at a script of the ugui package.
            var packageGuid = AssetDatabase.AssetPathToGUID(PackageAsset);
            if (string.IsNullOrEmpty(packageGuid))
            {
                throw new InvalidOperationException("The package asset " + PackageAsset + " was not found; install com.unity.ugui.");
            }
            WriteMaterial("OfficialPackageReference", "10000000000000000000000000000005", packageGuid);

            // 6. Duplicate GUID: DuplicateB is a byte copy of DuplicateA and of its .meta file.
            File.Copy(Folder + "/DuplicateA.png", Folder + "/DuplicateB.png", true);
            File.Copy(Folder + "/DuplicateA.png.meta", Folder + "/DuplicateB.png.meta", true);

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(0);
            }
        }

        private static void CreateTexture(string name, Action<TextureImporter> configure)
        {
            var path = Folder + "/" + name + ".png";
            var texture = new Texture2D(4, 4);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            configure(importer);
            importer.SaveAndReimport();
        }

        private static void WriteMaterial(string name, string guid, string shaderGuid)
        {
            var path = Folder + "/" + name + ".mat";
            File.WriteAllText(
                path,
                "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!21 &2100000\nMaterial:\n  serializedVersion: 8\n  m_Name: " + name + "\n  m_Shader: {fileID: 4800000, guid: " + shaderGuid + ", type: 3}\n");
            File.WriteAllText(
                path + ".meta",
                "fileFormatVersion: 2\nguid: " + guid + "\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");
        }
    }
}
#endif
