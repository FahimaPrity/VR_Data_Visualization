using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[ExecuteAlways]
public class UILayoutSetup : MonoBehaviour
{
    // ---- Purple / teal glass theme ----
    private static readonly Color glass =
        new Color(0.04f, 0.05f, 0.14f, 0.86f);
    private static readonly Color accent =                    // teal (labels, accent bar)
        new Color(0.35f, 1f, 0.90f, 1f);
    private static readonly Color activeBtn =                 // selected metric button (teal, 3D panel-er moto)
        new Color(0.22f, 0.85f, 0.78f, 1f);
    private static readonly Color white =
        new Color(1f, 1f, 1f, 1f);
    private static readonly Color muted =
        new Color(0.82f, 0.76f, 1f, 1f);
    private static readonly Color buttonColor =
        new Color(0.10f, 0.17f, 0.31f, 0.92f);
    private static readonly Color fieldColor =
        new Color(0.06f, 0.09f, 0.21f, 0.97f);

    private Transform canvasT;

    // ---- Slim top toolbar (canvas px, QHD 2560x1440 reference) ----
    private const float BarMargin = 36f;     // screen-er kinara theke
    private const float BarH = 132f;         // toolbar height
    private const float BarPad = 36f;        // toolbar-er bhitore left/right padding
    private const float LblY = 14f;          // toolbar-er upor theke label
    private const float CtrlY = 46f;         // toolbar-er upor theke control
    private const float CtrlH = 64f;

    private const float StepBtn = 56f;
    private const float StepVal = 80f;
    private const float StepGap = 4f;
    private const float StepW = StepBtn * 2 + StepVal + StepGap * 2;
    private const float StepSpacing = StepW + 8f;

    [Header("Edit-mode preview (Play chapar age Game view-e design dekha jay)")]
    [SerializeField] private bool showPreviewInEditor = true;
    [SerializeField] private bool autoFrameCamera = true;
    [Tooltip("Edit mode-e UI panel (Spatial Data Studio) lukiye shudhu environment dekhay. Play-te UI ager moto thake.")]
    [SerializeField] private bool hideUIInEditor = true;

    // =========================================================
    // 3D CONTROL BOARD: station-er "Train Information Display Board"-er moto
    // environment-er bhitore jhulano dark-glass board (world-space canvas).
    // Frame/glass SceneEnvironment-er Panel_Control, control gulo ekhane.
    // =========================================================
    public static UILayoutSetup Instance { get; private set; }
    public Transform Board { get; private set; }

    private const float BoardW = 1440f;
    private const float BoardH = 520f;
    private const float BoardScale = 0.025f;          // 1440 x 0.025 = 36 world unit

    private Canvas boardCanvas;
    private Canvas overlayCanvas;

    private void OnEnable()
    {
        Instance = this;
        ApplyLayout();

        if (Application.isPlaying)
        {
            // Play: UI sobsomoy dekhabe (scene save-er somoy lukano thakleo)
            if (overlayCanvas != null) overlayCanvas.enabled = true;
            if (boardCanvas != null) boardCanvas.enabled = true;
        }
        else
        {
            if (hideUIInEditor)
            {
                if (overlayCanvas != null) overlayCanvas.enabled = false;
                if (boardCanvas != null) boardCanvas.enabled = false;
            }

            if (showPreviewInEditor)
            {
                SceneEnvironment.BuildPreview();
                if (autoFrameCamera) FrameCameraForPreview();
            }
        }
    }

    private void OnDisable()
    {
        // Play dile / script reload hole preview muche jay, UI abar chalu hoy
        SceneEnvironment.DestroyPreview();

        if (overlayCanvas != null) overlayCanvas.enabled = true;
        if (boardCanvas != null) boardCanvas.enabled = true;
        if (Instance == this) Instance = null;
    }

