using UnityEngine;

// Pose the hands after the guest's walk and thank-you animation have evaluated.
[DefaultExecutionOrder(5400)]
public sealed class Chapter1WeddingFishPlate : MonoBehaviour
{
    [System.Serializable]
    private struct Palm
    {
        public Vector3 surface, fingers, normal;
    }

    [System.Serializable]
    private struct ReceiverPalms
    {
        public string meshName;
        public Palm left, right;
    }

    private sealed class ServingHand
    {
        internal readonly Transform shoulder, elbow, wrist;
        private Quaternion palmFrame;
        private Vector3 palmCenter;

        internal ServingHand(Animator animator, bool left, Palm palm)
        {
            shoulder = Chapter1WeddingRigBones.Resolve(animator, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
                left ? "L_Upperarm" : "R_Upperarm");
            elbow = Chapter1WeddingRigBones.Resolve(animator, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                left ? "L_Forearm" : "R_Forearm");
            wrist = Chapter1WeddingRigBones.Resolve(animator, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand,
                left ? "L_Hand" : "R_Hand");
            if (!shoulder || !elbow || !wrist) return;
            if (palm.fingers.sqrMagnitude > .5f)
            {
                // The original portrait meshes are not CPU-readable in the player.
                // These points are on the palm skin in each wrist's bind space.
                palmFrame = Quaternion.LookRotation(palm.fingers, palm.normal);
                palmCenter = palm.surface;
                return;
            }
            Vector3 fingers = (wrist.position - elbow.position).normalized;
            Transform middle = animator.isHuman ? animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal) : null;
            Vector3 contact = middle ? Vector3.Lerp(wrist.position, middle.position, .74f)
                : wrist.position + (wrist.position - elbow.position) * .34f;
            if (middle) fingers = (middle.position - wrist.position).normalized;
            palmFrame = Quaternion.Inverse(wrist.rotation) * Quaternion.LookRotation(fingers, shoulder.forward);
            palmCenter = wrist.InverseTransformPoint(contact);
        }

        internal void Support(Vector3 contact, Vector3 fingers, Vector3 normal, Vector3 outside)
        {
            Quaternion rotation = Quaternion.LookRotation(fingers, normal) * Quaternion.Inverse(palmFrame);
            Vector3 offset = Quaternion.Inverse(wrist.rotation) * wrist.TransformVector(palmCenter);
            Chapter1IncidentRig.Solve(shoulder, elbow, wrist, contact - rotation * offset, outside * .62f - Vector3.up);
            wrist.rotation = rotation;
        }
    }

    private ServingHand left, right;
    private float stature, leftHandShare;
    internal bool RightHandHoldsCup { get; set; }
    [SerializeField] private Transform fishRest, leftSupport, rightSupport;
    [SerializeField] private ReceiverPalms[] receiverPalms;
    public Transform FishRest => fishRest;

    public bool Prepare(Animator animator, float height)
    {
        ReceiverPalms palms = default;
        if (receiverPalms != null)
            foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.sharedMesh) continue;
                palms = System.Array.Find(receiverPalms, entry => entry.meshName == skin.sharedMesh.name);
                if (palms.meshName != null) break;
            }
        left = new ServingHand(animator, true, palms.left);
        right = new ServingHand(animator, false, palms.right);
        if (!left.shoulder || !left.elbow || !left.wrist || !right.shoulder || !right.elbow || !right.wrist)
            return false;
        stature = height;
        transform.localScale = Vector3.one * (.39f * height);
        LateUpdate();
        return true;
    }

    private void LateUpdate()
    {
        if (stature <= 0f) return;
        Vector3 across = Vector3.ProjectOnPlane(right.shoulder.position - left.shoulder.position, Vector3.up).normalized;
        Vector3 forward = Vector3.Cross(across, Vector3.up);
        Vector3 center = (left.shoulder.position + right.shoulder.position) * .5f
            + (forward * .218f - Vector3.up * .144f) * stature;
        leftHandShare = Mathf.MoveTowards(leftHandShare, RightHandHoldsCup ? 1f : 0f, Time.deltaTime * 3.2f);
        center -= across * (.14f * stature * leftHandShare);
        transform.SetPositionAndRotation(center, Quaternion.LookRotation(forward) * Quaternion.Euler(9f, 0f, 0f));
        Vector3 support = Vector3.Lerp(leftSupport.position, center - transform.up * (.014f * stature), leftHandShare);
        left.Support(support, leftSupport.forward, leftSupport.up, -across);
        if (!RightHandHoldsCup) right.Support(rightSupport.position, rightSupport.forward, rightSupport.up, across);
    }
}
