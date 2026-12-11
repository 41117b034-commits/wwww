using UnityEngine;
using UnityEngine.XR;

// Place the carrier's own closed hands under the passenger's posed thighs.
[DefaultExecutionOrder(4800)]
public sealed class Chapter3CarryHands : MonoBehaviour
{
    Chapter3Rescue rescue;
    Chapter3Player player;
    Chapter3Weapons equipment;
    Transform visualRoot;
    readonly Transform[] hands = new Transform[2];
    readonly Chapter3RifleSleeve[] sleeves = new Chapter3RifleSleeve[2];

    public void Configure(Chapter3Rescue branch, Chapter3Player carrier, Chapter3Weapons weapons)
    {
        rescue = branch;
        player = carrier;
        equipment = weapons;
    }

    void LateUpdate()
    {
        var pose = rescue ? rescue.Pose : null;
        bool carrying = rescue && (rescue.Supporting || rescue.CurrentStage == Chapter3Rescue.Stage.Handoff);
        if (!carrying || !player || !player.IsVR || !equipment || !pose || !pose.BonesReady || pose.CarryWeight <= .001f)
        {
            if (visualRoot && visualRoot.gameObject.activeSelf) visualRoot.gameObject.SetActive(false);
            return;
        }

        if (!visualRoot)
        {
            visualRoot = new GameObject("背負比胡的雙手").transform;
            visualRoot.SetParent(transform, false);
            CreateHand(0, equipment.leftHand);
            CreateHand(1, equipment.rightHand);
        }
        if (!visualRoot.gameObject.activeSelf) visualRoot.gameObject.SetActive(true);
        visualRoot.rotation = Quaternion.LookRotation(rescue.CarryFacing);
        for (int i = 0; i < hands.Length; i++)
        {
            Transform hand = hands[i];
            if (!hand) continue;
            bool left = i == 0;
            bool tracked = player.TryGetHandPose(left ? XRNode.LeftHand : XRNode.RightHand, out var controller);
            if (hand.gameObject.activeSelf != tracked) hand.gameObject.SetActive(tracked);
            if (tracked)
            {
                Vector3 inward = visualRoot.right * (left ? 1f : -1f);
                Quaternion cup = Quaternion.LookRotation(inward * .78f - visualRoot.forward * .60f + Vector3.up * .18f, Vector3.up);
                float grip = Mathf.SmoothStep(0, 1, pose.CarryWeight);
                hand.rotation = Quaternion.Slerp(controller.rotation, cup, grip);
                Vector3 contact = Vector3.Lerp(controller.position, pose.ThighSupport(left), grip);
                hand.position += contact - hand.TransformPoint(ChapterHuntingKnife.PalmGrip);
            }
            Chapter3RifleSleeve.Show(ref sleeves[i], hand, left, equipment.sleeveFabric,
                visualRoot, player.view.transform, tracked, carrying: true);
        }
    }

    void CreateHand(int index, Transform weaponHand)
    {
        var source = weaponHand ? weaponHand.GetComponentInChildren<Chapter3ViewArm>(true) : null;
        if (!source || !source.vrHandMesh) return;
        var obj = new GameObject(index == 0 ? "左手托腿" : "右手托腿", typeof(MeshFilter), typeof(MeshRenderer));
        obj.layer = source.gameObject.layer;
        var hand = obj.transform;
        hand.SetParent(visualRoot, false);
        hand.localScale = new Vector3(index == 0 ? -1f : 1f, 1f, 1f);
        obj.GetComponent<MeshFilter>().sharedMesh = source.vrHandMesh;
        obj.GetComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        hands[index] = hand;
    }

    void OnDisable()
    {
        if (visualRoot) visualRoot.gameObject.SetActive(false);
    }
}
