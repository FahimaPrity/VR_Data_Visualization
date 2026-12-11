using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Networking;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[Serializable]
public class CategoryData
{
    public float Employed;
    public float Full_time;
    public string Major_category;
    public float Median;
    public float Unemployment_rate;
}

[Serializable] public class DataList   { public CategoryData[] items; }
[Serializable] public class StringList { public string[] items; }

public class DataAPIManager : MonoBehaviour
{
    [Header("Mode")]
    [Tooltip("OFF = PC mouse UI (ekhon).  ON = Quest 2 / VR (pore).")]
    [SerializeField] private bool vrMode = false;

    [Header("Server")]
    [SerializeField] private string serverHost = "127.0.0.1";
    [SerializeField] private int serverPort = 5000;

    [Header("Chart")]
    [SerializeField] private GameObject barPrefab;
    [SerializeField] private Transform chartRoot;
    public string activeMetric = "Employed";
    [SerializeField] private float maxBarHeightLimit = 12f;
    [SerializeField] private float barSpacing = 3.5f;
    [Header("VR chart placement (shudhu vrMode ON hole)")]
    [SerializeField] private float vrChartScale = 0.07f;
    [SerializeField] private Vector3 vrChartPosition = new Vector3(0f, 0f, 3f);

    [Header("Style (glass room / neon platform / glossy bars)")]
    [Tooltip("OFF korle ager moto plain scene dekhabe")]
    [SerializeField] private bool styledScene = true;
    [Tooltip("Meta Quest-friendly look: kom draw call, bloom/glass nai, uchu contrast color. Vr Mode ON hole auto on. PC-te preview korte eta tick koro.")]
    [SerializeField] private bool questLook = false;
    [Tooltip("ON = Calm mode: shanto, simple background, kom busy, dizziness kom, easy to read. Neon room / skyline / particle / bloom / floating / animation shob bondho. (Thesis last task)")]
    [SerializeField] private bool calmMode = true;
    [Tooltip("Calm mode + onek bar hole: ON = shudhu peak bar-e value label (baki hover/legend-e). OFF (default) = shob bar-e value dekhabe.")]
    [SerializeField] private bool hideCrowdedLabels = false;

    [Header("AR (webcam background)")]
    [Tooltip("ON = live webcam chhobi background hobe (AR-style). Runtime-e B key diye on/off kora jay. Calm mode-er sathe sobcheye bhalo.")]
    [SerializeField] private bool arMode = false;
    private WebCamTexture arTex;
    private GameObject arQuad;
    private Material arMat;

    [Header("Floating charts (paper-style) + 360 rotation")]
    [Tooltip("ON = chart baatase vashe (floor-e na): bar chart uchute + Y-axis scale line, pie chart khara. F key diye on/off. Left/Right = graph jaygay 360 ghore, Z/X = graph room-er char dike gol gol ghore, R = auto ghora.")]
    [SerializeField] private bool floatingCharts = true;
    private float chartSpin;          // chart nijer axis-e 360 ghorano (0-360) | Left / Right arrow
    [Tooltip("Z/X dile chart room-er majh diye gol (circle) path-e ghore; ei radius-ta se path-er boro-chhoto.")]
    [SerializeField] private float roomOrbitRadius = 9f;
    [Tooltip("Z/X ba auto-orbit-e chart room-er char dike koto degree/second-e ghore. Runtime-e + / - diye bodlano jay.")]
    [SerializeField] private float orbitSpeed = 60f;
    private float liftTarget, liftOffset;   // chart upore uthano (0-30), Shift + mouse wheel / PageUp / PageDown
    private bool layDown;             // L = chart shuye dao (flat), U = abar uthao (khara)
    private float tiltT;              // 0 = khara (default), 1 = shuye ache; smooth animate hoy
    private bool orbitAuto;           // T key: chart nijei room-er char dike ghurte thake
    private float spinVel, orbitVel;  // smooth start/stop (hotath thame na, dhire dhire thame)
    private float camOrbit;           // chart room-er char dike gol hoye ghorar angle (0-360) | Z / X
    private bool chartAutoSpin;       // R key (default off - dizziness)
    private const float BarLift = 4f, PieLift = 10f;

    [Header("PC UI References (vrMode OFF hole)")]
    [SerializeField] private Canvas pcCanvas;
    [SerializeField] private TMP_Dropdown categoryDropdown;
    [SerializeField] private TMP_Dropdown queryTypeDropdown;

    [Header("Metric button highlight (optional)")]
    [SerializeField] private Image employedButtonImage;
    [SerializeField] private Image fullTimeButtonImage;
    [SerializeField] private Image medianButtonImage;
    private static readonly Color activeButtonColor   = new Color(0.22f, 0.85f, 0.78f);   // teal
    private static readonly Color inactiveButtonColor = new Color(0.10f, 0.17f, 0.31f);
    private static readonly Color activeTextColor     = new Color(0.03f, 0.07f, 0.13f);  // teal-er upor gaadho nil
    private static readonly Color inactiveTextColor   = new Color(0.90f, 0.94f, 1.00f);

    // ---- State (PC UI ar VR panel duitai eta use kore) ----
    public event Action OnStateChanged;
    public event Action OnDataUpdated;
    public string StatusLine { get; private set; } = "";
    public int QueryTypeIndex { get; private set; } = 0;   // 0 All, 1 Top, 2 Bottom, 3 Range, 4 Above, 5 Below
    public int TopN { get; private set; } = 5;
    public int MinPct { get; private set; } = 20;          // max value-r % (typing lage na)
    public int MaxPct { get; private set; } = 80;

    private static readonly string[] QueryNames = { "All", "Top N", "Bottom N", "Range", "Above X", "Below X" };
    private readonly List<string> categories = new List<string> { "All Categories" };
    private int categoryIndex = 0;

    // Sort: 0 Default, 1 High to Low, 2 Low to High, 3 A-Z
    public int SortIndex { get; private set; } = 0;
    private static readonly string[] SortNames  = { "Default", "High to Low", "Low to High", "A - Z" };
    private static readonly string[] SortParams = { null, "desc", "asc", "alpha" };
    public string SortName => SortNames[SortIndex];
    private TMP_Text sortButtonText;

    // PC stepper (- value +) gulo: UILayoutSetup banay, ekhane naam diye khuje wire kori
    private GameObject nStepper, minStepper, maxStepper;
    private GameObject valueLabel;   // "VALUE" label, stepper na thakle lukano
    private TMP_Text nValueText, minValueText, maxValueText;

    private readonly List<Transform> labels = new List<Transform>();
    private Coroutine currentRequest;
    private Coroutine barAnim;
    private Material barMat;

    // hover tooltip + intro
    private readonly List<GameObject> barObjs = new List<GameObject>();
    private readonly List<Color> barBaseCols = new List<Color>();
    private List<CategoryData> currentData;
    private int hoverIndex = -1;
    private GameObject tooltipRoot;
    private RectTransform tooltipRT;
    private TextMeshProUGUI tooltipText;
    private bool introDone;
    private string buildError;   // SceneEnvironment.Build fail korle error message
    [Tooltip("Debug: scene build error status line-e dekhabe. Normal-e OFF (professional look), error Console-e dekhay.")]
    [SerializeField] private bool showSceneErrorOnScreen = false;

    // Bar / Pie view
    private int chartMode = 0;                         // 0 = Bar, 1 = Pie
    private TMP_Text viewButtonText;
    private readonly List<Vector3> sliceDirs = new List<Vector3>();   // pie slice-er bahirer dik (hover explode)
    private Coroutine pieAnim;
    private int pieFocusIndex = -1;                    // selected category-r slice (pie-te highlight + bahire)
    // Click kore pin kora category (Bar <-> Pie-te thake, legend + status-e dekhay)
    private string pinnedName;
    private readonly List<Color> barOrigCols = new List<Color>();
    public string ViewName => chartMode == 0 ? "Bar" : "Pie";
    private class PcLabel { public RectTransform rt; public Vector3 world; public Vector3 local; public float tierPx; }
    private readonly List<PcLabel> pcLabels = new List<PcLabel>();
    private RectTransform pcLabelLayerRT;
    private GameObject legendRoot;
    private TextMeshProUGUI legendText;
    private TMP_Text statusText;

    public string QueryTypeName => QueryNames[QueryTypeIndex];
    public string CategoryName  => categories[categoryIndex];
    public bool VRMode => vrMode;
    public bool CalmMode { get { return styledScene && calmMode; } }   // edit-mode preview-o eta follow kore

#if UNITY_EDITOR
    private bool lastPreviewCalm;
    // Inspector-e Calm Mode tick/untick korle edit-mode preview (Play-er age-er title card) ao bodle jay
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        if (lastPreviewCalm == CalmMode) return;
        lastPreviewCalm = CalmMode;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null && !Application.isPlaying) SceneEnvironment.RefreshPreviewIfAny();
        };
    }
