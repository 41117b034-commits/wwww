using System.Collections;
using UnityEngine;

public sealed partial class Chapter2Controller
{
    public bool Introducing { get; private set; }
    public string CameraBeat { get; private set; } = "gameplay";
    public Vector3 TreeFallDirection { get; private set; }
    public float TreeFallProgress { get; private set; }

    IEnumerator ClearChoppingSpace()
    {
        // Step to the player's left before handing over the axe. Keep the guide
        // outside both the close chopping view and the eventual falling trunk.
        var guide=workers[0];
        Vector3 forward=Vector3.ProjectOnPlane(sacredTree.position-treeApproach.position,Vector3.up).normalized;
        Vector3 left=-Vector3.Cross(Vector3.up,forward);
        Vector3 start=guide.transform.position;
        Vector3 end=treeApproach.position+left*3.6f+forward*.65f;
        end.y=start.y;
        guide.Rig.ClearInteractionPose();ui.Line("","");
        for(float t=0;t<1;t+=Time.deltaTime/1.2f)
        { guide.transform.position=Vector3.Lerp(start,end,Mathf.SmoothStep(0,1,t));guide.Face(end+forward);yield return null; }
        guide.transform.position=end;guide.Face(sacredTree.position);
    }

    IEnumerator FallingTreeWarning()
    {
        // Retain the player's actual position when choosing the fall direction.
        TreeFallDirection = Vector3.ProjectOnPlane(player.transform.position - sacredTree.position, Vector3.up).normalized;
        if (TreeFallDirection.sqrMagnitude < .01f) TreeFallDirection = Vector3.back;
        foreach (var worker in workers) worker.gameObject.AddComponent<Chapter2StartleReaction>().Prepare();
        yield return CameraShot(new Vector3(0, 1.95f, 3.3f), new Vector3(0, 1.05f, 9.5f), .7f);
        CameraBeat = "tree-warning";
        ui.Line(workers[0].DisplayName, "退後……它要倒下了。");
        float warningEnd = ChapterExitMenu.StoryTime + BeginChapterVoice(workers[0], "族人", "退後……它要倒下了。", 2.25f);
        Vector3 fallSide=Vector3.Cross(Vector3.up,TreeFallDirection).normalized;
        for (int i = 0; i < workers.Length; i++)
        {
            float side=Vector3.Dot(workers[i].transform.position-sacredTree.position,fallSide);
            // Move sideways out of the fall corridor, not backwards along it.
            Vector3 retreat=fallSide*(side>=0?1:-1);
            workers[i].GetComponent<Chapter2StartleReaction>().Begin(sacredTree,i,retreat);
        }
        // Startle resets speaking; keep the warning alive while retreating.
        workers[0].speaking = true;
        yield return new WaitForSeconds(2.25f);
        while (ChapterExitMenu.StoryTime < warningEnd) yield return null;
        if (chapterAudio) chapterAudio.StopVoice();
        workers[0].speaking = false;
        // Show the tree coming into the foreground while retaining room beside the trunk.
        yield return CameraShot(new Vector3(4.6f, 2.6f, 2.8f), sacredTree.position + Vector3.up * 3.2f, .7f);
        CameraBeat = "tree-falling";
    }

    IEnumerator IntroduceForest()
    {
        Introducing = true;
        ui.objective.text = "聆聽族人介紹聖地"; ui.hint.text = "";
        routeGuide.GuidanceEnabled = false;
        var guide = workers[0];
        guide.Face(player.transform.position);
        yield return CameraShot(player.view.transform.position, guide.transform.position + Vector3.up * .9f, .65f);
        CameraBeat = "introduction";
        yield return Say(guide, "族人", "前面就是西仔希克。這片森林，守護著我們的生活。", 6);
        yield return Say(guide, "族人", "現在開始你可以自由探索，了解這裡的環境。", 5);
        ui.Line("", "");
        player.Warp(player.transform.position, guide.transform.position);
        player.canMove = true; player.canLook = true;
        Introducing = false; CameraBeat = "exploration";
    }

    IEnumerator BeginForestEscort()
    {
        var guide = workers[0];
        Introducing = true;
        ui.objective.text = "跟隨族人，前往巨木";
        ui.hint.text = "";
        player.canMove = false; player.canLook = false;
        CameraBeat = "guide-approaching";
        yield return forestEscort.ComeToPlayer();
        guide.Face(player.transform.position);
        CameraBeat = "guide-in-front";
        guide.Rig.pointTarget = sacredTree; guide.Rig.pointProgress = 1;
        yield return Say(guide, "族人", "沿著這條小徑，跟我來。不要離隊太遠。", 3);
        guide.Rig.conversationTarget = null;
        Vector3 from = guide.Rig.Forward;
        Vector3 toward = Vector3.ProjectOnPlane(sacredTree.position - guide.transform.position, Vector3.up).normalized;
        for (float t = 0; t < 1; t += Time.deltaTime / 1.2f)
        { guide.Face(guide.transform.position + Vector3.Slerp(from, toward, Mathf.SmoothStep(0, 1, t))); yield return null; }
        guide.Face(sacredTree.position);
        guide.Rig.pointTarget = null; guide.Rig.pointProgress = 0;
        ui.Line("", "");
        // Hand control back at the same location the player finished exploring.
        player.canMove = true; player.canLook = true;
        ui.hint.text = "";
        routeGuide.GuidanceEnabled = true; Introducing = false; CameraBeat = "gameplay";
    }

