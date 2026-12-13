using System.Collections;
using UnityEngine;

public sealed partial class Chapter3Rescue
{
    public Chapter3Enemy AmbushGuard {get;private set;}
    public bool AmbushShotFired {get;private set;}
    public bool AmbushRevealed {get;private set;}
    public Vector3 AmbushHiddenPosition=>new Vector3(-9.35f,0,93.85f);
    public Vector3 AmbushFiringPosition=>new Vector3(-6.65f,0,93.65f);
    Renderer[] hiddenOfficer;
    bool bawanIntervening;

    bool ScuffleContinues(Chapter3Enemy guard)
    {
        return guard && !guard.Defeated && !guard.LegWounded &&
            (CurrentStage == Stage.Choice || (CombatActive && Flat(player.InteractionPosition, InjuryPosition) < 7f));
    }

    IEnumerator ScuffleAfterDialogue()
    {
        var guard = AmbushGuard;
        var bawan = school.bawan;
        if (!guard || !bawan || !bawan.Rig || !guard.actor.Rig) yield break;
        bawanIntervening = true;
        bawanMotor.Reset();
        bawanMotor.AvoidPeople = true;
        var rig = bawan.Rig;
        var other = guard.actor.Rig;
        guard.ScufflePartner = bawan;
        float spacing = Mathf.Clamp((rig.Height + other.Height) * .22f, .70f, .80f);
        Vector3 mark = bawan.transform.position;
        float nextCheck = 0f;
        bool hasMark = false;
        while (ScuffleContinues(guard))
        {
            if (Time.time >= nextCheck)
            {
                hasMark = FindScuffleMark(bawan, guard, spacing, out mark);
                nextCheck = Time.time + 1.25f;
            }
            if (hasMark)
            {
                if (Flat(bawan.transform.position, mark) < .12f) break;
                bawanMotor.Move(bawan, mark, 3.05f, .07f);
            }
            yield return null;
        }
        if (ScuffleContinues(guard))
        {
            Vector3 bawanStart = bawan.transform.position, officerStart = guard.transform.position;
            Vector3 along = Vector3.ProjectOnPlane(officerStart - bawanStart, Vector3.up).normalized;
            bawan.Face(officerStart);
            rig.pushTarget = other;
            float phase = 0f;
            int round = 0;
            while (ScuffleContinues(guard))
            {
                // Each performer gives ground and recovers, keeping the exchange beside the trail.
                float press = ScuffleBeat(phase);
                float answer = ScuffleBeat(Mathf.Repeat(phase + .50f, 1f));
                rig.pushWeight = press;
                guard.ScuffleReach = answer;
                guard.StagedCrouch = .18f * press + .055f * answer;
                Vector3 officerStep = officerStart + along * (.17f * press - .10f * answer);
                Vector3 bawanStep = bawanStart + along * (.07f * press - .08f * answer);
                if (Chapter3PathMotor.ClearForLeader(guard.actor, officerStep)) guard.transform.position = officerStep;
                if (Chapter3PathMotor.ClearForLeader(bawan, bawanStep)) bawan.transform.position = bawanStep;
                yield return null;
                phase += Time.deltaTime / (round % 2 == 0 ? 1.95f : 2.25f);
                if (phase >= 1f) { phase %= 1f; round++; }
            }
        }
        EndIntervention();
        if (CombatActive) SayDepartureLine();
    }