#endif

    // Calm mode on/off (SceneEnvironment-e rakha, Start()-e set hoy)
    private static bool Calm { get { return SceneEnvironment.Calm; } }
    // Calm mode-e rong gulo ektu soft (chokhe kom lage, tobu spasto)
    private static Color ValueColor { get { return Calm ? new Color(0.74f, 0.92f, 0.92f) : new Color(0.55f, 1f, 0.90f); } }
    private static Color PanelDark(float a) { return Calm ? new Color(0.07f, 0.09f, 0.13f, a) : new Color(0.06f, 0.04f, 0.14f, a); }

    // =========================================================
    // START
    // =========================================================
    private void Start()
    {
        if (FindFirstObjectByType<EvalLogger>() == null) gameObject.AddComponent<EvalLogger>();

        if (chartRoot == null)
            chartRoot = new GameObject("ChartRoot").transform;

        // Calm mode: Build()-er AGE set korte hobe
        SceneEnvironment.Calm = styledScene && calmMode;

        // glass room + skyline + neon platform + floating panels + bloom
        if (styledScene)
        {
            try
            {
                SceneEnvironment.Build(vrMode ? vrChartPosition : Vector3.zero,
                                       vrMode ? vrChartScale : 1f,
                                       vrMode || questLook);
                if (SceneEnvironment.LastError != null)
                {
                    buildError = "stage: " + SceneEnvironment.LastError;
                    Debug.LogWarning("[SceneEnvironment] scene built, but these stages failed: " + SceneEnvironment.LastError);
                }
                else Debug.Log("[SceneEnvironment] scene built OK");
            }
            catch (Exception e)
            {
                // Build fail hole-o UI ar data kaj korbe; error Console-e ar Hint text-e dekhabe
                Debug.LogError("[SceneEnvironment] build failed: " + e);
                buildError = e.GetType().Name + ": " + e.Message;
            }
        }

        // 3D control board: environment-er neon frame wala panel-er upor boshao (VR-e nijer VR panel ache, tai lukao)
        UILayoutSetup boardUi = UILayoutSetup.Instance;
        if (boardUi != null)
        {
            if (vrMode) boardUi.HideBoard();
            else boardUi.MountBoard(styledScene ? SceneEnvironment.ControlMount : null, Camera.main);
        }

        if (vrMode)
        {
            if (pcCanvas == null) pcCanvas = UiCanvas();
            if (pcCanvas != null && pcCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                pcCanvas.gameObject.SetActive(false);

            ImmersiveCameraController pcCam = FindFirstObjectByType<ImmersiveCameraController>();
            if (pcCam != null)
            {
                if (UnityEngine.XR.XRSettings.isDeviceActive)
                {
                    pcCam.enabled = false;               // headset / XR Device Simulator: camera XR Origin chalay
                }
                else
                {
                    // Headset nai: PC-te VR layout preview. Camera VR-er moto jayga-e boshe,
                    // WASD + right-click diye ghora jay (VR scale-er jonno dhire).
                    pcCam.ConfigureForVrPreview();
                    pcCam.FlyTo(new Vector3(0f, 1.6f, 0f), Quaternion.identity, 0.2f);
                }
            }

            if (FindFirstObjectByType<VRPanelBuilder>() == null)
                new GameObject("VRPanelBuilder").AddComponent<VRPanelBuilder>();
        }
        else
        {
            SetupPcUi();
        }

        maxBarHeightLimit = 9f;
        AutoFindMetricButtons();
        UpdateMetricButtons();
        if (buildError != null && showSceneErrorOnScreen && statusText != null)
            statusText.text = "[Scene error] " + buildError;
        if (arMode) SetAr(true);
        if (vrMode) StartCoroutine(AutoRecenterVr());     // VR: scene + chart + panel camera-r shamne ane
        StartCoroutine(LoadCategoriesThenFetch());
    }

    private void MatchDropdownTemplate(TMP_Dropdown target, TMP_Dropdown source)
    {
        if (target == null || source == null || target == source || source.template == null) return;

        RectTransform newT = Instantiate(source.template, target.transform, false);
        newT.name = "Template";

        Transform lbl = newT.Find("Viewport/Content/Item/Item Label");
        TMP_Text itemText = lbl != null ? lbl.GetComponent<TMP_Text>() : null;
        if (itemText == null) { Destroy(newT.gameObject); return; }

        RectTransform oldT = target.template;
        target.template = newT;
        target.itemText = itemText;
        Transform img = newT.Find("Viewport/Content/Item/Item Image");
        target.itemImage = img != null ? img.GetComponent<Image>() : null;

        ScrollRect sr = newT.GetComponent<ScrollRect>();
        if (sr != null) { sr.vertical = true; sr.scrollSensitivity = 25f; }

        newT.gameObject.SetActive(false);
        if (oldT != null) Destroy(oldT.gameObject);
    }

    // FIX: dropdown list khulle scroll top-e reset + template height + scroll settings
    private static void FixDropdown(TMP_Dropdown dd, float listHeight = 260f)
    {
        if (dd == null) return;

        if (dd.GetComponent<DropdownScrollFix>() == null)
            dd.gameObject.AddComponent<DropdownScrollFix>();

        if (dd.template != null)
        {
            dd.template.sizeDelta = new Vector2(dd.template.sizeDelta.x, listHeight);

            ScrollRect sr = dd.template.GetComponent<ScrollRect>();
            if (sr != null)
            {
                sr.vertical = true;
                sr.scrollSensitivity = 25f;
                sr.movementType = ScrollRect.MovementType.Clamped;
                if (sr.content != null) sr.content.pivot = new Vector2(0.5f, 1f);
            }
        }
    }

    private void SetupPcUi()
    {
        FindStatusText();
        SetupSortButton();
        SetupViewButton();
        MatchDropdownTemplate(queryTypeDropdown, categoryDropdown);

        // FIX: duita dropdown-ei scroll-top fix
        FixDropdown(categoryDropdown);
        FixDropdown(queryTypeDropdown);

        if (queryTypeDropdown != null)
        {
            queryTypeDropdown.ClearOptions();
            queryTypeDropdown.AddOptions(new List<string>(QueryNames));
            queryTypeDropdown.SetValueWithoutNotify(0);
            queryTypeDropdown.onValueChanged.RemoveListener(OnQueryTypeChanged);
            queryTypeDropdown.onValueChanged.AddListener(OnQueryTypeChanged);
        }

        // FIX: category dropdown-er listener nishchit kora
        if (categoryDropdown != null)
        {
            categoryDropdown.onValueChanged.RemoveListener(OnCategoryChanged);
            categoryDropdown.onValueChanged.AddListener(OnCategoryChanged);
        }

        SetupSteppers();
    }

    // =========================================================
    // PC STEPPERS (typing nai, headset-er moto - / +)
    // =========================================================
    // Screen-overlay canvas (bar label, tooltip, 2D legend-er jonno). 3D control board (world-space) na.
    private Canvas overlayCache;
    private Canvas UiCanvas()
    {
        if (overlayCache != null) return overlayCache;
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { overlayCache = c; return c; }
        return FindFirstObjectByType<Canvas>();
    }

    // Control element (stepper, VALUE label) kothay: 3D board-e, na thakle overlay canvas-e
    private Transform ControlRoot()
    {
        if (UILayoutSetup.Instance != null && UILayoutSetup.Instance.Board != null) return UILayoutSetup.Instance.Board;
        Canvas c = UiCanvas();
        return c != null ? c.transform : null;
    }

    private void SetupSteppers()
    {
        Transform ctrl = ControlRoot();
        if (ctrl == null) return;

        WireStepper(ctrl, "NStepper",   () => ChangeN(-1),   () => ChangeN(1),   out nStepper,   out nValueText);
        WireStepper(ctrl, "MinStepper", () => ChangeMin(-5), () => ChangeMin(5), out minStepper, out minValueText);
        WireStepper(ctrl, "MaxStepper", () => ChangeMax(-5), () => ChangeMax(5), out maxStepper, out maxValueText);

        Transform vl = ctrl.Find("Lbl_Value");
        valueLabel = vl != null ? vl.gameObject : null;

        // purono typing box gulo ar lagbe na
        foreach (string n in new[] { "NInput", "MinInput", "MaxInput" })
        {
            Transform t = ctrl.Find(n);
            if (t != null) t.gameObject.SetActive(false);
        }

        UpdateStepperUi();
    }

    private static void WireStepper(Transform canvasT, string name, UnityAction onMinus, UnityAction onPlus,
                                    out GameObject root, out TMP_Text valueText)
    {
        root = null; valueText = null;
        Transform t = canvasT.Find(name);          // Find inactive object-o khuje pay
        if (t == null) return;

        root = t.gameObject;
        Transform minus = t.Find("Minus");
        Transform plus  = t.Find("Plus");
        Transform val   = t.Find("Value/Text");

        if (minus != null) { Button b = minus.GetComponent<Button>(); b.onClick.RemoveAllListeners(); b.onClick.AddListener(onMinus); }
        if (plus  != null) { Button b = plus.GetComponent<Button>();  b.onClick.RemoveAllListeners(); b.onClick.AddListener(onPlus); }
        if (val   != null) valueText = val.GetComponent<TMP_Text>();
    }

    private void UpdateStepperUi()
    {
        bool showN   = (QueryTypeIndex == 1 || QueryTypeIndex == 2);
        bool showMin = (QueryTypeIndex == 3 || QueryTypeIndex == 4);
        bool showMax = (QueryTypeIndex == 3 || QueryTypeIndex == 5);

        if (nStepper != null)   nStepper.SetActive(showN);
        if (minStepper != null) minStepper.SetActive(showMin);
        if (maxStepper != null) maxStepper.SetActive(showMax);
        if (valueLabel != null) valueLabel.SetActive(showN || showMin || showMax);

        if (nValueText != null)   nValueText.text = TopN.ToString();
        if (minValueText != null) minValueText.text = (QueryTypeIndex == 4 ? ">" : "") + MinPct + "%";
        if (maxValueText != null) maxValueText.text = (QueryTypeIndex == 5 ? "<" : "") + MaxPct + "%";
    }

    // =========================================================
    // PC UI HANDLERS (mouse)
    // =========================================================
    public void OnCategoryChanged(int index)
    {
        categoryIndex = Mathf.Clamp(index, 0, categories.Count - 1);
        Changed();
    }

    public void OnQueryTypeChanged(int index)
    {
        QueryTypeIndex = index;
        Changed();
    }

    private void FindStatusText()
    {
        GameObject hint = GameObject.Find("Hint");
        if (hint != null) statusText = hint.GetComponent<TMP_Text>();
        if (statusText != null) statusText.color = new Color(0.88f, 0.95f, 1.00f);
        if (statusText != null)
        {
            // lomba status line (Selected: ...) panel-er bhitore fit korbe, kete jabe na
            statusText.fontSizeMax = statusText.fontSize;
            statusText.fontSizeMin = 8f;
            statusText.enableAutoSizing = true;
        }
    }

    private void UpdateStatus(int shown)
    {
        int total = Mathf.Max(categories.Count - 1, shown);
        string metric = MetricTitle();

        string q;
        switch (QueryTypeIndex)
        {
            case 1:  q = $"Top {TopN}"; break;
            case 2:  q = $"Bottom {TopN}"; break;
            case 3:  q = $"Range {MinPct}% - {MaxPct}% of max"; break;
            case 4:  q = $"Above {MinPct}% of max"; break;
            case 5:  q = $"Below {MaxPct}% of max"; break;
            default: q = "All"; break;
        }

        string text = $"Showing {shown} of {total} categories   |   {metric}   |   {q}";
        if (categoryIndex > 0) text += $"   |   {CategoryName}";
        if (SortIndex > 0) text += $"   |   Sort: {SortName}";
        if (!string.IsNullOrEmpty(pinnedName)) text += $"   |   Selected: {pinnedName}";
        if (!vrMode) text += "   |   Z/X: go around room   Left/Right: spin   L/U: lay down / stand up   Shift+Wheel or PgUp/PgDn: lift   T: auto   +/-: speed   0: reset";
        if (buildError != null && showSceneErrorOnScreen) text = "[Scene error] " + buildError + "   |   " + text;
        StatusLine = text;
        if (statusText != null) statusText.text = text;
        OnDataUpdated?.Invoke();
    }

    private string MetricTitle()
    {
        return activeMetric == "Full_time" ? "Full-time" : activeMetric;
    }

    // =========================================================
    // BUTTON ACTIONS
    // =========================================================
    public void SelectEmployed() { activeMetric = "Employed";  Changed(); }
    public void SelectFullTime() { activeMetric = "Full_time"; Changed(); }
    public void SelectMedian()   { activeMetric = "Median";    Changed(); }

    private void AutoFindMetricButtons()
    {
        if (employedButtonImage == null) employedButtonImage = FindImage("EmployedButton");
        if (fullTimeButtonImage == null) fullTimeButtonImage = FindImage("FullTimeButton");
        if (medianButtonImage   == null) medianButtonImage   = FindImage("MedianButton");
    }

    private static Image FindImage(string objName)
    {
        GameObject go = GameObject.Find(objName);
        return go != null ? go.GetComponent<Image>() : null;
    }

    private void UpdateMetricButtons()
    {
        StyleMetricButton(employedButtonImage, activeMetric == "Employed");
        StyleMetricButton(fullTimeButtonImage, activeMetric == "Full_time");
        StyleMetricButton(medianButtonImage,   activeMetric == "Median");
    }

    private static void StyleMetricButton(Image img, bool active)
    {
        if (img == null) return;
        img.color = active ? activeButtonColor : inactiveButtonColor;
        TMP_Text txt = img.GetComponentInChildren<TMP_Text>();
        if (txt != null)
        {
            txt.color = active ? activeTextColor : inactiveTextColor;
            txt.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
        }
    }

    // ---- Sort ----
    public void CycleSort(int dir)
    {
        SortIndex = (SortIndex + dir + SortNames.Length) % SortNames.Length;
        UpdateSortButton();
        Changed();
    }

    private void UpdateSortButton()
    {
        if (sortButtonText != null) sortButtonText.text = "Sort: " + SortName;
    }

    private void SetupSortButton()
    {
        GameObject go = GameObject.Find("SortButton");
        if (go == null) return;
        Button b = go.GetComponent<Button>();
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => CycleSort(1));
        sortButtonText = go.GetComponentInChildren<TMP_Text>();
        UpdateSortButton();
    }

    // ---- Bar <-> Pie ----
    private void SetupViewButton()
    {
        GameObject go = GameObject.Find("ViewButton");
        if (go == null) return;
        Button b = go.GetComponent<Button>();
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => CycleView(1));
        viewButtonText = go.GetComponentInChildren<TMP_Text>();
        UpdateViewButton();
    }

    private void UpdateViewButton()
    {
        if (viewButtonText != null) viewButtonText.text = "View: " + ViewName;
    }

    /// Bar <-> Pie. Cached data diye abar draw kore (server call lage na). Keyboard: P
    public void CycleView(int dir)
    {
        chartMode = (chartMode + 1) % 2;
        chartSpin = 0f;                  // view bodlale ghorano reset
        UpdateViewButton();
        EvalLogger.Log("view", ViewName);
        OnStateChanged?.Invoke();
        if (categoryIndex > 0) { FetchFilteredData(); return; }     // category select thakle notun data lagbe
        if (currentData != null && currentData.Count > 0)
        {
            Generate3DBars(currentData);
            UpdateStatus(currentData.Count);
        }
    }

    // ---- PC stepper + VR panel duitai eta use kore ----
    public void CycleCategory(int dir)
    {
        categoryIndex = (categoryIndex + dir + categories.Count) % categories.Count;
        Changed();
    }
    public void CycleQueryType(int dir)
    {
        QueryTypeIndex = (QueryTypeIndex + dir + QueryNames.Length) % QueryNames.Length;
        Changed();
    }
    public void ChangeN(int delta)   { TopN = Mathf.Clamp(TopN + delta, 1, 16); Changed(); }
    public void ChangeMin(int delta)
    {
        MinPct = Mathf.Clamp(MinPct + delta, 0, 95);
        if (MaxPct <= MinPct) MaxPct = Mathf.Min(100, MinPct + 5);
        Changed();
    }
    public void ChangeMax(int delta)
    {
        MaxPct = Mathf.Clamp(MaxPct + delta, 5, 100);
        if (MinPct >= MaxPct) MinPct = Mathf.Max(0, MaxPct - 5);
        Changed();
    }

    private void Changed()
    {
        EvalLogger.Log("state", $"metric={activeMetric};query={QueryTypeName};category={CategoryName};sort={SortName};view={ViewName}");
        UpdateMetricButtons();
        UpdateStepperUi();
        OnStateChanged?.Invoke();
        FetchFilteredData();
    }

    // =========================================================
    // NETWORK
    // =========================================================
    private string BaseUrl => $"http://{serverHost}:{serverPort}";

    private IEnumerator LoadCategoriesThenFetch()
    {
        using (UnityWebRequest req = UnityWebRequest.Get(BaseUrl + "/api/categories"))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                StringList list = JsonUtility.FromJson<StringList>("{\"items\":" + req.downloadHandler.text + "}");
                if (list != null && list.items != null) categories.AddRange(list.items);

                if (categoryDropdown != null)
                {
                    categoryDropdown.ClearOptions();
                    categoryDropdown.AddOptions(new List<string>(categories));
                    categoryDropdown.SetValueWithoutNotify(0);
                    categoryDropdown.RefreshShownValue();
                }
            }
            else Debug.LogWarning("Categories load failed: " + req.error);
        }

        OnStateChanged?.Invoke();
        FetchFilteredData();
    }

    public void FetchFilteredData()
    {
        if (currentRequest != null) StopCoroutine(currentRequest);
        currentRequest = StartCoroutine(GetDataFromAPI());
    }

    private string BuildUrl()
    {
        string url = $"{BaseUrl}/api/query?metric={activeMetric}";

        // Range / Above / Below: sob backend-e, max value-r % hishebe (PC o VR ek-i result)
        switch (QueryTypeIndex)
        {
            case 1: url += $"&query_type=top&n={TopN}"; break;
            case 2: url += $"&query_type=bottom&n={TopN}"; break;
            case 3: url += $"&query_type=range&min_pct={MinPct}&max_pct={MaxPct}"; break;
            case 4: url += $"&query_type=range&min_pct={MinPct}"; break;
            case 5: url += $"&query_type=range&max_pct={MaxPct}"; break;
            default: url += "&query_type=all"; break;
        }

        // Bar: category filter. Pie: filter hoy na - share shob category-r tulonay dekhate hobe (nahole 1 slice = 100%)
        if (categoryIndex > 0 && chartMode == 0)
            url += $"&category={UnityWebRequest.EscapeURL(CategoryName)}";

        if (SortParams[SortIndex] != null)
            url += "&sort=" + SortParams[SortIndex];

        return url;
    }

    private IEnumerator GetDataFromAPI()
    {
        string requestUrl = BuildUrl();
        Debug.Log("Fetching API URL: " + requestUrl);

        float t0 = Time.realtimeSinceStartup;
        using (UnityWebRequest request = UnityWebRequest.Get(requestUrl))
        {
            yield return request.SendWebRequest();
            EvalLogger.Log("api_ms", ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0", CultureInfo.InvariantCulture));

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("API Error: " + request.error);
                yield break;
            }

            DataList data = JsonUtility.FromJson<DataList>("{\"items\":" + request.downloadHandler.text + "}");

            if (data != null && data.items != null && data.items.Length > 0)
            {
                var result = new List<CategoryData>(data.items);
                Generate3DBars(result);
                UpdateStatus(result.Count);
            }
            else
            {
                Debug.LogWarning("Filter-er por kono data nai.");
                ClearChart();
                UpdateStatus(0);
            }
        }
    }

    // =========================================================
    // CHART
    // =========================================================
    private void ClearChart()
    {
        if (barAnim != null) { StopCoroutine(barAnim); barAnim = null; }
        if (pieAnim != null) { StopCoroutine(pieAnim); pieAnim = null; }
        sliceDirs.Clear();
        pieFocusIndex = -1;
        SceneEnvironment.HideLegend();
        barObjs.Clear();
        barBaseCols.Clear();
        barOrigCols.Clear();
        hoverIndex = -1;
        if (tooltipRoot != null) tooltipRoot.SetActive(false);
        if (vrTipRoot != null) vrTipRoot.SetActive(false);
        labels.Clear();
        if (legendRoot != null) legendRoot.SetActive(false);
        pcLabels.Clear();
        if (pcLabelLayerRT != null)
            for (int k = pcLabelLayerRT.childCount - 1; k >= 0; k--)
                Destroy(pcLabelLayerRT.GetChild(k).gameObject);
        if (chartRoot == null) return;
        for (int i = chartRoot.childCount - 1; i >= 0; i--)
        {
            GameObject child = chartRoot.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    private void Generate3DBars(List<CategoryData> dataList)
    {
        ClearChart();
        if (dataList == null || dataList.Count == 0) return;
        currentData = dataList;

        ApplyChartTransform();
        chartRoot.localScale = Vector3.one * (vrMode ? vrChartScale : 1f);

        if (styledScene)
        {
            SceneEnvironment.Floating = floatingCharts;
            SceneEnvironment.SetPieMode(chartMode == 1);
        }
        if (chartMode == 1) { GeneratePie(dataList); return; }

        float maxDataValue = 0f;
        foreach (var d in dataList) maxDataValue = Mathf.Max(maxDataValue, GetMetricValue(d));
        if (maxDataValue <= 0) maxDataValue = 1f;

        float heightFactor = dataList.Count <= 2 ? 0.5f : (!vrMode && dataList.Count <= 6 ? 0.65f : 1f);
        float heightLimit = maxBarHeightLimit * heightFactor;
        float scale = heightLimit / maxDataValue;

        float centerOffset = (dataList.Count - 1) * barSpacing * 0.5f;
        bool crowded = dataList.Count > 8;
        bool showNames = dataList.Count <= 6;
        var barColors = new List<Color>();
        bool usePcLabels = !vrMode && EnsurePcLabelLayer();

        // styled: glossy shared material + grow animation (Calm mode-e animation nai)
        Material mat = null;
        if (styledScene)
        {
            if (barMat == null)
                barMat = SceneEnvironment.MakeLit(Color.white, new Color(0.01f, 0.01f, 0.01f), Calm ? 0.3f : 0.9f);
            mat = barMat;
        }
        bool animate = styledScene && !Calm;
        var animBars = new List<Transform>();
        var animHeights = new List<float>();

        // Calm + onek bar: shudhu sobcheye boro bar-e label (baki info hover tooltip + legend-e). Chokhe bhir kom.
        bool declutter = Calm && crowded && hideCrowdedLabels;
        int peakIdx = 0;
        for (int p = 1; p < dataList.Count; p++)
            if (GetMetricValue(dataList[p]) > GetMetricValue(dataList[peakIdx])) peakIdx = p;

        for (int i = 0; i < dataList.Count; i++)
        {
            float value = GetMetricValue(dataList[i]);
            float h = Mathf.Max(value * scale, 0.4f);
            float x = i * barSpacing - centerOffset;
            bool showLabel = !declutter || i == peakIdx;

            GameObject bar = barPrefab != null
                ? Instantiate(barPrefab, chartRoot)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.transform.SetParent(chartRoot, false);
            bar.transform.localRotation = Quaternion.identity;
            bar.name = dataList[i].Major_category;

            if (animate)
            {
                // 0 theke uthe asbe (AnimateBars)
                bar.transform.localPosition = new Vector3(x, 0.01f, 0);
                bar.transform.localScale = new Vector3(1.4f, 0.02f, 1.4f);
                animBars.Add(bar.transform);
                animHeights.Add(h);
            }
            else
            {
                bar.transform.localPosition = new Vector3(x, h / 2f, 0);
                bar.transform.localScale = new Vector3(1.4f, h, 1.4f);
            }

            int catIdx = categories.IndexOf(dataList[i].Major_category);
            float hue = catIdx > 0 ? (float)(catIdx - 1) / Mathf.Max(1, categories.Count - 1) : (float)i / dataList.Count;

            // category onujayi alada color (legend-er sathe mile). Calm: ektu shanto palette
            Color c = PaletteColor(hue);
            barColors.Add(c);
            barObjs.Add(bar);
            barBaseCols.Add(c);
            barOrigCols.Add(c);
            if (styledScene && !Calm) SceneEnvironment.MakePool(chartRoot, new Vector3(x, 0.03f, 0f), c, 3.8f);

            Renderer r = bar.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", c);
                mpb.SetColor("_Color", c);
                if (styledScene) mpb.SetColor("_EmissionColor", c * 0.4f);
                r.SetPropertyBlock(mpb);
            }

            if (!showLabel)
            {
                // Calm: label nai (tooltip-e dekhabe)
            }
            else if (usePcLabels)
            {
                AddPcLabel(chartRoot.TransformPoint(new Vector3(x, h, 0f)),
                           showNames ? dataList[i].Major_category : null,
                           FormatValue(value), 0f);
            }
            else
            {
                float valueShift = (crowded && i % 2 == 1) ? 1.6f : 0f;
                if (Calm && !crowded && dataList.Count > 1) valueShift = (i % 2) * 1.7f;   // Calm: pasher label ekta uchu ekta nichu = overlap kom
                labels.Add(MakeBarLabel("ValueLabel", FormatValue(value), new Vector3(x, h + 0.9f + valueShift, 0),
                                        barSpacing * 2.0f, 1.4f, crowded ? 9f : 11f,
                                        ValueColor, true));
                if (showNames)
                {
                    float tierShift = (vrMode && crowded) ? (i % 2) * 2.8f : 0f;
                    if (Calm) tierShift = 1.0f + valueShift + (i % 2) * 3.0f;   // naam gulo value-er upore, pasher naam theke alada uchute
                    labels.Add(MakeBarLabel("NameLabel", dataList[i].Major_category,
                                            new Vector3(x, h + 3.3f + tierShift, 0),
                                            barSpacing * (crowded ? 2.0f : 1.7f), 2.6f, crowded ? 7.5f : 9f,
                                            Color.white));
                }
            }
        }

        if (floatingCharts) BuildAxis(maxDataValue, scale, centerOffset);

        if (styledScene)
        {
            if (animate) barAnim = StartCoroutine(AnimateBars(animBars, animHeights));

            // platform bar-er sonkhyar sathe fit + floating panel-e live data
            SceneEnvironment.FitPlatform((dataList.Count - 1) * barSpacing + 5f);

            int pn = Mathf.Min(8, dataList.Count);
            float[] norm = new float[pn];
            for (int i = 0; i < pn; i++) norm[i] = GetMetricValue(dataList[i]) / maxDataValue;

            int peak = 0;
            for (int i = 1; i < dataList.Count; i++)
                if (GetMetricValue(dataList[i]) > GetMetricValue(dataList[peak])) peak = i;

            SceneEnvironment.UpdatePanels(MetricTitle(), norm,
                dataList[peak].Major_category, FormatValue(maxDataValue));
        }

        if (!vrMode) SetupPcCamera(dataList.Count);
        UpdateLegend(dataList, barColors);
        ApplyPin();
    }

    // =========================================================
    // PIE CHART (3D extruded slices, bar-er moto same palette/glow/animation)
    // =========================================================
    private void GeneratePie(List<CategoryData> dataList)
    {
        const float R = 7f;        // pie radius
        const float SliceH = 1.4f; // slice height

        float total = 0f, maxValue = 0f;
        foreach (var d in dataList)
        {
            float v = Mathf.Max(0f, GetMetricValue(d));
            total += v;
            maxValue = Mathf.Max(maxValue, v);
        }
        if (total <= 0f) total = 1f;
        if (maxValue <= 0f) maxValue = 1f;

        if (barMat == null)
            barMat = SceneEnvironment.MakeLit(Color.white, new Color(0.01f, 0.01f, 0.01f), Calm ? 0.3f : 0.9f);

        bool crowded = dataList.Count > 8;
        bool showNames = dataList.Count <= 6;
        bool usePcLabels = !vrMode && EnsurePcLabelLayer();

        var barColors = new List<Color>();
        var slices = new List<Transform>();
        float start = 0f;

        for (int i = 0; i < dataList.Count; i++)
        {
            float value = Mathf.Max(0f, GetMetricValue(dataList[i]));
            float frac = value / total;
            float a0 = start * Mathf.PI * 2f;
            float a1 = (start + frac) * Mathf.PI * 2f;
            float mid = (a0 + a1) * 0.5f;
            start += frac;

            GameObject slice = new GameObject(dataList[i].Major_category);
            slice.transform.SetParent(chartRoot, false);
            slice.transform.localPosition = Vector3.zero;

            Mesh mesh = BuildSliceMesh(a0, a1, R, SliceH);
            slice.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = slice.AddComponent<MeshRenderer>();
            mr.sharedMaterial = barMat;
            slice.AddComponent<MeshCollider>().sharedMesh = mesh;

            // bar-er sathe same color mapping (legend-er sathe mile)
            int catIdx = categories.IndexOf(dataList[i].Major_category);
            float hue = catIdx > 0 ? (float)(catIdx - 1) / Mathf.Max(1, categories.Count - 1) : (float)i / dataList.Count;
            Color c = PaletteColor(hue);

            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            if (styledScene) mpb.SetColor("_EmissionColor", c * 0.65f);      // pie top face bar-er moto ujjwal
            mr.SetPropertyBlock(mpb);

            // Category select kora thakle: oi slice bahire pop kore, baki gulo halka (dim)
            bool focus = categoryIndex > 0 && dataList[i].Major_category == CategoryName;
            bool dim = categoryIndex > 0 && !focus;
            Color shown = dim ? Color.Lerp(c, new Color(0.25f, 0.22f, 0.35f), 0.55f) : c;
            if (dim)
            {
                mpb.SetColor("_BaseColor", shown);
                mpb.SetColor("_Color", shown);
                if (styledScene) mpb.SetColor("_EmissionColor", shown * 0.25f);
                mr.SetPropertyBlock(mpb);
            }

            barColors.Add(c);                      // legend-e asol color
            barObjs.Add(slice);
            barBaseCols.Add(shown);                // hover restore-e dim color
            barOrigCols.Add(c);
            Vector3 dir = new Vector3(Mathf.Sin(mid), 0f, Mathf.Cos(mid));
            sliceDirs.Add(dir);
            slices.Add(slice.transform);
            if (focus)
            {
                pieFocusIndex = i;
                slice.transform.localPosition = dir * 0.9f + Vector3.up * 0.35f;
            }

            // percent label (naam shudhu kom category hole, baki-ta legend-e)
            string pctText = (frac * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%";
            Vector3 lp = dir * (R + 1.1f) + Vector3.up * (SliceH * 0.6f);
            // Calm: khub chhoto slice (<3%) er label ekshathe goliye jay, tai nai (hover tooltip-e share dekhay). hideCrowdedLabels ON hole <6%
            float minFrac = (hideCrowdedLabels && crowded) ? 0.06f : 0.03f;
            bool showPct = !Calm || frac >= minFrac || focus;
            if (!showPct)
            {
            }
            else if (usePcLabels)
            {
                AddPcLabel(chartRoot.TransformPoint(lp),
                           (showNames || focus) ? dataList[i].Major_category : null, pctText, 0f);
            }
            else
            {
                labels.Add(MakeBarLabel("ValueLabel", pctText, lp + Vector3.up * 0.8f, 5f, 1.4f,
                                        crowded ? 9f : 11f, ValueColor, true));
                if (showNames)
                    labels.Add(MakeBarLabel("NameLabel", dataList[i].Major_category, lp + Vector3.up * 2.6f,
                                            6f, 2.6f, 8f, Color.white));
            }
        }

        if (!Calm) pieAnim = StartCoroutine(AnimatePie(slices));      // Calm: slice ghure ashe na

        if (styledScene)
        {
            SceneEnvironment.FitPlatform(16f);

            int pn = Mathf.Min(8, dataList.Count);
            float[] norm = new float[pn];
            for (int i = 0; i < pn; i++) norm[i] = Mathf.Max(0f, GetMetricValue(dataList[i])) / maxValue;

            int peak = 0;
            for (int i = 1; i < dataList.Count; i++)
                if (GetMetricValue(dataList[i]) > GetMetricValue(dataList[peak])) peak = i;

            // Peak panel pie-te-o thakbe (bar chart-er moto), baam-er panel-e mini pie
            SceneEnvironment.UpdatePanels(MetricTitle(), norm,
                dataList[peak].Major_category, FormatValue(maxValue));

            float[] shares = new float[dataList.Count];
            for (int i = 0; i < dataList.Count; i++)
                shares[i] = Mathf.Max(0f, GetMetricValue(dataList[i])) / total;
            SceneEnvironment.UpdateMiniPie(shares, barColors.ToArray());
        }

        if (!vrMode) SetupPcCamera(dataList.Count);
        UpdateLegend(dataList, barColors);
        ApplyPin();
    }

    /// Pie-r ekta slice: top + bahirer deyal + dui pasher deyal (angle radian, 0 = +z, clockwise)
    private static Mesh BuildSliceMesh(float a0, float a1, float radius, float height)
    {
        float gap = Mathf.Min(0.012f, (a1 - a0) * 0.2f);   // slice-er majhe soru fak
        a0 += gap;
        a1 -= gap;
        if (a1 <= a0) a1 = a0 + 0.001f;

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();

        int seg = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) * Mathf.Rad2Deg / 4f));

        Vector3 Pt(float a, float y) { return new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius); }
        Vector3 Out(float a) { return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); }

        // winding automatic: normal-er dike face thik kore
        void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 n0, Vector3 n1, Vector3 n2)
        {
            Vector3 face = Vector3.Cross(p1 - p0, p2 - p0);
            int b = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2);
            norms.Add(n0); norms.Add(n1); norms.Add(n2);
            if (Vector3.Dot(face, n0 + n1 + n2) >= 0f) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); }
            else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); }
        }

        Vector3 up = Vector3.up;
        Vector3 centerTop = new Vector3(0f, height, 0f);
        Vector3 centerBot = Vector3.zero;

        for (int k = 0; k < seg; k++)
        {
            float t0 = Mathf.Lerp(a0, a1, (float)k / seg);
            float t1 = Mathf.Lerp(a0, a1, (float)(k + 1) / seg);

            // top
            Tri(centerTop, Pt(t0, height), Pt(t1, height), up, up, up);

            // bahirer deyal (smooth normal)
            Vector3 n0 = Out(t0), n1 = Out(t1);
            Tri(Pt(t1, height), Pt(t0, height), Pt(t0, 0f), n1, n0, n0);
            Tri(Pt(t1, height), Pt(t0, 0f), Pt(t1, 0f), n1, n0, n1);
        }

        // dui pasher deyal
        Vector3 sn0 = new Vector3(-Mathf.Cos(a0), 0f, Mathf.Sin(a0));
        Tri(centerBot, centerTop, Pt(a0, height), sn0, sn0, sn0);
        Tri(centerBot, Pt(a0, height), Pt(a0, 0f), sn0, sn0, sn0);

        Vector3 sn1 = new Vector3(Mathf.Cos(a1), 0f, -Mathf.Sin(a1));
        Tri(centerBot, centerTop, Pt(a1, height), sn1, sn1, sn1);
        Tri(centerBot, Pt(a1, height), Pt(a1, 0f), sn1, sn1, sn1);

        Mesh m = new Mesh();
        m.name = "PieSlice";
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    // slice gulo ekta ekta kore bare + ghure ashe (bar-er moto stagger + ease-out)
    private IEnumerator AnimatePie(List<Transform> slices)
    {
        const float dur = 0.8f;
        const float stagger = 0.05f;
        float total = dur + slices.Count * stagger;
        float t = 0f;

        while (t < total)
        {
            t += Time.deltaTime;
            for (int i = 0; i < slices.Count; i++)
            {
                if (slices[i] == null) continue;
                float k = Mathf.Clamp01((t - i * stagger) / dur);
                float e = 1f - Mathf.Pow(1f - k, 3f);
                float s = Mathf.Max(e, 0.01f);
                slices[i].localScale = new Vector3(s, s, s);
                slices[i].localRotation = Quaternion.Euler(0f, (1f - e) * -50f, 0f);
            }
            yield return null;
        }

        for (int i = 0; i < slices.Count; i++)
        {
            if (slices[i] == null) continue;
            slices[i].localScale = Vector3.one;
            slices[i].localRotation = Quaternion.identity;
        }
        pieAnim = null;
    }

    // bar gulo ekta ekta kore uthe ashe (stagger + ease-out)
    private IEnumerator AnimateBars(List<Transform> bars, List<float> heights)
    {
        const float dur = 0.7f;
        const float stagger = 0.04f;
        float total = dur + bars.Count * stagger;
        float t = 0f;

        while (t < total)
        {
            t += Time.deltaTime;
            for (int i = 0; i < bars.Count; i++)
            {
                if (bars[i] == null) continue;
                float k = Mathf.Clamp01((t - i * stagger) / dur);
                float e = 1f - Mathf.Pow(1f - k, 3f);
                float hh = Mathf.Max(heights[i] * e, 0.02f);
                Vector3 s = bars[i].localScale;
                s.y = hh;
                bars[i].localScale = s;
                Vector3 p = bars[i].localPosition;
                p.y = hh * 0.5f;
                bars[i].localPosition = p;
            }
            yield return null;
        }

        for (int i = 0; i < bars.Count; i++)
        {
            if (bars[i] == null) continue;
            Vector3 s = bars[i].localScale; s.y = heights[i]; bars[i].localScale = s;
            Vector3 p = bars[i].localPosition; p.y = heights[i] * 0.5f; bars[i].localPosition = p;
        }
        barAnim = null;
    }

    // Category-r color. Calm mode: kom hue (teal -> blue -> soft violet), kom saturation = chokhe kom lage.
    private Color PaletteColor(float hue)
    {
        if (Calm) return Color.HSVToRGB(Mathf.Lerp(0.50f, 0.78f, hue), 0.42f, 0.95f);
        return styledScene
            ? Color.HSVToRGB(Mathf.Lerp(0.45f, 0.87f, hue), 0.5f, 1f)
            : Color.HSVToRGB(hue, 0.8f, 0.95f);
    }

    private string FormatValue(float v)
    {
        return v.ToString("N0", CultureInfo.InvariantCulture);
    }

    // =========================================================
    // LEGEND (PC)
    // =========================================================
    private void EnsureLegend()
    {
        if (legendRoot != null) return;

        Canvas canvas = UiCanvas();
        if (canvas == null) return;

        legendRoot = new GameObject("Legend", typeof(RectTransform), typeof(Image));
        RectTransform rt = legendRoot.GetComponent<RectTransform>();
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-36f, -200f);     // toolbar-er niche

        Image bg = legendRoot.GetComponent<Image>();
        bg.color = PanelDark(0.93f);
        bg.raycastTarget = true;

        GameObject tgo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform trt = tgo.GetComponent<RectTransform>();
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(24f, 16f);
        trt.offsetMax = new Vector2(-24f, -16f);

        legendText = tgo.GetComponent<TextMeshProUGUI>();
        legendText.fontSize = 23;
        legendText.color = Color.white;
        legendText.alignment = TextAlignmentOptions.TopLeft;
        legendText.textWrappingMode = TextWrappingModes.NoWrap;
        legendText.overflowMode = TextOverflowModes.Ellipsis;
        legendText.raycastTarget = false;
    }

    private void UpdateLegend(List<CategoryData> data, List<Color> colors)
    {
        bool show = (!vrMode || styledScene) && data.Count > 6;

        // Styled scene-e: floating glass legend (Pic 4/5-er moto neon frame + float)
        if (styledScene && SceneEnvironment.Root != null)
        {
            if (legendRoot != null) legendRoot.SetActive(false);   // purono 2D overlay lukao
            if (!show) { SceneEnvironment.HideLegend(); return; }

            string[] names = new string[data.Count];
            string[] vals = new string[data.Count];
            for (int i = 0; i < data.Count; i++)
            {
                names[i] = (data[i].Major_category == pinnedName ? "» " : "") + data[i].Major_category;
                vals[i] = FormatValue(GetMetricValue(data[i]));
            }
            SceneEnvironment.UpdateLegend(names, vals, colors.ToArray(),
                chartMode == 1 ? "SHARE BY CATEGORY" : "CATEGORIES");
            return;
        }

        if (!show) { if (legendRoot != null) legendRoot.SetActive(false); return; }

        EnsureLegend();
        if (legendRoot == null || legendText == null) return;
        legendRoot.SetActive(true);

        const float lineH = 36f;
        legendRoot.GetComponent<RectTransform>().sizeDelta = new Vector2(640f, data.Count * lineH + 32f);

        var sb = new System.Text.StringBuilder();
        sb.Append("<line-height=36>");
        for (int i = 0; i < data.Count; i++)
        {
            string hex = ColorUtility.ToHtmlStringRGB(colors[i]);
            sb.Append("<mark=#").Append(hex).Append("FF>   </mark>");
            sb.Append("<pos=44><color=#7CFFE0><b>").Append(FormatValue(GetMetricValue(data[i]))).Append("</b></color>");
            sb.Append("<pos=178>").Append(data[i].Major_category == pinnedName ? "» " : "").Append(data[i].Major_category);
            if (i < data.Count - 1) sb.Append('\n');
        }
        legendText.text = sb.ToString();
    }

    // =========================================================
    // PC BAR LABEL (screen-space UI pill)
    // =========================================================
    private bool EnsurePcLabelLayer()
    {
        if (pcLabelLayerRT != null) return true;

        Canvas canvas = UiCanvas();
        if (canvas == null) return false;

        GameObject go = new GameObject("BarLabels", typeof(RectTransform));
        pcLabelLayerRT = go.GetComponent<RectTransform>();
        pcLabelLayerRT.SetParent(canvas.transform, false);
        pcLabelLayerRT.anchorMin = Vector2.zero;
        pcLabelLayerRT.anchorMax = Vector2.one;
        pcLabelLayerRT.offsetMin = Vector2.zero;
        pcLabelLayerRT.offsetMax = Vector2.zero;
        pcLabelLayerRT.SetAsFirstSibling();
        return true;
    }

    private void AddPcLabel(Vector3 worldAnchor, string nameText, string valueText, float tierPx)
    {
        GameObject go = new GameObject("BarLabel", typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(pcLabelLayerRT, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0f);

        Image bg = go.GetComponent<Image>();
        bg.color = PanelDark(0.93f);
        bg.raycastTarget = false;

        GameObject tgo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform trt = tgo.GetComponent<RectTransform>();
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(14f, 8f);
        trt.offsetMax = new Vector2(-14f, -8f);

        TextMeshProUGUI t = tgo.GetComponent<TextMeshProUGUI>();
        t.fontSize = 30;
        t.fontStyle = FontStyles.Bold;
        t.color = ValueColor;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        t.text = string.IsNullOrEmpty(nameText)
            ? valueText
            : $"<size=24><color=#FFFFFF>{nameText}</color></size>\n{valueText}";

        Vector2 pref = t.GetPreferredValues(t.text, 280f, 0f);
        rt.sizeDelta = new Vector2(pref.x + 28f, pref.y + 16f);

        // local position rakhi: chart ghurle label-o shathe shathe ghore
        Vector3 localAnchor = chartRoot != null ? chartRoot.InverseTransformPoint(worldAnchor) : worldAnchor;
        pcLabels.Add(new PcLabel { rt = rt, world = worldAnchor, local = localAnchor, tierPx = tierPx });
    }

    private readonly List<Rect> placedRects = new List<Rect>();

    private void UpdatePcLabels(Camera cam)
    {
        if (pcLabels.Count == 0 || pcLabelLayerRT == null) return;
        placedRects.Clear();

        for (int i = 0; i < pcLabels.Count; i++)
        {
            PcLabel l = pcLabels[i];
            if (l.rt == null) continue;

            Vector3 wp = chartRoot != null ? chartRoot.TransformPoint(l.local) : l.world;
            Vector3 sp = cam.WorldToScreenPoint(wp);
            if (sp.z <= 0f) { l.rt.gameObject.SetActive(false); continue; }
            l.rt.gameObject.SetActive(true);

            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(pcLabelLayerRT, sp, null, out local))
                continue;

            Vector2 size = l.rt.sizeDelta;
            Rect r = new Rect(local.x - size.x * 0.5f, local.y + 12f + l.tierPx, size.x, size.y);

            for (int guard = 0; guard < 24; guard++)
            {
                bool moved = false;
                for (int k = 0; k < placedRects.Count; k++)
                {
                    if (r.Overlaps(placedRects[k]))
                    {
                        r.y = placedRects[k].yMax + 4f;
                        moved = true;
                    }
                }
                if (!moved) break;
            }

            l.rt.anchoredPosition = new Vector2(local.x, r.y);
            placedRects.Add(r);
        }
    }

    private Transform MakeBarLabel(string objName, string text, Vector3 localPos, float width, float height, float fontSize, Color color, bool pill = false)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(chartRoot, false);
        go.transform.localPosition = localPos;

        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = new Vector2(width, height);
        t.enableAutoSizing = false;
        t.fontSize = fontSize;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Bottom;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.color = color;
        if (pill)
        {
            t.outlineWidth = 0f;
            t.text = "<mark=" + (Calm ? "#10161FDD" : "#0E0820DD") + ">  " + text + "  </mark>";
        }
        else
        {
            t.outlineWidth = 0.3f;
            t.outlineColor = new Color32(0, 0, 0, 255);
            t.text = text;
        }
        return go.transform;
    }

    private void SetupPcCamera(int barCount)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        float width = Mathf.Max(0, barCount - 1) * barSpacing + barSpacing * 2.5f;
        float vHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float dist = (width * 0.5f) / (vHalf * Mathf.Max(cam.aspect, 0.5f)) * 1.15f;
        dist = Mathf.Max(dist, 22f);

        Vector3 pos = new Vector3(0f, maxBarHeightLimit * 0.45f, -dist);
        Quaternion rot = Quaternion.Euler(-10f, 0f, 0f);

        if (chartMode == 1)
        {
            // pie: kachhe theke, upor theke ektu niche-r dike takiye (top face dekha jay)
            dist = 24f;
            pos = new Vector3(0f, 12f, -dist);
            rot = Quaternion.Euler(12f, 0f, 0f);
        }

        if (floatingCharts)
        {
            if (chartMode == 1) { pos = new Vector3(0f, PieLift, -26f); rot = Quaternion.identity; }   // khara pie shamne theke
            else pos.y += BarLift;
        }

        // ImmersiveCameraController thakle smooth glide + yaw/pitch sync hoy
        ImmersiveCameraController ctrl = cam.GetComponent<ImmersiveCameraController>();
        if (ctrl != null && ctrl.enabled)
        {
            if (Calm && !introDone)
            {
                // Calm: prothombar camera shathe shathe boshe, kono cinematic intro nai (dizziness kom)
                introDone = true;
                ctrl.SnapTo(pos, rot);
            }
            else if (!introDone && styledScene)
            {
                // prothombar: upor theke dhire dhire nime ashe (cinematic intro)
                introDone = true;
                cam.transform.SetPositionAndRotation(new Vector3(0f, 32f, -dist * 1.5f), Quaternion.Euler(26f, 0f, 0f));
                ctrl.FlyTo(pos, rot, 3.5f);
            }
            else ctrl.FlyTo(pos, rot);
        }
        else cam.transform.SetPositionAndRotation(pos, rot);
    }

    // =========================================================
    // HOVER (PC): bar-e mouse nile highlight + tooltip
    // =========================================================
    private void Update()
    {
        Keyboard arKb = Keyboard.current;
        if (arKb != null && arKb.bKey.wasPressedThisFrame) SetAr(!arMode);   // B = AR on/off

        if (arKb != null)
        {
            if (arKb.fKey.wasPressedThisFrame) ToggleFloating();              // F = floating on/off
            if (arKb.rKey.wasPressedThisFrame) chartAutoSpin = !chartAutoSpin; // R = chart auto ghora on/off

            // Left / Right arrow = graph nijer axis-e jaygay ghore (chaka-r moto)
            float spinIn = (arKb.rightArrowKey.isPressed ? 1f : 0f) - (arKb.leftArrowKey.isPressed ? 1f : 0f);
            // Z / X = graph room-er char dike gol gol ghure (pura 360)
            float orbitIn = (arKb.xKey.isPressed ? 1f : 0f) - (arKb.zKey.isPressed ? 1f : 0f);

            if (arKb.tKey.wasPressedThisFrame) orbitAuto = !orbitAuto;                     // T = auto room-er char dike ghora on/off
            if (arKb.equalsKey.wasPressedThisFrame || arKb.numpadPlusKey.wasPressedThisFrame)
                orbitSpeed = Mathf.Min(orbitSpeed + 15f, 240f);                             // + = druto
            if (arKb.minusKey.wasPressedThisFrame || arKb.numpadMinusKey.wasPressedThisFrame)
                orbitSpeed = Mathf.Max(orbitSpeed - 15f, 15f);                              // - = dhire
            if (arKb.digit0Key.wasPressedThisFrame)                                        // 0 = shob reset
            {
                chartSpin = 0f; camOrbit = 0f; spinVel = 0f; orbitVel = 0f; orbitAuto = false; layDown = false; liftTarget = 0f;
                if (currentData != null) ApplyChartTransform();
            }

            if (arKb.lKey.wasPressedThisFrame) layDown = true;     // L = bar / pie duitai shuye dao
            if (arKb.uKey.wasPressedThisFrame) layDown = false;    // U = abar uthao (khara kore dao)

            // smooth start/stop: speed dhire dhire barhe/kome, professional dekhay
            float spinTarget  = spinIn * 120f + (chartAutoSpin ? 12f : 0f);
            float orbitTarget = orbitIn * orbitSpeed + (orbitAuto ? orbitSpeed * 0.5f : 0f);
            spinVel  = Mathf.MoveTowards(spinVel,  spinTarget,  480f * Time.deltaTime);
            orbitVel = Mathf.MoveTowards(orbitVel, orbitTarget, orbitSpeed * 4f * Time.deltaTime);

            if (currentData != null && (Mathf.Abs(spinVel) > 0.01f || Mathf.Abs(orbitVel) > 0.01f))
            {
                chartSpin = Mathf.Repeat(chartSpin + spinVel  * Time.deltaTime, 360f);
                camOrbit  = Mathf.Repeat(camOrbit  + orbitVel * Time.deltaTime, 360f);
                ApplyChartTransform();
            }
        }

        // Upore uthano / namano: Shift + mouse wheel (UI-r upor na thakle) ba PageUp / PageDown
        if (arKb != null)
        {
            float liftIn = 0f;
            Mouse lm = Mouse.current;
            bool overUiNow = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (lm != null && !overUiNow && arKb.leftShiftKey.isPressed)
            {
                float wheel = lm.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) liftTarget += Mathf.Sign(wheel) * 2f;
            }
            if (arKb.pageUpKey.isPressed)   liftIn += 1f;
            if (arKb.pageDownKey.isPressed) liftIn -= 1f;
            liftTarget = Mathf.Clamp(liftTarget + liftIn * 12f * Time.deltaTime, 0f, 30f);
        }
        if (!Mathf.Approximately(liftOffset, liftTarget))
        {
            liftOffset = Mathf.Lerp(liftOffset, liftTarget, 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (Mathf.Abs(liftOffset - liftTarget) < 0.01f) liftOffset = liftTarget;
            if (currentData != null) ApplyChartTransform();
        }

        // shuano / uthano animation (smooth, ~0.8 sec)
        float tiltGoal = layDown ? 1f : 0f;
        if (!Mathf.Approximately(tiltT, tiltGoal))
        {
            tiltT = Mathf.MoveTowards(tiltT, tiltGoal, Time.deltaTime / 0.8f);
            if (currentData != null) ApplyChartTransform();
        }

        if (vrMode)
        {
            if (vrPanel == null) vrPanel = FindFirstObjectByType<VRPanelBuilder>();
            VRController.Poll(Camera.main, vrPanel);     // controller ray (XR Device Simulator / Quest)
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) RecenterVr();   // H = shob camera-r shamne anao
            HandleGaze();
            HandleSelectInput();
            return;
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.pKey.wasPressedThisFrame) CycleView(1);   // P = Bar <-> Pie

        HandleHover();
        HandleSelectInput();
    }

    private void HandleHover()
    {
        Camera cam = Camera.main;
        Mouse mouse = Mouse.current;
        int found = -1;

        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (cam != null && mouse != null && barObjs.Count > 0 && !overUi)
        {
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                Transform tt = hit.collider.transform;
                while (tt != null && found < 0)
                {
                    found = barObjs.IndexOf(tt.gameObject);
                    tt = tt.parent;
                }
            }
        }

        if (found != hoverIndex)
        {
            SetHover(hoverIndex, false);
            hoverIndex = found;
            SetHover(found, true);
            ShowTooltip(found);
        }

        if (hoverIndex >= 0 && mouse != null) MoveTooltip(mouse.position.ReadValue());
    }

    private void SetHover(int i, bool on)
    {
        if (i < 0 || i >= barObjs.Count || barObjs[i] == null) return;

        GameObject bar = barObjs[i];
        if (chartMode == 1 && i < sliceDirs.Count)
        {
            // pie: slice bahire + ektu upore pop kore
            Vector3 popped = sliceDirs[i] * 0.9f + Vector3.up * 0.35f;
            Vector3 rest = (i == pieFocusIndex || IsPinned(i)) ? popped : Vector3.zero;
            bar.transform.localPosition = on ? popped + sliceDirs[i] * 0.3f : rest;
        }
        else
        {
            Vector3 s = bar.transform.localScale;
            float w = on ? 1.65f : (IsPinned(i) ? 1.55f : 1.4f);
            bar.transform.localScale = new Vector3(w, s.y, w);
        }

        Renderer r = bar.GetComponent<Renderer>();
        if (r == null) return;

        Color c = barBaseCols[i];
        Color shown = on ? Color.Lerp(c, Color.white, 0.25f) : c;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", shown);
        mpb.SetColor("_Color", shown);
        if (styledScene) mpb.SetColor("_EmissionColor", c * (on ? 1.3f : (IsPinned(i) ? 1.0f : (chartMode == 1 ? 0.65f : 0.4f))));
        r.SetPropertyBlock(mpb);
    }

    // =========================================================
    // PIN / LINK: bar ba slice-e click korle category pin hoy (Mouse left click / VR-preview-e Space).
    // C = pin muche dao. Bar <-> Pie switch korleo pin thake, legend-e » diye dekhay, status line-e "Selected".
    // =========================================================
    private bool IsPinned(int i)
    {
        return !string.IsNullOrEmpty(pinnedName) && currentData != null && i >= 0 && i < currentData.Count
               && currentData[i].Major_category == pinnedName;
    }

    private void HandleSelectInput()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool select = (vrMode && VRController.Active)
            ? VRController.TriggerDown                                   // controller trigger
            : ((mouse != null && mouse.leftButton.wasPressedThisFrame)
               || (vrMode && kb != null && kb.spaceKey.wasPressedThisFrame));
        if (select && hoverIndex >= 0) TogglePin(hoverIndex);
        if (vrMode && VRController.Active && VRController.GripDown) ClearPin();   // grip = pin muche dao
        if (kb != null && kb.cKey.wasPressedThisFrame) ClearPin();
    }

    private void TogglePin(int i)
    {
        if (currentData == null || i < 0 || i >= currentData.Count) return;
        string n = currentData[i].Major_category;
        if (string.IsNullOrEmpty(n)) return;
        pinnedName = (pinnedName == n) ? null : n;
        PinChanged();
    }

    private void ClearPin()
    {
        if (pinnedName == null) return;
        pinnedName = null;
        PinChanged();
    }

    private void PinChanged()
    {
        EvalLogger.Log("pin", pinnedName ?? "none");
        ApplyPin();
        if (currentData != null)
        {
            if (barOrigCols.Count == currentData.Count) UpdateLegend(currentData, barOrigCols);
            UpdateStatus(currentData.Count);
        }
        OnStateChanged?.Invoke();
    }

    private void ApplyPin()
    {
        if (currentData == null) return;
        bool any = !string.IsNullOrEmpty(pinnedName);
        int n = Mathf.Min(barObjs.Count, Mathf.Min(barOrigCols.Count, currentData.Count));
        for (int i = 0; i < n; i++)
        {
            if (barObjs[i] == null) continue;
            string cat = currentData[i].Major_category;
            bool pinned = any && cat == pinnedName;
            bool dim = !pinned && (any || (chartMode == 1 && categoryIndex > 0 && cat != CategoryName));
            Color o = barOrigCols[i];
            barBaseCols[i] = dim ? Color.Lerp(o, new Color(0.25f, 0.22f, 0.35f), 0.35f) : o;   // pin-er dim ektu halka
            SetHover(i, i == hoverIndex);
        }
    }

    // =========================================================
    // VR RECENTER: pura scene (room + chart + panel) camera-r shamne 3m-e boshay.
    // Auto 1.5 sec pore ekbar hoy, ar H key chaple abar hoy.
    // =========================================================
    public void RecenterVr()
    {
        Camera cam = Camera.main;
        if (!vrMode || cam == null || chartRoot == null) return;

        Vector3 fwd = cam.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 pos = cam.transform.position + fwd * 3.0f;
        pos.y = Mathf.Max(0f, cam.transform.position.y - 1.4f);       // floor-e
        vrChartPosition = pos;
        vrChartRot = Quaternion.LookRotation(fwd);

        if (SceneEnvironment.Root != null)
        {
            SceneEnvironment.Root.position = pos;
            SceneEnvironment.Root.rotation = vrChartRot;
        }
        if (vrPanel != null) vrPanel.Recenter();

        if (currentData != null && currentData.Count > 0) Generate3DBars(currentData);
        else chartRoot.SetPositionAndRotation(pos, vrChartRot);
    }

    private IEnumerator AutoRecenterVr()
    {
        yield return new WaitForSeconds(1.5f);
        RecenterVr();
    }

    private void EnsureTooltip()
    {
        if (tooltipRoot != null) return;

        Canvas canvas = UiCanvas();
        if (canvas == null) return;

        tooltipRoot = new GameObject("BarTooltip", typeof(RectTransform), typeof(Image));
        tooltipRT = tooltipRoot.GetComponent<RectTransform>();
        tooltipRT.SetParent(canvas.transform, false);
        tooltipRT.anchorMin = tooltipRT.anchorMax = new Vector2(0.5f, 0.5f);
        tooltipRT.pivot = new Vector2(0f, 0f);

        Image bg = tooltipRoot.GetComponent<Image>();
        bg.color = PanelDark(0.95f);
        bg.raycastTarget = false;

        // neon purple border
        GameObject b = new GameObject("Border", typeof(RectTransform), typeof(Image));
        RectTransform brt = b.GetComponent<RectTransform>();
        brt.SetParent(tooltipRT, false);
        brt.anchorMin = Vector2.zero; brt.anchorMax = new Vector2(0f, 1f);
        brt.pivot = new Vector2(0f, 0.5f);
        brt.sizeDelta = new Vector2(6f, 0f);
        Image bi = b.GetComponent<Image>();
        bi.color = Calm ? new Color(0.55f, 0.75f, 0.78f) : new Color(0.25f, 1f, 0.85f);
        bi.raycastTarget = false;

        GameObject tgo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform trt = tgo.GetComponent<RectTransform>();
        trt.SetParent(tooltipRT, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(22f, 12f);
        trt.offsetMax = new Vector2(-18f, -12f);

        tooltipText = tgo.GetComponent<TextMeshProUGUI>();
        tooltipText.fontSize = 26;
        tooltipText.color = Color.white;
        tooltipText.alignment = TextAlignmentOptions.TopLeft;
        tooltipText.textWrappingMode = TextWrappingModes.NoWrap;
        tooltipText.raycastTarget = false;
    }

    // Tooltip-er text (PC UI ar VR 3D tooltip duitai eta use kore)
    private string BuildTooltipText(int i)
    {
        CategoryData d = currentData[i];
        const string k = "<color=#7CFFE0>";

        // API shudhu selected metric pathay, tai baki field 0 ashe.
        // 0 dekhano na - shudhu real data + ei data theke hishab kora logical jinish dekhai.
        float value = GetMetricValue(d);
        float total = 0f, peak = 0f;
        int rank = 1;
        foreach (CategoryData o in currentData)
        {
            float ov = GetMetricValue(o);
            total += ov;
            peak = Mathf.Max(peak, ov);
            if (ov > value) rank++;
        }
        float avg = total / Mathf.Max(1, currentData.Count);

        string metricName = activeMetric == "Employed" ? "Employed"
                          : activeMetric == "Full_time" ? "Full-time" : "Median salary";

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append("<size=115%><b>").Append(d.Major_category).Append("</b></size>\n");
        sb.Append(k).Append(metricName).Append("</color><pos=9em><b>").Append(FormatValue(value)).Append("</b>\n");
        sb.Append(k).Append("Rank</color><pos=9em>#").Append(rank).Append(" of ").Append(currentData.Count).Append('\n');

        if (avg > 0f)
        {
            float vsAvg = (value / avg - 1f) * 100f;
            sb.Append(k).Append("vs average</color><pos=9em>")
              .Append(vsAvg >= 0f ? "+" : "").Append(vsAvg.ToString("0.0", CultureInfo.InvariantCulture)).Append("%\n");
        }
        if (peak > 0f)
            sb.Append(k).Append("% of peak</color><pos=9em>")
              .Append((value / peak * 100f).ToString("0", CultureInfo.InvariantCulture)).Append("%\n");
        if (chartMode == 1 && total > 0f)
            sb.Append(k).Append("Share</color><pos=9em>")
              .Append((value / total * 100f).ToString("0.0", CultureInfo.InvariantCulture)).Append("%\n");

        // Baki metric gulo: API diye thakle (0 na hole) dekhao
        if (activeMetric != "Employed" && d.Employed > 0f)
            sb.Append(k).Append("Employed</color><pos=9em>").Append(d.Employed.ToString("N0", CultureInfo.InvariantCulture)).Append('\n');
        if (activeMetric != "Full_time" && d.Full_time > 0f)
            sb.Append(k).Append("Full-time</color><pos=9em>").Append(d.Full_time.ToString("N0", CultureInfo.InvariantCulture)).Append('\n');
        if (activeMetric != "Median" && d.Median > 0f)
            sb.Append(k).Append("Median</color><pos=9em>").Append(d.Median.ToString("N0", CultureInfo.InvariantCulture)).Append('\n');
        if (d.Unemployment_rate > 0f)
        {
            float ur = d.Unemployment_rate <= 1f ? d.Unemployment_rate * 100f : d.Unemployment_rate;
            sb.Append(k).Append("Unemployment</color><pos=9em>").Append(ur.ToString("0.0", CultureInfo.InvariantCulture)).Append("%\n");
        }

        string t = sb.ToString().TrimEnd('\n');
        return t;
    }

    private void ShowTooltip(int i)
    {
        if (i < 0 || currentData == null || i >= currentData.Count)
        {
            if (tooltipRoot != null) tooltipRoot.SetActive(false);
            return;
        }

        EnsureTooltip();
        if (tooltipRoot == null) return;

        string t = BuildTooltipText(i);

        tooltipText.text = t;
        Vector2 pref = tooltipText.GetPreferredValues(t, 2000f, 0f);
        // <pos> offset preferred width-e dhora hoy na, tai minimum width rakhlam
        tooltipRT.sizeDelta = new Vector2(Mathf.Max(pref.x + 44f, 430f), pref.y + 26f);

        tooltipRoot.SetActive(true);
        tooltipRoot.transform.SetAsLastSibling();
    }

    // =========================================================
    // VR GAZE: headset / XR Device Simulator / PC VR-preview-e matha ghurie takale hover + tooltip.
    // Controller lagbe na (pore controller ray-o add kora jabe).
    // =========================================================
    private GameObject vrTipRoot, vrReticle;
    private VRPanelBuilder vrPanel;
    private Quaternion vrChartRot = Quaternion.identity;   // VR: chart kon dike mukh kore
    private TextMeshPro vrTipText;
    private Transform vrTipBg;
    private float vrTipW = 1.4f, vrTipH = 0.6f;     // tooltip box-er size (placement-er jonno)

    private void HandleGaze()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        int found = -1;
        bool hasHit = false;
        RaycastHit hit = default(RaycastHit);
        // Controller thakle controller ray, na thakle matha (gaze)
        Ray pointer = VRController.Active ? VRController.PointerRay : new Ray(cam.transform.position, cam.transform.forward);
        if (barObjs.Count > 0 && !VRController.OverUi && Physics.Raycast(pointer, out hit, 30f))
        {
            hasHit = true;
            Transform tt = hit.collider.transform;
            while (tt != null && found < 0)
            {
                found = barObjs.IndexOf(tt.gameObject);
                tt = tt.parent;
            }
        }

        if (VRController.Active)
        {
            if (vrReticle != null) vrReticle.SetActive(false);     // controller laser thakle gaze dot lagbe na
        }
        else
        {
            if (vrReticle != null && !vrReticle.activeSelf) vrReticle.SetActive(true);
            UpdateReticle(cam, hasHit ? hit.distance : 3f);
        }

        if (found != hoverIndex)
        {
            SetHover(hoverIndex, false);
            hoverIndex = found;
            SetHover(found, true);
            ShowVrTooltip(found);
        }
        if (hoverIndex >= 0 && hasHit) PlaceVrTooltip(cam, hit.point);
    }

    // chhoto gaze dot: object-er doorotto-e boshe (stereo-te double-vision hoy na)
    private void UpdateReticle(Camera cam, float dist)
    {
        if (vrReticle == null || vrReticle.transform.parent != cam.transform)
        {
            if (vrReticle != null) Destroy(vrReticle);
            vrReticle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            vrReticle.name = "GazeReticle";
            Destroy(vrReticle.GetComponent<Collider>());
            vrReticle.transform.SetParent(cam.transform, false);
            Renderer r = vrReticle.GetComponent<Renderer>();
            r.sharedMaterial = SceneEnvironment.MakeLit(SceneEnvironment.Teal, SceneEnvironment.Teal * 2.5f, 0.2f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        float d = Mathf.Clamp(dist, 0.8f, 8f);
        vrReticle.transform.localPosition = new Vector3(0f, 0f, d - 0.02f);
        vrReticle.transform.localScale = Vector3.one * (d * 0.006f);
    }

    private void EnsureVrTooltip()
    {
        if (vrTipRoot != null) return;

        vrTipRoot = new GameObject("VrTooltip");
        vrTipRoot.transform.localScale = Vector3.one * 1.35f;      // ektu boro, porte shohoj

        GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.name = "Bg";
        Destroy(bg.GetComponent<Collider>());
        bg.transform.SetParent(vrTipRoot.transform, false);
        Renderer br = bg.GetComponent<Renderer>();
        // emission linear color, tai Calm-e onek chhoto value = dhusor-nil (purple na)
        Color dark = Calm ? new Color(0.007f, 0.010f, 0.018f) : new Color(0.05f, 0.03f, 0.13f);
        br.sharedMaterial = SceneEnvironment.MakeLit(dark, dark, 0f);
        br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        vrTipBg = bg.transform;

        GameObject tgo = new GameObject("Text");
        tgo.transform.SetParent(vrTipRoot.transform, false);
        vrTipText = tgo.AddComponent<TextMeshPro>();
        vrTipText.fontSize = 0.7f;                       // world unit: ~7cm em, 3m-e porar moto
        vrTipText.color = Color.white;
        vrTipText.alignment = TextAlignmentOptions.TopLeft;
        vrTipText.textWrappingMode = TextWrappingModes.NoWrap;
        vrTipText.rectTransform.pivot = new Vector2(0f, 1f);

        vrTipRoot.SetActive(false);
    }

    private void ShowVrTooltip(int i)
    {
        if (i < 0 || currentData == null || i >= currentData.Count)
        {
            if (vrTipRoot != null) vrTipRoot.SetActive(false);
            return;
        }

        EnsureVrTooltip();
        string t = BuildTooltipText(i);
        vrTipText.text = t;
        vrTipText.ForceMeshUpdate();
        Vector2 pref = vrTipText.GetPreferredValues(t, 10f, 10f);

        float w = Mathf.Max(pref.x, 1.35f);              // <pos> offset-er jonno minimum width
        float h = pref.y;
        vrTipText.rectTransform.sizeDelta = new Vector2(w, h);
        vrTipText.rectTransform.localPosition = new Vector3(0.03f, -0.025f, -0.004f);
        vrTipW = w + 0.06f;
        vrTipH = h + 0.05f;
        vrTipBg.localScale = new Vector3(w + 0.06f, h + 0.05f, 1f);
        vrTipBg.localPosition = new Vector3((w + 0.06f) * 0.5f, -(h + 0.05f) * 0.5f, 0f);
        vrTipRoot.SetActive(true);
    }

    private void PlaceVrTooltip(Camera cam, Vector3 point)
    {
        if (vrTipRoot == null || !vrTipRoot.activeSelf) return;

        // bar/slice-er thik upore (bounds), value label-er-o upore: tooltip chart ar label dhake na
        Vector3 anchor = point;
        if (hoverIndex >= 0 && hoverIndex < barObjs.Count && barObjs[hoverIndex] != null)
        {
            Renderer r = barObjs[hoverIndex].GetComponent<Renderer>();
            if (r != null) anchor = new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z);
        }

        float k = vrTipRoot.transform.localScale.x;
        Quaternion rot = Quaternion.LookRotation(anchor - cam.transform.position, Vector3.up);
        // box-er niche-er edge label-er upore, majhkhane
        Vector3 pos = anchor + Vector3.up * (0.20f + vrTipH * k) - (rot * Vector3.right) * (vrTipW * k * 0.5f);
        vrTipRoot.transform.position = pos;
        vrTipRoot.transform.rotation = rot;
    }

    private void MoveTooltip(Vector2 screenPos)
    {
        if (tooltipRoot == null || !tooltipRoot.activeSelf) return;

        RectTransform canvasRT = tooltipRT.parent as RectTransform;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, screenPos, null, out local)) return;

        Rect cr = canvasRT.rect;
        Vector2 size = tooltipRT.sizeDelta;
        float x = Mathf.Min(local.x + 28f, cr.xMax - size.x - 10f);
        float y = Mathf.Min(local.y + 28f, cr.yMax - size.y - 10f);
        tooltipRT.anchoredPosition = new Vector2(x, y);
    }

    private void LateUpdate()
    {
        // neon pulse + orb bobbing (Calm mode-e Tick kichu kore na)
        SceneEnvironment.Tick(Time.time);

        // floating orb ghure
        if (SceneEnvironment.Orb != null)
            SceneEnvironment.Orb.Rotate(0f, 20f * Time.deltaTime, 6f * Time.deltaTime, Space.Self);

        Camera cam = Camera.main;
        if (cam == null) return;
        UpdateArQuad(cam);
        foreach (Transform l in labels)
        {
            if (l == null) continue;
            Vector3 dir = l.position - cam.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) l.rotation = Quaternion.LookRotation(dir);
        }
        UpdatePcLabels(cam);
    }

    // =========================================================
    // AR (webcam background): B key diye on/off, ba Inspector-e "Ar Mode".
    // Live webcam chhobi background hoy, chart + legend tar upore bhashe (AR-style).
    // Design: chhobi ektu dim (lekha spasto), floor lukano, kono extra movement nai (dizziness kom).
    // =========================================================
    private void SetAr(bool on)
    {
        SceneEnvironment.SetAr(on);
        if (!on)
        {
            arMode = false;
            if (arQuad != null) arQuad.SetActive(false);
            if (arTex != null && arTex.isPlaying) arTex.Stop();
            return;
        }

        Camera cam = Camera.main;
        if (cam == null) return;
        if (WebCamTexture.devices.Length == 0)
        {
            Debug.LogWarning("[AR] Kono webcam paoa jayni (camera onno app-e use hocche na to?).");
            arMode = false;
            SceneEnvironment.SetAr(false);
            return;
        }

        arMode = true;
        if (arTex == null) arTex = new WebCamTexture();
        if (arQuad == null)
        {
            arQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            arQuad.name = "ARBackground";
            Destroy(arQuad.GetComponent<Collider>());
            arQuad.transform.SetParent(cam.transform, false);

            arMat = new Material(Shader.Find("Sprites/Default"));
            arMat.mainTexture = arTex;
            arMat.color = new Color(0.65f, 0.65f, 0.70f, 1f);                       // chhobi ektu dim = lekha/chart spasto
            arMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Background;  // shobar pichone, glass panel dheke dey na

            Renderer r = arQuad.GetComponent<Renderer>();
            r.sharedMaterial = arMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        arQuad.SetActive(true);
        if (!arTex.isPlaying) arTex.Play();
    }

    // webcam quad camera-r shamne puro screen dheke rakhe (cover), mirror kora (selfie-style)
    private void UpdateArQuad(Camera cam)
    {
        if (!arMode || arQuad == null || arTex == null || arTex.width < 32) return;

        float d = Mathf.Min(cam.farClipPlane * 0.5f, 200f);
        float h = 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float screenA = Mathf.Max(cam.aspect, 0.1f);
        float vidA = arTex.width / (float)arTex.height;

        float vw, vh;
        if (vidA >= screenA) { vh = h; vw = h * vidA; }
        else { vw = h * screenA; vh = vw / vidA; }
        if (arTex.videoVerticallyMirrored) vh = -vh;

        arQuad.transform.localPosition = new Vector3(0f, 0f, d);
        arQuad.transform.localRotation = Quaternion.identity;
        arQuad.transform.localScale = new Vector3(-vw, vh, 1f);
    }

    private void OnDestroy()
    {
        if (arTex != null && arTex.isPlaying) arTex.Stop();
    }

    // =========================================================
    // FLOATING CHARTS (paper-style) + 360 degree rotation
    //  F = floating on/off | Left/Right = graph jaygay ghore | Z/X = graph room-er char dike ghore | R = auto-ghora (default off)
    //  Bar: chart-er majh-er (Y) axis-e ghore, pichone Y-axis scale line + value.
    //  Pie: khara (viewer-er dike mukh kora) vashe, nijer Z axis-e (chaka-r moto) ghore.
    // =========================================================
    private void ApplyChartTransform()
    {
        if (chartRoot == null) return;
        float sc = vrMode ? vrChartScale : 1f;
        float lift = floatingCharts ? (chartMode == 1 ? PieLift : BarLift) : 0f;
        Vector3 basePos = vrMode ? vrChartPosition : Vector3.zero;
        Quaternion baseRot = vrMode ? vrChartRot : Quaternion.identity;

        // Z/X: chart room-er majh-er circle path-e gol gol ghore (angle 0 = ager jaygay, tai shuru-te kono jump nai)
        Quaternion orbit = Quaternion.Euler(0f, camOrbit, 0f);
        float R = roomOrbitRadius * sc;
        Vector3 orbitOffset = baseRot * ((orbit * new Vector3(0f, 0f, R)) - new Vector3(0f, 0f, R));

        chartRoot.position = basePos + orbitOffset + Vector3.up * ((lift + liftOffset) * sc);
        // platform (slab + neon ring + pie disc) chart-er sathe jay, bhashe na
        SceneEnvironment.MovePlatform((orbit * new Vector3(0f, 0f, roomOrbitRadius)) - new Vector3(0f, 0f, roomOrbitRadius));
        // L/U: shuano o uthano. Pie (floating): khara -90 <-> shuye 0. Bar: khara 0 <-> shuye 90 (bar-gulo pichone shuye pore)
        float t = Mathf.SmoothStep(0f, 1f, tiltT);
        Quaternion stand = (chartMode == 1)
            ? Quaternion.Euler(floatingCharts ? -90f * (1f - t) : 0f, 0f, 0f)
            : Quaternion.Euler(90f * t, 0f, 0f);
        // Left/Right: chart nijer axis-e ghore (room sthir)
        chartRoot.rotation = baseRot * stand * Quaternion.Euler(0f, chartSpin, 0f);
    }

    private void ToggleFloating()
    {
        floatingCharts = !floatingCharts;
        if (currentData != null && currentData.Count > 0)
        {
            Generate3DBars(currentData);
            UpdateStatus(currentData.Count);
        }
    }

    private static float NiceStep(float raw)
    {
        if (raw <= 0f) return 1f;
        float p = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(raw)));
        float f = raw / p;
        float n = f <= 1f ? 1f : (f <= 2f ? 2f : (f <= 5f ? 5f : 10f));
        return n * p;
    }

    private Transform MakeAxisCube(string objName, Vector3 localPos, Vector3 localScale, Material m)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = objName;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(chartRoot, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    // Paper-er moto Y axis: pichone halka grid line + baam-e value scale + bhashmaan base
    private void BuildAxis(float maxValue, float scale, float centerOffset)
    {
        if (maxValue <= 0f || chartRoot == null) return;

        float step = NiceStep(maxValue / 4f);
        float topValue = Mathf.Ceil(maxValue / step) * step;
        float left = -centerOffset - 2.2f;
        float right = centerOffset + 2.2f;
        float zBack = 1.0f;

        Material lineMat = SceneEnvironment.MakeLit(new Color(0.70f, 0.76f, 0.82f), new Color(0.03f, 0.04f, 0.05f), 0.05f);
        Color labelCol = new Color(0.80f, 0.86f, 0.90f);

        MakeAxisCube("AxisBase", new Vector3(0f, -0.08f, 0f), new Vector3(right - left, 0.10f, 3.2f), lineMat);
        MakeAxisCube("AxisSpine", new Vector3(left, topValue * scale * 0.5f, zBack), new Vector3(0.05f, topValue * scale, 0.05f), lineMat);

        for (float v = 0f; v <= topValue + step * 0.001f; v += step)
        {
            float y = v * scale;
            if (v > 0f)
                MakeAxisCube("AxisGrid", new Vector3(0f, y, zBack), new Vector3(right - left, 0.03f, 0.03f), lineMat);

            GameObject go = new GameObject("AxisLabel");
            go.transform.SetParent(chartRoot, false);
            go.transform.localPosition = new Vector3(left - 2.7f, y, zBack);
            TextMeshPro t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(5f, 1f);
            t.fontSize = 7f;
            t.alignment = TextAlignmentOptions.Right;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = labelCol;
            t.text = FormatValue(v);
            labels.Add(go.transform);          // billboard: ghurleo lekha shamne mukh kore thake
        }
    }

    private float GetMetricValue(CategoryData item)
    {
        switch (activeMetric)
        {
            case "Employed":          return item.Employed;
            case "Full_time":         return item.Full_time;
            case "Unemployment_rate": return item.Unemployment_rate;
            default:                  return item.Median;
        }
    }
}

