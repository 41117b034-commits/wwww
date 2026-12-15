using UnityEngine;
using UnityEngine.UI;
using static VillageUI;

// A fixed, viewer-facing diagram. Draw once per change of control, independently of
// the tracked model so the player can still see the key when their hands are down.
[DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
public sealed class TutorialControllerGuide : MaskableGraphic
{
    internal enum Cue { Hidden, Idle, Forward, Turn, Primary, Secondary, Menu, Trigger }

    internal const float Width = 288, Height = 460;
    static readonly Color Ink = new Color32(3, 12, 12, 255);
    static readonly Color Slate = new Color32(23, 47, 48, 255);
    static readonly Color Rim = new Color32(91, 124, 120, 255);
    static readonly Color Ivory = new Color32(255, 246, 219, 255);
    static readonly Color Light = new Color32(255, 192, 55, 255);
    static readonly Color Amber = new Color32(235, 88, 8, 255);

    bool left;
    Cue cue;
    Text primary, secondary, caption;
    string hand;
    // Geometry is authored for the left hand. Mirror the shell, never its lettering.
    float Side => left ? 1 : -1;
    Color Shell => cue == Cue.Idle ? Rim : Ivory;

    internal static TutorialControllerGuide Create(Transform board, bool left, bool vr)
    {
        string name = left ? "左手" : "右手";
        var r = Box(board, name + "按鍵圖", 0, 0, Width, Height);
        var guide = r.gameObject.AddComponent<TutorialControllerGuide>();
        guide.raycastTarget = false;
        guide.maskable = false;
        r.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        guide.left = left;
        guide.hand = (vr ? "" : "VR ") + name;
        guide.primary = Label(r, left ? "X" : "A", guide.Side * 28, 53, 53, 53, 38, Ivory);
        guide.secondary = Label(r, left ? "Y" : "B", guide.Side * 57, 113, 53, 53, 38, Ivory);
        guide.caption = Label(r, "", 0, -198, 264, 58, 32, Ink);
        guide.primary.fontStyle = guide.secondary.fontStyle = guide.caption.fontStyle = FontStyle.Bold;
        r.gameObject.SetActive(false);
        return guide;
    }

    internal void Display(Cue next)
    {
        if (cue == next) return;
        cue = next;
        gameObject.SetActive(cue != Cue.Hidden);
        if (cue == Cue.Hidden) return;
        primary.enabled = secondary.enabled = cue != Cue.Trigger;
        primary.color = cue == Cue.Primary ? Ink : Ivory;
        secondary.color = cue == Cue.Secondary ? Ink : Ivory;
        caption.color = cue == Cue.Idle ? Ivory : Ink;
        string key = cue switch
        {
            Cue.Forward => "前推",
            Cue.Turn => "左右推",
            Cue.Primary => primary.text,
            Cue.Secondary => secondary.text,
            Cue.Menu => "選單",
            Cue.Trigger => "前端扳機",
            _ => ""
        };
        caption.text = key.Length == 0 ? hand : hand + "  " + key;
        SetVerticesDirty();
    }

    internal void Place(float x, float y, float scale)
    {
        rectTransform.anchoredPosition = new Vector2(left ? -x : x, y);
        rectTransform.localScale = Vector3.one * scale;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (cue == Cue.Hidden) return;
        if (cue == Cue.Trigger) DrawTriggerEnd(mesh);
        else DrawFront(mesh);

        // Keep the hand label readable on both the sky and the wooden deck.
        float span = cue == Cue.Trigger ? 111f : 90f;
        Bar(mesh, -span, -198, span, -198, 62, Ink);
        Bar(mesh, -span, -198, span, -198, 52, cue == Cue.Idle ? Slate : Light);
    }

    void DrawFront(VertexHelper mesh)
    {
        Hoop(mesh, 112, 137, 110);
        Grip(mesh);
        Oval(mesh, 0, 69, 114, 108, Ink);
        Oval(mesh, 0, 73, 109, 101, Rim, Slate);
        Oval(mesh, 0, 75, 104, 94, Slate, Ink);

        bool push = cue == Cue.Forward || cue == Cue.Turn;
        Key(mesh, -36, 104, 36, push);
        if (push)
        {
            if (cue == Cue.Forward)
            {
                Bar(mesh, -36, 84, -36, 122, 9, Ink);
                Bar(mesh, -53, 106, -36, 124, 9, Ink);
                Bar(mesh, -19, 106, -36, 124, 9, Ink);
            }
            else
            {
                Bar(mesh, -60, 104, -12, 104, 8, Ink);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Bar(mesh, -60, 104, -47, 104 + sign * 14, 8, Ink);
                    Bar(mesh, -12, 104, -25, 104 + sign * 14, 8, Ink);
                }
            }
        }
        else
        {
            Oval(mesh, -36, 104, 29, 29, Ink);
            Oval(mesh, -36, 107, 24, 24, Slate);
            Oval(mesh, -36, 108, 19, 19, Rim);
            Oval(mesh, -36, 108, 15, 15, Slate, Ink);
        }

        Key(mesh, 28, 53, 25, cue == Cue.Primary);
        Key(mesh, 57, 113, 25, cue == Cue.Secondary);
        Key(mesh, -39, 24, 19, cue == Cue.Menu);
        if (left)
        {
            for (int y = 17; y <= 31; y += 7)
                Bar(mesh, -49, y, -29, y, 4, cue == Cue.Menu ? Ink : Ivory);
        }
        else
        {
            Oval(mesh, -39, 24, 10, 10, Rim);
            Oval(mesh, -39, 24, 6, 6, Ink);
        }
    }

    void Key(VertexHelper mesh, float x, float y, float r, bool active)
    {
        if (active)
        {
            Oval(mesh, x, y, r + 12, r + 12, Ivory);
            Oval(mesh, x, y, r + 7, r + 7, Ink);
            Oval(mesh, x, y, r + 2, r + 2, Light, Amber);
        }
        else
        {
            Oval(mesh, x, y, r + 5, r + 5, Ink);
            Oval(mesh, x, y, r + 2, r + 2, Rim);
            Oval(mesh, x, y, r - 1, r - 1, Slate, Ink);
        }
    }

    // Look straight at the end facing away from the player. The Cosmos bumper
    // is above the recessed index trigger. The grip switch stays on the side.
    void DrawTriggerEnd(VertexHelper mesh)
    {
        Hoop(mesh, 108, 133, 114);
        Grip(mesh);

        // Shoulders and the separate, unlit bumper.
        Oval(mesh, 0, 86, 90, 71, Ink);
        Oval(mesh, 0, 88, 83, 63, Rim, Ink);
        Oval(mesh, 0, 88, 76, 58, Slate, Ink);
        Bar(mesh, -24, 111, 24, 111, 41, Ink);
        Bar(mesh, -24, 111, 24, 111, 32, Rim);
        Bar(mesh, -23, 108, 23, 108, 23, Slate);

        // Broad face and lip of the trigger, seen from the front.
        Bar(mesh, 0, 59, 0, 26, 95, Ink);
        Bar(mesh, 0, 56, 0, 30, 84, Ivory);
        Bar(mesh, 0, 56, 0, 30, 74, Ink);
        Bar(mesh, 0, 54, 0, 31, 64, Amber);
        Bar(mesh, -15, 56, 15, 56, 33, Light);
        Bar(mesh, 0, 52, 0, 35, 52, Light);
        Bar(mesh, -14, 66, 14, 66, 5, Ivory);

        // Inward arrows land on the trigger, clear of the bumper and handle.
        for (int side = -1; side <= 1; side += 2)
        {
            Arrow(side, 23, Ink);
            Arrow(side, 12, Light);
        }
        void Arrow(int side, float width, Color tint)
        {
            Bar(mesh, side * 61, 43, side * 121, 43, width, tint);
            Bar(mesh, side * 61, 43, side * 85, 66, width, tint);
            Bar(mesh, side * 61, 43, side * 85, 20, width, tint);
        }
    }

    void Grip(VertexHelper mesh)
    {
        Bar(mesh, 0, 19, -30, -111, 102, Ink);
        Bar(mesh, 0, 19, -30, -111, 92, Rim);
        Bar(mesh, 0, 19, -30, -111, 84, Slate);
        Bar(mesh, 10, 8, -18, -108, 54, Ink);
        Bar(mesh, 24, 6, 6, -65, 18, Ink);
        Bar(mesh, 24, 4, 7, -62, 10, Rim);
        Bar(mesh, -50, -119, -8, -129, 5, Rim);
        Bar(mesh, -37, -21, -53, -94, 6, Rim);
    }

    void Hoop(VertexHelper mesh, float y, float width, float height)
    {
        // Hollow tracking ring. The opening shows the scene behind the controller.
        const int count = 56;
        int start = mesh.currentVertCount;
        for (int i = 0; i < count; i++)
        {
            float angle = 2 * Mathf.PI * i / count;
            var n = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var edge = new Vector2(n.x * width, y + n.y * height);
            Vertex(mesh, edge, Ink);
            Vertex(mesh, edge - n * 6, Ink);
            // Broken light band around the Cosmos tracking ring.
            bool lit = (i % 7) < 5;
            Vertex(mesh, edge - n * 6, lit ? Shell : Slate);
            Vertex(mesh, edge - n * 25, lit ? Color.Lerp(Rim, Shell, .65f) : Ink);
            Vertex(mesh, edge - n * 25, Ink);
            Vertex(mesh, edge - n * 31, Ink);
            for (int band = 0; band < 6; band += 2)
            {
                int a = start + i * 6 + band;
                int b = start + (i + 1) % count * 6 + band;
                mesh.AddTriangle(a, a + 1, b);
                mesh.AddTriangle(b, a + 1, b + 1);
            }
        }
    }

    // Round line ends and elliptical faces use the shared overlay shader.
    void Bar(VertexHelper mesh, float x, float y, float endX, float endY, float width, Color tint)
    {
        var a = new Vector2(x, y);
        var b = new Vector2(endX, endY);
        Vector2 side = Vector2.Perpendicular(b - a).normalized * (width * .5f);
        int i = mesh.currentVertCount;
        Vertex(mesh, a + side, tint);
        Vertex(mesh, b + side, tint);
        Vertex(mesh, b - side, tint);
        Vertex(mesh, a - side, tint);
        mesh.AddTriangle(i, i + 1, i + 2);
        mesh.AddTriangle(i, i + 2, i + 3);
        Oval(mesh, x, y, width * .5f, width * .5f, tint);
        Oval(mesh, endX, endY, width * .5f, width * .5f, tint);
    }

    void Oval(VertexHelper mesh, float x, float y, float rx, float ry, Color top, Color? bottom = null)
    {
        int count = rx > 55 ? 56 : rx > 12 ? 28 : 12;
        int start = mesh.currentVertCount;
        Color low = bottom ?? top;
        Vertex(mesh, new Vector2(x, y), Color.Lerp(low, top, .5f));
        for (int i = 0; i < count; i++)
        {
            float angle = 2 * Mathf.PI * i / count;
            float t = Mathf.Sin(angle);
            Vertex(mesh, new Vector2(x + rx * Mathf.Cos(angle), y + ry * t), Color.Lerp(low, top, .5f + .5f * t));
            mesh.AddTriangle(start, start + 1 + (i + 1) % count, start + 1 + i);
        }
    }

    void Vertex(VertexHelper mesh, Vector2 point, Color tint)
    {
        point.x *= Side;
        mesh.AddVert(point, tint, Vector2.zero);
    }
}
