using System;
using System.Collections.Generic;
using ProjectFantasy.Characters;
using UnityEngine;

namespace ProjectFantasy.Combat
{
    // One fighter in the match (the local player or a bot): name, kills, placement, and what happens
    // on defeat: drop the loot, fall over, then a bot disappears and the local player respawns
    // (respawning is a prototype convenience; a real round would end for that player).
    [RequireComponent(typeof(Health), typeof(PlayerCharacter), typeof(PlayerCombat))]
    public class Combatant : MonoBehaviour
    {
        public static readonly List<Combatant> All = new List<Combatant>();
        // killer (may be null), victim, weapon name
        public static event Action<Combatant, Combatant, string> Killed;

        public string displayName = "Kämpfer";
        public bool isLocalPlayer;
        public bool respawnAfterDefeat;
        public Vector3 respawnPoint;
        public float removeDelay = 6f;
        public float respawnDelay = 5f;

        public int Kills { get; private set; }
        public int Placement { get; private set; }
        public bool IsAlive => health != null && !health.IsDead;
        public float DefeatedAt { get; private set; } = -1f;
        public Health Health => health;

        // Prototype respawn only while the round is still being fought.
        public bool CanRespawn
        {
            get
            {
                if (!respawnAfterDefeat || AliveCount < 2) return false;
                var zone = ZoneController.Instance;
                return zone == null || zone.State != ZoneController.PhaseState.Closed;
            }
        }

        Health health;
        PlayerCharacter body;
        PlayerCombat combat;
        CharacterController controller;
        Behaviour brain;

        public static int AliveCount
        {
            get
            {
                int n = 0;
                foreach (var c in All) if (c.IsAlive) n++;
                return n;
            }
        }

        void Awake()
        {
            health = GetComponent<Health>();
            body = GetComponent<PlayerCharacter>();
            combat = GetComponent<PlayerCombat>();
            controller = GetComponent<CharacterController>();
            brain = GetComponent<BotBrain>();
        }

        void OnEnable()
        {
            All.Add(this);
            health.Died += OnDefeated;
        }

        void OnDisable()
        {
            All.Remove(this);
            health.Died -= OnDefeated;
        }

        void OnDefeated(DamageInfo info)
        {
            Placement = AliveCount + 1;
            DefeatedAt = Time.time;
            var killer = info.source != null ? info.source.GetComponentInParent<Combatant>() : null;
            if (killer == this) killer = null;
            if (killer != null) killer.Kills++;

            combat.DropAll(transform.position);
            body.ClearScriptedInput();
            body.enabled = false;
            combat.enabled = false;
            if (brain == null) brain = GetComponent<BotBrain>(); // added after this component
            if (brain != null) brain.enabled = false;
            controller.enabled = false;

            Killed?.Invoke(killer, this, info.weaponName);
        }

        void Update()
        {
            if (DefeatedAt < 0f || IsAlive) return;
            float since = Time.time - DefeatedAt;
            if (!isLocalPlayer && since > removeDelay) Destroy(gameObject);
            else if (isLocalPlayer && CanRespawn && since > respawnDelay) Respawn();
        }

        void Respawn()
        {
            body.enabled = true;
            combat.enabled = true;
            var zone = ZoneController.Instance;
            body.Teleport(zone != null && !zone.IsInside(respawnPoint) ? zone.SafePointFor(respawnPoint) + Vector3.up * 0.05f : respawnPoint);
            controller.enabled = true;
            combat.ResetLoadout();
            health.ResetFull();
            DefeatedAt = -1f;
            Placement = 0;
        }
    }
}
