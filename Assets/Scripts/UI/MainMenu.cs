using ProjectFantasy.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectFantasy.UI
{
    // Main menu (uGUI, built in code): title, character editor with a live preview in the
    // diorama behind, and match search. Searching waits a few seconds for players, then fills the
    // round with bots and loads the map. The chosen look is saved for the next session.
    public class MainMenu : MonoBehaviour
    {
        public string mapScene = "Map_Fantasy_Prototype";
        public float searchSeconds = 5f;
        public CharacterLook preview;
        public MenuCharacterPreview previewMotion;

        static readonly string[] HairNames = { "Kurz", "Lang", "Zopf", "Stachelig", "Kapuze" };
        static readonly string[] HairColorNames = { "Braun", "Schwarz", "Blond", "Silber", "Rot", "Blau" };
        static readonly string[] SkinNames = { "Hell", "Mittel", "Gebräunt", "Dunkel" };
        static readonly string[] OutfitNames = { "Tunika", "Robe", "Rüstung" };
        static readonly string[] OutfitColorNames = { "Blau", "Rot", "Grün", "Violett", "Weiß", "Braun" };
        static readonly string[] AccentNames = { "Gold", "Silber", "Rot", "Violett" };
        static readonly string[] ExtraNames = { "Nichts", "Stirnband", "Hut", "Umhang" };

        public CharacterAppearance Current { get; private set; }
        public bool Searching { get; private set; }
        public float SearchElapsed => Searching ? Time.time - searchStart : 0f;

        RectTransform root;
        readonly TextMeshProUGUI[] values = new TextMeshProUGUI[7];
        TextMeshProUGUI searchText;
        GameObject searchButton, cancelButton, searchPanel;
        float searchStart;
        bool loading;

        void Start()
        {
            Current = AppearanceStore.Load();
            Build();
            Refresh();
        }

        // ---------- Actions ----------

        public void Change(int row, int delta)
        {
            if (Searching) return;
            var a = Current;
            switch (row)
            {
                case 0: a.hair = (HairStyle)Wrap((int)a.hair + delta, HairNames.Length); break;
                case 1: a.hairColor = Wrap(a.hairColor + delta, HairColorNames.Length); break;
                case 2: a.skinTone = Wrap(a.skinTone + delta, SkinNames.Length); break;
                case 3: a.outfit = (Outfit)Wrap((int)a.outfit + delta, OutfitNames.Length); break;
                case 4: a.outfitColor = Wrap(a.outfitColor + delta, OutfitColorNames.Length); break;
                case 5: a.accentColor = Wrap(a.accentColor + delta, AccentNames.Length); break;
                case 6: a.extra = (Extra)Wrap((int)a.extra + delta, ExtraNames.Length); break;
            }
            SetLook(a);
        }

        public void Randomize()
        {
            if (Searching) return;
            SetLook(CharacterAppearance.Random(new System.Random(System.Environment.TickCount)));
        }

        void SetLook(CharacterAppearance a)
        {
            Current = a.Clamped();
            AppearanceStore.Save(Current);
            if (previewMotion != null) previewMotion.ShowFront();
            Refresh();
        }

        public void StartSearch()
        {
            if (Searching) return;
            Searching = true;
            searchStart = Time.time;
            searchButton.SetActive(false);
            cancelButton.SetActive(true);
            searchPanel.SetActive(true);
        }

        public void CancelSearch()
        {
            Searching = false;
            searchButton.SetActive(true);
            cancelButton.SetActive(false);
            searchPanel.SetActive(false);
        }

        static int Wrap(int v, int n) => ((v % n) + n) % n;

        void Refresh()
        {
            var a = Current;
            values[0].text = HairNames[(int)a.hair];
            values[1].text = HairColorNames[a.hairColor];
            values[2].text = SkinNames[a.skinTone];
            values[3].text = OutfitNames[(int)a.outfit];
            values[4].text = OutfitColorNames[a.outfitColor];
            values[5].text = AccentNames[a.accentColor];
            values[6].text = ExtraNames[(int)a.extra];
            if (preview != null) preview.Apply(a);
        }

        void Update()
        {
            if (!Searching || loading) return;
            float t = Time.time - searchStart;
            int dots = 1 + (int)(t * 2f) % 3;
            if (t < searchSeconds)
                searchText.text = $"Suche Spieler{new string('.', dots)}   0:{(int)t:00}";
            else
            {
                searchText.text = "Runde gefunden! Bots füllen die freien Plätze.";
                if (t > searchSeconds + 1.2f)
                {
                    loading = true;
                    SceneManager.LoadScene(mapScene);
                }
            }
            var k = Keyboard.current;
            if (k != null && k.escapeKey.wasPressedThisFrame) CancelSearch();
        }

        // ---------- Build ----------

        void Build()
        {
            var canvasGo = new GameObject("Menu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)canvasGo.transform;

            var title = Text(root, "Title", "PROJECT FANTASY", new Vector2(0, 1), new Vector2(64, -64 - 96), new Vector2(1100, 96), 84, Palette.Accent, TextAlignmentOptions.Left);
            title.outlineWidth = 0.25f;
            Text(root, "Subtitle", "Battle Royale im Sonnenkönigreich", new Vector2(0, 1), new Vector2(70, -64 - 96 - 46), new Vector2(1000, 44), 30, Palette.Plaster, TextAlignmentOptions.Left);

            // Character editor.
            const float rowH = 62f, panelW = 560f;
            string[] labels = { "Frisur", "Haarfarbe", "Hautton", "Kleidung", "Farbe", "Akzent", "Zubehör" };
            float panelH = 90 + labels.Length * rowH + 90;
            var panel = Panel(root, "CharacterPanel", new Vector2(0, 0.5f), new Vector2(64, -panelH / 2f - 50), new Vector2(panelW, panelH));
            Text(panel, "Header", "Dein Charakter", Vector2.zero, new Vector2(28, panelH - 70), new Vector2(panelW - 56, 50), 36, Palette.Accent, TextAlignmentOptions.Left);
            for (int i = 0; i < labels.Length; i++)
            {
                float y = panelH - 90 - (i + 1) * rowH;
                Text(panel, labels[i], labels[i], Vector2.zero, new Vector2(28, y + 8), new Vector2(190, 44), 26, Palette.Haze, TextAlignmentOptions.Left);
                int row = i;
                Button(panel, "Prev" + i, "<", new Vector2(220, y + 6), new Vector2(54, 48), () => Change(row, -1));
                values[i] = Text(panel, "Value" + i, "", Vector2.zero, new Vector2(280, y + 8), new Vector2(190, 44), 26, Palette.Plaster, TextAlignmentOptions.Center);
                Button(panel, "Next" + i, ">", new Vector2(476, y + 6), new Vector2(54, 48), () => Change(row, 1));
            }
            Button(panel, "Random", "Zufällig", new Vector2(28, 24), new Vector2(panelW - 56, 56), Randomize);

            // Match search.
            searchButton = Button(root, "Search", "Runde suchen", new Vector2(-64 - 460, 64), new Vector2(460, 96), StartSearch, new Vector2(1, 0), 40, true);
            cancelButton = Button(root, "Cancel", "Abbrechen", new Vector2(-64 - 460, 64), new Vector2(460, 76), CancelSearch, new Vector2(1, 0), 32);
            cancelButton.SetActive(false);
            var sp = Panel(root, "SearchPanel", new Vector2(1, 0), new Vector2(-64 - 760, 64 + 96), new Vector2(760, 80));
            searchText = Text(sp, "Text", "", Vector2.zero, new Vector2(20, 14), new Vector2(720, 52), 30, Palette.Accent, TextAlignmentOptions.Center);
            searchPanel = sp.gameObject;
            searchPanel.SetActive(false);

            Text(root, "Controls", "WASD laufen  ·  Maus zielen  ·  Linksklick angreifen  ·  Leertaste springen  ·  Shift sprinten  ·  E aufheben  ·  1-3 Waffe  ·  R nachladen  ·  F2 Pixel-Filter",
                 new Vector2(0, 0), new Vector2(64, 20), new Vector2(1700, 36), 20, Palette.Haze, TextAlignmentOptions.Left);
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
            c.a = 0.85f;
            img.color = c;
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = Palette.Outline;
            o.effectDistance = new Vector2(4, -4);
            return rt;
        }

        TextMeshProUGUI Text(RectTransform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, Color c, TextAlignmentOptions align)
        {
            var rt = Rect(parent, name, anchor, pos, size);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = FontStyles.Bold;
            t.characterSpacing = 3f;
            t.color = c;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Truncate;
            t.outlineWidth = 0.18f;
            t.outlineColor = Palette.Outline;
            return t;
        }

        GameObject Button(RectTransform parent, string name, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick,
                          Vector2? anchor = null, float fontSize = 28, bool primary = false)
        {
            var rt = Rect(parent, name, anchor ?? Vector2.zero, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;
            var btn = rt.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            Color baseC = primary ? Palette.Accent : Color.Lerp(Palette.UiPanel, Palette.Plaster, 0.18f);
            colors.normalColor = baseC;
            colors.highlightedColor = Color.Lerp(baseC, Palette.SunLight, 0.35f);
            colors.selectedColor = Color.Lerp(baseC, Palette.SunLight, 0.25f);
            colors.pressedColor = Color.Lerp(baseC, Palette.Outline, 0.3f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = Palette.Outline;
            o.effectDistance = new Vector2(3, -3);
            Text(rt, "Label", label, Vector2.zero, Vector2.zero, size, fontSize, primary ? Palette.Outline : Palette.Plaster, TextAlignmentOptions.Center)
                .outlineWidth = primary ? 0f : 0.18f;
            return rt.gameObject;
        }
    }
}
