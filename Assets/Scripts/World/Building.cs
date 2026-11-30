using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectFantasy.World
{
    [Serializable]
    public class BuildingStorey
    {
        [Tooltip("Local height of this storey's walkable floor.")]
        public float baseY;
        [Tooltip("Floor, back and side walls, stairs and props of this storey.")]
        public GameObject root;
        [Tooltip("Camera-facing walls, cut away while the view target is on this storey.")]
        public GameObject frontWalls;
    }

    // HD-2D cutaway: while the view target is inside, the roof and every storey above the
    // target's storey are hidden, and the camera-facing walls of the target's storey too.
    // Hidden parts stop rendering and casting shadows, so sunlight reaches the open interior.
    // Their colliders stay, so the building still blocks movement as before.
    public class Building : MonoBehaviour
    {
        public const int Outside = int.MinValue;

        [Tooltip("Local-space volume that counts as inside.")]
        public Vector3 boundsCenter;
        public Vector3 boundsSize = Vector3.one;
        [Tooltip("Ordered from lowest (cellar) to highest.")]
        public List<BuildingStorey> storeys = new List<BuildingStorey>();
        public GameObject roof;

        const float EdgeMargin = 0.2f;
        const float StoreyTolerance = 0.6f;

        readonly HashSet<Renderer> hidden = new HashSet<Renderer>();
        int appliedLevel = Outside;
        bool applied;

        public int CurrentLevel => appliedLevel;

        void LateUpdate()
        {
            var target = ViewTarget.Current;
            int level = target != null ? LevelIndexFor(target.position) : Outside;
            if (applied && level == appliedLevel) return;
            Apply(level);
        }

        void OnDisable()
        {
            RestoreAll();
            applied = false;
            appliedLevel = Outside;
        }

        // Index into storeys for a world position, or Outside.
        public int LevelIndexFor(Vector3 worldPos)
        {
            if (storeys.Count == 0) return Outside;
            Vector3 p = transform.InverseTransformPoint(worldPos);
            Vector3 min = boundsCenter - boundsSize * 0.5f;
            Vector3 max = boundsCenter + boundsSize * 0.5f;
            if (p.x < min.x + EdgeMargin || p.x > max.x - EdgeMargin ||
                p.z < min.z + EdgeMargin || p.z > max.z - EdgeMargin ||
                p.y < min.y - 0.5f || p.y > max.y)
                return Outside;

            int index = 0;
            for (int i = 0; i < storeys.Count; i++)
                if (p.y >= storeys[i].baseY - StoreyTolerance) index = i;
            return index;
        }

        void Apply(int level)
        {
            RestoreAll();
            if (level != Outside)
            {
                Hide(roof);
                for (int i = 0; i < storeys.Count; i++)
                {
                    if (i > level)
                    {
                        Hide(storeys[i].root);
                        Hide(storeys[i].frontWalls);
                    }
                    else if (i == level)
                    {
                        Hide(storeys[i].frontWalls);
                    }
                }
            }
            appliedLevel = level;
            applied = true;
        }

        void Hide(GameObject go)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r.forceRenderingOff || !hidden.Add(r)) continue;
                r.forceRenderingOff = true;
            }
        }

        void RestoreAll()
        {
            foreach (var r in hidden)
                if (r != null) r.forceRenderingOff = false;
            hidden.Clear();
        }

        public bool IsHidden(Renderer r) => hidden.Contains(r);
    }
}