    /// DataAPIManager Start-e call kore: board-ke environment-er Panel_Control-er upor boshay
    public void MountBoard(Transform mount, Camera cam)
    {
        if (Board == null) return;
        if (boardCanvas != null) boardCanvas.worldCamera = cam;
        if (mount == null) return;                    // styled scene nai: board nijer jayga-e thake

        Board.SetParent(mount, false);
        Board.localPosition = new Vector3(0f, 0f, -0.15f);
        Board.localRotation = Quaternion.identity;
        Board.localScale = Vector3.one * BoardScale;
    }

    public void HideBoard()
    {
        if (Board != null) Board.gameObject.SetActive(false);
    }

    private static Canvas FindOverlayCanvas()
    {
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
        return null;
    }

    private void EnsureBoard()
    {
        GameObject go = GameObject.Find("ControlBoard");
        if (go == null)
        {
            go = new GameObject("ControlBoard", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            go.transform.position = new Vector3(-30f, 28f, 14f);        // edit mode-e ei jayga-i (Play-te environment-er upor mount hoy)
            go.transform.rotation = Quaternion.Euler(0f, -18f, 0f);
            go.transform.localScale = Vector3.one * BoardScale;
        }

        boardCanvas = go.GetComponent<Canvas>();
        boardCanvas.renderMode = RenderMode.WorldSpace;
        if (Camera.main != null) boardCanvas.worldCamera = Camera.main;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(BoardW, BoardH);
        rt.pivot = new Vector2(0.5f, 0.5f);

        Board = go.transform;
    }

    // purono screen-overlay toolbar-er element gulo board-e niye ashi (reference thik thake)
    private void MigrateFromOverlay()
    {
        if (overlayCanvas == null) return;
        string[] names =
        {
            "VisionOSGlassPanel", "PanelBorder", "TopPanel", "PanelGlow", "TopGlow", "AccentBar",
            "Divider", "Divider2", "BottomDivider", "SepA", "SepB", "Title", "Subtitle",
            "Lbl_Metric", "Lbl_Category", "Lbl_Query", "Lbl_Value",
            "EmployedButton", "FullTimeButton", "MedianButton", "Dropdown", "QueryTypeDropdown",
            "NInput", "MinInput", "MaxInput", "NStepper", "MinStepper", "MaxStepper",
            "SortButton", "ViewButton", "HintBg", "Hint", "ExtraRow"
        };
        foreach (string n in names)
        {
            Transform t = overlayCanvas.transform.Find(n);
            if (t != null) t.SetParent(Board, false);
        }
    }

    // Rounded-corner glass sprite (runtime-e toiri, asset lage na)
    private static Sprite roundSprite;
    private static Sprite RoundSprite()
    {
        if (roundSprite != null) return roundSprite;

        const int n = 64;
        const int r = 20;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, r, n - r);
                float cy = Mathf.Clamp(py, r, n - r);
                float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
            }
        tex.Apply();
        roundSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                                    SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        return roundSprite;
    }

    private static void Round(Image img, float cornerDiv)
    {
        if (img == null) return;
        img.sprite = RoundSprite();
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = cornerDiv;      // boro = chhoto corner
    }

    private void RoundAll()
    {
        foreach (Image img in canvasT.GetComponentsInChildren<Image>(true))
        {
            if (img == null) continue;
            switch (img.gameObject.name)
            {
                case "VisionOSGlassPanel":
                case "PanelBorder":
                case "PanelGlow":
                case "TopPanel":
                case "HintBg":
                    Round(img, 4f);                   // board base: chhoto corner (3D frame sharp)
                    break;
                case "EmployedButton":
                case "FullTimeButton":
                case "MedianButton":
                case "SortButton":
                case "ViewButton":
                case "Dropdown":
                case "QueryTypeDropdown":
                case "Minus":
                case "Plus":
                case "Value":
                    Round(img, 1.7f);                 // control: ~12px corner
                    break;
            }
        }
    }

    [ContextMenu("Rebuild Preview")]
    public void RebuildPreview()
    {
        if (Application.isPlaying) return;
        SceneEnvironment.BuildPreview();
    }

    [ContextMenu("Frame Camera For Preview")]
    public void FrameCameraForPreview()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 p = new Vector3(0f, 4f, -36f);
        Quaternion r = Quaternion.Euler(-10f, 0f, 0f);

        // already thik jayga-e thakle kichu korar dorkar nai (scene unnecessarily dirty hobe na)
        if ((cam.transform.position - p).sqrMagnitude < 0.01f &&
            Quaternion.Angle(cam.transform.rotation, r) < 0.1f) return;

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(cam.transform, "Frame Camera For Preview");
#endif
        cam.transform.SetPositionAndRotation(p, r);
    }

    [ContextMenu("Apply VisionOS Layout")]
    public void ApplyLayout()
    {
        overlayCanvas = FindOverlayCanvas();
        EnsureBoard();
        if (Board == null) return;
        canvasT = Board;
        MigrateFromOverlay();

        const float pad = 50f;
        Color teal = new Color(0.35f, 1f, 0.90f, 0.45f);

        // 3D frame/glow SceneEnvironment-er Panel_Control-e ache; ekhane shudhu halka dark base
        CreatePanel("VisionOSGlassPanel", Vector2.zero, new Vector2(BoardW, BoardH),
            new Color(0.03f, 0.05f, 0.13f, 0.74f), true, false);
        SetActive("PanelBorder", false);
        SetActive("TopPanel", false);
        SetActive("PanelGlow", false);
        SetActive("TopGlow", false);
        SetActive("AccentBar", false);
        SetActive("Divider", false);
        SetActive("Divider2", false);
        SetActive("BottomDivider", false);
        SetActive("SepB", false);

        // ---- header (board-er title row) ----
        CreateText("Title", "VR_Data_Visualization", 58, FontStyles.Bold, white,
            new Vector2(pad, -20), new Vector2(1100, 72));
        CreateText("Subtitle", "Recent_grads Analytics", 30, FontStyles.Normal, muted,
            new Vector2(pad, -102), new Vector2(900, 40));
        CreatePanel("SepA", new Vector2(pad, -148), new Vector2(BoardW - 2 * pad, 2), teal, false, false);

        // ---- row 1: Metric | Category | Query ----
        float yLbl = -166f, yCtl = -202f;
        float xCat = 690f;
        float xQuery = xCat + 390f;

        CreateText("Lbl_Metric", "METRIC", 30, FontStyles.Bold, accent, new Vector2(pad, yLbl), new Vector2(400, 32));
        StyleButton("EmployedButton", new Vector2(pad, yCtl), new Vector2(190, 72), true);
        StyleButton("FullTimeButton", new Vector2(pad + 200, yCtl), new Vector2(190, 72), false);
        StyleButton("MedianButton",   new Vector2(pad + 400, yCtl), new Vector2(190, 72), false);

        CreateText("Lbl_Category", "CATEGORY", 30, FontStyles.Bold, accent, new Vector2(xCat, yLbl), new Vector2(400, 32));
        StyleDropdown("Dropdown", new Vector2(xCat, yCtl), new Vector2(370, 72), "All Categories");

        CreateText("Lbl_Query", "QUERY TYPE", 30, FontStyles.Bold, accent, new Vector2(xQuery, yLbl), new Vector2(400, 32));
        StyleDropdown("QueryTypeDropdown", new Vector2(xQuery, yCtl), new Vector2(310, 72), "All");

        // ---- row 2: Value stepper | View | Sort ----
        float yLbl2 = -300f, yCtl2 = -336f;
        CreateText("Lbl_Value", "VALUE", 30, FontStyles.Bold, accent, new Vector2(pad, yLbl2), new Vector2(400, 32));

        SetActive("NInput", false);
        SetActive("MinInput", false);
        SetActive("MaxInput", false);

        CreateStepper("NStepper", new Vector2(pad, yCtl2), "5");
        CreateStepper("MinStepper", new Vector2(pad, yCtl2), "20%");
        CreateStepper("MaxStepper", new Vector2(pad + StepSpacing, yCtl2), "80%");

        RemoveObject("ExtraRow");

        CreateButtonIn(canvasT, "SortButton", "Sort: Default",
            new Vector2(BoardW - pad - 320f, yCtl2), new Vector2(320, 64), 28);
        CreateButtonIn(canvasT, "ViewButton", "View: Bar",
            new Vector2(BoardW - pad - 320f - 12f - 200f, yCtl2), new Vector2(200, 64), 28);

        // ---- status line (board-er niche-r row, station board-er footer-er moto) ----
        CreatePanel("HintBg", new Vector2(pad, -430), new Vector2(BoardW - 2 * pad, 52),
            new Color(0.03f, 0.05f, 0.13f, 0.75f), false, false);
        CreateText("Hint", "Loading data...", 32, FontStyles.Normal, white,
            new Vector2(pad + 24, -436), new Vector2(BoardW - 2 * pad - 48, 44));

        SpaceText("Lbl_Metric", 7f);
        SpaceText("Lbl_Category", 7f);
        SpaceText("Lbl_Query", 7f);
        SpaceText("Lbl_Value", 7f);
        SpaceText("Title", 2f);
        SpaceText("Subtitle", 3f);

        Transform hint = canvasT.Find("Hint");
        Transform hintBg = canvasT.Find("HintBg");
        if (hint != null)
        {
            TMP_Text t = hint.GetComponent<TMP_Text>();
            if (t != null) t.overflowMode = TextOverflowModes.Ellipsis;
            if (hintBg != null && hintBg.GetSiblingIndex() > hint.GetSiblingIndex())
                hintBg.SetSiblingIndex(hint.GetSiblingIndex());
        }

        StyleAllControls();
        RoundAll();

        if (!Application.isPlaying)
        {
            SetActive("MinStepper", false);
            SetActive("MaxStepper", false);
        }
    }

    // screen-er width-e stretch kora panel (toolbar background/border/glow)
    private void CreateStretchPanel(string name, float left, float right, float topY, float height,
                                    Color color, bool first)
    {
        GameObject go = GetOrCreate(canvasT, name, typeof(RectTransform), typeof(Image));
        if (first) go.transform.SetAsFirstSibling();

        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, topY - height);
        rt.offsetMax = new Vector2(-right, topY);
    }

    // letter spacing (floating panel-er "PEAK  EMPLOYED" title-er moto)
    private void SpaceText(string name, float spacing)
    {
        Transform t = canvasT.Find(name);
        if (t == null) return;
        TMP_Text tmp = t.GetComponent<TMP_Text>();
        if (tmp != null) tmp.characterSpacing = spacing;
    }

    // dan kinara theke fixed doori-te anchor
    private void AnchorTopRight(string name, float right, float y)
    {
        RectTransform rt = canvasT.Find(name) as RectTransform;
        if (rt == null) return;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-right, y);
    }

    private void StyleAllControls()
    {
        foreach (TMP_Text t in canvasT.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t == null) continue;

            if (t.name == "Title") continue;
            if (t.name == "Subtitle") continue;
            if (t.name.StartsWith("Lbl_")) continue;
            if (t.name == "Hint") continue;

            if (t.transform.parent != null &&
                t.transform.parent.name == "Value")
            {
                t.color = white;
                t.fontSize = 32;
                continue;
            }

            if (t.transform.parent != null &&
                t.transform.parent.GetComponent<Button>() != null)
            {
                t.color = white;
                t.fontSize = 30;
            }
        }

        foreach (Image img in canvasT.GetComponentsInChildren<Image>(true))
        {
            if (img == null) continue;

            string n = img.gameObject.name;

            if (n == "Dropdown" || n == "QueryTypeDropdown")
                img.color = fieldColor;

            // Metric button-er color StyleButton() (active/inactive) handle kore,
            // tai ekhane override kora hoyni.
            if (n == "SortButton" || n == "ViewButton" ||
                n == "Minus" || n == "Plus")
                img.color = buttonColor;
        }

        foreach (TMP_Dropdown dd in
                 canvasT.GetComponentsInChildren<TMP_Dropdown>(true))
        {
            if (dd.captionText != null)
            {
                dd.captionText.color = white;
                dd.captionText.fontSize = 32;
                dd.captionText.overflowMode = TextOverflowModes.Ellipsis;
                dd.captionText.textWrappingMode = TextWrappingModes.NoWrap;
            }

            if (dd.itemText != null)
            {
                dd.itemText.color = new Color(0.08f, 0.10f, 0.15f);
                dd.itemText.fontSize = 28;
            }

            if (dd.template != null)
            {
                dd.template.sizeDelta =
                    new Vector2(dd.template.sizeDelta.x, 440);

                Image bg = dd.template.GetComponent<Image>();
                if (bg != null)
                    bg.color = new Color(0.92f, 0.93f, 1f, 1f);

                ScrollRect sr = dd.template.GetComponent<ScrollRect>();
                if (sr != null) sr.scrollSensitivity = 25f;
            }
        }

        foreach (Button b in canvasT.GetComponentsInChildren<Button>(true))
        {
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.90f, 0.82f, 1f);
            cb.pressedColor = new Color(0.72f, 0.60f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.12f;
            b.colors = cb;
        }
    }

    private void CreateStepper(string name, Vector2 pos, string startText)
    {
        GameObject g = GetOrCreate(canvasT, name, typeof(RectTransform));
        SetRect(g.GetComponent<RectTransform>(), pos,
            new Vector2(StepW, CtrlH));

        CreateButtonIn(g.transform, "Minus", "-",
            Vector2.zero, new Vector2(StepBtn, CtrlH), 34);

        CreateValueBox(g.transform, "Value", startText,
            new Vector2(StepBtn + StepGap, 0),
            new Vector2(StepVal, CtrlH));

        CreateButtonIn(g.transform, "Plus", "+",
            new Vector2(StepBtn + StepGap + StepVal + StepGap, 0),
            new Vector2(StepBtn, CtrlH), 34);
    }

    private void CreateValueBox(Transform parent, string name,
        string text, Vector2 pos, Vector2 size)
    {
        GameObject go = GetOrCreate(parent, name,
            typeof(RectTransform), typeof(Image));

        SetRect(go.GetComponent<RectTransform>(), pos, size);

        Image img = go.GetComponent<Image>();
        img.color = fieldColor;
        img.raycastTarget = false;

        Transform tt = go.transform.Find("Text");

        if (tt == null)
        {
            GameObject tgo = new GameObject("Text",
                typeof(RectTransform), typeof(TextMeshProUGUI));
            tgo.transform.SetParent(go.transform, false);
            tt = tgo.transform;
            Stretch(tgo.GetComponent<RectTransform>());
            tgo.GetComponent<TMP_Text>().text = text;
        }

        TMP_Text t = tt.GetComponent<TMP_Text>();
        t.fontSize = 28;
        t.fontStyle = FontStyles.Bold;
        t.color = white;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
    }

    private void CreateButtonIn(Transform parent, string name,
        string label, Vector2 pos, Vector2 size, float fontSize)
    {
        GameObject go = GetOrCreate(parent, name,
            typeof(RectTransform), typeof(Image), typeof(Button));

        SetRect(go.GetComponent<RectTransform>(), pos, size);

        Image img = go.GetComponent<Image>();
        img.color = buttonColor;

        Button b = go.GetComponent<Button>();
        b.targetGraphic = img;

        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.90f, 0.82f, 1f);
        cb.pressedColor = new Color(0.72f, 0.60f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.12f;
        b.colors = cb;

        Transform tt = go.transform.Find("Text");

        if (tt == null)
        {
            GameObject tgo = new GameObject("Text",
                typeof(RectTransform), typeof(TextMeshProUGUI));
            tgo.transform.SetParent(go.transform, false);
            tt = tgo.transform;
            Stretch(tgo.GetComponent<RectTransform>());
            tgo.GetComponent<TMP_Text>().text = label;
        }

        TMP_Text t = tt.GetComponent<TMP_Text>();
        t.fontSize = fontSize;
        t.fontStyle = FontStyles.Bold;
        t.color = white;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
    }

    private void CreatePanel(string name, Vector2 pos,
        Vector2 size, Color color, bool first, bool blockRaycast)
    {
        GameObject go = GetOrCreate(canvasT, name,
            typeof(RectTransform), typeof(Image));

        if (first) go.transform.SetAsFirstSibling();

        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = blockRaycast;

        SetRect(go.GetComponent<RectTransform>(), pos, size);
    }

    private void CreateText(string name, string text, float size,
        FontStyles style, Color color, Vector2 pos, Vector2 dim)
    {
        Transform existing = canvasT.Find(name);
        GameObject go;

        if (existing != null)
            go = existing.gameObject;
        else
        {
            go = new GameObject(name,
                typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(canvasT, false);
        }

        TMP_Text t = go.GetComponent<TMP_Text>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;

        SetRect(go.GetComponent<RectTransform>(), pos, dim);
    }

    private void StyleButton(string name, Vector2 pos,
        Vector2 size, bool active)
    {
        Transform tr = canvasT.Find(name);
        if (tr == null) return;

        SetRect(tr as RectTransform, pos, size);

        Image img = tr.GetComponent<Image>();
        if (img != null)
            img.color = active ? activeBtn : buttonColor;

        TMP_Text label = tr.GetComponentInChildren<TMP_Text>();
        if (label != null)
        {
            label.fontSize = 30;
            label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
            label.color = white;
            label.alignment = TextAlignmentOptions.Center;
        }
    }

    private void StyleDropdown(string name, Vector2 pos,
        Vector2 size, string previewCaption)
    {
        Transform tr = canvasT.Find(name);
        if (tr == null) return;

        SetRect(tr as RectTransform, pos, size);

        Image img = tr.GetComponent<Image>();
        if (img != null) img.color = fieldColor;

        TMP_Dropdown dd = tr.GetComponent<TMP_Dropdown>();
        if (dd == null) return;

        if (dd.captionText != null)
        {
            dd.captionText.fontSize = 32;
            dd.captionText.color = white;
            dd.captionText.alignment = TextAlignmentOptions.MidlineLeft;
        }

        if (!Application.isPlaying)
        {
            dd.options = new List<TMP_Dropdown.OptionData>
            {
                new TMP_Dropdown.OptionData(previewCaption)
            };
            dd.SetValueWithoutNotify(0);
            dd.RefreshShownValue();
        }
    }

    private static GameObject GetOrCreate(Transform parent,
        string name, params Type[] components)
    {
        Transform tr = parent.Find(name);
        if (tr != null) return tr.gameObject;

        GameObject go = new GameObject(name, components);
        go.transform.SetParent(parent, false);
        return go;
    }

    private void SetActive(string name, bool active)
    {
        Transform tr = canvasT.Find(name);
        if (tr != null && tr.gameObject.activeSelf != active)
            tr.gameObject.SetActive(active);
    }

    private void RemoveObject(string name)
    {
        Transform tr = canvasT.Find(name);
        if (tr == null) return;

        if (Application.isPlaying)
            Destroy(tr.gameObject);
        else
            DestroyImmediate(tr.gameObject);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void SetRect(RectTransform rt, Vector2 pos, Vector2 size)
    {
        if (rt == null) return;

        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}