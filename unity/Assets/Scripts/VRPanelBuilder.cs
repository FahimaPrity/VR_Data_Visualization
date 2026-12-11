using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// VR (Quest 2) control panel. Shudhu DataAPIManager.vrMode ON hole kaj kore.
/// Control: Metric, Category < >, Query Type < >, N - +, Min/Max % - +, Sort < >.
/// </summary>
public class VRPanelBuilder : MonoBehaviour
{
    [Header("Refs (khali rakhle nijei khuje nei)")]
    [SerializeField] private DataAPIManager manager;
    [SerializeField] private Transform head;

    [Header("Placement")]
    [SerializeField] private float distance = 0.3f;
    [SerializeField] private float sideOffset = -1.6f;      // ekdom baam pashe (~80 degree), chart ar mini panel-er sathe overlap kore na
    [SerializeField] private float heightBelowHead = 0.35f;
    [SerializeField] private float panelScale = 0.0011f;

    private const float W = 1000f, H = 950f;

    // ---- Purple / teal glass theme ----
    private static readonly Color BgColor    = new Color(0.04f, 0.05f, 0.14f, 0.94f);
    private static readonly Color LabelColor = new Color(0.45f, 1.00f, 0.88f, 1f);
    private static readonly Color ActiveBtn  = new Color(0.22f, 0.85f, 0.78f, 1f);
    private static readonly Color IdleBtn    = new Color(0.10f, 0.17f, 0.31f, 1f);
    private static readonly Color IdleText   = new Color(0.90f, 0.94f, 1.00f, 1f);
    private static readonly Color ValueBg    = new Color(0.06f, 0.09f, 0.21f, 1f);
    private static readonly Color BorderCol  = new Color(0.35f, 1.00f, 0.90f, 0.9f);
    private static readonly Color AccentCol  = new Color(0.20f, 1.00f, 0.82f, 1f);
    // Calm mode: border/accent dhusor-halka (neon na)
    private static Color BorderColor { get { return SceneEnvironment.Calm ? new Color(0.55f, 0.68f, 0.72f, 0.55f) : BorderCol; } }
    private static Color AccentColor { get { return SceneEnvironment.Calm ? new Color(0.50f, 0.72f, 0.74f, 0.80f) : AccentCol; } }

    private RectTransform panelRT;
    public RectTransform PanelRect { get { return panelRT; } }   // controller ray interaction-er jonno
    private Image empImg, ftImg, medImg;
    private TextMeshProUGUI categoryText, queryText, nText, minText, maxText, sortText, viewText;
    private RectTransform nRow, minRow, maxRow, sortRow, viewRow;

    private void Start()
    {
        if (manager == null) manager = FindFirstObjectByType<DataAPIManager>();
        if (manager == null || !manager.VRMode) { enabled = false; return; }
        if (head == null && Camera.main != null) head = Camera.main.transform;

        Build();
        Place();
        StartCoroutine(PlaceWhenTracked());

        manager.OnStateChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (manager == null) return;
        manager.OnStateChanged -= Refresh;
    }

    private IEnumerator PlaceWhenTracked()
    {
        yield return new WaitForSeconds(1f);
        Place();
    }

    [ContextMenu("Recenter")]
    public void Recenter() { Place(); }

    private void Place()
    {
        Vector3 basePos = head != null ? head.position : new Vector3(0f, 1.5f, 0f);
        Vector3 fwd = head != null ? head.forward : Vector3.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd);

        Vector3 pos = basePos + fwd * distance + right * sideOffset;
        pos.y = basePos.y - heightBelowHead;
        transform.position = pos;

        Vector3 dir = pos - basePos;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) dir = fwd;
        transform.rotation = Quaternion.LookRotation(dir.normalized);
    }

    // =========================================================
    // BUILD
    // =========================================================
    private void Build()
    {
        GameObject cgo = new GameObject("VRPanelCanvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);

        Canvas canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        cgo.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;

        panelRT = cgo.GetComponent<RectTransform>();
        panelRT.sizeDelta = new Vector2(W, H);
        panelRT.localScale = Vector3.one * panelScale;

        Type tracked = Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
        if (tracked != null) cgo.AddComponent(tracked);
        else Debug.Log("VRPanelBuilder: XR Interaction Toolkit paini, tai TrackedDeviceGraphicRaycaster add hoyni.");

        RectTransform bg = NewRect("Background", panelRT, Vector2.zero, new Vector2(W, H));
        Image bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.color = BgColor;
        bgImg.raycastTarget = true;

        // neon border + accent bar (glass look)
        NewBar(panelRT, "BorderTop",    new Vector2(0, 0),     new Vector2(W, 5), BorderColor);
        NewBar(panelRT, "BorderBottom", new Vector2(0, H - 5), new Vector2(W, 5), BorderColor);
        NewBar(panelRT, "BorderLeft",   new Vector2(0, 0),     new Vector2(5, H), BorderColor);
        NewBar(panelRT, "BorderRight",  new Vector2(W - 5, 0), new Vector2(5, H), BorderColor);
        NewBar(panelRT, "AccentBar",    new Vector2(0, 0),     new Vector2(10, H), AccentColor);

        NewText(panelRT, "Title", "VR_Data_Visualization", 54, FontStyles.Bold, Color.white,
                new Vector2(40, 20), new Vector2(920, 70), TextAlignmentOptions.MidlineLeft);

        NewButton(panelRT, "Employed",  "Employed",  new Vector2(40, 110),  new Vector2(290, 90), 38, manager.SelectEmployed, out empImg);
        NewButton(panelRT, "FullTime",  "Full-time", new Vector2(355, 110), new Vector2(290, 90), 38, manager.SelectFullTime, out ftImg);
        NewButton(panelRT, "Median",    "Median",    new Vector2(670, 110), new Vector2(290, 90), 38, manager.SelectMedian,   out medImg);

        NewStepperRow("CategoryRow", "CATEGORY",   220, "<", ">", () => manager.CycleCategory(-1),  () => manager.CycleCategory(1),  out categoryText);
        NewStepperRow("QueryRow",    "QUERY TYPE", 328, "<", ">", () => manager.CycleQueryType(-1), () => manager.CycleQueryType(1), out queryText);

        nRow   = NewStepperRow("NRow",   "N",     436, "-", "+", () => manager.ChangeN(-1),   () => manager.ChangeN(1),   out nText);
        minRow = NewStepperRow("MinRow", "MIN %", 436, "-", "+", () => manager.ChangeMin(-5), () => manager.ChangeMin(5), out minText);
        maxRow = NewStepperRow("MaxRow", "MAX %", 544, "-", "+", () => manager.ChangeMax(-5), () => manager.ChangeMax(5), out maxText);

        sortRow = NewStepperRow("SortRow", "SORT", 436, "<", ">", () => manager.CycleSort(-1), () => manager.CycleSort(1), out sortText);
        viewRow = NewStepperRow("ViewRow", "VIEW", 544, "<", ">", () => manager.CycleView(-1), () => manager.CycleView(1), out viewText);
    }

    // =========================================================
    // REFRESH
    // =========================================================
    private void Refresh()
    {
        if (manager == null || panelRT == null) return;

        StyleMetric(empImg, manager.activeMetric == "Employed");
        StyleMetric(ftImg,  manager.activeMetric == "Full_time");
        StyleMetric(medImg, manager.activeMetric == "Median");

        categoryText.text = manager.CategoryName;
        queryText.text    = manager.QueryTypeName;
        nText.text        = manager.TopN.ToString();
        minText.text      = manager.MinPct + "%";
        maxText.text      = manager.MaxPct + "%";
        sortText.text     = manager.SortName;

        int q = manager.QueryTypeIndex;            // 0 All, 1 Top, 2 Bottom, 3 Range, 4 Above, 5 Below
        bool showN   = (q == 1 || q == 2);
        bool showMin = (q == 3 || q == 4);
        bool showMax = (q == 3 || q == 5);

        nRow.gameObject.SetActive(showN);
        minRow.gameObject.SetActive(showMin);
        maxRow.gameObject.SetActive(showMax);

        int slot = 0;
        if (showN)   { SetY(nRow,   436f + slot * 108f); slot++; }
        if (showMin) { SetY(minRow, 436f + slot * 108f); slot++; }
        if (showMax) { SetY(maxRow, 436f + slot * 108f); slot++; }
        SetY(sortRow, 436f + slot * 108f);
        SetY(viewRow, 436f + (slot + 1) * 108f);
        viewText.text = manager.ViewName;
    }

    private static void StyleMetric(Image img, bool active)
    {
        if (img == null) return;
        img.color = active ? ActiveBtn : IdleBtn;
        TMP_Text t = img.GetComponentInChildren<TMP_Text>();
        if (t != null) t.color = active ? new Color(0.03f, 0.07f, 0.13f) : IdleText;
    }

    private static void SetY(RectTransform rt, float y)
    {
        rt.anchoredPosition = new Vector2(0f, -y);
    }

    // =========================================================
    // UI HELPERS
    // =========================================================
    private static RectTransform NewRect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(pos.x, -pos.y);
        rt.sizeDelta = size;
        return rt;
    }

    private static void NewBar(Transform parent, string name, Vector2 pos, Vector2 size, Color col)
    {
        RectTransform rt = NewRect(name, parent, pos, size);
        Image im = rt.gameObject.AddComponent<Image>();
        im.color = col;
        im.raycastTarget = false;
    }

    private static TextMeshProUGUI NewText(Transform parent, string name, string text, float size, FontStyles style,
                                           Color color, Vector2 pos, Vector2 dim, TextAlignmentOptions align)
    {
        RectTransform rt = NewRect(name, parent, pos, dim);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private static Button NewButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
                                    float fontSize, UnityAction onClick, out Image img)
    {
        RectTransform rt = NewRect(name, parent, pos, size);
        img = rt.gameObject.AddComponent<Image>();
        img.color = IdleBtn;

        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.normalColor      = Color.white;
        cb.highlightedColor = new Color(0.90f, 0.82f, 1f);
        cb.pressedColor     = new Color(0.72f, 0.60f, 1f);
        cb.selectedColor    = Color.white;
        b.colors = cb;
        b.onClick.AddListener(onClick);

        NewText(rt, "Text", label, fontSize, FontStyles.Bold, IdleText, Vector2.zero, size, TextAlignmentOptions.Center);
        return b;
    }

    // [label]  [<]  [ value ]  [>]
    private RectTransform NewStepperRow(string name, string label, float y, string leftLabel, string rightLabel,
                                        UnityAction onLeft, UnityAction onRight, out TextMeshProUGUI valueText)
    {
        RectTransform row = NewRect(name, panelRT, new Vector2(0f, y), new Vector2(W, 90f));
        NewText(row, "Label", label, 30, FontStyles.Bold, LabelColor,
                new Vector2(40, 0), new Vector2(230, 90), TextAlignmentOptions.MidlineLeft);

        Image dummy;
        NewButton(row, "Left", leftLabel, new Vector2(275, 0), new Vector2(90, 90), 48, onLeft, out dummy);

        RectTransform vbg = NewRect("ValueBg", row, new Vector2(375, 0), new Vector2(460, 90));
        Image vi = vbg.gameObject.AddComponent<Image>();
        vi.color = ValueBg;
        vi.raycastTarget = false;

        valueText = NewText(row, "Value", "", 36, FontStyles.Bold, Color.white,
                            new Vector2(385, 0), new Vector2(440, 90), TextAlignmentOptions.Center);
        valueText.enableAutoSizing = true;
        valueText.fontSizeMin = 20;
        valueText.fontSizeMax = 36;

        NewButton(row, "Right", rightLabel, new Vector2(845, 0), new Vector2(90, 90), 48, onRight, out dummy);
        return row;
    }
}