/// TMP_Dropdown list khulle scroll shobar upore reset kore ("All Categories" / "All" dekha jay).
/// Alada file lagbe na, DataAPIManager.FixDropdown() eta code theke add kore.
public class DropdownScrollFix : MonoBehaviour, IPointerClickHandler, ISubmitHandler
{
    public void OnPointerClick(PointerEventData e) { Restart(); }
    public void OnSubmit(BaseEventData e)          { Restart(); }

    private Coroutine routine;

    private void Restart()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(ResetScroll());
    }

    private IEnumerator ResetScroll()
    {
        // list banano + layout hote kichu frame lage, tai kichu frame dhore top-e dhore rakhi
        for (int i = 0; i < 6; i++)
        {
            yield return null;

            ScrollRect sr = GetComponentInChildren<ScrollRect>(false);
            if (sr == null) continue;

            Canvas.ForceUpdateCanvases();
            if (sr.content != null)
            {
                sr.content.pivot = new Vector2(0.5f, 1f);
                sr.content.anchoredPosition = Vector2.zero;
            }
            sr.StopMovement();
            sr.verticalNormalizedPosition = 1f;
        }
        routine = null;
    }
}

/// Evaluation helper (thesis user study): FPS overlay + event log + task timer -> CSV.
/// F3 = FPS overlay on/off | F6 = task start | F7 = task done | F9 = CSV save (auto-save on quit)
/// Alada file lagbe na, DataAPIManager.Start() eta nijei add kore.
public class EvalLogger : MonoBehaviour
{
    public static EvalLogger Instance;

