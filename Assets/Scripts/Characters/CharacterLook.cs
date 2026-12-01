using UnityEngine;

namespace ProjectFantasy.Characters
{
    // Gives a fighter its own sprite sheet built from a CharacterAppearance.
    // The local player can take the look saved in the main menu.
    public class CharacterLook : MonoBehaviour
    {
        public CharacterAppearance appearance = CharacterAppearance.Default;
        [Tooltip("Use the appearance the player chose in the menu (local player).")]
        public bool useSavedAppearance;
        [Tooltip("Material the sheet is put on (alpha-clipped, lit).")]
        public Material template;
        public Renderer target;

        Texture2D sheet;
        Material instance;

        void Start()
        {
            if (useSavedAppearance) appearance = AppearanceStore.Load();
            Apply(appearance);
        }

        public void Apply(CharacterAppearance a)
        {
            appearance = a.Clamped();
            if (target == null) return;
            if (sheet != null) Destroy(sheet);
            sheet = CharacterSpriteBuilder.Build(appearance);
            if (instance == null)
            {
                instance = new Material(template != null ? template : target.sharedMaterial) { name = "CharacterLook" };
                target.sharedMaterial = instance;
            }
            instance.SetTexture("_BaseMap", sheet);
        }

        void OnDestroy()
        {
            if (sheet != null) Destroy(sheet);
            if (instance != null) Destroy(instance);
        }
    }
}
