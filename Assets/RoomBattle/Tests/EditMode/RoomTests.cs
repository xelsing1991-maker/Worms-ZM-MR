using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RoomMR.EditMode
{
    public sealed class RoomTests
    {
        private static Type GameType(string name) => Type.GetType("RoomBattle."+name+", Assembly-CSharp",true);

        [Test] public void SceneAndPrefabReferences()
        {
            void Walk(GameObject root)
            {
                foreach(var t in root.GetComponentsInChildren<Transform>(true))
                foreach(var c in t.GetComponents<Component>())
                {
                    Assert.IsTrue(c,root.name+" / "+t.name+" Missing Script");
                    using var so = new SerializedObject(c);
                    var it=so.GetIterator();
                    while(it.Next(true))
                    {
                        if(it.propertyType==SerializedPropertyType.ObjectReference &&
                           it.objectReferenceValue==null && it.objectReferenceInstanceIDValue!=0)
                            Assert.Fail(t.name+" / "+c.GetType().Name+" / "+it.propertyPath);
                    }
                }
            }
            var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/RoomBattle/Scenes/RoomBattle.unity");
            foreach(var root in scene.GetRootGameObjects()) Walk(root);
            foreach(string path in AssetDatabase.GetDependencies(scene.path).Where(p=>p.EndsWith(".prefab")))
                Walk(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        }

        [Test] public void AllCatLoadouts()
        {
            var catalog=GameType("CatCatalog");
            var avatar=GameType("CatAvatar2D");
            var data=catalog.GetProperty("Data").GetValue(null);
            var cats=(Array)catalog.GetField("assets").GetValue(data);
            var guns=(Array)catalog.GetField("weapons").GetValue(data);
            var image=catalog.GetMethod("Image");
            var flags=BindingFlags.Static|BindingFlags.NonPublic;
            var muzzle=avatar.GetMethod("MuzzlePixels",flags);
            var skin=avatar.GetMethod("Skin",flags);
            var size=avatar.GetMethod("WeaponScale",flags);
            var held=GameType("CatArmory").GetMethod("InPaws");
            var ids=new System.Collections.Generic.HashSet<string>();
            Assert.AreEqual(50,cats.Length);
            Assert.AreEqual(10,guns.Length);
            var types=Enum.GetValues(GameType("WeaponType"));
            Assert.AreEqual(167,types.Length);
            var sheet=Resources.Load<Texture2D>("Cats/Launchers");
            int pairs=0;
            Sprite At(int id)=>(Sprite)image.Invoke(null,new object[]{id});
            for(int i=0;i<50;i++)
            {
                var c=cats.GetValue(i);
                Assert.IsTrue(ids.Add((string)c.GetType().GetField("id").GetValue(c)));
                var anchor=(int[])c.GetType().GetField("weapon_anchor_px").GetValue(c);
                var body=At(i);
                Assert.AreEqual(512,body.rect.width);
                Assert.AreEqual(96,At(50+i).rect.width);
                var grip=new Vector2(anchor[0],anchor[1])-body.pivot;
                Assert.IsTrue(body.rect.size.x>anchor[0] && anchor[0]>0 && grip.y>0 && grip.y<256);
                foreach(var type in types)
                {
                    int gun=(int)skin.Invoke(null,new object[]{i,type});
                    var spec=guns.GetValue(gun);
                    var exit=(int[])spec.GetType().GetField("muzzle_px").GetValue(spec);
                    var sprite=At(100+gun);
                    var barrel=new Vector2(exit[0],exit[1])-sprite.pivot;
                    Assert.IsTrue(barrel.x>0 && exit[0]<sprite.rect.width && exit[1]<sprite.rect.height);
                    var inPaws=(Sprite)held.Invoke(null,new object[]{type,gun});
                    Assert.IsTrue(inPaws);
                    if (inPaws!=sprite)
                    {
                        var tip=barrel*inPaws.pixelsPerUnit;
                        if(inPaws.texture!=sheet) tip.x=-tip.x;
                        tip+=inPaws.pivot;
                        Assert.IsTrue(new Rect(Vector2.zero,inPaws.rect.size).Contains(tip),type.ToString());
                    }
                    var zoom=(float)size.Invoke(null,new[]{type});
                    foreach(float angle in new[]{-70f,0f,30f,82f})
                    {
                        Vector2 p=(Vector2)muzzle.Invoke(null,new object[]{i,type,angle});
                        var profile=GameType("WeaponBalance").GetMethod("Get").Invoke(null,new[]{type});
                        var radius=(float)profile.GetType().GetField("collisionRadius").GetValue(profile);
                        int id=(int)type;
                        float reach=(id>=2 && id<=11 || id==13 || id>=17) ? 68f : 0f;
                        Vector2 lifted=new Vector2(grip.x+reach,Mathf.Max(grip.y,(radius+.002f)/.00026f-barrel.y*zoom));
                        Assert.Less(lifted.y-grip.y,48);
                        var expected=lifted+(Vector2)(Quaternion.Euler(0,0,angle)*(barrel*zoom));
                        Assert.Less((p-expected).magnitude,.02f);
                    }
                    pairs++;
                }
            }
            Assert.AreEqual(8350,pairs);
        }

        [Test] public void SceneIsEnabled()
        {
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == "Assets/RoomBattle/Scenes/RoomBattle.unity" && File.Exists(s.path)));
        }

        [Test] public void WeaponProfilesAndSprites()
        {
            var get = GameType("WeaponBalance").GetMethod("Get");
            var types = Enum.GetValues(GameType("WeaponType"));
            var art=GameType("CatArmory");
            var launcher=art.GetMethod("Launcher");
            var charge=art.GetMethod("Charge");
            var visuals=new System.Collections.Generic.HashSet<(Texture2D,Rect,Rect)>();
            var labels=new System.Collections.Generic.HashSet<string>();
            Assert.AreEqual(167,types.Length);
            foreach (var type in types)
            {
                var p = get.Invoke(null,new[] { type });
                object Value(string key) => p.GetType().GetField(key).GetValue(p);
                var icon=(Sprite)launcher.Invoke(null,new[]{type});
                var load=(Sprite)charge.Invoke(null,new[]{Value("payload")});
                Assert.IsTrue(icon);
                Assert.AreEqual((int)type>=17,load!=null);
                Assert.IsTrue(visuals.Add((icon.texture,icon.rect,load?load.rect:default)),type.ToString());
                Assert.IsTrue(labels.Add((string)Value("name")),type.ToString());
                Assert.IsTrue((int)Value("damage") > 0,type.ToString());
                Assert.IsTrue(Resources.Load<Texture2D>("WeaponsPack/"+Value("icon")),type.ToString());
                if (!(bool)Value("hitscan")) Assert.Greater((float)Value("fuse"),0);
                if (!(bool)Value("placed") && !(bool)Value("hitscan"))
                    Assert.Greater((float)Value("maxSpeed"),(float)Value("minSpeed"));
            }
        }

        [Test] public void LocalizedBattleLines()
        {
            var game = GameType("RoomBattleGame");
            var cues = Enum.GetNames(game.GetNestedType("Cue",BindingFlags.NonPublic));
            var phrases = (string[,])game.GetField("Phrases",BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Assert.AreEqual(cues.Length,phrases.GetLength(0));
            var languages = new[] { "ru", "en" };
            for (int i=0; i<cues.Length; i++)
                for (int j=0; j<languages.Length; j++)
                {
                    Assert.IsNotEmpty(phrases[i,j]);
                    var path = "Voices/"+languages[j]+"/"+cues[i];
                    var clip = Resources.Load<AudioClip>(path);
                    Assert.IsTrue(clip,path);
                    Assert.AreEqual(1,clip.channels,path);
                    Assert.That(clip.length,Is.InRange(1f,3f),path);
                }
        }

        [Test] public void MenusHaveLabels()
        {
            var fields = GameType("RoomBattleGame").GetFields(BindingFlags.Static | BindingFlags.NonPublic);
            var labels = (string[])fields.First(f => f.Name == "MenuItems").GetValue(null);
            foreach (var page in fields.Where(f => f.FieldType == typeof(int[]) && (f.Name.EndsWith("Menu") || f.Name == "Results")))
                foreach (var item in (int[])page.GetValue(null))
                    Assert.IsNotEmpty(labels[item],page.Name);
        }

        [Serializable] public sealed class Data { public int value; }
        [Test] public void AtomicSaveRestoresPreviousVersion()
        {
            string key = "test-"+Guid.NewGuid().ToString("N");
            string file = Path.Combine(Application.persistentDataPath,key+".json");
            var storage = GameType("BattleStorage");
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var save = storage.GetMethod("Save",flags);
            var read = storage.GetMethod("Read",flags).MakeGenericMethod(typeof(Data));
            Data Load() => (Data)read.Invoke(null,new object[] {key,new Func<Data,bool>(d=>d.value>0)});
            try
            {
                for (int i=1;i<=2;i++)
                    Assert.AreEqual(true,save.Invoke(null,new object[] {key,JsonUtility.ToJson(new Data {value=i})}));
                Assert.AreEqual(2,Load().value);
                File.WriteAllText(file,"{}");
                Assert.AreEqual(1,Load().value);
            }
            finally { foreach (var suffix in new[]{"",".tmp",".bak"}) File.Delete(file+suffix); }
        }
    }
}
