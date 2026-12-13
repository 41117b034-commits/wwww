using UnityEngine;

// Animates the rendered prop and hand. Tracking, aim and input keep their own transforms.
internal readonly struct ChapterRifleReloadPose
{
    readonly Transform bolt, handle;
    readonly Vector3 home, pivot;
    readonly Quaternion rest;

    internal ChapterRifleReloadPose(Transform movingPart)
    {
        bolt = movingPart;
        handle = bolt ? bolt.Find("槍機柄球") : null;
        var body = bolt ? bolt.Find("槍機") : null;
        home = bolt ? bolt.localPosition : Vector3.zero;
        rest = bolt ? bolt.localRotation : Quaternion.identity;
        pivot = body ? Vector3.Scale(body.localPosition, bolt.localScale) : Vector3.zero;
    }

    static float Slide(float progress)
    {
        float outwards = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.23f, .40f, progress));
        return outwards * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.63f, .79f, progress)));
    }

    static float Turn(float progress)
    {
        float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.17f, .27f, progress));
        return lift * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.76f, .86f, progress)));
    }

    internal void PoseBolt(float progress)
    {
        if (!bolt) return;
        // The scene group is at the rifle origin, while the visible cylinder is off-centre.
        Quaternion turn = Quaternion.AngleAxis(32f * Turn(progress), Vector3.forward);
        Vector3 shift = rest * (pivot - turn * pivot);
        bolt.SetLocalPositionAndRotation(home + shift + Vector3.back * (.10f * Slide(progress)), rest * turn);
    }

    internal void PoseHand(Transform hand, Transform rifle, float progress)
    {
        if (!hand || !rifle || !handle || progress <= 0f) return;
        float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f, .17f, progress));
        float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.86f, .985f, progress));
        float weight = reach * (1f - release);
        Vector3 palm = ChapterHuntingKnife.PalmGrip;
        Vector3 contact = Vector3.Lerp(hand.TransformPoint(palm), handle.position, weight);
        contact += rifle.TransformVector(new Vector3(.028f, .020f, 0f)) * Mathf.Sin(weight * Mathf.PI);
        Quaternion wrist = rifle.rotation * Quaternion.Euler(-46f - 9f * Slide(progress), 13f, 32f + 18f * Turn(progress));
        hand.rotation = Quaternion.Slerp(hand.rotation, wrist, weight);
        hand.position += contact - hand.TransformPoint(palm);
    }
}