    private struct Row { public float t; public string type; public string detail; }
    private readonly List<Row> rows = new List<Row>();

    private float acc, frames, lastFps;
    private float fpsSum, fpsMin = float.MaxValue, fpsMax;
    private int fpsCount;

    private bool showOverlay = false;      // default lukano. F3 chaple dekhay
    private float taskStart = -1f;
    private int taskNo;
    private string lastSaved = "";
    private GUIStyle style;

    private void Awake() { Instance = this; }

    public static void Log(string type, string detail)
    {
        if (Instance != null) Instance.Add(type, detail);
    }

    private void Add(string type, string detail)
    {
        rows.Add(new Row { t = Time.unscaledTime, type = type, detail = detail });
    }

    private void Update()
    {
        acc += Time.unscaledDeltaTime;
        frames += 1f;
        if (acc >= 1f)
        {
            lastFps = frames / acc;
            if (Time.unscaledTime > 3f)               // shuru-r warm-up baad
            {
                fpsSum += lastFps; fpsCount++;
                fpsMin = Mathf.Min(fpsMin, lastFps);
                fpsMax = Mathf.Max(fpsMax, lastFps);
            }
            acc = 0f; frames = 0f;
        }

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f3Key.wasPressedThisFrame) showOverlay = !showOverlay;

