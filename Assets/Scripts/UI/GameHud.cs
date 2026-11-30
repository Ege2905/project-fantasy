using ProjectFantasy.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectFantasy.UI
{
    // In-game HUD (uGUI), built in code on start: health and armor bars, three weapon slots,
    // ammo / mana, reload bar, pickup hint and a crosshair that follows the aim.
    public class GameHud : MonoBehaviour
    {
        public PlayerCombat player;

        RectTransform root;
        Image healthFill, armorFill, manaFill, reloadFill, crosshair;
        TextMeshProUGUI healthText, armorText, ammoText, hintText, reloadText;
        GameObject manaGroup, reloadGroup, hintGroup;
        readonly Image[] slotFrames = new Image[PlayerCombat.SlotCount];
        readonly Image[] slotIcons = new Image[PlayerCombat.SlotCount];
        readonly TextMeshProUGUI[] slotNames = new TextMeshProUGUI[PlayerCombat.SlotCount];
        Health health;

        void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerCombat>();
            if (player != null) health = player.GetComponent<Health>();
            Build();
        }

        // ---------- Build ----------

        void Build()
        {
            var canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)canvasGo.transform;

            // Bottom-left: armor above health.
            var vitals = Panel(root, "Vitals", new Vector2(0, 0), new Vector2(32, 32), new Vector2(420, 96));
            armorFill = Bar(vitals, "Armor", new Vector2(14, 58), new Vector2(392, 22), Palette.Steel, out armorText);
            armorText.color = Palette.Outline; // dark on the light steel bar
            armorText.outlineWidth = 0f;
            healthFill = Bar(vitals, "Health", new Vector2(14, 14), new Vector2(392, 36), Palette.Life, out healthText);

            // Bottom-center: weapon slots.
            const float slotW = 220, slotH = 86, gap = 12;
            float total = PlayerCombat.SlotCount * slotW + (PlayerCombat.SlotCount - 1) * gap;
            var slotsRoot = Rect(root, "Slots", new Vector2(0.5f, 0), new Vector2(-total / 2f, 32), new Vector2(total, slotH));
            for (int i = 0; i < PlayerCombat.SlotCount; i++)
            {
                var frame = Panel(slotsRoot, "Slot_" + (i + 1), Vector2.zero, new Vector2(i * (slotW + gap), 0), new Vector2(slotW, slotH));
                slotFrames[i] = frame.GetComponent<Image>();
                slotIcons[i] = Img(frame, "Icon", new Vector2(12, 14), new Vector2(14, slotH - 28), Palette.Accent);
                Text(frame, "Key", (i + 1).ToString(), new Vector2(slotW - 30, slotH - 30), new Vector2(24, 24), 20, Palette.Haze, TextAlignmentOptions.Center);
                slotNames[i] = Text(frame, "Name", "-", new Vector2(36, 10), new Vector2(slotW - 66, slotH - 20), 22, Palette.Plaster, TextAlignmentOptions.Left);
            }

            // Bottom-right: ammo, mana.
            var ammo = Panel(root, "Ammo", new Vector2(1, 0), new Vector2(-32 - 340, 32), new Vector2(340, 96));
            ammoText = Text(ammo, "AmmoText", "", new Vector2(16, 44), new Vector2(308, 44), 30, Palette.Plaster, TextAlignmentOptions.Right);
            manaGroup = Rect(ammo, "ManaGroup", Vector2.zero, new Vector2(16, 14), new Vector2(308, 24)).gameObject;
            manaFill = Bar((RectTransform)manaGroup.transform, "Mana", Vector2.zero, new Vector2(308, 24), Palette.Magic, out _);

            // Center: reload bar and pickup hint.
            reloadGroup = Rect(root, "Reload", new Vector2(0.5f, 0.5f), new Vector2(-110, -120), new Vector2(220, 46)).gameObject;
            reloadText = Text((RectTransform)reloadGroup.transform, "Label", "Lädt nach", new Vector2(0, 18), new Vector2(220, 28), 22, Palette.Plaster, TextAlignmentOptions.Center);
            reloadFill = Bar((RectTransform)reloadGroup.transform, "Bar", Vector2.zero, new Vector2(220, 14), Palette.Accent, out _);

            hintGroup = Panel(root, "Hint", new Vector2(0.5f, 0), new Vector2(-230, 140), new Vector2(460, 52)).gameObject;
            hintText = Text((RectTransform)hintGroup.transform, "Text", "", new Vector2(12, 6), new Vector2(436, 40), 26, Palette.Accent, TextAlignmentOptions.Center);

            // Crosshair: a small ring of four ticks, follows the aim point on screen.
            var ch = Rect(root, "Crosshair", Vector2.zero, Vector2.zero, new Vector2(36, 36));
            crosshair = ch.gameObject.AddComponent<Image>();
            crosshair.color = Color.clear;
            crosshair.raycastTarget = false;
            Img(ch, "T", new Vector2(16, 24), new Vector2(4, 12), Palette.Plaster);
            Img(ch, "B", new Vector2(16, 0), new Vector2(4, 12), Palette.Plaster);
            Img(ch, "L", new Vector2(0, 16), new Vector2(12, 4), Palette.Plaster);
            Img(ch, "R", new Vector2(24, 16), new Vector2(12, 4), Palette.Plaster);
        }

        RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        RectTransform Panel(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = Rect(parent, name, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            var c = Palette.UiPanel;
            c.a = 0.82f;
            img.color = c;
            img.raycastTarget = false;
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.Outline;
            outline.effectDistance = new Vector2(3, -3);
            return rt;
        }

        Image Img(RectTransform parent, string name, Vector2 pos, Vector2 size, Color c)
        {
            var rt = Rect(parent, name, Vector2.zero, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        Image Bar(RectTransform parent, string name, Vector2 pos, Vector2 size, Color c, out TextMeshProUGUI label)
        {
            var back = Img(parent, name + "Back", pos, size, Palette.Outline);
            var fill = Img((RectTransform)back.transform, name + "Fill", new Vector2(2, 2), size - new Vector2(4, 4), c);
            fill.rectTransform.pivot = Vector2.zero;
            label = Text((RectTransform)back.transform, name + "Text", "", new Vector2(8, 0), new Vector2(size.x - 16, size.y), Mathf.Clamp(size.y * 0.7f, 14, 26), Palette.Plaster, TextAlignmentOptions.Left);
            return fill;
        }

        TextMeshProUGUI Text(RectTransform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize, Color c, TextAlignmentOptions align)
        {
            var rt = Rect(parent, name, Vector2.zero, pos, size);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = FontStyles.Bold;
            t.characterSpacing = 3f;
            t.color = c;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Truncate; // the default font has no ellipsis glyph
            t.outlineWidth = 0.18f;
            t.outlineColor = Palette.Outline;
            return t;
        }

        // ---------- Update ----------

        void LateUpdate()
        {
            if (player == null || root == null) return;

            if (health != null)
            {
                SetFill(healthFill, health.Current / health.maxHealth);
                // Both numbers on the big bar: the thin armor bar is too short to hold readable text.
                healthText.text = Mathf.CeilToInt(health.Current) +
                                  (health.Armor > 0f ? "     Rüstung " + Mathf.CeilToInt(health.Armor) : "");
                SetFill(armorFill, health.Armor / health.maxArmor);
                armorText.text = "";
            }

            for (int i = 0; i < PlayerCombat.SlotCount; i++)
            {
                var w = player.slots[i];
                bool sel = i == player.selected;
                slotNames[i].text = w != null ? w.displayName : "leer";
                slotNames[i].color = w != null ? Palette.Plaster : Palette.CastleStoneDark;
                slotIcons[i].color = w != null ? w.color : Palette.Outline;
                var c = sel ? Palette.Accent : Palette.UiPanel;
                c.a = sel ? 0.95f : 0.82f;
                slotFrames[i].color = sel ? Color.Lerp(Palette.UiPanel, Palette.Accent, 0.35f) : c;
                slotFrames[i].rectTransform.localScale = Vector3.one * (sel ? 1.06f : 1f);
            }

            var cur = player.Current;
            manaGroup.SetActive(cur != null && cur.ammo == AmmoType.Mana);
            SetFill(manaFill, player.mana / player.maxMana);
            ammoText.text = AmmoLine(cur);

            reloadGroup.SetActive(player.IsReloading);
            if (player.IsReloading) SetFill(reloadFill, player.ReloadProgress);

            var p = player.NearestWeaponPickup;
            hintGroup.SetActive(p != null);
            if (p != null)
            {
                bool full = System.Array.IndexOf(player.slots, null) < 0;
                hintText.text = (Gamepad.current != null ? "B" : "E") + "  –  " + p.Label + (full ? " tauschen" : " aufheben");
            }

            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 screen = cam.WorldToScreenPoint(player.AimPoint);
                float scale = root.localScale.x > 0f ? root.localScale.x : 1f;
                crosshair.rectTransform.anchoredPosition = new Vector2(screen.x, screen.y) / scale - new Vector2(18, 18);
            }
        }

        string AmmoLine(WeaponData w)
        {
            if (w == null) return "";
            switch (w.ammo)
            {
                case AmmoType.Arrows: return "Pfeile  " + player.arrows;
                case AmmoType.Bullets: return "Kugel  " + player.Loaded(player.selected) + " / " + player.bullets;
                case AmmoType.Mana: return "Mana  " + Mathf.FloorToInt(player.mana);
                default: return w.displayName;
            }
        }

        static void SetFill(Image fill, float t)
        {
            var parent = (RectTransform)fill.rectTransform.parent;
            float full = parent.rect.width - 4f;
            fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, full * Mathf.Clamp01(t)), fill.rectTransform.sizeDelta.y);
        }
    }
}
