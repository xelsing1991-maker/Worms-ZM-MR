using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private OVRSpatialAnchor _boardAnchor;
        private async void PinBoard(bool restore)
        {
            if (_sceneLoading || _desktop || _active) return;
            _sceneLoading = true;
            _menuOpen = false;
            SetStatus(restore ? "Поиск якоря в комнате…" : "Сохранение расположения…");
            GameObject pending = null;
            bool prepared = false;
            string message = "Якорь недоступен. Можно восстановить арену по двум точкам.";
            try
            {
                var old = LocalArenaStore.PinnedId;
                if (restore)
                {
                    if (!old.HasValue) { message = "Сначала закрепи ручную арену."; return; }
                    var list = new List<OVRSpatialAnchor.UnboundAnchor>();
                    var load = LoadLocalAnchor(old.Value,list);
                    if (await Task.WhenAny(load,Task.Delay(10000)) != load || !await load || !this) return;
                    var unbound = list[0];
                    if (!unbound.TryGetPose(out Pose pose)) return;
                    Vector3 forward = Vector3.ProjectOnPlane(pose.rotation * Vector3.forward,Vector3.up).normalized;
                    if (forward.sqrMagnitude < 0.9f) return;
                    pending = new GameObject("Local board anchor");
                    pending.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    var anchor = pending.AddComponent<OVRSpatialAnchor>();
                    unbound.BindTo(anchor);
                    var restored = new List<BattleLane>();
                    if (!LocalArenaStore.TryRestore(pose.position,forward,restored,true)) return;
                    foreach (var lane in restored) lane.transform.SetParent(pending.transform,true);
                    _boardAnchor = anchor;
                    pending = null;
                    _lanes.AddRange(restored);
                    SetArenaSource(ArenaSource.Drawn);
                    SetRealityMode(true);
                    prepared = true;
                }
                else
                {
                    var lanes = ArenaLanes;
                    if (_arenaSource != ArenaSource.Drawn || lanes.Count == 0) return;
                    pending = new GameObject("Local board anchor");
                    pending.transform.SetPositionAndRotation(lanes[0].transform.position,
                        Quaternion.LookRotation(lanes[0].Tangent,Vector3.up));
                    var anchor = pending.AddComponent<OVRSpatialAnchor>();
                    var ready = WaitForAnchor(anchor);
                    if (await Task.WhenAny(ready,Task.Delay(8000)) != ready || !await ready || !this) return;
                    var saved = await anchor.SaveAnchorAsync();
                    if (!this || !saved.Success) return;
                    if (!LocalArenaStore.Save(lanes,anchor.Uuid))
                    {
                        await anchor.EraseAnchorAsync();
                        message = "Не удалось записать карту. Прежняя привязка сохранена.";
                        return;
                    }
                    var previous = _boardAnchor;
                    foreach (var lane in lanes) lane.transform.SetParent(pending.transform,true);
                    _boardAnchor = anchor;
                    pending = null;
                    if (previous) Destroy(previous.gameObject);
                    message = "Арена закреплена на этом Quest.";
                    if (old.HasValue && old != anchor.Uuid)
                        await OVRSpatialAnchor.EraseAnchorsAsync(null,new[] { old.Value });
                }
            }
            catch (Exception ex) { Debug.LogWarning("ROOM_BATTLE_ANCHOR " + ex.Message); }
            finally
            {
                if (pending) Destroy(pending);
                if (this)
                {
                    _sceneLoading = false;
                    OpenMenu(prepared ? null : message,prepared || !restore ? ArenaMenu : QuestRoomMenu);
                    if (prepared) RegenerateArena();
                }
            }
        }

        private static async Task<bool> WaitForAnchor(OVRSpatialAnchor anchor) =>
            await anchor.WhenCreatedAsync() && anchor && await anchor.WhenLocalizedAsync();

        private static async Task<bool> LoadLocalAnchor(Guid id,List<OVRSpatialAnchor.UnboundAnchor> list)
        {
            var loaded = await OVRSpatialAnchor.LoadUnboundAnchorsAsync(new[] {id},list);
            return loaded.Success && list.Count == 1 && (list[0].Localized || await list[0].LocalizeAsync(5));
        }
    }
}