        if (kb.f6Key.wasPressedThisFrame)
        {
            taskNo++;
            taskStart = Time.unscaledTime;
            Add("task_start", "task " + taskNo);
        }
        if (kb.f7Key.wasPressedThisFrame && taskStart >= 0f)
        {
            float d = Time.unscaledTime - taskStart;
            Add("task_end", "task " + taskNo + " time_s=" + d.ToString("0.00", CultureInfo.InvariantCulture));
            taskStart = -1f;
        }
        if (kb.f9Key.wasPressedThisFrame) Save();
    }

    private void OnGUI()
    {
        if (!showOverlay) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.fontSize = 14;
            style.normal.textColor = new Color(0.55f, 1f, 0.9f);
        }
        float avg = fpsCount > 0 ? fpsSum / fpsCount : 0f;
        float mn = fpsCount > 0 ? fpsMin : 0f;
        string t = "FPS " + lastFps.ToString("0") + "  |  avg " + avg.ToString("0") + "  min " + mn.ToString("0")
                 + (taskStart >= 0f ? "  |  TASK " + taskNo + "  " + (Time.unscaledTime - taskStart).ToString("0.0") + "s" : "")
                 + "     [F3 hide  F6 start  F7 done  F9 save]";
        GUI.Label(new Rect(10f, 6f, 900f, 24f), t, style);
        if (lastSaved.Length > 0) GUI.Label(new Rect(10f, 26f, 1200f, 24f), "Saved: " + lastSaved, style);
    }

    public void Save()
    {
        try
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath,
                "eval_log_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("time_s,type,detail");
            foreach (Row r in rows)
                sb.Append(r.t.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.type).Append(',')
                  .Append('"').Append(r.detail.Replace("\"", "\"\"")).Append('"').AppendLine();

            float avg = fpsCount > 0 ? fpsSum / fpsCount : 0f;
            sb.AppendLine("summary,fps_avg," + avg.ToString("0.0", CultureInfo.InvariantCulture));
            sb.AppendLine("summary,fps_min," + (fpsCount > 0 ? fpsMin : 0f).ToString("0.0", CultureInfo.InvariantCulture));
            sb.AppendLine("summary,fps_max," + fpsMax.ToString("0.0", CultureInfo.InvariantCulture));
            sb.AppendLine("summary,fps_samples," + fpsCount);

            System.IO.File.WriteAllText(path, sb.ToString());
            lastSaved = path;
            Debug.Log("[EvalLogger] saved: " + path);
        }
        catch (Exception e) { Debug.LogWarning("[EvalLogger] save failed: " + e.Message); }
    }

    private void OnApplicationQuit()
    {
        if (rows.Count > 0) Save();
    }
}