// =============================================================
// SceneEnvironment  (plain static class - alada file lagbe na)
// Glass room + night skyline + neon platform + floating panels
// + glowing orb + lights + bloom.  DataAPIManager eta call kore.
//
// CALM MODE (SceneEnvironment.Calm = true): shanto, simple background.
// Room / skyline / particle / bloom / floating / neon pulse shob bondho,
// shudhu soft floor + platform + legend + control board thake.
// =============================================================
public static class SceneEnvironment
{
    public static Transform Root { get; private set; }
    public static Transform Orb  { get; private set; }

    /// Calm mode: kom busy, dizziness kom, easy to read. DataAPIManager.calmMode theke Build()-er age set hoy.
    public static bool Calm;
    /// Floating chart mode: chart floor-e na, baatase vashe. Tai floor platform / pie disc lukano.
    public static bool Floating;
    // Calm background (camera + fog ek-i color, tai floor dhire dhire mishe jay)
    private static readonly Color CalmBg = new Color(0.10f, 0.12f, 0.16f);

    public static readonly Color Purple = new Color(0.62f, 0.32f, 1.00f);
    public static readonly Color Teal   = new Color(0.20f, 1.00f, 0.82f);
    public static readonly Color Lavender = new Color(0.78f, 0.74f, 1.00f);

    public const float RoomHalf   = 70f;
    public const float RoomHeight = 38f;

    private const float PW = 16f, PH = 12f;      // floating panel size
    private const float PlatformDepth = 7f;

    private static float S = 1f;                 // overall scale (VR e choto)
    private static Transform platform;
    private static Transform platformGroup;        // platform + ring + pie disc ek group-e, jate chart-er sathe ghurte pare
    private static readonly Transform[] ringA = new Transform[4];
    private static readonly Transform[] ringB = new Transform[4];
    private static Transform panelL, panelR;
    private static TextMeshPro lTitle, rLabel, rValue, rName;
    private static Transform[] miniBars;

    // floating legend (Pic 3 -> Pic 4/5 style) + pie platform + floating bob
    private const float LW = 34f, LH = 15.5f;
    private static Transform panelLegend;
    private static TextMeshPro legendTitle, legendL, legendR;

    // 3D control board (station "Train Information Display Board"): UILayoutSetup-er world-space canvas ekhane boshe
    private const float CW = 36f, CH = 13f;
    private static Transform panelControl;
    private static Vector3 baseControl;
    public static Transform ControlMount { get { return panelControl; } }
    private static Transform pieDisc, pieRingA, pieRingB;
    private static Transform miniPieRoot;          // baam-er panel-er mini pie (pie view-te)
    private static Material miniPieMat;
    private static bool pieMode;
    private static Vector3 baseL, baseR, baseLegend;

    private static Material matDark, matGlass, matNeonTeal, matNeonPurple;
    private static Material matPool;          // soft glow (bar-er niche + particle)
    private static Texture2D glowTex;

    private const string RuntimeName = "StyledEnvironment";
    private const string PreviewName = "StyledEnvironment_Preview";   // edit-mode preview (save hoy na)
    private static VolumeProfile previewProfile;
    private static GameObject hiddenFloor;       // preview-er somoy lukano "StudioFloor"
    private static bool vrLook;                  // Quest Look: kom draw call, bloom/glass/point light nai, uchu contrast color
    private static bool previewMat;               // preview-e reflection/specular off (default sky-er reflection-e floor fika dekhay)

    // ---------------------------------------------------------
    public static void Build(Vector3 position, float scale, bool questLook = false)
    {
        LastError = null;
        try { PurgePreview(); }                           // edit-mode preview thakle muche dao
        catch (Exception e) { Debug.LogWarning("[SceneEnvironment] preview purge: " + e.Message); }
        if (Root != null && Root.name == RuntimeName) return;
        BuildCore(position, scale, false, questLook);
    }

    /// Edit mode-e (Play chapar age) Game/Scene view-e design dekhar jonno. Scene-e save hoy na.
    public static void BuildPreview()
    {
        if (Application.isPlaying) return;
        PurgePreview();
        // Preview-o DataAPIManager-er Calm Mode setting follow kore
        DataAPIManager mgr = UnityEngine.Object.FindFirstObjectByType<DataAPIManager>();
        Calm = mgr != null && mgr.CalmMode;
        BuildCore(Vector3.zero, 1f, true);
    }

    /// Edit mode-e preview thakle (Calm Mode toggle korle) abar banay
    public static void RefreshPreviewIfAny()
    {
        if (Application.isPlaying) return;
        foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
            if (g != null && g.name == PreviewName && g.transform.parent == null) { BuildPreview(); return; }
    }

