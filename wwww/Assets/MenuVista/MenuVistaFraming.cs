using UnityEngine;

/// <summary>Keeps the menu above the seated visitor and the player behind the chair.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
public sealed class MenuVistaFraming : MonoBehaviour
{
    private Camera desktop;
    private RectTransform panel;
    private MenuVistaPages pages;
    private Vector3 standingEye;
    private Vector3 menuPosition;
    private Vector3 authoredScale;
    private Vector3 forward;
    private float verticalField;
    private float referenceHeight;
    private float framedAspect = -1f;

    public float ViewingDistance => Vector3.Dot(menuPosition - standingEye, forward);
    public float PanelHeightOffset => menuPosition.y - standingEye.y;

    private void Awake()
    {
        desktop = GetComponent<Canvas>().worldCamera;
        panel = (RectTransform)transform;
        pages = GetComponentInChildren<MenuVistaPages>(true);
        standingEye = desktop.transform.position;
        menuPosition = panel.position;
        authoredScale = panel.localScale;
        forward = Vector3.ProjectOnPlane(desktop.transform.forward, Vector3.up).normalized;
        verticalField = desktop.fieldOfView;
        float depth = Vector3.Dot(menuPosition - standingEye, desktop.transform.forward);
        referenceHeight = 2f * depth * Mathf.Tan(verticalField * .5f * Mathf.Deg2Rad);
    }

    public void PlaceTrackedViewer(Transform origin, Vector3 trackedEye, Vector3 trackedForward)
    {
        // Calibrate at entry or a recenter. Subsequent head motion is fully tracked.
        float yaw = Vector3.SignedAngle(trackedForward, forward, Vector3.up);
        origin.RotateAround(trackedEye, Vector3.up, yaw);
        origin.position += standingEye - trackedEye;
    }

    private void LateUpdate()
    {
        if (!desktop.enabled)
        {
            framedAspect = -1f;
            return;
        }
        float aspect = desktop.aspect;
        if (Mathf.Abs(aspect - framedAspect) < .001f) return;

        float narrow = 1f - Mathf.InverseLerp(.68f, 1.45f, aspect);
        desktop.fieldOfView = Mathf.Lerp(verticalField, 68f, narrow);
        desktop.transform.position = standingEye + new Vector3(-.14f, 0f, -2.00f) * narrow;
        panel.position = menuPosition + new Vector3(-.14f, .49f, 0f) * narrow;

        float depth = Vector3.Dot(panel.position - desktop.transform.position, desktop.transform.forward);
        float height = 2f * depth * Mathf.Tan(desktop.fieldOfView * .5f * Mathf.Deg2Rad);
        // The chapter panel and return tab extend twelve layout units on either side.
        float width = ((pages ? pages.WidestPage : panel.rect.width) + 24f) * authoredScale.x;
        panel.localScale = authoredScale * Mathf.Min(height / referenceHeight, .9f * height * aspect / width);
        framedAspect = aspect;
    }
}