/// =============================================================
/// VR controller ray (XR Device Simulator / Quest controller).
/// - Right controller (na thakle left) theke laser ray
/// - Bar / pie slice-e ray nile hover + tooltip, TRIGGER chaple pin
/// - VR panel-er button-e ray nile boro hoy, TRIGGER chaple click
/// - GRIP chaple pin muche jay
/// Haat (hand tracking): pointer pose + PINCH = click, GRASP = pin muche dao (OpenXR Hand Interaction / XR Device Simulator Hand mode).
/// Controller na thakle MOUSE pointer hishebe kaj kore (left click = trigger, C = pin muche dao).
/// Tai Vr Mode ON korei PC-te VR panel + bar click test kora jay, XR Origin / Simulator lagbe na.
/// Alada file / XRI UI module lagbe na, shob Input System diye.
/// =============================================================
public static class VRController
{
    public static bool Active { get; private set; }
    public static Ray PointerRay { get; private set; }
    public static bool TriggerDown { get; private set; }
    public static bool GripDown { get; private set; }
    public static bool OverUi { get; private set; }

    private static bool prevTrigger, prevGrip;
    private static LineRenderer laser;
    private static GameObject dot;          // laser-er shesh-e chhoto glowing dot
    private static Button hoverBtn;
    // Controller trigger + HAAT-er PINCH (ongul jora lagano) duitai click hishebe dhora hoy
    private static readonly string[] TriggerNames = { "triggerPressed", "trigger", "pinchValue", "selectValue", "select" };
    // Controller grip + haat-er GRASP (muthi kora)
    private static readonly string[] GripNames = { "gripPressed", "grip", "graspValue" };

