using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Builds the whole UI in code: HUD (level, key status, messages, legend)
/// and one reusable centre panel for title / win / game-over screens.
/// </summary>
public class UIManager : MonoBehaviour
{
    private Font font;
    private Canvas canvas;
    private Text levelText, keyText, messageText, panelTitle, panelBody, buttonLabel, legendText;
    private GameObject joystick;
    private bool touchMode;

    private const string KeyboardHelp = "WASD / Arrows: move     YELLOW = key     BLUE = exit     GREEN = safe room     RED = trap";
    private const string TouchHelp = "YELLOW = key   BLUE = exit   GREEN = safe   RED = trap";
    private GameObject panel;
    private Button panelButton;
    private Action onPanelButton;
    private float messageTimer;

    public void Build(bool startInTouchMode)
    {
        if (canvas != null) return;

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        EnsureEventSystem();

        var canvasGO = new GameObject("UI", typeof(RectTransform));
        canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();
        var root = (RectTransform)canvasGO.transform;

        // HUD
        levelText = MakeText(root, "LEVEL 1", 46, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -30), new Vector2(700, 60), Color.white);
        keyText = MakeText(root, "KEY: not found", 32, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -92), new Vector2(700, 50), new Color(0.7f, 0.7f, 0.7f));
        messageText = MakeText(root, "", 38, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(1400, 120), Color.white);
        legendText = MakeText(root, KeyboardHelp, 24, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-40, 30),
            new Vector2(1600, 40), new Color(0.75f, 0.75f, 0.75f));

        BuildJoystick(root);   // built before the panel so menus draw on top of it
        BuildPanel(root);
        SetTouchMode(startInTouchMode);
    }

    private void BuildPanel(RectTransform root)
    {
        panel = new GameObject("Panel", typeof(RectTransform));
        var prt = (RectTransform)panel.transform;
        prt.SetParent(root, false);
        prt.anchorMin = Vector2.zero;
        prt.anchorMax = Vector2.one;
        prt.offsetMin = Vector2.zero;
        prt.offsetMax = Vector2.zero;
        panel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);

        Vector2 mid = new Vector2(0.5f, 0.5f);
        panelTitle = MakeText(prt, "", 100, TextAnchor.MiddleCenter, mid, new Vector2(0, 180), new Vector2(1600, 140), new Color(0.9f, 0.12f, 0.1f));
        panelBody = MakeText(prt, "", 34, TextAnchor.MiddleCenter, mid, new Vector2(0, 20), new Vector2(1300, 180), new Color(0.85f, 0.85f, 0.85f));

        var buttonGO = new GameObject("Button", typeof(RectTransform));
        var brt = (RectTransform)buttonGO.transform;
        brt.SetParent(prt, false);
        brt.anchorMin = brt.anchorMax = brt.pivot = mid;
        brt.anchoredPosition = new Vector2(0, -160);
        brt.sizeDelta = new Vector2(380, 95);
        var image = buttonGO.AddComponent<Image>();
        image.color = Color.white;
        panelButton = buttonGO.AddComponent<Button>();
        ColorBlock colors = panelButton.colors;
        colors.normalColor = new Color(0.55f, 0.06f, 0.05f);
        colors.highlightedColor = new Color(0.8f, 0.12f, 0.08f);
        colors.selectedColor = new Color(0.7f, 0.1f, 0.07f);
        colors.pressedColor = new Color(0.35f, 0.03f, 0.02f);
        panelButton.colors = colors;
        panelButton.targetGraphic = image;
        panelButton.onClick.AddListener(() => onPanelButton?.Invoke());

        buttonLabel = MakeText(brt, "PLAY", 42, TextAnchor.MiddleCenter, mid, Vector2.zero, new Vector2(380, 95), Color.white);

        panel.SetActive(false);
    }

    // ------------------------------------------------------------ touch joystick

    private void BuildJoystick(RectTransform root)
    {
        Sprite circle = MakeCircleSprite();

        joystick = new GameObject("Joystick", typeof(RectTransform));
        var area = (RectTransform)joystick.transform;
        area.SetParent(root, false);
        area.anchorMin = area.anchorMax = Vector2.zero;      // bottom-left corner
        area.pivot = new Vector2(0.5f, 0.5f);                // so touch positions are relative to the centre
        area.anchoredPosition = new Vector2(230, 230);
        area.sizeDelta = new Vector2(300, 300);
        var ring = joystick.AddComponent<Image>();
        ring.sprite = circle;
        ring.color = new Color(1f, 1f, 1f, 0.12f);

        var knobGO = new GameObject("Knob", typeof(RectTransform));
        var knob = (RectTransform)knobGO.transform;
        knob.SetParent(area, false);
        knob.anchorMin = knob.anchorMax = knob.pivot = new Vector2(0.5f, 0.5f);
        knob.sizeDelta = new Vector2(130, 130);
        var knobImage = knobGO.AddComponent<Image>();
        knobImage.sprite = circle;
        knobImage.color = new Color(1f, 1f, 1f, 0.45f);
        knobImage.raycastTarget = false; // the ring receives the touches

        var stick = joystick.AddComponent<TouchJoystick>();
        stick.knob = knob;
        stick.radius = 110f;
    }

    /// <summary>Shows the joystick and switches the help text for phones.</summary>
    public void SetTouchMode(bool on)
    {
        touchMode = on;
        if (joystick != null) joystick.SetActive(on);
        if (legendText != null) legendText.text = on ? TouchHelp : KeyboardHelp;
    }

    /// <summary>Soft white circle drawn in code (no image files needed).</summary>
    private static Sprite MakeCircleSprite()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
            float a = Mathf.Clamp01(r - d); // 1 inside, smooth 1-pixel edge
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private static bool ScreenWasTouched()
    {
#if ENABLE_INPUT_SYSTEM
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        return ts != null && ts.primaryTouch.press.isPressed;
#else
        return Input.touchCount > 0;
#endif
    }

    // -------------------------------------------------------------- public API

    public void SetLevel(int level) => levelText.text = "LEVEL " + level;

    public void SetKey(bool hasKey)
    {
        keyText.text = hasKey ? "KEY: FOUND - get to the exit!" : "KEY: not found";
        keyText.color = hasKey ? new Color(1f, 0.85f, 0.2f) : new Color(0.7f, 0.7f, 0.7f);
    }

    public void ShowMessage(string message, float seconds)
    {
        messageText.text = message;
        messageTimer = seconds;
        SetMessageAlpha(1f);
    }

    public void ShowPanel(string title, string body, string button, Action onClick)
    {
        panelTitle.text = title;
        panelBody.text = body;
        buttonLabel.text = button;
        onPanelButton = onClick;
        panel.SetActive(true);
        // Selected button = Enter / Space also presses it
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(panelButton.gameObject);
    }

    public void HidePanel()
    {
        if (panel != null) panel.SetActive(false);
    }

    // ---------------------------------------------------------------- internals

    private void Update()
    {
        // A laptop with a touchscreen, or a phone Unity didn't recognise: show the joystick on first touch
        if (!touchMode && canvas != null && ScreenWasTouched()) SetTouchMode(true);

        if (messageTimer <= 0f) return;
        messageTimer -= Time.deltaTime;
        SetMessageAlpha(Mathf.Clamp01(messageTimer / 0.5f)); // fade out in the last half second
    }

    private void SetMessageAlpha(float a)
    {
        Color c = messageText.color;
        c.a = a;
        messageText.color = c;
    }

    private Text MakeText(RectTransform parent, string text, int size, TextAnchor align,
                          Vector2 anchor, Vector2 position, Vector2 boxSize, Color color)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = boxSize;

        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.text = text;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;

        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.85f);
        shadow.effectDistance = new Vector2(2, -2);
        return t;
    }

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        var module = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        module.AssignDefaultActions();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }
}
