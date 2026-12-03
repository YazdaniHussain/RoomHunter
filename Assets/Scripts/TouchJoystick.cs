using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// On-screen joystick for phones. Put your thumb inside the circle and drag:
/// the knob follows it, and Value tells the player which way (and how fast) to go.
/// Unity's EventSystem sends us the touch (or mouse) through these three interfaces.
/// </summary>
public class TouchJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    /// <summary>-1..1 on each axis. PlayerController reads this every frame.</summary>
    public static Vector2 Value { get; private set; }

    public RectTransform knob;
    public float radius = 110f;      // how far the knob can move, in canvas units
    public float deadZone = 0.15f;   // tiny thumb wobbles don't move the player

    private RectTransform area;

    private void Awake()
    {
        area = (RectTransform)transform;
    }

    public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

    public void OnDrag(PointerEventData eventData)
    {
        // Convert the finger's screen position into a point relative to the circle's centre
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                area, eventData.position, eventData.pressEventCamera, out Vector2 local))
            return;

        Vector2 clamped = Vector2.ClampMagnitude(local, radius); // keep the knob inside the ring
        knob.anchoredPosition = clamped;

        Vector2 v = clamped / radius;
        Value = v.magnitude < deadZone ? Vector2.zero : v;
    }

    public void OnPointerUp(PointerEventData eventData) => ResetKnob();

    private void OnDisable() => ResetKnob();

    private void ResetKnob()
    {
        Value = Vector2.zero;
        if (knob != null) knob.anchoredPosition = Vector2.zero;
    }
}
