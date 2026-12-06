using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class Chapter4Crosshair : MaskableGraphic
{
    public static Chapter4Crosshair Create(Transform parent)
    {
        var go = new GameObject("十字準心", typeof(RectTransform), typeof(Chapter4Crosshair));
        go.layer = parent.gameObject.layer;
        var mark = go.GetComponent<Chapter4Crosshair>();
        mark.rectTransform.SetParent(parent, false);
        mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(.5f, .5f);
        mark.rectTransform.sizeDelta = new Vector2(36, 36);
        mark.raycastTarget = false;
        go.AddComponent<GameDialogueOverlayGraphic>();
        return mark;
    }

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        var outline = new Color32(20, 24, 19, 245);
        var fill = new Color32(255, 247, 215, 255);
        for (int arm = 0; arm < 4; arm++)
        {
            Vector2 direction = arm == 0 ? Vector2.up : arm == 1 ? Vector2.right :
                arm == 2 ? Vector2.down : Vector2.left;
            Vector2 side = new Vector2(direction.y, -direction.x);
            AddArm(vertices, direction, side, 4f, 16f, 3f, outline);
            AddArm(vertices, direction, side, 5.3f, 14.7f, 1.55f, fill);
        }
    }

    static void AddArm(VertexHelper vertices, Vector2 direction, Vector2 side, float start, float end, float width, Color32 color)
    {
        int first = vertices.currentVertCount;
        Vector2 near = direction * start, far = direction * end, half = side * width;
        vertices.AddVert(near - half, color, Vector2.zero);
        vertices.AddVert(far - half, color, Vector2.zero);
        vertices.AddVert(far + half, color, Vector2.zero);
        vertices.AddVert(near + half, color, Vector2.zero);
        vertices.AddTriangle(first, first + 1, first + 2);
        vertices.AddTriangle(first, first + 2, first + 3);
    }
}
