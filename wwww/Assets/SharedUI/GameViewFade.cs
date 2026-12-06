using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

// Keep the curtain in its original UI draw order, including cards shown over black.
// From inside a closed mesh, every eye ray meets one face, even looking behind the HUD.
[DisallowMultipleComponent, RequireComponent(typeof(Image))]
public sealed class GameViewFade : BaseMeshEffect
{
    Canvas standaloneCanvas;
    Camera meshView;
    Vector3 localCenter;
    float radius;

    public static void Attach(Image image, Canvas standalone = null)
    {
        if (!image) return;
        if (!image.TryGetComponent(out GameViewFade fade))
            fade = image.gameObject.AddComponent<GameViewFade>();
        if (standalone) fade.standaloneCanvas = standalone;
        if (!image.TryGetComponent<GameDialogueOverlayGraphic>(out _))
            image.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        fade.Refresh();
    }

    Camera WorldView()
    {
        var canvas = graphic.canvas;
        return canvas && canvas.renderMode == RenderMode.WorldSpace ? canvas.worldCamera : null;
    }

    void LateUpdate() => Refresh();

    void Refresh()
    {
        // Chapter one's exit and fallback curtain have their own overlay canvas.
        if (standaloneCanvas)
        {
            bool xr = XRSettings.isDeviceActive || InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
            var mode = xr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            if (standaloneCanvas.renderMode != mode) standaloneCanvas.renderMode = mode;
            if (xr && !standaloneCanvas.worldCamera) standaloneCanvas.worldCamera = Camera.main;
        }
        Camera view = WorldView();
        if (view != meshView || (view && graphic.color.a > 0f &&
            Vector3.Distance(transform.TransformPoint(localCenter), view.transform.position) > radius * .5f))
            graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        meshView = WorldView();
        if (!IsActive() || !meshView || vertices.currentVertCount == 0) return;

        var vertex = UIVertex.simpleVert;
        vertices.PopulateUIVertex(ref vertex, 0);
        vertices.Clear();
        var center = meshView.transform.position;
        localCenter = transform.InverseTransformPoint(center);
        radius = Mathf.Min(meshView.farClipPlane * .25f, Mathf.Max(4f, meshView.nearClipPlane * 4f));
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
            vertex.position = transform.InverseTransformPoint(center + radius * corner);
            vertices.AddVert(vertex);
        }
        AddFace(vertices, 0, 1, 3, 2);
        AddFace(vertices, 4, 6, 7, 5);
        AddFace(vertices, 0, 4, 5, 1);
        AddFace(vertices, 2, 3, 7, 6);
        AddFace(vertices, 0, 2, 6, 4);
        AddFace(vertices, 1, 5, 7, 3);
    }

    static void AddFace(VertexHelper vertices, int a, int b, int c, int d)
    {
        vertices.AddTriangle(a, b, c);
        vertices.AddTriangle(a, c, d);
    }
}