    IEnumerator FrameSpeaker(Chapter2Actor actor)
    {
        Vector3 at = actor.transform.position;
        Vector3 position = at + new Vector3(actor.police ? .45f : -.35f, 1.55f, -3.9f);
        actor.Face(position);
        yield return CameraShot(position, at + Vector3.up * .9f, .65f);
        CameraBeat = actor.police ? "police-speaking" : "villager-speaking";
    }

    IEnumerator FrameTreeExchange()
    {
        var guide=workers[0];
        guide.Face(officer.transform.position);officer.Face(guide.transform.position);
        Vector3 midpoint=(guide.transform.position+officer.transform.position)*.5f;
        // Both partners remain visible, so the reply has an on-screen recipient.
        yield return CameraShot(midpoint+new Vector3(0,1.65f,-5.8f),midpoint+Vector3.up*1.05f,.7f);
        CameraBeat="police-speaking";
    }
    IEnumerator StepForwardToOfficer()
    {
        ui.Line("","");
        var guide=workers[0];Vector3 start=guide.transform.position;
        Vector3 direction=Vector3.ProjectOnPlane(officer.transform.position-start,Vector3.up).normalized;
        Vector3 end=start+direction*Mathf.Min(1.25f,Mathf.Max(0,Vector3.Distance(start,officer.transform.position)-2.2f));
        guide.Rig.BeginDepartureWalk(0);CameraBeat="villager-step-forward";
        for(float t=0;t<1;t+=Time.deltaTime/1.1f)
        {
            guide.transform.position=Vector3.Lerp(start,end,Mathf.SmoothStep(0,1,t));
            guide.Face(officer.transform.position);officer.Face(guide.transform.position);yield return null;
        }
        guide.transform.position=end;guide.Face(officer.transform.position);officer.Face(end);
        CameraBeat="villager-speaking";
    }

    IEnumerator FrameConfrontation()
    {
        yield return CameraShot(new Vector3(.15f, 1.6f, 3.7f), new Vector3(.15f, .85f, 8.7f), .75f);
        CameraBeat = "confrontation";
        workers[0].Face(officer.transform.position); officer.Face(workers[0].transform.position);
    }

    IEnumerator CameraShot(Vector3 position, Vector3 target, float seconds)
    {
        player.canMove = false; player.canLook = false;
        if (player.IsVR)
        {
            // Move the XR origin under a short fade; tracked head rotation stays in control.
            yield return Fade(1, .18f);
            player.WarpViewToGround(position, target);
            yield return Fade(0, .25f);
            yield break;
        }
        var view = player.view.transform;
        Vector3 start = view.position; Quaternion rotation = view.rotation;
        Quaternion end = Quaternion.LookRotation(target - position);
        for (float t = 0; t < 1; t += Time.deltaTime / seconds)
        { float k = Mathf.SmoothStep(0, 1, t); view.SetPositionAndRotation(Vector3.Lerp(start, position, k), Quaternion.Slerp(rotation, end, k)); yield return null; }
        view.SetPositionAndRotation(position, end);
    }

    IEnumerator RestoreChoppingView()
    {
        player.canMove = false;
        bool fade = player.IsVR;
        if (fade) yield return Fade(1, .18f);
        PlaceChoppingStance();
        if (fade) yield return Fade(0, .25f);
        player.canLook = true; CameraBeat = "chopping";
    }

    void PlaceChoppingStance()
    {
        const float markAboveEye = .30f;
        Vector3 approach = treeApproach.position;
        Vector3 outward = Vector3.ProjectOnPlane(approach - sacredTree.position, Vector3.up).normalized;
        chopStance = approach + outward * DesktopChopSetback;
        if (player.IsVR)
        {
            float eyeHeight = player.TryGetTrackedHeadPosition(out var head) ? head.y
                : Chapter2Player.StandingEyeHeight + Chapter2Player.TrackingClearance + player.vrHeightOffset;
            chopMarkHeight = approach.y - sacredTree.position.y + eyeHeight + markAboveEye;
            // Measure from the near bark so an off-centre headset still starts within axe reach.
            if (TryGetChopContact(approach, out var bark))
                chopStance = bark.point + outward * .88f;
        }
        var boundary = player.worldBoundary;
        float floor = boundary && boundary.GroundHeight(chopStance, out float y) ? y : approach.y;
        chopStance.y = floor + .02f;
        if (player.IsVR) player.WarpViewToGround(chopStance, sacredTree.position, floor);
        else player.Warp(chopStance, sacredTree.position);
        // Keep the notch fixed on the tree after the player leans or crouches.
        chopMarkHeight = player.view.transform.position.y - sacredTree.position.y + markAboveEye;
    }
}