    private static void BuildCore(Vector3 position, float scale, bool preview, bool questLook = false)
    {
        S = scale;
        pieMode = false;
        previewMat = preview;
        vrLook = questLook && !preview;
        GameObject go = new GameObject(preview ? PreviewName : RuntimeName);
        Root = go.transform;
        Root.position = position;
        Root.localScale = Vector3.one * scale;

        // purono version-er "StudioFloor" scene-e thakle bright floor hoye notun dark floor dheke dey.
        // Shudhu Play-er somoy lukay, scene file-e kono change hoy na.
        if (!preview)
        {
            GameObject oldFloor = GameObject.Find("StudioFloor");
            if (oldFloor != null) oldFloor.SetActive(false);

            RenderSettings.ambientMode = AmbientMode.Flat;
            // Quest LCD-te pure black "dhoshor" dekhay, tai ambient ektu uchu. Calm: shada-neutral shanto alo
            RenderSettings.ambientLight = Calm
                ? new Color(0.52f, 0.55f, 0.62f)
                : (vrLook ? new Color(0.30f, 0.22f, 0.52f) : new Color(0.16f, 0.09f, 0.30f));
        }
        else
        {
            // Edit mode: purono "StudioFloor" (fika bright floor) shamoyik lukao, preview shesh hole abar ferot dao
            GameObject f = GameObject.Find("StudioFloor");
            if (f != null && f.activeSelf)
            {
                f.SetActive(false);
                hiddenFloor = f;
            }
        }
        // default skybox-er reflection-e floor shada-nil dekhato, tai off
        if (!preview)
        {
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.2f;
            if (Calm)
            {
                // Calm: dur-er floor dhire dhire background-e mishe jay (kono kora "horizon line" nai)
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = CalmBg;
                RenderSettings.fogStartDistance = 150f * S;   // legend/panel kokhono fog-e jhapsha hobe na
                RenderSettings.fogEndDistance = 520f * S;
            }
            DynamicGI.UpdateEnvironment();
        }

        Stage("Materials", () =>
        {
            matDark       = vrLook
                ? MakeLit(new Color(0.08f, 0.06f, 0.20f), new Color(0.08f, 0.05f, 0.18f), 0.2f, 0f)   // kalo na, deep indigo
                : MakeLit(new Color(0.05f, 0.035f, 0.12f), new Color(0.045f, 0.027f, 0.10f), 0.8f, 0f);
            // Calm: panel prai opaque (lekha spasto porar jonno), nahole halka transparent glass
            matGlass      = Calm
                ? MakeGlass(new Color(0.07f, 0.09f, 0.14f, 0.90f))
                : MakeGlass(new Color(0.45f, 0.30f, 0.90f, 0.14f));
            // Calm: glass panel shobsomoy lekhar PICHONE ankhe (render queue kom), nahole kono angle-e lekha dhunsor hoye jay
            if (Calm) matGlass.renderQueue = (int)RenderQueue.Transparent - 100;
            if (Calm)
            {
                // Calm: panel frame / ring gulo dhusor-halka (chokhe lage na, kono glow nai)
                Color softTeal   = new Color(0.45f, 0.62f, 0.64f);
                Color softPurple = new Color(0.50f, 0.46f, 0.66f);
                matNeonTeal   = MakeLit(softTeal,   softTeal * 0.25f,   0.3f);
                matNeonPurple = MakeLit(softPurple, softPurple * 0.25f, 0.3f);
            }
            else
            {
                float neonK   = vrLook ? 2.0f : 3.0f;       // Quest: bloom nai tai kom HDR
                matNeonTeal   = MakeLit(Teal,   Teal * neonK,   0.5f);
                matNeonPurple = MakeLit(Purple, Purple * neonK, 0.5f);
            }
        });

        // Protita stage alada: ekta fail korleo baki-gulo toiri hoy (error Console-e stage-er naam shoho dekhay)
        if (!preview) Stage("DimDirectionalLight", DimDirectionalLight);
        if (!Calm || preview) Stage("BuildSkyBox", BuildSkyBox);   // Calm runtime-e camera solid color; preview-e sky dorkar
        if (!Calm) Stage("BuildRoom", vrLook ? (Action)BuildRoomVR : BuildRoom);
        if (!Calm) Stage("BuildSkyline", vrLook ? (Action)BuildSkylineVR : BuildSkyline);
        Stage("BuildPlatform", BuildPlatform);
        if (Calm) Stage("BuildCalmFloor", BuildCalmFloor);
        else Stage("BuildFloorGrid", vrLook ? (Action)BuildFloorGridVR : BuildFloorGrid);
        Stage("BuildPanels", BuildPanels);
        // Orb (upore-er gol glowing jinish) shoriye deya hoyeche. Abar chaile nicher line-er // tule dao:
        // Stage("BuildOrb", BuildOrb);
        if (!Calm) Stage("BuildParticles", BuildParticles);
        if (!vrLook && !Calm) Stage("BuildLights", BuildLights);     // Quest/Calm: real-time point light nai, emissive + ambient
        Stage("FitPlatform", () => FitPlatform(12f));

        if (preview)
        {
            Stage("BuildPreviewStage", BuildPreviewStage);     // edit mode: shudhu environment
            Stage("BuildPreviewVolume", BuildPreviewVolume);   // bloom, scene-er Volume-e hat na diye
            Stage("HideInEditor", HideInEditor);               // scene file-e save hobe na
        }
        else
        {
            Stage("SetupCameraAndPostFx", SetupCameraAndPostFx);
        }
    }

    /// Kono stage fail korle shudhu seta skip hoy; Console-e stage + stack dekhay
    public static string LastError { get; private set; }

    private static void Stage(string name, Action step)
    {
        try { step(); }
        catch (Exception e)
        {
            Debug.LogError("[SceneEnvironment] stage '" + name + "' failed: " + e);
            LastError = (LastError == null ? "" : LastError + ", ") + name;
        }
    }

    // ---------------------------------------------------------
    // Chart room-er char dike ghorle platform-o chart-er sathe jay (Root-er local offset)
    public static void MovePlatform(Vector3 rootLocalOffset)
    {
        if (platformGroup != null) platformGroup.localPosition = rootLocalOffset;
    }

    // Platform bar-er sonkhyar sathe size hoy
    // ---------------------------------------------------------
    public static void FitPlatform(float width)
    {
        if (Root == null || platform == null) return;
        width = Mathf.Max(width, 12f);
        float d = PlatformDepth;

        platform.localScale = new Vector3(width, 0.3f, d);
        platform.localPosition = new Vector3(0f, -0.15f, 0f);

        PlaceRing(ringA, width, d, 0.03f, 0.14f);
        PlaceRing(ringB, width + 3f, d + 3f, -0.28f, 0.10f);

        float px = vrLook ? width * 0.5f + 24f : Mathf.Min(width * 0.5f + 14f, 33f);   // VR: chart-er bahire
        float boost  = vrLook ? 1.25f : 1f;          // Quest: text boro, nahole headset-e porte kosto
        float lboost = (vrLook ? 1.10f : 1f) * (Calm ? 1.12f : 1f);   // Calm: legend ektu boro, porte shohoj
        float ps = (pieMode ? 0.98f : 1.2f) * boost; // pie view-te panel ektu chhoto (jayga kom)
        float py = vrLook ? (pieMode ? 11f : 14.5f) : (pieMode ? 8f : 11.5f);   // bar view: ektu uchute (Peak naam bar-er pill-er upore)
        baseL = new Vector3(-px, py, 8f);
        baseR = new Vector3(px, py, 8f);
        panelL.localPosition = baseL;
        panelL.localRotation = Quaternion.Euler(0f, -28f, 0f);
        panelL.localScale = Vector3.one * ps;
        panelR.localPosition = baseR;
        panelR.localRotation = Quaternion.Euler(0f, 28f, 0f);
        panelR.localScale = Vector3.one * ps;

        // floating legend
        if (vrLook)
        {
            // VR: chart-er thik pichone, majhkhane (naam gulo bar-e na, ekhane)
            baseLegend = new Vector3(0f, 23f, 16f);
            panelLegend.localRotation = Quaternion.identity;
            panelLegend.localScale = Vector3.one * (Calm ? 1.12f : 1.0f);
        }
        else if (pieMode)
        {
            // pie-r pichone, majhkhane (duipashe mini pie ar Peak panel thakay legend-er sathe lage na)
            baseLegend = Floating ? new Vector3(21f, 12f, 8f) : new Vector3(2f, 11f, 14f);   // floating pie: legend dan pashe
            panelLegend.localRotation = Quaternion.identity;
            panelLegend.localScale = Vector3.one * 0.70f * lboost;
        }
        else
        {
            // bar view: screen-er upor-dan (UI panel-er pashe)
            baseLegend = new Vector3(Mathf.Max(width * 0.5f + 3f, 29f), vrLook ? 29f : 28f, 14f);
            panelLegend.localRotation = Quaternion.Euler(0f, 18f, 0f);
            panelLegend.localScale = Vector3.one * 0.95f * lboost;     // 34 wide x 0.95 = screen-e puro dhoke
        }
        panelLegend.localPosition = baseLegend;

        // control board: legend-er mirror (upor-baam). Pie view-te chhoto + ektu niche
        if (pieMode)
        {
            baseControl = new Vector3(-24f, 21.5f, 18f);
            panelControl.localScale = Vector3.one * 0.74f;
        }
        else
        {
            baseControl = new Vector3(-Mathf.Max(width * 0.5f + 3f, 29f) + 3.5f, vrLook ? 29f : 28f, 14f);
            panelControl.localScale = Vector3.one * (vrLook ? 1.15f : 1.06f);
        }
        panelControl.localRotation = Quaternion.Euler(0f, -18f, 0f);
        panelControl.localPosition = baseControl;
    }

    // Bar <-> Pie: platform alada, pie mode-e Peak panel lukay (legend oi jayga nay)
    public static void SetPieMode(bool pie)
    {
        if (Root == null || platform == null || pieDisc == null) return;
        pieMode = pie;

        bool showFlat = !pie && !Floating;
        bool showDisc = pie && !Floating;
        platform.gameObject.SetActive(showFlat);
        for (int i = 0; i < 4; i++)
        {
            ringA[i].gameObject.SetActive(showFlat);
            ringB[i].gameObject.SetActive(showFlat);
        }
        pieDisc.gameObject.SetActive(showDisc);
        pieRingA.gameObject.SetActive(showDisc);
        pieRingB.gameObject.SetActive(showDisc);
    }

