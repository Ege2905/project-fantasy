using ProjectFantasy.Characters;
using ProjectFantasy.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectFantasy.Combat
{
    // Builds a complete fighter: movement, pixel-art billboard, health, weapons, match identity,
    // and either the local player's camera target or a bot brain. Used in the editor (the player
    // placed in the scene) and at runtime (bots).
    public static class CombatantFactory
    {
        public static GameObject Create(string name, Vector3 feet, Material skin, bool localPlayer, CharacterAppearance? appearance = null)
        {
            var go = new GameObject(name);
            if (localPlayer) go.tag = "Player";
            go.transform.position = feet;

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;
            var character = go.AddComponent<PlayerCharacter>();
            if (localPlayer) go.AddComponent<ViewTarget>();

            // Keeps trigger events (pickups, zones) working whatever steers the character.
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.5f;
            trigger.center = new Vector3(0f, 0.9f, 0f);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Sprite";
            DestroySafe(quad.GetComponent<Collider>());
            quad.transform.SetParent(go.transform, false);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = skin;
            renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
            renderer.receiveShadows = true;

            var view = go.AddComponent<PlayerSpriteView>();
            view.character = character;
            view.quad = renderer;

            // Cosmetic look: the player's saved choice, or the one handed in (bots: random).
            var look = go.AddComponent<CharacterLook>();
            look.template = skin;
            look.target = renderer;
            look.useSavedAppearance = localPlayer;
            look.appearance = appearance ?? CharacterAppearance.Default;

            var health = go.AddComponent<Health>();
            health.maxHealth = 100f;
            health.maxArmor = 100f;
            var feedback = go.AddComponent<HitFeedback>();
            feedback.numberHeight = 2.2f;
            feedback.cameraShakeOnHit = localPlayer ? 0.25f : 0f;
            go.AddComponent<PlayerCombat>();

            var combatant = go.AddComponent<Combatant>();
            combatant.displayName = name;
            combatant.isLocalPlayer = localPlayer;
            combatant.respawnAfterDefeat = localPlayer;
            combatant.respawnPoint = feet;

            if (!localPlayer) go.AddComponent<BotBrain>();
            return go;
        }

        static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
