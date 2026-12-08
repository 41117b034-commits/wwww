using UnityEngine;

public static class ChapterHuntingKnife
{
    public static readonly Vector3 Grip = new Vector3(-.005f, -.027f, 0);
    public static readonly Vector3 PalmGrip = new Vector3(-.010f, -.006f, -.047f);
    public static readonly Quaternion PalmRotation = Quaternion.AngleAxis(18, Vector3.forward) * Quaternion.Euler(-65, 0, 0);

    public static Transform Create(Transform parent)
    {
        var model = Resources.Load<GameObject>("Chapter3/HuntingKnife");
        if (!model)
        {
            Debug.LogError("Missing shared hunting knife model.", parent);
            return null;
        }
        var instance = Object.Instantiate(model, parent, false);
        instance.name = model.name;
        return instance.transform;
    }

    // Keep the authored pickup and equipment anchors, including their interaction references.
    public static void ReplaceArt(Transform anchor)
    {
        if (!anchor) return;
        int originalChildren = anchor.childCount;
        if (!Create(anchor)) return;
        for (int i = 0; i < originalChildren; i++) anchor.GetChild(i).gameObject.SetActive(false);
    }
}
