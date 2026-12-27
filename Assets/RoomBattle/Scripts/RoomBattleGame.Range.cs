using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private BattleLane _range;
        private void CreateRange(bool keepMenu=false)
        {
            if (_active) return;
            if (_fighters.Count != 0) ResetMatch();
            ClearPreparedArena();
            if (_range)
            {
                _range.gameObject.SetActive(false);
                _lanes.Remove(_range);
                Destroy(_range.gameObject);
            }
            if (_desktop) ResetDesktopView();
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            var view = head ? Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized : Vector3.forward;
            if (view.sqrMagnitude < 0.1f) view = Vector3.forward;
            float depth = Mathf.Max(0.65f,0.28f*RangeRows+0.18f);
            float length = Mathf.Max(1.8f,0.72f*teamCount+0.42f);
            var origin = (head ? head.position : Vector3.up*1.6f) + view*Mathf.Max(length*0.57f,0.78f+depth/2) - Vector3.up*0.62f;
            _range = BattleLane.Create(origin, Vector3.Cross(Vector3.up,view),Vector3.up,
                length,"Range",depth,isManual:true,procedural:true,thickness:0.06f);
            _lanes.Add(_range);
            SetArenaSource(ArenaSource.Range);
            if (!keepMenu) OpenMenu(page:ArenaMenu);
            RegenerateArena();
        }

        private int RangeRows => Mathf.Clamp(_teamSize,1,8);
        private bool PrepareRange()
        {
            _cover.Clear();
            _supplies.Clear();
            _preparedDeployment = null;
            if (!_range) return false;
            _range.ResetGroundDamage();
            Physics.SyncTransforms();
            var places = new List<(BattleLane Lane,float Offset,float Lateral)>();
            for (int i=0;i<RangeRows;i++)
                for (int t=0;t<teamCount;t++)
                {
                    float x = (t-(teamCount-1)*0.5f)*0.72f;
                    float z = (i-(RangeRows-1)*0.5f)*0.28f;
                    places.Add((_range,x,z));
                }
            if (!ArenaDeployment.Ready(places,teamCount)) return false;
            _preparedDeployment = places;
            return true;
        }

        private bool ValidStarts(List<(BattleLane Lane,float Offset,float Lateral)> places) =>
            _compact ? CompactStarts(places) : _arenaSource == ArenaSource.Range ? ArenaDeployment.Ready(places,teamCount) :
                ArenaQuality.Accept(ArenaLanes,places,teamCount,_cover);
    }
}
