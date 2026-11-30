using UnityEngine;
using UnityEngine.AI;

namespace ProjectFantasy.Combat
{
    // Fills the match with bots at random reachable points, away from the player and each other.
    public class BotSpawner : MonoBehaviour
    {
        [Range(0, 49)] public int botCount = 15;
        public Material[] skins;
        public float mapHalfSize = 140f;
        public float minDistanceToPlayer = 25f;
        public float minDistanceBetweenBots = 12f;
        public int seed = 7;

        public int Spawned { get; private set; }

        void Start()
        {
            var rng = new System.Random(seed);
            var placed = new System.Collections.Generic.List<Vector3>();
            Vector3 player = Vector3.zero;
            foreach (var c in Combatant.All) if (c.isLocalPlayer) player = c.transform.position;

            for (int attempt = 0; attempt < botCount * 40 && placed.Count < botCount; attempt++)
            {
                var p = new Vector3(((float)rng.NextDouble() * 2f - 1f) * mapHalfSize, 0f, ((float)rng.NextDouble() * 2f - 1f) * mapHalfSize);
                if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                if (Vector3.Distance(hit.position, player) < minDistanceToPlayer) continue;
                bool crowded = false;
                foreach (var q in placed) if (Vector3.Distance(q, hit.position) < minDistanceBetweenBots) { crowded = true; break; }
                if (crowded) continue;
                placed.Add(hit.position);
            }

            for (int i = 0; i < placed.Count; i++)
            {
                var skin = skins != null && skins.Length > 0 ? skins[i % skins.Length] : null;
                // Bots stay scene roots: hit and sight checks tell fighters apart by their root transform.
                CombatantFactory.Create("Bot " + (i + 1), placed[i] + Vector3.up * 0.05f, skin, false);
            }
            Spawned = placed.Count;
        }
    }
}
