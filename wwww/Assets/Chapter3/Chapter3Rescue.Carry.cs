using System.Collections;
using UnityEngine;

public sealed partial class Chapter3Rescue
{
    public bool CarryTransition {get;private set;}
    public Vector3 CarryFacing=>carryForward;
    Vector3 carryForward=Vector3.forward;
    float carrierYaw;
    Vector3 lastCarrierPosition;
    Chapter3CarryHands carryHands;
    Chapter3StretcherBearer upperBearer, lowerBearer;

    IEnumerator TransferToBearers()
    {
        var cloth = school.stretcherCloth;
        var pihu = school.pihu;
        Vector3 top = cloth.TransformPoint(Vector3.up * .5f);
        upperBearer = Chapter3StretcherBearer.Begin(school.tado, Pose, true, -cloth.right);
        lowerBearer = Chapter3StretcherBearer.Begin(school.bawan, Pose, false, cloth.right);
        player.FocusOn(Pose.BearerContact(true));
        yield return Say(school.tado,"到了，我接住他。你先喘口氣。",3.8f);
        while (!upperBearer.AtPatient || !lowerBearer.AtPatient) yield return null;
        yield return ReachForPihu(0, 1);

        // First take his weight at the player. Then carry him level to the bed.
        Vector3 start = pihu.transform.position;
        Vector3 away = Vector3.ProjectOnPlane(start - player.InteractionPosition, Vector3.up).normalized;
        Vector3 pickup = start + away * .45f;
        float holdY = Mathf.Max(top.y + .38f, pihu.GroundHeight + pihu.Rig.Height * .45f);
        Vector3 lifted = new Vector3(pickup.x, holdY, pickup.z);
        Vector3 aboveBed = new Vector3(top.x, holdY, top.z);
        Pose.BeginStretcher(cloth);
        yield return MoveSupported(start, lifted, top, 2.1f, true);
        player.FocusOn(top + Vector3.up * .4f);
        float travelTime = Mathf.Max(1.5f, Vector3.Distance(lifted, aboveBed) / .85f);
        yield return MoveSupported(lifted, aboveBed, top, travelTime, false);
        yield return MoveSupported(aboveBed, top, top, 3.2f, false);
        yield return ReachForPihu(1, 0);
        ReleaseBearers();
    }

    IEnumerator MoveSupported(Vector3 from, Vector3 to, Vector3 bed, float seconds, bool levelBody)
    {
        for (float elapsed = 0; ; elapsed += Time.deltaTime)
        {
            float blend = Mathf.SmoothStep(0, 1, elapsed / seconds);
            Vector3 centre = Vector3.Lerp(from, to, blend);
            var root = school.pihu.transform;
            root.position = new Vector3(centre.x, root.position.y, centre.z);
            // While levelling, blend directly from the captured piggyback pose
            // to the raised support plane. Carry and descent use that same plane.
            Pose.SetStretcherTransfer(levelBody ? blend : 1, (levelBody ? to : centre) - bed, levelBody ? 1 - blend : 0);
            if (elapsed >= seconds) yield break;
            yield return null;
        }
    }

    IEnumerator ReachForPihu(float from, float to)
    {
        for (float elapsed = 0; ; elapsed += Time.deltaTime)
        {
            upperBearer.Weight = lowerBearer.Weight = Mathf.SmoothStep(from, to, elapsed / .9f);
            if (elapsed >= .9f) yield break;
            yield return null;
        }
    }

    void ReleaseBearers()
    {
        if (upperBearer) upperBearer.Release();
        if (lowerBearer) lowerBearer.Release();
    }
    static Vector3 CarryPosition(Vector3 carrier,Vector3 forward)
    {var point=carrier-forward*.50f;point.y=0;return point;}

    Vector3 InitialCarryFacing()
    {
        var forward = Vector3.ProjectOnPlane(player.view.transform.forward, Vector3.up);
        return forward.sqrMagnitude > .01f ? forward.normalized : player.transform.forward;
    }

    Vector3 FollowCarrier(Vector3 carrier)
    {
        // Turning the head to check the passenger leaves the body facing along the path.
        float yaw = player.transform.eulerAngles.y;
        var facing = Quaternion.AngleAxis(Mathf.DeltaAngle(carrierYaw, yaw), Vector3.up) * carryForward;
        carrierYaw = yaw;
        Vector3 travel = Vector3.ProjectOnPlane(carrier - lastCarrierPosition, Vector3.up);
        lastCarrierPosition = carrier;
        if (player.IsVR && travel.sqrMagnitude > .000004f)
        {
            var gaze = InitialCarryFacing();
            if (Vector3.Dot(travel.normalized, gaze) > .65f)
                facing = Vector3.RotateTowards(facing, gaze, Time.deltaTime * 2.8f, 0);
        }
        return facing;
    }

    IEnumerator LiftOntoBack(Vector3 target)
    {
        CarryTransition=true;player.canMove=false;
        yield return TransferCarry(target,0,1,1.15f);
        CarryTransition=false;player.canMove=true;
        Pose.SetCarried(1,player.transform,carryForward);
    }
    bool TryPutDownPosition(out Vector3 target)
    {
        Vector3 right=Vector3.Cross(Vector3.up,carryForward),start=school.pihu.transform.position;
        foreach(var offset in new[]{right*1.2f+carryForward*.35f,-right*1.2f+carryForward*.35f,right*.95f-carryForward*.45f,-right*.95f-carryForward*.45f,-carryForward*1.3f})
        {
            target=player.InteractionPosition+offset;target.y=0;
            if(Chapter3PathMotor.Clear(start,target)&&Chapter3PathMotor.Clear(target,target))return true;
        }
        target=start;return false;
    }
    IEnumerator PutDownCarried(Vector3 target)
    {
        CarryTransition=true;player.canMove=false;FollowGuide.Hide();
        yield return TransferCarry(target,1,0,1.1f);
        Pose.SetCarried(0,player.transform,carryForward);
        CurrentStage=Stage.AwaitingLift;LiftProgress=0;CarryTransition=false;
        combat.weapons.gameObject.SetActive(true);player.speed=Chapter3Player.WalkSpeed;player.canMove=true;
        Notice(school.pihu.DisplayName,"我在這裡等你……",2.5f);
    }
    IEnumerator TransferCarry(Vector3 target,float from,float to,float seconds)
    {
        Vector3 start=school.pihu.transform.position;
        // A continuous transfer of the original actor, not a second avatar
        // attached to the camera. No view pitch is inherited by the carried body.
        for(float time=0;time<seconds;time+=Time.deltaTime)
        {
            float blend=Mathf.SmoothStep(0,1,time/seconds);
            school.pihu.transform.position=Vector3.Lerp(start,target,blend);
            Pose.SetCarried(Mathf.Lerp(from,to,blend),player.transform,carryForward);
            yield return null;
        }
        school.pihu.transform.position=target;Pose.SetCarried(to,player.transform,carryForward);
    }
}