    // ---------------------------------------------------------
    // Floating legend (2D overlay-er bodole glass panel)
    // ---------------------------------------------------------
    public static void UpdateLegend(string[] names, string[] values, Color[] cols, string title)
    {
        if (Root == null || panelLegend == null) return;

        int n = names.Length;
        int perCol = Mathf.CeilToInt(n * 0.5f);
        System.Text.StringBuilder l = new System.Text.StringBuilder("<line-height=130%>");
        System.Text.StringBuilder r = new System.Text.StringBuilder("<line-height=130%>");

        for (int i = 0; i < n; i++)
        {
            string nm = names[i].Length > 21 ? names[i].Substring(0, 20) + "…" : names[i];
            bool left = i < perCol;
            System.Text.StringBuilder sb = left ? l : r;
            int row = left ? i : i - perCol;
            if (row > 0) sb.Append('\n');

            sb.Append("<mark=#").Append(ColorUtility.ToHtmlStringRGB(cols[i])).Append("FF>   </mark>");
            sb.Append("<pos=2.2em><color=").Append(Calm ? "#BFE6E2" : "#7CFFE0").Append("><b>").Append(values[i]).Append("</b></color>");
            sb.Append("<pos=7.6em>").Append(nm);
        }

        legendTitle.text = title;
        legendL.text = l.ToString();
        legendR.text = r.ToString();
        panelLegend.gameObject.SetActive(true);
    }

    /// AR mode: floor lukiye dey (webcam chhobi dekha jabe), fog bondho. Off hole ager moto.
    public static void SetAr(bool on)
    {
        if (Root == null) return;
        Transform f = Root.Find("CalmFloor");
        if (f != null) f.gameObject.SetActive(!on);
        if (Calm) RenderSettings.fog = !on;
    }

    public static void HideLegend()
    {
        if (panelLegend != null) panelLegend.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------
    // Mini pie (baam-er floating panel, pie view-te)
    // ---------------------------------------------------------
    public static void UpdateMiniPie(float[] shares, Color[] cols)
    {
        if (Root == null || miniPieRoot == null) return;

        for (int i = miniPieRoot.childCount - 1; i >= 0; i--)
        {
            GameObject old = miniPieRoot.GetChild(i).gameObject;
            old.SetActive(false);
            Kill(old);
        }

        float start = 0f;
        for (int i = 0; i < shares.Length; i++)
        {
            float a0 = start * Mathf.PI * 2f;
            float a1 = (start + shares[i]) * Mathf.PI * 2f;
            start += shares[i];

            GameObject go = new GameObject("Slice" + i);
            go.transform.SetParent(miniPieRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = SectorMesh(a0, a1, 4f);

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = miniPieMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Color c = cols[i];
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            mpb.SetColor("_EmissionColor", c * 0.6f);
            mr.SetPropertyBlock(mpb);
        }
    }

    // Chapta sector (XY plane, -z dik-e mukh kora). Angle 0 = upor, clockwise.
    private static Mesh SectorMesh(float a0, float a1, float r)
    {
        float gap = Mathf.Min(0.02f, (a1 - a0) * 0.2f);
        a0 += gap;
        a1 -= gap;
        if (a1 <= a0) a1 = a0 + 0.001f;

        int seg = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) * Mathf.Rad2Deg / 6f));

        List<Vector3> v = new List<Vector3>();
        List<Vector3> n = new List<Vector3>();
        List<int> t = new List<int>();

