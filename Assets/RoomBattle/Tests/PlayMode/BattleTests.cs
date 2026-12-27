using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace RoomMR.PlayMode
{
    public class BattleTests
    {
        protected Component game;
        protected const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        protected static Type Kind(string type) => Type.GetType("RoomBattle."+type+", Assembly-CSharp",true);
        protected static object Field(object obj,string name) => obj.GetType().GetField(name,Flags).GetValue(obj);
        protected object Get(string name) => Field(game,name);
        protected void Set(string name,object value)
        {
            var f = game.GetType().GetField(name,Flags);
            f.SetValue(game,f.FieldType.IsEnum ? Enum.ToObject(f.FieldType,value) : value);
        }
        protected object Call(string method,params object[] args) => game.GetType().GetMethod(method,Flags).Invoke(game,args);
        protected IList Fighters => (IList)Get("_fighters");
        protected Component Active => (Component)Get("_active");
        private static void RenderView(string name)
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1280,720,24);
            var image = new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,1280,720),0,0);
                image.Apply();
                System.IO.Directory.CreateDirectory("Logs");
                System.IO.File.WriteAllBytes("Logs/"+name+".png",image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(image);
            }
        }
        protected void StartFight()
        {
            Call("RestartGame");
            if (!Active && (int)Get("_confirmedCapacity") > 0) Call("RestartGame");
            Assert.IsTrue(Active,Get("_lastStatus") as string);
        }

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("RoomBattle");
            yield return null;
            game = GameObject.Find("RoomBattleGame").GetComponent(Kind("RoomBattleGame"));
            Assert.IsNotNull(game);
            Assert.IsNotNull(Camera.main);
            Set("_teamSize",4);
            Set("teamCount",2);
            Set("_playerTeam",0);
            Set("_openingRule",0);
            Set("_mode",0);
            Set("_sideIndex",0);
            Set("_scaleIndex",2);
            Set("_randomDeployment",true);
            Set("retreatSeconds",0f);
            var settings = Get("landscape");
            settings.GetType().GetField("seed").SetValue(settings,137);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1;
            if (game) Call("ResetMatch",false);
            yield return null;
        }

        private void Range(int teamSize=1, int teams=2)
        {
            Set("_teamSize",teamSize);
            Set("teamCount",teams);
            Set("initialHealth",120);
            Set("_mode",2);
            Call("CreateRange");
            StartFight();
            Assert.AreEqual(teamSize*teams,Fighters.Count);
        }

        public IEnumerator ShootingSeries(int count)
        {
            var slime = Enum.Parse(Kind("WeaponType"),"SlimeGun");
            int shots = 0;
            float started = Time.realtimeSinceStartup;
            for (int i=1;i<=count;i++)
            {
                Range();
                Time.timeScale = 3;
                for (int shot=0;shot<10;shot++)
                {
                    Assert.IsTrue(Active);
                    var target = (Component)Fighters[1];
                    Set("_weapon",slime);
                    Set("_aimAngle",0f);
                    var origin = (Vector3)Call("PlayerAimOrigin", (Vector3)Get("_aimHeading"));
                    var path = target.transform.position-origin;
                    var angle = Mathf.Asin(path.normalized.y)*Mathf.Rad2Deg;
                    Call("Fire",slime,angle,0f);
                    Assert.AreEqual(shot+1,Get("_shots"));
                    Assert.AreEqual(108-shot*12,target.GetType().GetProperty("Health").GetValue(target));
                    shots++;
                    float deadline = Time.realtimeSinceStartup+5;
                    while (Active && (bool)Get("_busy") && Time.realtimeSinceStartup<deadline) yield return null;
                    Assert.IsFalse((bool)Get("_busy"),"Завис ход "+i+"/"+shot);
                }
                Assert.IsFalse(Active);
                StringAssert.Contains("Победили",(string)Get("_summary"));
                if (i==1 || i%10==0)
                    Debug.Log($"ROOM_STRESS matches={i} shots={shots} seconds={Time.realtimeSinceStartup-started:F2} allocatedMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576} managedKB={GC.GetTotalMemory(false)/1024}");
                Call("ResetMatch",false);
                yield return null;
            }
            Assert.AreEqual(count*10,shots);
        }

        [UnityTest] public IEnumerator SpectatorBotsFinishUnaided()
        {
            Set("_teamSize",1);
            Set("_mode",3);
            Set("initialHealth",50);
            Set("_difficulty",4);
            Set("matchSeconds",60);
            Call("CreateRange");
            StartFight();
            Time.timeScale = 4;
            float deadline = Time.realtimeSinceStartup+35;
            while (Active && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(Active,"ИИ не завершил бой за 35 секунд");
            Assert.Greater((int)Get("_lostHP"),0);
            StringAssert.Contains("Победили",(string)Get("_summary"));
        }

        [UnityTest] public IEnumerator WalkOnGreenCape()
        {
            Set("_sideIndex",10);
            var terrain=Get("landscape");
            terrain.GetType().GetField("seed").SetValue(terrain,170300751);
            Call("CreateSideArena");
            StartFight();
            yield return null;
            yield return null;
            int free=0;
            foreach(Component cat in Fighters)
            {
                var start=cat.transform.position;
                float best=0;
                foreach(float sign in new[]{1f,-1f})
                {
                    var lane=cat.GetType().GetProperty("Lane").GetValue(cat);
                    var move=cat.GetType().GetMethod("Move",Flags);
                    for(int i=0;i<36;i++)
                    {
                        if(!(bool)move.Invoke(cat,new object[]{sign*.003f,0f})) break;
                        if((bool)cat.GetType().GetProperty("IsJumping").GetValue(cat)) break;
                    }
                    var travelled=Mathf.Abs(cat.transform.position.x-start.x);
                    Debug.Log($"CATS_WALK {cat.name} active={cat==Active} pos={start:F3} dir={sign} moved={travelled:F5} state={cat.GetType().GetProperty("State",Flags).GetValue(cat)}");
                    if(!(bool)cat.GetType().GetProperty("IsJumping").GetValue(cat))
                        best=Mathf.Max(best,travelled);
                    ((MonoBehaviour)cat).StopAllCoroutines();
                    cat.GetType().GetField("_jumping",Flags).SetValue(cat,false);
                    cat.GetType().GetMethod("SetStandingPose",Flags).Invoke(cat,new[]{lane,(object)start});
                    Physics.SyncTransforms();
                }
                if(best>=.06f) free++;
            }
            Assert.AreEqual(Fighters.Count,free,"Нет выхода со стартовой позиции");
            // Пакетный редактор не получает фокус Game View. Только на время
            // проверки направляем события тестового устройства в игровой цикл.
            var settings=InputSystem.settings;
            var oldFocus=settings.backgroundBehavior;
#if UNITY_EDITOR
            var oldRoute=settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            var kb=InputSystem.AddDevice<Keyboard>();
            try
            {
                var player=Active;
                foreach(var key in new[]{Key.D,Key.A})
                {
                    float from=player.transform.position.x;
                    InputSystem.QueueStateEvent(kb,new KeyboardState(key));
                    kb.MakeCurrent();
                    yield return new WaitForSeconds(.10f);
                    Assert.IsTrue(kb[key].isPressed,"Нет ввода с виртуальной клавиатуры");
                    yield return new WaitForSeconds(.23f);
                    InputSystem.QueueStateEvent(kb,new KeyboardState());
                    yield return null;
                    float dx=player.transform.position.x-from;
                    Debug.Log($"CATS_WALK input={key} x={dx:F5}");
                    Assert.Greater(key==Key.D ? dx : -dx,.04f,"Нет движения по клавише "+key);
                }
            }
            finally
            {
                InputSystem.RemoveDevice(kb);
                settings.backgroundBehavior=oldFocus;
#if UNITY_EDITOR
                settings.editorInputBehaviorInPlayMode=oldRoute;
#endif
            }
        }

        [UnityTest] public IEnumerator CatSelectionAimAndJump()
        {
            var flags=BindingFlags.Static|BindingFlags.NonPublic;
            foreach(string page in new[]{"FightMenu","ControlsMenu","CatsPage"})
            {
                Call("EnterPage",game.GetType().GetField(page,flags).GetValue(null));
                yield return null;
                Assert.IsTrue(((Transform)Get("_menuSurface")).gameObject.activeInHierarchy);
            }
            var deck=(int[])Call("DeployCats",50);
            var large=(int[])Call("DeployCats",64);
            Assert.AreEqual(64,large.Length);
            Assert.IsTrue(Array.TrueForAll(large,id=>id>=0 && id<50));
            Assert.AreEqual(50,new System.Collections.Generic.HashSet<int>(deck).Count);
            Range();
            yield return null;
            var fighter=Active;
            var model=(Component)Field(fighter,"_model");
            var gun=(SpriteRenderer)Field(model,"_weapon");
            var paw=(SpriteRenderer)Field(model,"_paw");
            var direction=(Vector3)Get("_aimHeading");
            foreach(var type in Enum.GetValues(Kind("WeaponType")))
            foreach(var h in new[]{direction,-direction})
            {
                fighter.GetType().GetMethod("Aim",Flags).Invoke(fighter,new object[]{32f,type,h});
                model.GetType().GetMethod("Animate",Flags).Invoke(model,new[]{(object)0f,fighter.GetType().GetProperty("State",Flags).GetValue(fighter)});
                var world=(Vector3)fighter.GetType().GetMethod("MuzzleInDirection",Flags).Invoke(fighter,new object[]{h,32f,type});
                var data=Kind("CatCatalog").GetProperty("Data").GetValue(null);
                var spec=((Array)Field(data,"weapons")).GetValue((int)Field(model,"_gun"));
                var delta=(Vector2)spec.GetType().GetProperty("Barrel").GetValue(spec);
                Assert.Greater(paw.sortingOrder,gun.sortingOrder);
                Assert.Less(Vector3.Distance(world,gun.transform.TransformPoint(delta)),.0001f,type.ToString());
            }
            var start=fighter.transform.position;
            bool jumped=(bool)fighter.GetType().GetMethod("Jump",Flags).Invoke(fighter,new object[]{Vector2.zero,Get("_surfaces")});
            Assert.IsTrue(jumped);
            yield return new WaitForSeconds(.16f);
            Assert.Greater(fighter.transform.position.y,start.y+.005f);
            yield return new WaitForSeconds(1.7f);
            Assert.IsFalse((bool)fighter.GetType().GetProperty("IsJumping").GetValue(fighter));
        }

        [UnityTest] public IEnumerator WeaponsAndRecovery()
        {
            int checkedCount=0;
            var failures=new System.Collections.Generic.List<string>();
            var profileOf=Kind("WeaponBalance").GetMethod("Get");
            var health=Kind("BattleFighter").GetProperty("Health");
            var flashCount=Kind("ShotFlash").GetField("Shown",BindingFlags.Static|BindingFlags.NonPublic);
            var activeShots=Kind("BattleProjectile").GetProperty("InFlight",BindingFlags.Static|BindingFlags.NonPublic);
            foreach (object weapon in Enum.GetValues(Kind("WeaponType")))
            {
                Range();
                Time.timeScale = 8;
                Set("_weapon",weapon);
                Set("_shortPath",false);
                Set("_showTrajectory",true);
                Set("_wind",Vector3.zero);
                Set("_shotSpeed",2f);
                var p=profileOf.Invoke(null,new[]{weapon});
                bool direct=(bool)Field(p,"hitscan"), placed=(bool)Field(p,"placed");
                var shooter=Active;
                var target=(Component)Fighters[1];
                var model=Field(shooter,"_model");
                Vector3 heading=(target.transform.position-shooter.transform.position).normalized;
                Set("_aimHeading",heading);
                float angle=direct ? 0f : 16f;
                if(direct)
                {
                    target.transform.position=shooter.transform.position+heading*.25f;
                    Physics.SyncTransforms();
                    for(int i=0;i<4;i++)
                    {
                        Set("_aimAngle",angle);
                        var origin=(Vector3)Call("PlayerAimOrigin",heading);
                        var delta=target.transform.position-origin;
                        angle=Mathf.Atan2(delta.y,Vector3.Dot(heading,delta))*Mathf.Rad2Deg;
                    }
                }
                Set("_aimAngle",angle);
                Set("_lastImpact",Vector3.positiveInfinity);
                Call("UpdateAimMarker");
                var marker=(Component)Get("_aimMarker");
                var predicted=marker.transform.position;
                bool armed=marker.gameObject.activeSelf && !(bool)Get("_aimBlocked") &&
                    ((SpriteRenderer)Field(model,"_weapon")).sprite!=null;
                float miss=float.PositiveInfinity;
                if(direct)
                {
                    var origin=(Vector3)Call("PlayerAimOrigin",heading);
                    float r=angle*Mathf.Deg2Rad;
                    var ray=new Ray(origin,heading*Mathf.Cos(r)+Vector3.up*Mathf.Sin(r));
                    if(target.GetComponent<CapsuleCollider>().Raycast(ray,out var hit,(float)Field(p,"range")))
                        miss=Vector3.Distance(predicted,hit.point);
                }
                int fxBefore=(int)flashCount.GetValue(null);
                int hpBefore=(int)health.GetValue(target);
                Call("Fire",weapon,angle,2f);
                bool animation=(float)Field(model,placed?"_squash":"_recoil")>0;
                float deadline=Time.realtimeSinceStartup+10;
                while (Active && (bool)Get("_busy") && Time.realtimeSinceStartup<deadline) yield return null;
                int damage=hpBefore-(int)health.GetValue(target);
                int effects=(int)flashCount.GetValue(null)-fxBefore;
                if(!direct) miss=Vector3.Distance(predicted,(Vector3)Get("_lastImpact"));
                bool finished=!(bool)Get("_busy") && !(bool)activeShots.GetValue(null);
                bool fired=(int)Get("_shots")==1;
                bool environment=false;
                if(direct && finished)
                {
                    // Второй выстрел по разрушаемой преграде. Нельзя пробить её той же очередью.
                    Call("ResetMatch",false);
                    Range();
                    Set("_weapon",weapon);
                    target=(Component)Fighters[1];
                    var forward=(target.transform.position-Active.transform.position).normalized;
                    Set("_aimHeading",forward);
                    Set("_aimAngle",0f);
                    var wall=new GameObject("Преграда");
                    wall.transform.SetPositionAndRotation(Active.transform.position+forward*.37f,Quaternion.LookRotation(forward));
                    wall.AddComponent<BoxCollider>().size=new Vector3(.35f,.35f,.04f);
                    ((IList)Field(Get("_cover"),"_obstacles")).Add((wall,1));
                    Physics.SyncTransforms();
                    int before=(int)health.GetValue(target);
                    Call("Fire",weapon,0f,2f);
                    environment=!wall.activeSelf && (int)health.GetValue(target)==before;
                    UnityEngine.Object.Destroy(wall);
                }
                else if(finished)
                {
                    Call("ResetMatch",false);
                    Range();
                    target=(Component)Fighters[1];
                    // Отдельно проверяем взрыв у ног, для кольца — в зоне максимального урона.
                    var payload=Field(p,"payload");
                    float radius=(float)Field(p,"radius");
                    var pos=target.transform.position;
                    Vector3 blast=pos-Vector3.up*.04875f;
                    if(payload.ToString()=="Ring") blast-=heading*(radius*.65f+.02625f);
                    int before=(int)health.GetValue(target);
                    var floor=(Component)Get("_range");
                    int Pieces()=>((IList)Field(floor,"_pieces")).Count;
                    var previous=Pieces();
                    Call("ApplyWeaponBlast",blast,radius,(float)(int)Field(p,"damage"),null,0,payload);
                    damage=before-(int)health.GetValue(target);
                    bool cuts=payload.ToString() is not ("Frost" or "Vortex" or "Arc" or "Bloom");
                    environment=cuts ? Pieces()!=previous : Pieces()==previous;
                }
                if(!armed || !fired || !animation || !finished || effects==0 || damage<=0 ||
                    !environment || !(miss<.004f)) failures.Add(weapon.ToString());
                Debug.Log($"CATS_CHECK {weapon} aim={armed} shot={fired} anim={animation} damage={damage} env={environment} fx={effects} error={miss:F5} done={finished}");
                checkedCount++;
                Call("ResetMatch",false);
                yield return null;
            }
            Assert.AreEqual(167,checkedCount);
            Assert.IsEmpty(failures);
        }

        [UnityTest] public IEnumerator EightFullTeamsAndLocalHandoff()
        {
            Range(8,8);
            Set("_mode",1);
            Call("FinishAction");
            float deadline=Time.realtimeSinceStartup+6;
            while (!(bool)Get("_handoff") && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsTrue((bool)Get("_handoff"));
            Assert.AreEqual(1,Get("_turnTeam"));
            Assert.AreEqual(0,Time.timeScale);
            Assert.AreEqual(64,Fighters.Count);
        }

        [UnityTest] public IEnumerator FallIntoWater()
        {
            Range();
            var lane = (Component)Get("_range");
            var point = Active.transform.position;
            lane.GetType().GetMethod("MarkGroundBlast",Flags).Invoke(lane,new object[]{point-Vector3.up*0.049f,0.5f});
            Call("RecheckSupport");
            var fighter = Active;
            float deadline=Time.realtimeSinceStartup+6;
            while (Active && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.AreEqual(0,fighter.GetType().GetProperty("Health").GetValue(fighter));
            Assert.IsFalse(Active);
        }

        [UnityTest] public IEnumerator ManualTableWithoutScan()
        {
            Call("EnterManualSetup");
            var list = (IList)Get("_lanes");
            var lane = (Component)Kind("BattleLane").GetMethod("Create").Invoke(null,new object[]{
                new Vector3(0,0.8f,1.2f),Vector3.right,Vector3.up,1.2f,"MANUAL",0.75f,null,true,null,false,0.008f});
            list.Add(lane);
            Call("UndoManualSurface");
            Assert.AreEqual(0,list.Count);
            var stack = Get("_undone");
            Assert.AreSame(lane,stack.GetType().GetMethod("Pop").Invoke(stack,null));
            lane.gameObject.SetActive(true);
            list.Add(lane);
            Set("_manualSetup",false);
            Call("ClearManualPreview");
            Call("SetArenaSource",Enum.Parse(Kind("RoomBattleGame+ArenaSource"),"Drawn"));
            Call("RegenerateArena",true,false);
            Assert.NotNull(Get("_preparedDeployment"),Get("_lastStatus") as string);
            StartFight();
            Assert.GreaterOrEqual(Fighters.Count,2);
            lane.GetType().GetMethod("MarkGroundBlast",Flags).Invoke(lane,new object[]{lane.transform.position,0.6f});
            Assert.IsTrue(lane.GetComponent<BoxCollider>().enabled);
            yield return null;
        }

        [UnityTest] public IEnumerator PreviewAndGrenadeAgree()
        {
            Range();
            Set("_grenadeFuse",1);
            Set("_wind",new Vector3(0.12f,0,0));
            Set("_aimAngle",25f);
            Set("_shotSpeed",1.3f);
            Set("_weapon",Enum.Parse(Kind("WeaponType"),"Grenade"));
            Call("UpdateAimMarker");
            var marker = (Component)Get("_aimMarker");
            var expected = marker.transform.position;
            Call("Fire",Get("_weapon"),25f,1.3f);
            Assert.AreEqual(1,Get("_shots"));
            float deadline=Time.realtimeSinceStartup+4;
            while (Get("_phase").ToString()=="Action" && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.Less(Vector3.Distance(expected,(Vector3)Get("_lastImpact")),0.003f);
        }

        [UnityTest] public IEnumerator SimultaneousBlastsAndSceneReload()
        {
            for (int n=0;n<3;n++)
            {
                if (n>0) yield return Setup();
                Range(4);
                var center = ((Component)Get("_range")).transform.position;
                for (int i=0;i<8;i++)
                    Call("ApplyWeaponBlast",center+Vector3.forward*(0.1f*i-0.35f),0.45f,65f,null,0,Enum.ToObject(Kind("Payload"),0));
                yield return null;
                Call("ResetMatch",false);
                Assert.AreEqual(0,Fighters.Count);
            }
        }

        [UnityTest] public IEnumerator IslandMenuPreview()
        {
            yield return null;
            RenderView("Home");
            var menu = game.GetType().GetField("SideMenu",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            var rejected = new System.Collections.Generic.List<int>();
            for (int level=10; level<18; level++)
            {
                Set("_sideIndex",level);
                Call("EnterPage",menu);
                yield return null;
                if (level==10) RenderView("IslandMenu");
                Call("CreateSideArena");
                if (Get("_preparedDeployment")==null) { rejected.Add(level); continue; }
                yield return null;
                if (level==10) RenderView("IslandSetup");
                StartFight();
                yield return null;
                yield return null;
                RenderView("Island"+level);
                if (level==10)
                {
                    Call("OpenWeaponPicker",true);
                    yield return null;
                    yield return null;
                    RenderView("Armory");
                }
                Call("ResetMatch",false);
                yield return null;
            }
            Assert.IsEmpty(rejected,"Не загрузились острова");
        }

        [UnityTest] public IEnumerator QuickMatchBotResultsAndRestart()
        {
            yield return null;
            RenderView("Home");
            Set("_playerTeam",1);
            Call("CreateSideArena");
            Assert.NotNull(Get("_preparedDeployment"),Get("_lastStatus") as string);
            StartFight();
            Assert.AreEqual(1,Get("_turnTeam"));
            Assert.IsTrue(Fighters.Count >= 2 && Fighters.Count%2 == 0);
            yield return null;
            yield return null;
            RenderView("Battle");
            Call("OpenWeaponPicker",true);
            yield return null;
            yield return null;
            RenderView("Armory");
            Set("_pendingWeapon",Enum.Parse(Kind("WeaponType"),"Sniper"));
            Call("ConfirmWeapon");
            Assert.AreEqual("Sniper",Get("_weapon").ToString());
            Assert.IsFalse((bool)Get("_weaponPicker"));
            for (int i=0;i<Fighters.Count;i++)
            {
                var f = (Component)Fighters[i];
                Assert.IsTrue(f.GetComponent<CapsuleCollider>().enabled);
                for (int j=0;j<i;j++)
                    Assert.Greater(Vector3.Distance(f.transform.position,((Component)Fighters[j]).transform.position),0.05f);
            }
            if (Fighters.Count>=4)
            {
                var before = Active;
                var remaining = Get("_turnRemaining");
                Call("SelectTeammate");
                Assert.AreNotSame(before,Active);
                Assert.AreEqual(remaining,Get("_turnRemaining"));
            }
            Set("_chargeStartedAt",Time.unscaledTime);
            Call("OnApplicationPause",true);
            Assert.AreEqual(0f,Time.timeScale);
            Assert.AreEqual(-1f,Get("_chargeStartedAt"));
            Call("ResumeFight");
            Call("FinishAction");
            Time.timeScale = 8;
            float until = Time.realtimeSinceStartup+30;
            while ((int)Get("_turnCount") < 3 && Active && Time.realtimeSinceStartup < until) yield return null;
            Assert.GreaterOrEqual((int)Get("_turnCount"),3);
            foreach (Component f in Fighters)
                if ((int)f.GetType().GetProperty("Team").GetValue(f)==0)
                    f.GetType().GetMethod("Damage").Invoke(f,new object[]{999});
            until = Time.realtimeSinceStartup+10;
            while (Active && Time.realtimeSinceStartup<until) yield return null;
            Assert.IsFalse(Active);
            StringAssert.Contains("Победили", (string)Get("_summary"));
            Call("ResetMatch",false);
            Call("CreateSideArena");
            StartFight();
            Assert.AreEqual(1,Get("_turnCount"));
        }

        [UnityTest] public IEnumerator TerrainCutAndRestoration()
        {
            var create = Kind("BattleLane").GetMethod("Create");
            Vector3 center = new Vector3(3,0,6);
            foreach(float width in new[]{1f,.18f})
            {
                var lane = (Component)create.Invoke(null,new object[]{center,Vector3.forward,Vector3.up,2f,"probe",width,null,true,null,true,0.08f});
                bool Surface(Vector3 p) => Physics.Raycast(p+Vector3.up*.2f,Vector3.down,.4f);
                var cut=lane.GetType().GetMethod("MarkGroundBlast",Flags);
                var args=new object[]{center,.4f};
                Physics.SyncTransforms();
                Assert.IsTrue(Surface(center));
                cut.Invoke(lane,args);
                Physics.SyncTransforms();
                Assert.IsFalse(Surface(center));
                Assert.IsTrue(Surface(center+Vector3.forward*.18f));
                Assert.IsTrue(Surface(center-Vector3.forward*.18f));
                var pieces=(IList)Field(lane,"_pieces");
                if(width<.2f) Assert.AreEqual(2,pieces.Count);
                var firstCut=new ArrayList(pieces);
                for (int i=1;i<50;i++) cut.Invoke(lane,args);
                CollectionAssert.AreEqual(firstCut,pieces,"Повторный взрыв создал новые коллайдеры");
                lane.GetType().GetMethod("ResetGroundDamage",Flags).Invoke(lane,null);
                Physics.SyncTransforms();
                Assert.IsTrue(Surface(center));
                Assert.AreEqual(1,pieces.Count);
                lane.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(lane.gameObject);
            }
            yield return null;
        }
    }
}
