using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class ArenaCover
    {
        private static readonly (string Name, string Sprite, Vector3 Size, Color Color, int Health)[] Types =
        {
            ("Деревянный ящик", "crate", new Vector3(0.09f, 0.09f, 0.09f), new Color(0.57f, 0.32f, 0.15f), 32),
            ("Мешки с песком", "sandbags", new Vector3(0.16f, 0.10f, 0.08f), new Color(0.60f, 0.53f, 0.35f), 46),
            ("Баррикада", "barricade", new Vector3(0.15f, 0.13f, 0.06f), new Color(0.40f, 0.26f, 0.16f), 38)
        };
        private static readonly (string Name, string Sprite, Vector3 Size, Color Color, int Health)[] Nature =
        {
            ("Дерево", "tree", new Vector3(0.30f, 0.52f, 0.30f), new Color(0.27f, 0.49f, 0.15f), 48),
            ("Куст", "bush", new Vector3(0.24f, 0.15f, 0.22f), new Color(0.37f, 0.56f, 0.16f), 23),
            ("Камень", "rock", new Vector3(0.23f, 0.14f, 0.20f), new Color(0.45f, 0.44f, 0.40f), 65)
        };
        private readonly List<(GameObject Object, int Health)> _obstacles = new();

        public void Populate(IReadOnlyList<BattleLane> lanes, IReadOnlyList<Vector3> reserved = null)
        {
            Physics.SyncTransforms();
            foreach (var lane in lanes)
            {
                if (lane.Length < 0.55f) continue;
                var count = Mathf.Clamp(Mathf.CeilToInt(lane.Length * Mathf.Max(0.3f, lane.Width) * 3f), 1, 8);
                if (lane.IsManual)
                {
                    var area = (lane.MaxDistance - lane.MinDistance) * lane.Width;
                    count = Mathf.Clamp(Mathf.CeilToInt(area * 0.85f), 1, 32);
                }
                var placed = 0;
                for (var attempt = 0; attempt < count * 4 && placed < count; attempt++)
                {
                    var offset = Random.Range(lane.MinDistance, lane.MaxDistance);
                    var side = Random.Range(lane.MinSide, lane.MaxSide);
                    var foot = lane.SurfacePoint(offset, side, 0f);
                    var natural = lane.IsManual && placed % 5 < 3;
                    var type = natural ? Nature[placed % 5] : Types[Random.Range(0, Types.Length)];
                    if (natural && attempt % 4 == 3 && placed < count)
                        type = Nature[2];
                    var halfSize = type.Size * 0.5f;
                    var center = foot + lane.Normal * (halfSize.y + 0.005f);
                    var rotation = lane.transform.rotation;
                    if (!lane.HasSupportedFootprint(foot, halfSize.x * 0.98f, halfSize.z * 0.98f)) continue;
                    if (IntersectsReservedSpawn(lane, center, halfSize, reserved)) continue;

                    if (Physics.CheckBox(center, halfSize, rotation,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                    var crate = natural ? new GameObject() : GameObject.CreatePrimitive(PrimitiveType.Cube);
                    crate.name = type.Name;
                    crate.transform.SetParent(lane.transform.parent, false);
                    crate.transform.SetPositionAndRotation(center, rotation);
                    crate.transform.localScale = type.Size;
                    if (natural) BuildNature(crate, type.Sprite, type.Color);
                    else Tint(crate, type.Color);
                    var sprite = natural ? null : RoomBattleArt.GetPackSprite("props/" + type.Sprite);
                    if (sprite)
                    {
                        var face = new GameObject("Cover artwork");
                        face.transform.SetParent(crate.transform, false);
                        face.transform.localPosition = new Vector3(0f, 0f, -0.51f);
                        var renderer = face.AddComponent<SpriteRenderer>();
                        renderer.sprite = sprite;
                        var size = sprite.bounds.size;
                        face.transform.localScale = new Vector3(0.9f / size.x, 0.9f / size.y, 1f);
                    }
                    _obstacles.Add((crate, type.Health));
                    placed++;
                    Physics.SyncTransforms();
                }
            }
        }

        private static void BuildNature(GameObject root, string kind, Color color)
        {
            root.AddComponent<BoxCollider>();
            if (kind == "tree")
            {
                Part("Ствол", PrimitiveType.Cylinder, new Vector3(0f, -0.22f, 0f),
                    new Vector3(0.23f, 0.28f, 0.23f), new Color(0.39f, 0.24f, 0.11f));
                Part("Крона", PrimitiveType.Sphere, new Vector3(0f, 0.17f, 0f),
                    new Vector3(0.98f, 0.66f, 0.95f), color);
            }
            else if (kind == "bush")
            {
                for (var i = -1; i <= 1; i++)
                    Part("Листва", PrimitiveType.Sphere, new Vector3(i * 0.2f, -0.08f, 0f),
                        new Vector3(0.58f, i == 0 ? 0.83f : 0.68f, 0.9f), color * (1f - 0.13f * Mathf.Abs(i)));
            }
            else
            {
                Part("Камень", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.99f, 0.96f, 0.91f), color);
            }

            void Part(string name, PrimitiveType shape, Vector3 position, Vector3 scale, Color tint)
            {
                var part = GameObject.CreatePrimitive(shape);
                part.name = name;
                part.GetComponent<Collider>().enabled = false;
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = position;
                part.transform.localScale = scale;
                Tint(part, tint);
            }
        }

        private static void Tint(GameObject target, Color color)
        {
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Color", color);
            tint.SetColor("_BaseColor", color);
            target.GetComponent<Renderer>().SetPropertyBlock(tint);
        }

        private static bool IntersectsReservedSpawn(BattleLane lane, Vector3 center, Vector3 halfSize,
            IReadOnlyList<Vector3> reserved)
        {
            if (reserved == null) return false;
            foreach (var point in reserved)
            {
                var delta = point - center;
                if (Mathf.Abs(Vector3.Dot(delta, lane.Normal)) < halfSize.y + BattleFighter.StandingHeight &&
                    Mathf.Abs(Vector3.Dot(delta, lane.Tangent)) < halfSize.z + BattleFighter.BodyRadius + 0.015f &&
                    Mathf.Abs(Vector3.Dot(delta, lane.transform.right)) < halfSize.x + BattleFighter.BodyRadius + 0.015f)
                    return true;
            }
            return false;
        }

        public void ApplyBlast(Vector3 point, float radius, float damage)
        {
            for (var i = _obstacles.Count - 1; i >= 0; i--)
            {
                var (crate, health) = _obstacles[i];
                if (!crate) { _obstacles.RemoveAt(i); continue; }
                var distance = Vector3.Distance(crate.GetComponent<Collider>().ClosestPoint(point), point);
                if (distance >= radius) continue;
                health -= Mathf.CeilToInt(Mathf.Lerp(damage, 5f, distance / radius));
                if (health > 0) { _obstacles[i] = (crate, health); continue; }
                Remove(crate);
                _obstacles.RemoveAt(i);
            }
        }

        public void SetCollisionEnabled(bool enabled)
        {
            foreach (var (obstacle, _) in _obstacles)
                if (obstacle) obstacle.GetComponent<Collider>().enabled = enabled;
        }

        public void Clear()
        {
            foreach (var (crate, _) in _obstacles)
                if (crate) Remove(crate);
            _obstacles.Clear();
        }

        private static void Remove(GameObject crate)
        {
            crate.SetActive(false);
            Object.Destroy(crate);
        }
    }
}
