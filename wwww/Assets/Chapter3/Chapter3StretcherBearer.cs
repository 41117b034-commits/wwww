using UnityEngine;

// Read Pihu's posed bones after the carry and stretcher layer has finished.
[DefaultExecutionOrder(4750)]
public sealed class Chapter3StretcherBearer : MonoBehaviour
{
    Chapter2Actor actor;
    Chapter3InjuryPose patient;
    bool upper;
    Vector3 outside;
    Transform spine;
    readonly Transform[] shoulders = new Transform[2], elbows = new Transform[2];
    public float Weight { get; set; }
    public bool AtPatient { get; private set; }

    public static Chapter3StretcherBearer Begin(Chapter2Actor actor, Chapter3InjuryPose patient, bool upper, Vector3 outside)
    {
        var bearer = actor.GetComponent<Chapter3StretcherBearer>() ?? actor.gameObject.AddComponent<Chapter3StretcherBearer>();
        bearer.actor = actor; bearer.patient = patient; bearer.upper = upper; bearer.outside = outside;
        var animator = actor.Rig.animator;
        bearer.shoulders[0] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftUpperArm, "L_Upperarm", "LeftArm");
        bearer.shoulders[1] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightUpperArm, "R_Upperarm", "RightArm");
        bearer.elbows[0] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftLowerArm, "L_Forearm", "LeftForeArm");
        bearer.elbows[1] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightLowerArm, "R_Forearm", "RightForeArm");
        bearer.spine = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Spine, "Spine", "Spine1", "Waist");
        bearer.AtPatient = false; bearer.Weight = 0; bearer.enabled = true;
        return bearer;
    }

    void LateUpdate()
    {
        if (!patient) return;
        Vector3 contact = patient.BearerContact(upper);
        float height = actor.Rig.Height;
        Vector3 stand = contact + outside * (height * .32f);
        // Hands reach across the canvas. Feet must stay far enough outside its
        // poles for the walking capsule to take its first step after release.
        var bed = patient.Stretcher;
        if (bed)
        {
            Vector3 fromBed = stand - bed.position;
            float halfLength = bed.TransformVector(Vector3.forward * .5f).magnitude;
            if (Mathf.Abs(Vector3.Dot(fromBed, bed.forward)) < halfLength + .45f)
            {
                float halfWidth = bed.TransformVector(Vector3.right * .5f).magnitude;
                float railClearance = halfWidth + .07f + Chapter3PathMotor.LeaderRadius;
                stand += outside * Mathf.Max(0f, railClearance - Vector3.Dot(fromBed, outside));
            }
        }
        stand.y = transform.position.y;
        if ((transform.position - stand).sqrMagnitude > .0001f)
            transform.position = Vector3.MoveTowards(transform.position, stand, 2.5f * Time.deltaTime);
        AtPatient = (transform.position - stand).sqrMagnitude < .012f;
        actor.Face(Weight > 0 || AtPatient ? contact : stand);
        if (Weight <= 0 || !shoulders[0] || !shoulders[1]) return;

        Vector3 forward = actor.Rig.Forward, right = Vector3.Cross(Vector3.up, forward);
        float shoulderY = (shoulders[0].position.y + shoulders[1].position.y) * .5f;
        float drop = Mathf.Clamp(shoulderY - contact.y - height * .20f, 0, height * .42f);
        actor.BendWithPlantedFeet(drop * Weight);
        if (spine) spine.rotation = Quaternion.AngleAxis(28f * Weight, right) * spine.rotation;
        for (int i = 0; i < 2; i++)
        {
            var hand = i == 0 ? actor.Rig.LeftHand : actor.Rig.RightHand;
            if (!elbows[i] || !hand) continue;
            var side = (i == 0 ? -1 : 1) * right;
            Vector3 wrist = contact + side * (height * .09f);
            Vector3 before = hand.position - elbows[i].position;
            Quaternion rotation = hand.rotation;
            Chapter1IncidentRig.Solve(shoulders[i], elbows[i], hand, Vector3.Lerp(hand.position, wrist, Weight), side - Vector3.up);
            hand.rotation = Quaternion.FromToRotation(before, hand.position - elbows[i].position) * rotation;
        }
    }

    public void Release()
    {
        Weight = 0; AtPatient = false; patient = null; enabled = false;
    }
}
