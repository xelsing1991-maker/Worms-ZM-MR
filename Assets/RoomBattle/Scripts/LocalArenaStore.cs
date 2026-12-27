using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal static class LocalArenaStore
    {
        private const string Key = "RoomBattle.LocalArena.v1";

        [Serializable]
        private sealed class Layout
        {
            public int version = 1;
            public string anchor;
            public Surface[] surfaces;
        }

        [Serializable]
        private sealed class Surface
        {
            public Vector3 center;
            public float heading;
            public float length;
            public float width;
            public Vector3[] contour;
        }

        private static Layout ReadSaved() => BattleStorage.Read<Layout>("surfaces", l => l.version == 1 && l.surfaces != null);
        public static bool HasSaved => (ReadSaved()?.surfaces.Length ?? 0) > 0 || PlayerPrefs.HasKey(Key);

        private static Layout Pinned() => BattleStorage.Read<Layout>("pinned", l =>
            l.version == 1 && l.surfaces is { Length: >0 } && Guid.TryParse(l.anchor,out _));
        public static Guid? PinnedId => Guid.TryParse(Pinned()?.anchor,out var id) ? id : null;
        public static bool Save(IReadOnlyList<BattleLane> lanes, Guid? anchor = null)
        {
            if (lanes.Count == 0)
            {
                if (!BattleStorage.Save("surfaces", JsonUtility.ToJson(new Layout { surfaces = Array.Empty<Surface>() }))) return false;
                PlayerPrefs.DeleteKey(Key);
                PlayerPrefs.Save();
                return true;
            }

            var first = lanes[0];
            var origin = first.transform.position;
            var rotation = Quaternion.LookRotation(first.Tangent, Vector3.up);
            var inverse = Quaternion.Inverse(rotation);
            var surfaces = new Surface[lanes.Count];
            for (var i = 0; i < lanes.Count; i++)
            {
                var lane = lanes[i];
                var outline = lane.CopyOutline();
                if (outline != null)
                    for (var j = 0; j < outline.Length; j++) outline[j] = inverse * (outline[j] - origin);

                surfaces[i] = new Surface
                {
                    center = inverse * (lane.transform.position - origin),
                    heading = Vector3.SignedAngle(first.Tangent, lane.Tangent, Vector3.up),
                    length = lane.Length,
                    width = lane.Width,
                    contour = outline
                };
            }
            return BattleStorage.Save(anchor.HasValue ? "pinned" : "surfaces",
                JsonUtility.ToJson(new Layout { anchor = anchor?.ToString(), surfaces = surfaces }));
        }

        private static bool Finite(Vector3 point) =>
            float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);

        public static bool TryRestore(Vector3 origin, Vector3 forward, List<BattleLane> result, bool pinned = false)
        {
            Layout layout;
            try { layout = pinned ? Pinned() : ReadSaved() ?? JsonUtility.FromJson<Layout>(PlayerPrefs.GetString(Key)); }
            catch (ArgumentException) { return false; }
            if (layout?.surfaces == null || layout.surfaces.Length == 0) return false;

            var rotation = Quaternion.LookRotation(forward, Vector3.up);
            foreach (var surface in layout.surfaces)
            {
                if (surface == null || !Finite(surface.center) || !float.IsFinite(surface.heading)) break;
                if (surface.contour is { Length: > 0 })
                {
                    var outline = new List<Vector3>(surface.contour.Length);
                    foreach (var point in surface.contour)
                        if (Finite(point)) outline.Add(origin + rotation * point);
                    if (outline.Count != surface.contour.Length) break;
                    if (!ManualContour.TryCreate(outline, out var contour)) break;
                    result.Add(contour);
                }
                else
                {
                    if (!float.IsFinite(surface.length) || !float.IsFinite(surface.width) ||
                        surface.length < 0.45f || surface.width < 0.22f) break;
                    var tangent = Quaternion.AngleAxis(surface.heading, Vector3.up) * forward;
                    result.Add(BattleLane.Create(origin + rotation * surface.center, tangent, Vector3.up,
                        surface.length, "MANUAL", surface.width, isManual: true));
                }
            }

            if (result.Count == layout.surfaces.Length) return true;
            foreach (var lane in result)
            {
                lane.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(lane.gameObject);
            }
            result.Clear();
            return false;
        }
    }
}