        v.Add(Vector3.zero);
        for (int k = 0; k <= seg; k++)
        {
            float a = Mathf.Lerp(a0, a1, (float)k / seg);
            v.Add(new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f));
        }
        for (int i = 0; i < v.Count; i++) n.Add(new Vector3(0f, 0f, -1f));
        for (int k = 1; k <= seg; k++) { t.Add(0); t.Add(k); t.Add(k + 1); }

        Mesh m = new Mesh();
        m.name = "MiniPieSlice";
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

    private static void PlaceRing(Transform[] r, float w, float d, float y, float th)
    {
        r[0].localPosition = new Vector3(0f, y,  d * 0.5f); r[0].localScale = new Vector3(w + th, th * 0.4f, th);
        r[1].localPosition = new Vector3(0f, y, -d * 0.5f); r[1].localScale = new Vector3(w + th, th * 0.4f, th);
        r[2].localPosition = new Vector3( w * 0.5f, y, 0f); r[2].localScale = new Vector3(th, th * 0.4f, d);
        r[3].localPosition = new Vector3(-w * 0.5f, y, 0f); r[3].localScale = new Vector3(th, th * 0.4f, d);
    }

    // ---------------------------------------------------------
    // Floating panel gulo-te live data dekhay
    // ---------------------------------------------------------
    public static void UpdatePanels(string metric, float[] norm, string peakName, string peakValue)
    {
        if (Root == null || lTitle == null) return;

        // Bar view: mini bar chart.  Pie view: mini pie chart (UpdateMiniPie)
        lTitle.text = metric + (pieMode ? " share by category" : " by category");
        if (miniPieRoot != null) miniPieRoot.gameObject.SetActive(pieMode);
        for (int i = 0; i < miniBars.Length; i++)
        {
            bool on = !pieMode && norm != null && i < norm.Length;
            miniBars[i].gameObject.SetActive(on);
            if (!on) continue;
            float h = Mathf.Max(0.25f, norm[i] * 7.5f);
            miniBars[i].localScale = new Vector3(1f, h, 0.2f);
            miniBars[i].localPosition = new Vector3(-6.1f + i * 1.75f, -5f + h * 0.5f, -0.15f);
        }

        rLabel.text = "PEAK  " + metric.ToUpper();
        rValue.text = peakValue;
        rName.text  = peakName;
    }

    // ---------------------------------------------------------
    // ROOM
    // ---------------------------------------------------------
    private static void BuildRoom()
    {
        Prim(PrimitiveType.Cube, Root, "Floor",   new Vector3(0, -0.35f, 0),          new Vector3(RoomHalf * 2f, 0.1f, RoomHalf * 2f), matDark);
        Prim(PrimitiveType.Cube, Root, "Ceiling", new Vector3(0, RoomHeight, 0),      new Vector3(RoomHalf * 2f, 0.2f, RoomHalf * 2f), matDark);

        Material frame = MakeLit(new Color(0.05f, 0.07f, 0.10f), Color.black, 0.8f);

        for (int w = 0; w < 4; w++)
        {
            Transform wall = new GameObject("Wall" + w).transform;
            wall.SetParent(Root, false);
            wall.localRotation = Quaternion.Euler(0f, 90f * w, 0f);
            wall.localPosition = wall.localRotation * new Vector3(0f, 0f, RoomHalf);

            // quad-er front face (-z) room-er bhitorer dike
            Prim(PrimitiveType.Quad, wall, "Glass", new Vector3(0f, RoomHeight * 0.5f, 0f),
                 new Vector3(RoomHalf * 2f, RoomHeight, 1f), matGlass);

            for (int i = -4; i <= 4; i++)
                Prim(PrimitiveType.Cube, wall, "Mullion", new Vector3(i * (RoomHalf / 4f), RoomHeight * 0.5f, -0.2f),
                     new Vector3(0.45f, RoomHeight, 0.45f), frame);

            Prim(PrimitiveType.Cube, wall, "NeonTop",    new Vector3(0f, RoomHeight - 0.4f, -0.3f),
                 new Vector3(RoomHalf * 2f, 0.35f, 0.35f), matNeonTeal);
            Prim(PrimitiveType.Cube, wall, "NeonBottom", new Vector3(0f, -0.25f, -0.3f),
                 new Vector3(RoomHalf * 2f, 0.2f, 0.2f), matNeonTeal);
        }
    }

    private static void BuildSkyline()
    {
        Transform sky = new GameObject("Skyline").transform;
        sky.SetParent(Root, false);

        Material body = MakeLit(new Color(0.02f, 0.02f, 0.06f), Color.black, 0.3f);
        Material[] win =
        {
            MakeLit(new Color(0.1f, 0.1f, 0.15f), new Color(1.0f, 0.85f, 0.5f) * 1.4f, 0.2f),
            MakeLit(new Color(0.1f, 0.1f, 0.15f), Teal * 1.4f, 0.2f),
            MakeLit(new Color(0.1f, 0.1f, 0.15f), Purple * 1.4f, 0.2f)
        };

        System.Random rng = new System.Random(7);
        for (int i = 0; i < 70; i++)
        {
            float ang  = (float)(rng.NextDouble() * Math.PI * 2.0);
            float dist = 110f + (float)rng.NextDouble() * 90f;
            float bh   = 20f + (float)rng.NextDouble() * 90f;
            float bw   = 8f + (float)rng.NextDouble() * 12f;

            Transform b = Prim(PrimitiveType.Cube, sky, "Building",
                new Vector3(Mathf.Cos(ang) * dist, bh * 0.5f - 2f, Mathf.Sin(ang) * dist),
                new Vector3(bw, bh, bw), body);

            int bands = 2 + rng.Next(3);
            for (int k = 0; k < bands; k++)
            {
                float y01 = (float)rng.NextDouble() - 0.5f;
                Prim(PrimitiveType.Cube, b, "Lights", new Vector3(0f, y01, 0f),
                     new Vector3(1.02f, 0.006f, 1.02f), win[rng.Next(win.Length)]);
            }
        }
    }

    // =========================================================
    // QUEST LOOK: static mesh combine (draw call ~450 -> ~15), glass/bloom/point light nai,
    // patla line gulo mota (VR-e jhilmil kore), kalo-r bodole deep indigo
    // =========================================================
    private static Mesh cubeMeshCache;
    private static Mesh CubeMesh()
    {
        if (cubeMeshCache != null) return cubeMeshCache;
        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubeMeshCache = tmp.GetComponent<MeshFilter>().sharedMesh;
        Kill(tmp);
        return cubeMeshCache;
    }

    private static void AddCube(List<CombineInstance> list, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        CombineInstance ci = new CombineInstance();
        ci.mesh = CubeMesh();
        ci.transform = Matrix4x4.TRS(pos, rot, scale);
        list.Add(ci);
    }

    private static void FlushBatch(string name, List<CombineInstance> list, Material m)
    {
        if (list.Count == 0) return;
        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.CombineMeshes(list.ToArray(), true, true);

        GameObject go = new GameObject(name);
        go.transform.SetParent(Root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        list.Clear();
    }

    private static void BuildRoomVR()
    {
        Prim(PrimitiveType.Cube, Root, "Floor",   new Vector3(0, -0.35f, 0),     new Vector3(RoomHalf * 2f, 0.1f, RoomHalf * 2f), matDark);
        Prim(PrimitiveType.Cube, Root, "Ceiling", new Vector3(0, RoomHeight, 0), new Vector3(RoomHalf * 2f, 0.2f, RoomHalf * 2f), matDark);

        // glass wall nai (transparent overdraw mobile GPU-te bhari) - shudhu dekha-jay emon frame + neon
        Material frame = MakeLit(new Color(0.20f, 0.17f, 0.40f), new Color(0.06f, 0.05f, 0.14f), 0.2f);
        List<CombineInstance> frames = new List<CombineInstance>();
        List<CombineInstance> neons = new List<CombineInstance>();

        for (int w = 0; w < 4; w++)
        {
            Quaternion rot = Quaternion.Euler(0f, 90f * w, 0f);
            for (int i = -4; i <= 4; i++)
                AddCube(frames, rot * new Vector3(i * (RoomHalf / 4f), RoomHeight * 0.5f, RoomHalf - 0.2f),
                        rot, new Vector3(0.8f, RoomHeight, 0.8f));

            AddCube(neons, rot * new Vector3(0f, RoomHeight - 0.5f, RoomHalf - 0.3f), rot, new Vector3(RoomHalf * 2f, 0.6f, 0.6f));
            AddCube(neons, rot * new Vector3(0f, -0.2f, RoomHalf - 0.3f), rot, new Vector3(RoomHalf * 2f, 0.4f, 0.4f));
        }
        FlushBatch("RoomFrames", frames, frame);
        FlushBatch("RoomNeon", neons, matNeonTeal);
    }

    private static void BuildSkylineVR()
    {
        // Building gulo sky theke alada dekhabe (ager moto dark-on-dark na)
        Material body = MakeLit(new Color(0.12f, 0.10f, 0.28f), new Color(0.04f, 0.03f, 0.10f), 0.2f);
        Material[] win =
        {
            MakeLit(new Color(0.1f, 0.1f, 0.15f), new Color(1.0f, 0.85f, 0.5f) * 1.6f, 0.2f),
            MakeLit(new Color(0.1f, 0.1f, 0.15f), Teal * 1.6f, 0.2f),
            MakeLit(new Color(0.1f, 0.1f, 0.15f), Purple * 1.6f, 0.2f)
        };

        List<CombineInstance> bodies = new List<CombineInstance>();
        List<CombineInstance>[] strips =
        {
            new List<CombineInstance>(), new List<CombineInstance>(), new List<CombineInstance>()
        };

        System.Random rng = new System.Random(7);
        for (int i = 0; i < 40; i++)                    // 70 -> 40
        {
            float ang  = (float)(rng.NextDouble() * Math.PI * 2.0);
            float dist = 110f + (float)rng.NextDouble() * 90f;
            float bh   = 20f + (float)rng.NextDouble() * 90f;
            float bw   = 8f + (float)rng.NextDouble() * 12f;

            Vector3 c = new Vector3(Mathf.Cos(ang) * dist, bh * 0.5f - 2f, Mathf.Sin(ang) * dist);
            AddCube(bodies, c, Quaternion.identity, new Vector3(bw, bh, bw));

            int bands = 2 + rng.Next(3);
            for (int k = 0; k < bands; k++)
            {
                float y = c.y + ((float)rng.NextDouble() - 0.5f) * bh;
                AddCube(strips[rng.Next(3)], new Vector3(c.x, y, c.z), Quaternion.identity,
                        new Vector3(bw * 1.02f, 0.8f, bw * 1.02f));
            }
        }

        FlushBatch("SkylineBodies", bodies, body);
        for (int k = 0; k < 3; k++) FlushBatch("SkylineLights" + k, strips[k], win[k]);
    }

    private static void BuildFloorGridVR()
    {
        Material line = MakeLit(Purple * 0.4f, Purple * 1.2f, 0.2f);
        List<CombineInstance> list = new List<CombineInstance>();
        for (int i = -6; i <= 6; i++)
        {
            float p = i * (RoomHalf / 6.5f);
            AddCube(list, new Vector3(0f, -0.29f, p), Quaternion.identity, new Vector3(RoomHalf * 2f, 0.03f, 0.16f));
            AddCube(list, new Vector3(p, -0.29f, 0f), Quaternion.identity, new Vector3(0.16f, 0.03f, RoomHalf * 2f));
        }
        FlushBatch("FloorGrid", list, line);
    }

    // Calm mode: ekta boro, shada-shiddha, neutral floor (grid nai). Fog-er karone dur-e background-e mishe jay.
    private static void BuildCalmFloor()
    {
        Material floor = MakeLit(new Color(0.15f, 0.17f, 0.22f), Color.black, 0.05f, 0f);
        Prim(PrimitiveType.Cube, Root, "CalmFloor", new Vector3(0f, -0.35f, 0f), new Vector3(1200f, 0.1f, 1200f), floor);
    }

    // floor-e halka purple grid (faka floor-e depth dey)
    private static void BuildFloorGrid()
    {
        Material line = MakeLit(Purple * 0.3f, Purple * 1.0f, 0.3f);
        Transform g = new GameObject("FloorGrid").transform;
        g.SetParent(Root, false);
        for (int i = -6; i <= 6; i++)
        {
            float p = i * (RoomHalf / 6.5f);
            Prim(PrimitiveType.Cube, g, "GridX", new Vector3(0f, -0.29f, p), new Vector3(RoomHalf * 2f, 0.02f, 0.08f), line);
            Prim(PrimitiveType.Cube, g, "GridZ", new Vector3(p, -0.29f, 0f), new Vector3(0.08f, 0.02f, RoomHalf * 2f), line);
        }
    }

    // ---------------------------------------------------------
    // PLATFORM
    // ---------------------------------------------------------
    private static void BuildPlatform()
    {
        // Calm: neutral grey-blue slab, kono purple glow nai
        Material slab = Calm
            ? MakeLit(new Color(0.24f, 0.27f, 0.35f), Color.black, 0.2f, 0f)
            : MakeLit(new Color(0.04f, 0.03f, 0.10f), Purple * 0.25f, 0.9f, 0.3f);
        GameObject pg = new GameObject("PlatformGroup");
        pg.transform.SetParent(Root, false);
        platformGroup = pg.transform;
        platform = Prim(PrimitiveType.Cube, platformGroup, "PlatformSlab", Vector3.zero, Vector3.one, slab);

        for (int i = 0; i < 4; i++)
        {
            ringA[i] = Prim(PrimitiveType.Cube, platformGroup, "RingPurple" + i, Vector3.zero, Vector3.one, matNeonPurple);
            ringB[i] = Prim(PrimitiveType.Cube, platformGroup, "RingTeal" + i,   Vector3.zero, Vector3.one, matNeonTeal);
        }

        // Pie-r jonno gol platform + duto neon ring (pie mode-e dekhay)
        pieDisc  = Prim(PrimitiveType.Cylinder, platformGroup, "PieDisc",      new Vector3(0f, -0.15f, 0f), new Vector3(18f,   0.15f, 18f),   slab);
        pieRingA = Prim(PrimitiveType.Cylinder, platformGroup, "PieRingPurple", new Vector3(0f, -0.10f, 0f), new Vector3(18.5f, 0.08f, 18.5f), matNeonPurple);
        Material tealDim = Calm ? MakeLit(new Color(0.45f, 0.62f, 0.64f), new Color(0.11f, 0.155f, 0.16f), 0.3f)   // Calm: neon cyan ring nai
                                : MakeLit(Teal * 0.6f, Teal * 1.3f, 0.5f);      // bloom-e shada hoye jay na
        pieRingB = Prim(PrimitiveType.Cylinder, platformGroup, "PieRingTeal",   new Vector3(0f, -0.28f, 0f), new Vector3(19.6f, 0.02f, 19.6f), tealDim);
        pieDisc.gameObject.SetActive(false);
        pieRingA.gameObject.SetActive(false);
        pieRingB.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------
    // FLOATING PANELS
    // ---------------------------------------------------------
    private static Transform MakePanel(string name) { return MakePanel(name, PW, PH); }

    private static Transform MakePanel(string name, float w, float h)
    {
        Transform p = new GameObject(name).transform;
        p.SetParent(Root, false);

        Prim(PrimitiveType.Quad, p, "Glass", Vector3.zero, new Vector3(w, h, 1f), matGlass);
        float hx = w * 0.5f, hy = h * 0.5f;
        Prim(PrimitiveType.Cube, p, "FrameT", new Vector3(0,  hy, -0.05f), new Vector3(w, 0.12f, 0.12f), matNeonTeal);
        Prim(PrimitiveType.Cube, p, "FrameB", new Vector3(0, -hy, -0.05f), new Vector3(w, 0.12f, 0.12f), matNeonTeal);
        Prim(PrimitiveType.Cube, p, "FrameL", new Vector3(-hx, 0, -0.05f), new Vector3(0.12f, h, 0.12f), matNeonTeal);
        Prim(PrimitiveType.Cube, p, "FrameR", new Vector3( hx, 0, -0.05f), new Vector3(0.12f, h, 0.12f), matNeonTeal);
        return p;
    }

    private static void BuildPanels()
    {
        // Left: live mini bar chart
        panelL = MakePanel("Panel_Left");
        lTitle = Text(panelL, "Title", "", 9f, Teal, new Vector3(0f, 4.9f, -0.1f), new Vector2(14f, 1.8f), TextAlignmentOptions.Center);
        lTitle.enableAutoSizing = true; lTitle.fontSizeMin = 4f; lTitle.fontSizeMax = 9f;

        Material barM = MakeLit(Purple, Purple * 1.2f, 0.5f);
        miniBars = new Transform[8];
        for (int i = 0; i < miniBars.Length; i++)
            miniBars[i] = Prim(PrimitiveType.Cube, panelL, "Mini" + i, new Vector3(-6.1f + i * 1.75f, -5f, -0.15f),
                               new Vector3(1f, 0.25f, 0.2f), barM);

        // Pie view-te mini bar-er jaygay mini pie
        miniPieRoot = new GameObject("MiniPie").transform;
        miniPieRoot.SetParent(panelL, false);
        miniPieRoot.localPosition = new Vector3(0f, -1.0f, -0.15f);
        miniPieMat = MakeLit(Color.white, new Color(0.01f, 0.01f, 0.01f), 0.6f);
        miniPieRoot.gameObject.SetActive(false);

        // Right: peak value
        panelR = MakePanel("Panel_Right");
        rLabel = Text(panelR, "Label", "PEAK", 8.5f, Teal, new Vector3(0f, 4.3f, -0.1f), new Vector2(14f, 1.8f), TextAlignmentOptions.Center);
        rValue = Text(panelR, "Value", "", 26f, Color.white, new Vector3(0f, -0.8f, -0.1f), new Vector2(14f, 5f), TextAlignmentOptions.Center);
        rValue.enableAutoSizing = true; rValue.fontSizeMin = 8f; rValue.fontSizeMax = 26f;
        rName  = Text(panelR, "Name", "", 9.5f, new Color(0.88f, 0.84f, 1f), new Vector3(0f, 2.5f, -0.1f), new Vector2(14f, 2.2f), TextAlignmentOptions.Center);
        rName.enableAutoSizing = true; rName.fontSizeMin = 4f; rName.fontSizeMax = 9.5f;

        // Calm mode: duipashe-r mini chart + Peak panel lukano (busyness kom). Tooltip/legend-e shob info ache.
        if (Calm)
        {
            panelL.gameObject.SetActive(false);
            panelR.gameObject.SetActive(false);
        }

        // Legend: glass panel, 2 column (Pic 3 -> Pic 4/5 moto float kore)
        panelLegend = MakePanel("Panel_Legend", LW, LH);
        legendTitle = Text(panelLegend, "Title", "CATEGORIES", 8f, Teal,
                           new Vector3(0f, 6.4f, -0.1f), new Vector2(16f, 1.6f), TextAlignmentOptions.Center);
        legendL = Text(panelLegend, "ColL", "", 8.5f, Color.white,
                       new Vector3(-8.5f, -0.4f, -0.1f), new Vector2(16.4f, 10.8f), TextAlignmentOptions.TopLeft);
        legendR = Text(panelLegend, "ColR", "", 8.5f, Color.white,
                       new Vector3(8.5f, -0.4f, -0.1f), new Vector2(16.4f, 10.8f), TextAlignmentOptions.TopLeft);
        foreach (TextMeshPro t in new[] { legendL, legendR })
        {
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.fontStyle = FontStyles.Normal;
        }
        panelLegend.gameObject.SetActive(false);

        // Control board-er glass + neon frame (legend/Peak panel-er moto same style)
        panelControl = MakePanel("Panel_Control", CW, CH);
        if (vrLook) panelControl.gameObject.SetActive(false);      // VR-e eta faka frame, lagbe na
    }

    // ---------------------------------------------------------
    // ORB
    // ---------------------------------------------------------
    private static void BuildOrb()
    {
        Orb = new GameObject("Orb").transform;
        Orb.SetParent(Root, false);
        Orb.localPosition = new Vector3(0f, 24f, 14f);

        Material core = MakeGlass(new Color(0.55f, 0.40f, 1f, 0.35f));
        core.EnableKeyword("_EMISSION");
        core.SetColor("_EmissionColor", Purple * 0.7f);
        Prim(PrimitiveType.Sphere, Orb, "Core", Vector3.zero, Vector3.one * 5f, core);

        for (int i = 0; i < 3; i++)
        {
            Transform r = Prim(PrimitiveType.Cylinder, Orb, "Ring" + i, Vector3.zero,
                               new Vector3(8f, 0.03f, 8f), matNeonPurple);
            r.localRotation = Quaternion.Euler(i * 60f, i * 40f, 0f);
        }
    }

    // ---------------------------------------------------------
    // LIGHTS + CAMERA + BLOOM
    // ---------------------------------------------------------
    private static void BuildLights()
    {
        PointLight("PurpleLight", new Vector3(0f, 16f, 0f),   Purple, 70f, 3.0f);
        PointLight("TealLeft",    new Vector3(-30f, 8f, 10f), Teal,   50f, 2.0f);
        PointLight("TealRight",   new Vector3(30f, 8f, 10f),  Teal,   50f, 2.0f);
    }

    private static void PointLight(string n, Vector3 lp, Color c, float range, float intensity)
    {
        GameObject go = new GameObject(n);
        go.transform.SetParent(Root, false);
        go.transform.localPosition = lp;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = range * S;          // Light range parent scale follow kore na
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    private static void DimDirectionalLight()
    {
        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional)
            {
                // Calm: shada-neutral, bhalo alo (lekha ar bar-er rong spasto). Quest: point light nai, tai ekta key light
                l.intensity = Calm ? 1.0f : (vrLook ? 0.9f : 0.35f);
                l.color = Calm
                    ? new Color(1f, 0.98f, 0.96f)
                    : (vrLook ? new Color(0.90f, 0.84f, 1f) : new Color(0.75f, 0.65f, 1f));
            }
    }

    private static void SetupCameraAndPostFx()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Calm
                ? CalmBg
                : (vrLook ? new Color(0.06f, 0.04f, 0.14f) : new Color(0.03f, 0.02f, 0.07f));
            UniversalAdditionalCameraData ud = cam.GetUniversalAdditionalCameraData();
            if (ud != null) ud.renderPostProcessing = !vrLook && !Calm;     // Quest/Calm: post-processing (bloom) bondho
        }

        if (vrLook || Calm) return;                                 // Quest Look / Calm: bloom nai

        Volume vol = UnityEngine.Object.FindFirstObjectByType<Volume>();
        if (vol == null)
        {
            GameObject g = new GameObject("Global Volume");
            vol = g.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        }
        vol.enabled = true;
        vol.weight = 1f;

        VolumeProfile prof = vol.profile;     // runtime copy, asset change hoy na
        if (!prof.TryGet(out Bloom bloom)) bloom = prof.Add<Bloom>(true);
        bloom.active = true;
        bloom.intensity.Override(1.6f);
        bloom.threshold.Override(0.95f);
        bloom.scatter.Override(0.75f);
    }

    // ---------------------------------------------------------
    // EDIT-MODE PREVIEW (Play chapar age Game view-e design dekha)
    // HideAndDontSave: scene file-e save hoy na, Play dile auto muche jay.
    // ---------------------------------------------------------
    private static void PurgePreview()
    {
        foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
            if (g != null && g.name == PreviewName && g.transform.parent == null)
                UnityEngine.Object.DestroyImmediate(g);

        if (previewProfile != null)
        {
            UnityEngine.Object.DestroyImmediate(previewProfile);
            previewProfile = null;
        }
    }

    public static void DestroyPreview()
    {
        PurgePreview();
        previewMat = false;
        if (hiddenFloor != null)
        {
            hiddenFloor.SetActive(true);
            hiddenFloor = null;
        }
    }

    private static void Kill(UnityEngine.Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(o);
        else UnityEngine.Object.DestroyImmediate(o);
    }

    private static void HideInEditor()
    {
        foreach (Transform t in Root.GetComponentsInChildren<Transform>(true))
            t.gameObject.hideFlags = HideFlags.HideAndDontSave;
    }

    // Dark purple "sky" box: default Unity sky/shada floor ar dekha jabe na
    private static void BuildSkyBox()
    {
        const float D = 450f;
        // Calm: shanto dark slate (emission linear, tai chhoto value = CalmBg-er moto dekhay)
        Material sky    = Calm ? MakeLit(Color.black, new Color(0.010f, 0.0134f, 0.022f), 0f)
                               : MakeLit(new Color(0.03f, 0.02f, 0.08f), new Color(0.10f, 0.05f, 0.24f), 0f);
        Material ground = Calm ? MakeLit(Color.black, new Color(0.012f, 0.016f, 0.026f), 0f)
                               : MakeLit(new Color(0.02f, 0.01f, 0.05f), new Color(0.05f, 0.025f, 0.12f), 0f);

        Transform sb = new GameObject("SkyBox").transform;
        sb.SetParent(Root, false);

        for (int w = 0; w < 4; w++)
        {
            Quaternion rot = Quaternion.Euler(0f, 90f * w, 0f);
            Transform q = Prim(PrimitiveType.Quad, sb, "SkySide" + w,
                               rot * new Vector3(0f, 150f, D), new Vector3(D * 2.2f, 700f, 1f), sky);
            q.localRotation = rot;
        }

        Transform top = Prim(PrimitiveType.Quad, sb, "SkyTop", new Vector3(0f, 450f, 0f),
                             new Vector3(D * 2.2f, D * 2.2f, 1f), sky);
        top.localRotation = Quaternion.Euler(-90f, 0f, 0f);       // niche-er dike

        Transform gr = Prim(PrimitiveType.Quad, sb, "SkyGround", new Vector3(0f, -0.5f, 0f),
                            new Vector3(D * 2.2f, D * 2.2f, 1f), ground);
        gr.localRotation = Quaternion.Euler(90f, 0f, 0f);         // upor-er dike
    }

    // Edit mode: shudhu environment (room, skyline, platform, floor grid, orb, lights) + title card.
    // Play dile ei function chole na, tai Play-er jinish ager moto-i thake.
    private static void BuildPreviewStage()
    {
        FitPlatform(57.5f);
        panelL.gameObject.SetActive(false);
        panelR.gameObject.SetActive(false);
        panelLegend.gameObject.SetActive(false);
        panelControl.gameObject.SetActive(false);

        const float cz = 22f;                     // room-er bhitore, platform-er pichone
        const float cy = 13.6f;                   // title card-er majhkhan
        const float hw = 36f, hh = 9.5f;          // card-er ordhek width / height

        // Optional custom font: Assets/Resources/Fonts/PreviewFont (TMP Font Asset). Na thakle default font.
        TMP_FontAsset font = null;
        try { font = Resources.Load<TMP_FontAsset>("Fonts/PreviewFont"); } catch { }

        Color tealC = Calm ? new Color(0.72f, 0.88f, 0.90f) : new Color(0.40f, 1f, 0.88f);
        Color violet = new Color(0.80f, 0.62f, 1f);
        Color lav   = Calm ? new Color(0.80f, 0.84f, 0.90f) : new Color(0.93f, 0.89f, 1f);

        // ---- 1. soft glow (card-er pichone) ----
        Material glowMat = new Material(GlowMat());
        glowMat.renderQueue = (int)RenderQueue.Transparent - 200;
        Transform glow = Prim(PrimitiveType.Quad, Root, "TitleGlow", new Vector3(0f, cy, cz + 2f),
                              new Vector3(hw * 2.6f, hh * 3.2f, 1f), glowMat);
        MaterialPropertyBlock gp = new MaterialPropertyBlock();
        gp.SetColor("_Color", new Color(0.55f, 0.30f, 1f, 0.55f));
        glow.GetComponent<Renderer>().SetPropertyBlock(gp);
        glow.gameObject.SetActive(!Calm);                // Calm: glow nai

        // ---- 2. solid dark card (skyline pichone theke dekha jabe na, lekha shobsomoy spasto) ----
        Material cardMat = Calm ? MakeLit(new Color(0.02f, 0.025f, 0.04f), new Color(0.012f, 0.016f, 0.027f), 0.1f)
                                : MakeLit(new Color(0.045f, 0.03f, 0.13f), new Color(0.025f, 0.012f, 0.07f), 0.1f);
        Prim(PrimitiveType.Quad, Root, "TitleBacking", new Vector3(0f, cy, cz + 1.2f),
             new Vector3(hw * 2f, hh * 2f, 1f), cardMat);

        // ---- 3. patla frame + neon corner bracket ----
        Material purpDim = Calm ? matNeonTeal : MakeLit(Purple * 0.6f, Purple * 1.4f, 0.5f);
        Prim(PrimitiveType.Cube, Root, "FrameTop",    new Vector3(0f, cy + hh, cz), new Vector3(hw * 2f, 0.07f, 0.07f), purpDim);
        Prim(PrimitiveType.Cube, Root, "FrameBottom", new Vector3(0f, cy - hh, cz), new Vector3(hw * 2f, 0.07f, 0.07f), purpDim);
        Prim(PrimitiveType.Cube, Root, "FrameLeft",   new Vector3(-hw, cy, cz), new Vector3(0.07f, hh * 2f, 0.07f), purpDim);
        Prim(PrimitiveType.Cube, Root, "FrameRight",  new Vector3( hw, cy, cz), new Vector3(0.07f, hh * 2f, 0.07f), purpDim);

        foreach (int sx in new[] { -1, 1 })
            foreach (int sy in new[] { -1, 1 })
            if (!Calm)            // Calm: corner neon bracket nai
            {
                float px = sx * hw, py = cy + sy * hh;
                Prim(PrimitiveType.Cube, Root, "CornerH", new Vector3(px - sx * 2.5f, py, cz - 0.05f), new Vector3(5f, 0.25f, 0.25f), matNeonTeal);
                Prim(PrimitiveType.Cube, Root, "CornerV", new Vector3(px, py - sy * 2.5f, cz - 0.05f), new Vector3(0.25f, 5f, 0.25f), matNeonTeal);
            }

        // ---- text helper (outline nai: edit mode-e material leak hoy) ----
        TextMeshPro Make(string name, string txt, float size, Color col, float y, float spacing, bool bold, Vector2 rect, float x = 0f)
        {
            TextMeshPro t = Text(Root, name, txt, size, col, new Vector3(x, y, cz - 0.1f), rect, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.characterSpacing = spacing;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            if (font != null) t.font = font;
            return t;
        }

        // ---- 4. title: saturated teal -> violet gradient, title-er pichone soft teal glow ----
        Material tglow = new Material(GlowMat());
        tglow.renderQueue = (int)RenderQueue.Transparent - 50;
        Transform tg = Prim(PrimitiveType.Quad, Root, "TitleTextGlow", new Vector3(0f, cy + 4.6f, cz + 0.8f),
                            new Vector3(64f, 9f, 1f), tglow);
        MaterialPropertyBlock tp = new MaterialPropertyBlock();
        tp.SetColor("_Color", new Color(0.35f, 0.75f, 1f, 0.28f));
        tg.GetComponent<Renderer>().SetPropertyBlock(tp);
        tg.gameObject.SetActive(!Calm);

        TextMeshPro title = Make("PreviewTitle", "VR  DATA  VISUALIZATION", 38f, Color.white, cy + 4.6f, 8f, true, new Vector2(72f, 7f));
        title.enableVertexGradient = !Calm;               // Calm: sada lekha, gradient nai
        title.colorGradient = new VertexGradient(tealC, violet, tealC, violet);

        // ---- 5. divider: duidike line + majhe diamond ----
        Prim(PrimitiveType.Cube, Root, "DivL", new Vector3(-11f, cy + 1.5f, cz), new Vector3(20f, 0.09f, 0.09f), matNeonTeal);
        Prim(PrimitiveType.Cube, Root, "DivR", new Vector3( 11f, cy + 1.5f, cz), new Vector3(20f, 0.09f, 0.09f), matNeonTeal);
        Transform dia = Prim(PrimitiveType.Cube, Root, "DivDiamond", new Vector3(0f, cy + 1.5f, cz), new Vector3(0.9f, 0.9f, 0.12f), matNeonPurple);
        dia.localRotation = Quaternion.Euler(0f, 0f, 45f);

        // ---- 6. subtitle ----
        Make("PreviewSubtitle", "RECENT  GRADS  ANALYTICS", 18f, lav, cy - 0.8f, 25f, true, new Vector2(60f, 3f));

        // ---- 7. feature chips: protita ekta dark pill + neon border ----
        Material chipBg = Calm ? MakeLit(new Color(0.02f, 0.025f, 0.04f), new Color(0.016f, 0.021f, 0.034f), 0.1f)
                               : MakeLit(new Color(0.08f, 0.05f, 0.22f), new Color(0.05f, 0.03f, 0.14f), 0.1f);
        Material chipLine = Calm ? matNeonTeal : MakeLit(Teal * 0.7f, Teal * 1.6f, 0.5f);
        const float chipY = -4.4f, chipH = 3.2f;
        void Chip(float x, float w, string label)
        {
            Prim(PrimitiveType.Quad, Root, "ChipBg", new Vector3(x, cy + chipY, cz + 0.3f), new Vector3(w, chipH, 1f), chipBg);
            Prim(PrimitiveType.Cube, Root, "ChipT", new Vector3(x, cy + chipY + chipH * 0.5f, cz), new Vector3(w, 0.06f, 0.06f), chipLine);
            Prim(PrimitiveType.Cube, Root, "ChipB", new Vector3(x, cy + chipY - chipH * 0.5f, cz), new Vector3(w, 0.06f, 0.06f), chipLine);
            Prim(PrimitiveType.Cube, Root, "ChipL", new Vector3(x - w * 0.5f, cy + chipY, cz), new Vector3(0.06f, chipH, 0.06f), chipLine);
            Prim(PrimitiveType.Cube, Root, "ChipR", new Vector3(x + w * 0.5f, cy + chipY, cz), new Vector3(0.06f, chipH, 0.06f), chipLine);
            Make("ChipText", label, 12f, tealC, cy + chipY, 12f, true, new Vector2(w, chipH), x);
        }
        Chip(-21f, 19f, "16 CATEGORIES");
        Chip(0f,   19f, "BAR + PIE VIEWS");
        Chip(21f,  19f, "VR READY");

        // ---- 8. niche hint ----
        Make("PreviewHint", "PRESS  PLAY  TO  BEGIN", 11f, new Color(0.85f, 0.80f, 1f), cy - 7.7f, 30f, false, new Vector2(50f, 2f));
    }

    // (Ar use hoy na) Preview-e 16 ta sample bar (runtime-e real data diye replace hoy)
    private static void BuildPreviewBars()
    {
        float[] v = { 36900, 33063, 36421, 43538, 34500, 42745, 32350, 57383,
                      36825, 31913, 36343, 35000, 42200, 41890, 30100, 37344 };
        const float max = 57383f;
        const float spacing = 3.5f;
        float center = (v.Length - 1) * spacing * 0.5f;

        float[] norm = new float[8];
        Color[] cols = new Color[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            float h = Mathf.Max(v[i] / max * 9f, 0.4f);
            float x = i * spacing - center;
            Color c = Color.HSVToRGB(Mathf.Lerp(0.45f, 0.87f, (float)i / v.Length), 0.5f, 1f);
            cols[i] = c;

            Prim(PrimitiveType.Cube, Root, "PreviewBar" + i, new Vector3(x, h * 0.5f, 0f),
                 new Vector3(1.4f, h, 1.4f), MakeLit(c, c * 0.4f, 0.9f));
            MakePool(Root, new Vector3(x, 0.03f, 0f), c, 3.8f);

            if (i < norm.Length) norm[i] = v[i] / max;
        }

        FitPlatform((v.Length - 1) * spacing + 5f);
        UpdatePanels("Median", norm, "Engineering", "57,383");

        string[] names = { "Agriculture & Natural Resources", "Arts", "Biology & Life Science", "Business",
                           "Communications & Journalism", "Computers & Mathematics", "Education", "Engineering",
                           "Health", "Humanities & Liberal Arts", "Industrial Arts & Consumer Services",
                           "Interdisciplinary", "Law & Public Policy", "Physical Sciences",
                           "Psychology & Social Work", "Social Science" };
        string[] vals = new string[v.Length];
        for (int i = 0; i < v.Length; i++)
            vals[i] = ((int)v[i]).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        UpdateLegend(names, vals, cols, "CATEGORIES");
    }

    // Preview-er bloom: scene-er Global Volume-e hat dey na
    private static void BuildPreviewVolume()
    {
        GameObject g = new GameObject("PreviewVolume");
        g.transform.SetParent(Root, false);

        Volume vol = g.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 100f;

        previewProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        previewProfile.hideFlags = HideFlags.HideAndDontSave;
        Bloom bloom = previewProfile.Add<Bloom>(true);
        bloom.intensity.Override(1.6f);
        bloom.threshold.Override(0.95f);
        bloom.scatter.Override(0.75f);
        vol.sharedProfile = previewProfile;
    }

    // ---------------------------------------------------------
    // LIVE EFFECTS
    // ---------------------------------------------------------

    /// Proti frame call hoy (DataAPIManager.LateUpdate theke): neon pulse + orb bobbing.
    /// Calm mode-e kichui nore na (shob sthir).
    public static void Tick(float t)
    {
        if (Root == null || Calm) return;

        float pulse = 2.2f + 0.9f * Mathf.Sin(t * 1.6f);
        matNeonPurple.SetColor("_EmissionColor", Purple * pulse);

        if (Orb != null)
        {
            Vector3 lp = Orb.localPosition;
            lp.y = 24f + Mathf.Sin(t * 0.8f) * 0.8f;
            Orb.localPosition = lp;
        }

        // panel gulo halka upor-niche bhashe (float)
        if (panelL != null)      panelL.localPosition      = baseL      + Vector3.up * (Mathf.Sin(t * 0.9f) * 0.35f);
        if (panelR != null)      panelR.localPosition      = baseR      + Vector3.up * (Mathf.Sin(t * 0.9f + 1.3f) * 0.35f);
        if (panelLegend != null) panelLegend.localPosition = baseLegend + Vector3.up * (Mathf.Sin(t * 0.8f + 2.6f) * 0.4f);
        if (panelControl != null) panelControl.localPosition = baseControl + Vector3.up * (Mathf.Sin(t * 0.85f + 0.7f) * 0.35f);
    }

    /// Bar-er niche soft glow pool
    public static void MakePool(Transform parent, Vector3 localPos, Color c, float size)
    {
        Transform t = Prim(PrimitiveType.Quad, parent, "GlowPool", localPos,
                           new Vector3(size, size, 1f), GlowMat());
        t.localRotation = Quaternion.Euler(90f, 0f, 0f);   // upor-er dike

        c.a = 0.6f;
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mpb.SetColor("_Color", c);
        t.GetComponent<Renderer>().SetPropertyBlock(mpb);
    }

    // room-e bhashte thaka glowing dust
    private static void BuildParticles()
    {
        GameObject go = new GameObject("Dust");
        go.transform.SetParent(Root, false);
        go.transform.localPosition = new Vector3(0f, RoomHeight * 0.45f, 0f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 14f;
        main.startSpeed = 0.5f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
        main.startColor = new ParticleSystem.MinMaxGradient(Purple, Teal);
        main.maxParticles = vrLook ? 80 : 300;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var em = ps.emission;
        em.rateOverTime = vrLook ? 6f : 22f;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(RoomHalf * 1.6f, RoomHeight * 0.8f, RoomHalf * 1.6f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.2f),
                    new GradientAlphaKey(0.8f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = GlowMat();
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
    }

    private static Material GlowMat()
    {
        if (matPool == null)
        {
            Shader s = Shader.Find("Sprites/Default");
            matPool = new Material(s);
            matPool.mainTexture = GlowTexture();
        }
        return matPool;
    }

    private static Texture2D GlowTexture()
    {
        if (glowTex != null) return glowTex;
        const int n = 64;
        glowTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        glowTex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                glowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        glowTex.Apply();
        return glowTex;
    }

    // ---------------------------------------------------------
    // HELPERS
    // ---------------------------------------------------------
    private static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        return s != null ? s : Shader.Find("Standard");
    }

    public static Material MakeLit(Color c, Color emission, float smooth, float metallic = 0f)
    {
        Material m = new Material(LitShader());
        m.SetColor("_BaseColor", c); m.SetColor("_Color", c);
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Metallic", metallic);
        if (previewMat) NoReflections(m);
        if (emission.maxColorComponent > 0.001f)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emission);
        }
        return m;
    }

    public static Material MakeGlass(Color c)
    {
        Material m = new Material(LitShader());
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", 1f);
        m.SetFloat("_DstBlendAlpha", 10f);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", c); m.SetColor("_Color", c);
        m.SetFloat("_Smoothness", 0.9f);
        if (previewMat) NoReflections(m);
        return m;
    }

    private static void NoReflections(Material m)
    {
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.SetFloat("_SpecularHighlights", 0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
    }

    private static Transform Prim(PrimitiveType type, Transform parent, string name,
                                  Vector3 lp, Vector3 ls, Material m)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        Kill(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale = ls;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    private static TextMeshPro Text(Transform parent, string name, string text, float size, Color col,
                                    Vector3 lp, Vector2 rect, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = rect;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.color = col;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.text = text;
        return t;
    }
}