    private static bool Read(UnityEngine.InputSystem.XR.XRController c, string[] names)
    {
        foreach (string n in names)
        {
            UnityEngine.InputSystem.Controls.AxisControl a =
                c.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>(n);
            if (a != null) return a.ReadValue() > 0.55f;
        }
        return false;
    }

    private static void SetBtnScale(Button b, float k)
    {
        if (b != null) b.transform.localScale = Vector3.one * k;
    }

    private static void Deactivate()
    {
        Active = false; OverUi = false; TriggerDown = false; GripDown = false;
        prevTrigger = prevGrip = false;
        if (laser != null) laser.enabled = false;
        if (dot != null) dot.SetActive(false);
        if (hoverBtn != null) { SetBtnScale(hoverBtn, 1f); hoverBtn = null; }
    }

    private static void EnsureLaser()
    {
        if (laser != null) return;
        dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dot.name = "VRControllerDot";
        UnityEngine.Object.Destroy(dot.GetComponent<Collider>());
        Renderer dr = dot.GetComponent<Renderer>();
        dr.sharedMaterial = SceneEnvironment.MakeLit(SceneEnvironment.Teal, SceneEnvironment.Teal * 2.5f, 0.2f);
        dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        GameObject go = new GameObject("VRControllerLaser");
        laser = go.AddComponent<LineRenderer>();
        laser.positionCount = 2;
        laser.useWorldSpace = true;
        laser.startWidth = SceneEnvironment.Calm ? 0.0025f : 0.006f;     // Calm: patla laser
        laser.endWidth = SceneEnvironment.Calm ? 0.001f : 0.002f;
        laser.material = new Material(Shader.Find("Sprites/Default"));
        laser.startColor = SceneEnvironment.Calm ? new Color(0.85f, 0.90f, 0.95f, 0.55f) : new Color(0.40f, 1f, 0.90f, 0.95f);
        laser.endColor = SceneEnvironment.Calm ? new Color(0.85f, 0.90f, 0.95f, 0.10f) : new Color(0.70f, 0.50f, 1f, 0.40f);
        laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laser.receiveShadows = false;
    }

