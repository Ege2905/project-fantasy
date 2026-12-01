using ProjectFantasy.Characters;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectFantasy.Combat
{
    // Fills the match with bots at random reachable points, away from the player and each other.
    // Every bot gets a random cosmetic look.
    public class BotSpawner : MonoBehaviour
    {
        [Range(0, 49)] public int botCount = 15;
        [Tooltip("Sprite material the bots' generated sheets are put on.")]
        public Material characterTemplate;
        public float mapHalfSize = 140f;
        public float minDistanceToPlayer = 25f;
        public float minDistanceBetweenBots = 12f;
        public int seed = 7;

        public int Spawned { get; private set; }

        void Start()
        {
            var rng = new System.Random(seed);
            var looks = new System.Random(System.Environment.TickCount);
            var placed = new System.Collections.Generic.List<Vector3>();
            Vector3 player = Vector3.zero;
            foreach (var c in Combatant.All) if (c.isLocalPlayer) player = c.transform.position;

            for (int attempt = 0; attempt < botCount * 60 && placed.Count < botCount; attempt++)
            {
                // Sample from above so plateaus and the canyon floor are found too.
                var p = new Vector3(((float)rng.NextDouble() * 2f - 1f) * mapHalfSize, 0f, ((float)rng.NextDouble() * 2f - 1f) * mapHalfSize);
                if (!NavMesh.SamplePosition(p, out var hit, 25f, NavMesh.AllAreas)) continue;
                if (Vector3.Distance(hit.position, player) < minDistanceToPlayer) continue;
                bool crowded = false;
                foreach (var q in placed) if (Vector3.Distance(q, hit.position) < minDistanceBetweenBots) { crowded = true; break; }
                if (crowded) continue;
                placed.Add(hit.position);
            }

            for (int i = 0; i < placed.Count; i++)
            {
                // Bots stay scene roots: hit and sight checks tell fighters apart by their root transform.
                CombatantFactory.Create("Bot " + (i + 1), placed[i] + Vector3.up * 0.05f, characterTemplate, false,
                                        CharacterAppearance.Random(looks));
            }
            Spawned = placed.Count;
        }
    }
}
