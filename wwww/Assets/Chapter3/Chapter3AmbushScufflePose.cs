using UnityEngine;

// The left hand leaves the lowered prop after the ordinary grip layers have run.
[DefaultExecutionOrder(4850)]
public sealed class Chapter3AmbushScufflePose : MonoBehaviour
{
    Chapter3Enemy officer;
    void Awake() { officer = GetComponent<Chapter3Enemy>(); }

    void LateUpdate()
    {
        if (!officer || officer.Defeated || !officer.ScufflePartner || officer.ScuffleReach <= 0f) return;
        var rig = officer.actor.Rig;
        var partner = officer.ScufflePartner.Rig;
        if (!rig || !partner || !rig.LeftHand) return;
        Vector3 right = Vector3.Cross(Vector3.up, rig.Forward);
        // Both performers meet at arm's length: the officer pushes back and Bawan brings his hand up to resist.
        Vector3 meeting = Vector3.Lerp(partner.ShoveChest, rig.ShoveChest, .47f) - right * (.07f * rig.Height);
        float reach = officer.ScuffleReach;
        Vector3 block = Vector3.Lerp(partner.PropPalmPosition(false), meeting, reach);
        Vector3 reply = Vector3.Lerp(rig.PropPalmPosition(true), meeting, reach);
        partner.ApplyPropGrip(false, block, Vector3.up, partner.Forward, -right - Vector3.up * .45f, 0f);
        rig.ApplyPropGrip(true, reply, Vector3.up, rig.Forward, -right - Vector3.up * .4f, 0f);
    }
}