    static float ScuffleBeat(float phase)
    {
        float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.025f, .18f, phase));
        float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, .49f, phase));
        return reach * (1f - release);
    }

    // Prefer a clear profile beside the officer. A guest, the player or the rock can occupy either side.
    static readonly float[] scuffleAngles = { 74f, -74f, 105f, -105f, 52f, -52f, 137f, -137f };
    bool FindScuffleMark(Chapter2Actor bawan, Chapter3Enemy guard, float spacing, out Vector3 mark)
    {
        Vector3 centre = guard.transform.position;
        Vector3 view = Vector3.ProjectOnPlane(player.InteractionPosition - centre, Vector3.up).normalized;
        if (view.sqrMagnitude < .01f) view = guard.actor.Rig.Forward;
        float side = Vector3.Dot(Vector3.Cross(Vector3.up, view), bawan.transform.position - centre) >= 0f ? 1f : -1f;
        mark = centre;
        bool canWalkAround = false;
        for (int radius = 0; radius < 3; radius++)
        {
            foreach (float angle in scuffleAngles)
            {
                Vector3 point = centre + Quaternion.AngleAxis(angle * side, Vector3.up) * view * (spacing + .09f * radius);
                if (Chapter3PathMotor.ClearForLeader(bawan, point)) { mark = point; return true; }
                if (!canWalkAround && Chapter3PathMotor.CanStandForLeader(bawan, point))
                { mark = point; canWalkAround = true; }
            }
        }
        return canWalkAround;
    }

    void EndIntervention()
    {
        if (!bawanIntervening) return;
        if (school && school.bawan && school.bawan.Rig)
        {
            school.bawan.Rig.pushWeight = 0f;
            school.bawan.Rig.pushTarget = null;
        }
        if (AmbushGuard)
        {
            AmbushGuard.ScufflePartner = null;
            AmbushGuard.ScuffleReach = AmbushGuard.StagedCrouch = 0f;
            if (CombatActive && !AmbushGuard.Defeated) AmbushGuard.HoldFire(2f);
        }
        bawanMotor.Reset();
        bawanIntervening = false;
    }

    bool MoveBawanBesideAmbush()
    {
        if(!AmbushRevealed||!AmbushGuard||AmbushGuard.Defeated||Supporting||
            !CombatActive)return false;
        Vector3 feet=player.InteractionPosition;
        if(Flat(feet,InjuryPosition)>5f)return false;
        Vector3 toOfficer=Vector3.ProjectOnPlane(AmbushGuard.transform.position-feet,Vector3.up);
        if(toOfficer.sqrMagnitude<.01f)return false;
        var bawan=school.bawan;
        Vector3 forward=toOfficer.normalized,side=Vector3.Cross(Vector3.up,forward);
        Vector3 fromPlayer=Vector3.ProjectOnPlane(bawan.transform.position-feet,Vector3.up);
        float along=Vector3.Dot(fromPlayer,forward),across=Vector3.Dot(fromPlayer,side);
        bool inView=along>=-.45f&&along<=toOfficer.magnitude+.55f&&Mathf.Abs(across)<1.35f;
        if(inView||fromPlayer.sqrMagnitude<1.4f*1.4f||Flat(bawan.transform.position,AmbushGuard.transform.position)<1.4f)
        {
            // Step sideways at his current depth first, without crossing the player or the officer.
            if(across<-.1f || (Mathf.Abs(across)<=.1f && side.x<0))side=-side;
            Vector3 middle=feet+forward*Mathf.Clamp(along,-.9f,Mathf.Max(0,toOfficer.magnitude-1.4f));
            Vector3 target=middle+side*1.75f;
            if(!Chapter3PathMotor.ClearForLeader(bawan,target))
            {
                Vector3 other=middle-side*1.75f;
                if(Chapter3PathMotor.ClearForLeader(bawan,other))target=other;
                else if(!Chapter3PathMotor.Clear(target,target))target=feet-forward*.9f+side*1.75f;
            }
            bawanMotor.Move(bawan,target,Chapter3Player.WalkSpeed);
        }
        else
        {
            if(CurrentStage==Stage.Leaving)return false;
            if(!bawan.speaking)bawan.Face(AmbushGuard.transform.position);
        }
        return true;
    }
    void ShowAmbushOfficer(bool visible)
    {
        if (hiddenOfficer == null) return;
        foreach (var part in hiddenOfficer) if (part) part.forceRenderingOff = !visible;
    }
    void PrepareAmbush(bool checkpoint)
    {
        // Keep the waiting performer crouched behind the rock until the reunion cue.
        var go=Instantiate(combat.enemyTemplates[0],school.transform);
        go.name="林路岩石後埋伏的警察";
        go.transform.position=checkpoint?AmbushFiringPosition:AmbushHiddenPosition;
        AmbushGuard=go.GetComponent<Chapter3Enemy>();
        go.AddComponent<Chapter3AmbushScufflePose>();
        AmbushGuard.combat=combat;AmbushGuard.advances=false;AmbushGuard.attackInterval=7;
        AmbushGuard.engagementRange=17;AmbushGuard.escortTarget=null;
        AmbushGuard.AttackEnabled=false;AmbushGuard.StagedAimTarget=school.pihu;AmbushGuard.StagedAimWeight=1f;
        battle.Enemies.Add(AmbushGuard);go.SetActive(true);
        AmbushGuard.StagedCrouch=checkpoint?0:1;
        hiddenOfficer=go.GetComponentsInChildren<Renderer>(true);
        ShowAmbushOfficer(checkpoint);
        AmbushShotFired=AmbushRevealed=checkpoint;
    }
    GameObject woundMark;
    Material woundMaterial;
    void ShowPihuHit(bool impact)
    {
        var rig = school.pihu.Rig;
        if (!rig) return;
        if (!woundMark)
        {
            var leg = Chapter1WeddingRigBones.Resolve(rig.animator, HumanBodyBones.LeftLowerLeg, "L_Calf", "LeftLeg");
            if (!leg) return;
            Vector3 facing = Vector3.ProjectOnPlane(player.view.transform.position-leg.position, Vector3.up).normalized;
            float height = Mathf.Max(1f,rig.Height);
            woundMark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            woundMark.name = "比胡腿上的血跡";
            var collider = woundMark.GetComponent<Collider>(); collider.enabled=false; Destroy(collider);
            var spot = woundMark.transform;
            spot.SetPositionAndRotation(leg.position + facing * (height*.046f) - Vector3.up * (height*.045f),
                facing.sqrMagnitude>.01f ? Quaternion.LookRotation(facing) : Quaternion.identity);
            spot.localScale = new Vector3(.074f,.118f,.041f)*height;
            spot.SetParent(leg,true);
            if (!woundMaterial) woundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            woundMaterial.color = new Color(.38f,.035f,.025f);
            if (woundMaterial.HasProperty("_Smoothness")) woundMaterial.SetFloat("_Smoothness",.42f);
            woundMark.GetComponent<Renderer>().sharedMaterial=woundMaterial;
        }
        if (!impact) return;
        var burst = new GameObject("衣物中彈與血點").AddComponent<ParticleSystem>();
        burst.transform.SetPositionAndRotation(woundMark.transform.position,woundMark.transform.rotation);
        burst.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=burst.main;main.loop=false;main.playOnAwake=false;main.startLifetime=new ParticleSystem.MinMaxCurve(.12f,.32f);
        main.startSpeed=new ParticleSystem.MinMaxCurve(.45f,1.5f);main.startSize=new ParticleSystem.MinMaxCurve(.016f,.045f);
        main.gravityModifier=.65f; main.simulationSpace=ParticleSystemSimulationSpace.World;
        var emission=burst.emission;emission.enabled=false;
        var cone=burst.shape;cone.shapeType=ParticleSystemShapeType.Cone;cone.radius=.035f;cone.angle=32;
        var renderer=burst.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;
        renderer.mesh=woundMark.GetComponent<MeshFilter>().sharedMesh;renderer.sharedMaterial=woundMaterial;
        burst.Play();burst.Emit(13);Destroy(burst.gameObject,.65f);
    }

    void ReleaseAmbush()
    {
        EndIntervention();
        if(AmbushGuard)
        {
            if(battle)battle.Enemies.Remove(AmbushGuard);
            AmbushGuard.gameObject.SetActive(false);Destroy(AmbushGuard.gameObject);
        }
        hiddenOfficer=null;
        AmbushGuard=null;AmbushShotFired=AmbushRevealed=false;
    }
}
