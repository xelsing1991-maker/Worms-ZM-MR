using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;

namespace RoomBattle
{
    // Запекаем атлас в редакторе. У каждой страницы собственная загрузка, UV и точки хвата
    // одинаковы на ПК и в IL2CPP, без упаковки и распаковки исходных TGA на устройстве.
    public static class CatsArmagedonSetup
    {
        const string PathRoot = "Assets/CatsArmagedon/";
        [MenuItem("CATS ARMAGEDON/Обновить атлас")]
        public static void Bake()
        {
            var data=CatCatalog.Data;
            var roster=JsonUtility.FromJson<CatCatalog>(File.ReadAllText(PathRoot+"Editor/roster.json"));
            if (data.assets.Length!=50 || data.categories.Length!=10 || data.weapons.Length!=10 ||
                roster.assets.Length!=50 || roster.weapons.Length!=10) throw new InvalidDataException("Состав набора");
            for (int i=0;i<50;i++)
            {
                var a=data.assets[i]; var b=roster.assets[i];
                if(a.id!=b.id || a.file!=b.file || a.paw_file!=b.paw_file || a.weapon_id!=b.weapon_id ||
                    a.weapon_anchor_px[0]!=b.weapon_anchor_px[0] || a.weapon_anchor_px[1]!=b.weapon_anchor_px[1] ||
                    a.category!=data.categories[i/5].id || a.weapon_id!=data.weapons[i/5].id)
                    throw new InvalidDataException(a.id);
            }
            for(int i=0;i<10;i++)
            {
                var a=data.weapons[i]; var b=roster.weapons[i];
                if(a.id!=b.id || a.file!=b.file || a.muzzle_px[0]!=b.muzzle_px[0] || a.muzzle_px[1]!=b.muzzle_px[1])
                    throw new InvalidDataException(a.id);
            }
            for(int page=0;page<4;page++)
            {
                var sheet=new Texture2D(CatCatalog.Page,CatCatalog.Page,TextureFormat.RGBA32,false);
                sheet.SetPixels32(new Color32[CatCatalog.Page*CatCatalog.Page]);
                for(int i=page*16;i<(page==3?110:page*16+16);i++)
                {
                    var path=i<50?data.assets[i].file:i<100?data.assets[i-50].paw_file:data.weapons[i-100].file;
                    var import=(TextureImporter)AssetImporter.GetAtPath(path);
                    if(import.textureShape!=TextureImporterShape.Texture2D || !import.isReadable || import.npotScale!=TextureImporterNPOTScale.None ||
                       import.textureCompression!=TextureImporterCompression.Uncompressed)
                    {
                        import.textureType=TextureImporterType.Default;
                        import.textureShape=TextureImporterShape.Texture2D;
                        import.npotScale=TextureImporterNPOTScale.None;
                        import.textureCompression=TextureImporterCompression.Uncompressed;
                        import.alphaIsTransparency=true;
                        import.isReadable=true;
                        import.mipmapEnabled=false;
                        import.SaveAndReimport();
                    }
                    var src=AssetDatabase.LoadMainAssetAtPath(path) as Texture2D;
                    if(!src) throw new InvalidDataException(path+" / "+AssetDatabase.GetMainAssetTypeAtPath(path));
                    var rect=CatCatalog.Tile(i);
                    if(src.width!=rect.width || src.height!=rect.height) throw new InvalidDataException(path);
                    sheet.SetPixels32(rect.x,rect.y,rect.width,rect.height,src.GetPixels32());
                }
                var file=PathRoot+"Resources/Cats/Atlas"+page+".png";
                File.WriteAllBytes(file,sheet.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(sheet);
                AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(file);
                importer.alphaIsTransparency=true;
                importer.mipmapEnabled=true;
                importer.isReadable=false;
                importer.maxTextureSize=2048;
                importer.wrapMode=TextureWrapMode.Clamp;
                importer.filterMode=FilterMode.Trilinear;
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings{
                    name="Android",overridden=true,format=TextureImporterFormat.ASTC_6x6,maxTextureSize=2048,
                    compressionQuality=70 });
                importer.SaveAndReimport();
            }
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(data.assets[0].file);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown,new[]{icon},IconKind.Any);
            PlayerSettings.virtualRealitySplashScreen=icon;
            AssetDatabase.SaveAssets();
            Debug.Log("CATS ARMAGEDON / Atlas 50 + 50 + 10");
        }
    }
}
