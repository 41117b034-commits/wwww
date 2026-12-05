using UnityEngine;
using UnityEngine.UI;

// The table marker is rendered at the prop's depth. The HUD supplies a turn cue when it leaves view.
public sealed class Chapter3PickupArrow : MaskableGraphic
{
    public Transform Target { get; private set; }
    Chapter3Presentation presentation;
    Chapter3YellowArrow marker;
    Vector3 localTip;
    bool showDirection;

    public static void Show(Chapter3Presentation ui, Transform pickup, string surfaceName = "刀刃")
    {
        var arrow = ui.GetComponentInChildren<Chapter3PickupArrow>(true);
        if (!arrow)
        {
            var go = new GameObject("黃色武器指引箭頭", typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(ui.canvas.transform, false);
            arrow = go.AddComponent<Chapter3PickupArrow>();
            arrow.presentation = ui;
            arrow.rectTransform.sizeDelta = new Vector2(48, 64);
            arrow.raycastTarget = false;
            go.transform.SetSiblingIndex(ui.fade.transform.GetSiblingIndex());
        }
        if (!arrow.marker)
            arrow.marker = Chapter3YellowArrow.Create(null, "桌上物品指示", anchorAtTip: true).GetComponent<Chapter3YellowArrow>();
        var surface = pickup.Find(surfaceName);
        var tip = pickup.position;
        if (surface && surface.TryGetComponent<Renderer>(out var renderer))
        {
            var bounds = renderer.bounds;
            tip = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }
        arrow.Target = pickup;
        arrow.localTip = pickup.InverseTransformPoint(tip);
        arrow.gameObject.SetActive(true);
        arrow.marker.gameObject.SetActive(true);
        arrow.UpdateMarker();
    }

    public static void Hide(Chapter3Presentation ui)
    {
        var arrow = ui.GetComponentInChildren<Chapter3PickupArrow>(true);
        if (arrow) { arrow.Target = null; arrow.gameObject.SetActive(false); }
    }

    void LateUpdate()
    {
        if (!Target || !Target.gameObject.activeInHierarchy) { gameObject.SetActive(false); return; }
        UpdateMarker();
    }

    void UpdateMarker()
    {
        var camera = presentation.canvas.worldCamera;
        var view = camera.transform;
        Vector3 tip = Target.TransformPoint(localTip) + Vector3.up * .006f;
        marker.transform.SetPositionAndRotation(tip, Quaternion.LookRotation(-view.up, view.forward));
        marker.SizeMultiplier = Mathf.Clamp(Vector3.Distance(view.position, tip) * .05f, .08f, .55f);

        bool stereo = camera.stereoEnabled;
        bool inView = stereo
            ? InFrame(camera.WorldToViewportPoint(tip, Camera.MonoOrStereoscopicEye.Left)) &&
              InFrame(camera.WorldToViewportPoint(tip, Camera.MonoOrStereoscopicEye.Right))
            : InFrame(camera.WorldToViewportPoint(tip));
        bool needsDirection = !inView;
        if (showDirection != needsDirection)
        {
            showDirection = needsDirection;
            SetVerticesDirty();
        }
        if (inView) return;

        Vector3 local = view.InverseTransformPoint(tip);
        var direction = new Vector2(Mathf.Atan2(local.x, local.z),
            Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude));
        if (direction.sqrMagnitude < .0001f) direction = Vector2.left;
        var size = ((RectTransform)presentation.canvas.transform).rect.size;
        Vector2 limit = stereo ? new Vector2(size.x * .33f, size.y * .27f)
            : new Vector2(size.x * .5f - 48, size.y * .5f - 95);
        float edge = Mathf.Min(limit.x / Mathf.Max(.0001f, Mathf.Abs(direction.x)),
            limit.y / Mathf.Max(.0001f, Mathf.Abs(direction.y)));
        rectTransform.anchoredPosition = direction * edge;
        rectTransform.localRotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.down, direction));
        rectTransform.localScale = Vector3.one * Chapter3YellowArrow.PulseScale(Time.unscaledTime);
    }

    static bool InFrame(Vector3 point) => point.z > 0 && point.x > .045f && point.x < .955f &&
        point.y > .1f && point.y < .89f;

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        if (showDirection) Chapter3YellowArrow.PopulateUi(helper, 48);
        else helper.Clear();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (marker && Target && Target.gameObject.activeInHierarchy) marker.gameObject.SetActive(true);
    }

    protected override void OnDisable()
    {
        if (marker) marker.gameObject.SetActive(false);
        base.OnDisable();
    }

    protected override void OnDestroy()
    {
        if (marker) Destroy(marker.gameObject);
        base.OnDestroy();
    }
}
