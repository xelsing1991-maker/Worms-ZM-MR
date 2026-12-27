using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private bool _compact, _gripping;
        private readonly Stack<BattleLane> _undone = new();
        private Vector3 _gripCenter, _gripAxis;
        private float _gripSpan;

        private void ClearUndone()
        {
            while (_undone.Count>0)
            {
                var old = _undone.Pop();
                if (old) Destroy(old.gameObject);
            }
        }

        // Для маленькой реальной поверхности оцениваем опоры, выход и линии огня.
        private bool CompactBoard(List<BattleLane> lanes)
        {
            var lane = lanes[0];
            lane.ClearRelief();
            Physics.SyncTransforms();
            for (int attempt=0;attempt<3;attempt++)
            {
                _cover.Clear();
                var positions = ArenaDeployment.FindRandomPositions(lanes,
                    Mathf.Max(1,RequestedTeamSize-attempt)*teamCount,teams:teamCount);
                if (!ArenaDeployment.Ready(positions,teamCount)) continue;
                var reserved = positions.Select(p=>p.Lane.StandingPoint(p.Offset,p.Lateral)).ToArray();
                _cover.Populate(lanes,reserved,0.5f);
                if (!CompactStarts(positions)) continue;
                _preparedDeployment = positions;
                _compact = true;
                _supplies.Populate(lanes,animateDrop:false,reserved:reserved);
                Debug.Log($"ROOM_BATTLE_COMPACT area={lane.PlayableArea:F2} places={positions.Count}");
                return true;
            }
            _cover.Clear();
            return false;
        }

        private bool CompactStarts(List<(BattleLane Lane,float Offset,float Lateral)> places)
        {
            if (!ArenaDeployment.Ready(places,teamCount)) return false;
            for (int i=0;i<places.Count;i++)
            {
                var a = places[i];
                var start = a.Lane.StandingPoint(a.Offset,a.Lateral);
                bool reachable = false;
                for (int j=0;j<places.Count;j++)
                {
                    if (i%teamCount == j%teamCount) continue;
                    var b = places[j];
                    var end = b.Lane.StandingPoint(b.Offset,b.Lateral);
                    if (Mathf.Abs(start.y-end.y)>0.12f) continue;
                    if (!Physics.Linecast(start,end,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    { reachable=true; break; }
                }
                if (!reachable) return false;
            }
            return true;
        }

        private bool UpdateBoardGrip()
        {
            if (_desktop || !_rig || !_rig.trackingSpace || _manualStart.HasValue || _manualPoints.Count>0) return false;
            bool grip = LeftGrip && RightGrip;
            if (!grip && !_gripping) return false;
            if (Press(OVRInput.Button.Two) || !OVRInput.GetControllerPositionTracked(OVRInput.Controller.LTouch) ||
                !OVRInput.GetControllerPositionTracked(OVRInput.Controller.RTouch))
            {
                _gripping = false;
                _manualPreview.positionCount = 0;
                SetManualStatus();
                return true;
            }
            if (!grip)
            {
                _gripping = false;
                _manualPreview.positionCount = 0;
                ClearUndone();
                ClearPreparedArena();
                _lanes.Add(BattleLane.Create(_gripCenter,_gripAxis,Vector3.up,_gripSpan,"MANUAL",
                    _gripSpan*0.57f,isManual:true));
                SetManualStatus();
                return true;
            }
            var space = _rig.trackingSpace;
            var left = space.TransformPoint(OVRInput.GetLocalControllerPosition(OVRInput.Controller.LTouch));
            var right = space.TransformPoint(OVRInput.GetLocalControllerPosition(OVRInput.Controller.RTouch));
            var delta = Vector3.ProjectOnPlane(right-left,Vector3.up);
            if (delta.sqrMagnitude < 0.01f) return true;
            float smoothing = _gripping ? 1f-Mathf.Exp(-16*Time.unscaledDeltaTime) : 1f;
            _gripCenter = Vector3.Lerp(_gripCenter,(left+right)*0.5f,smoothing);
            _gripAxis = Vector3.Lerp(_gripAxis,delta.normalized,smoothing).normalized;
            _gripSpan = Mathf.Lerp(_gripSpan,Mathf.Clamp(delta.magnitude*2.2f,0.65f,2.4f),smoothing);
            if (!_gripping) SetStatus("Сведи руки или разведи · поверни площадку\nОтпусти хват, чтобы поставить · B отменить");
            _gripping = true;
            var x = _gripAxis*(_gripSpan*0.5f);
            var z = Vector3.Cross(Vector3.up,x)*0.57f;
            _manualPointer.enabled = false;
            _manualPreview.positionCount=5;
            _manualPreview.SetPosition(0,_gripCenter-x-z);
            _manualPreview.SetPosition(1,_gripCenter+x-z);
            _manualPreview.SetPosition(2,_gripCenter+x+z);
            _manualPreview.SetPosition(3,_gripCenter-x+z);
            _manualPreview.SetPosition(4,_gripCenter-x-z);
            return true;
        }
    }
}