    /// Proti frame DataAPIManager.Update (vrMode) theke call hoy
    public static void Poll(Camera cam, VRPanelBuilder panel)
    {
        if (cam == null) { Deactivate(); return; }

        Ray ray;
        bool trig, grip;
        bool xr = false;

        UnityEngine.InputSystem.XR.XRController c = UnityEngine.InputSystem.XR.XRController.rightHand;
        if (c == null) c = UnityEngine.InputSystem.XR.XRController.leftHand;

        if (c != null && c.added && c.isTracked.isPressed)
        {
            // ---- asol VR controller / XR Device Simulator ----
            xr = true;

            // aim pose thakle seta, nahole device pose
            Vector3 lp; Quaternion lr;
            var pp = c.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>("pointerPosition");
            var pr = c.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>("pointerRotation");
            if (pp != null && pr != null) { lp = pp.ReadValue(); lr = pr.ReadValue(); }
            else { lp = c.devicePosition.ReadValue(); lr = c.deviceRotation.ReadValue(); }
            if (lr.x == 0f && lr.y == 0f && lr.z == 0f && lr.w == 0f) lr = Quaternion.identity;

            // tracking space = camera-r parent (XR Origin / Camera Offset)
            Transform space = cam.transform.parent;
            Vector3 pos = space != null ? space.TransformPoint(lp) : lp;
            Quaternion rot = space != null ? space.rotation * lr : lr;
            ray = new Ray(pos, rot * Vector3.forward);

            trig = Read(c, TriggerNames);
            grip = Read(c, GripNames);
        }
        else
        {
            // ---- Controller nai (PC-te VR preview): MOUSE diye pointer. Left click = trigger. ----
            // XR Origin / Simulator kichu lagbe na.
            Mouse m = Mouse.current;
            if (m == null) { Deactivate(); return; }
            ray = cam.ScreenPointToRay(m.position.ReadValue());
            trig = m.leftButton.isPressed;
            grip = false;                       // pin muchte C key
        }

        Active = true;
        PointerRay = ray;
        TriggerDown = trig && !prevTrigger;
        GripDown = grip && !prevGrip;
        prevTrigger = trig; prevGrip = grip;

        // ---- VR panel: ray plane-e lage kina, kon button-er upor ----
        float panelT = float.MaxValue;
        Button found = null;
        if (panel != null && panel.isActiveAndEnabled && panel.PanelRect != null)
        {
            RectTransform prt = panel.PanelRect;
            Vector3 n = prt.forward;
            float denom = Vector3.Dot(n, ray.direction);
            if (Mathf.Abs(denom) > 1e-4f)
            {
                float t = Vector3.Dot(prt.position - ray.origin, n) / denom;
                if (t > 0f && t < 8f)
                {
                    Vector3 hit = ray.origin + ray.direction * t;
                    if (prt.rect.Contains((Vector2)prt.InverseTransformPoint(hit)))
                    {
                        panelT = t;
                        foreach (Button b in prt.GetComponentsInChildren<Button>(false))
                        {
                            RectTransform brt = (RectTransform)b.transform;
                            if (b.interactable && brt.rect.Contains((Vector2)brt.InverseTransformPoint(hit)))
                            { found = b; break; }
                        }
                    }
                }
            }
        }
        OverUi = panelT != float.MaxValue;     // panel-er pichone bar hover hobe na

        if (found != hoverBtn)
        {
            SetBtnScale(hoverBtn, 1f);
            hoverBtn = found;
            SetBtnScale(hoverBtn, 1.07f);
        }
        if (TriggerDown && hoverBtn != null)
        {
            EvalLogger.Log("vr_click", hoverBtn.name);
            hoverBtn.onClick.Invoke();
        }

        // ---- laser ----
        EnsureLaser();
        laser.enabled = xr;          // laser shudhu asol controller-e, mouse-e na
        float len = 3f;
        if (panelT != float.MaxValue) len = panelT;
        else
        {
            RaycastHit h;
            if (Physics.Raycast(ray, out h, 30f)) len = h.distance;
        }
        Vector3 end = ray.origin + ray.direction * len;
        laser.SetPosition(0, ray.origin);
        laser.SetPosition(1, end);
        if (dot != null)
        {
            dot.SetActive(true);
            dot.transform.position = end;
            dot.transform.localScale = Vector3.one * Mathf.Clamp(len * 0.012f, 0.012f, 0.06f);
        }
    }
}