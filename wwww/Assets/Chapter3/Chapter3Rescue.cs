using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Authored rescue branch. Choice is retained on retry; the ending commits the
// chapter result only after the outcome and Mona's roll call and close.
public sealed partial class Chapter3Rescue : MonoBehaviour
{
    public enum Stage { Inactive, Advancing, Injury, Choice, AwaitingLift, Supporting, Leaving, Handoff, Down, Complete, InjuryDialogue }
    public enum Decision { None, Rescue, Leave }
    public Stage CurrentStage {get;private set;}
    public Decision Selected {get;private set;}
    public bool Active=>CurrentStage!=Stage.Inactive;
    public bool Supporting=>CurrentStage==Stage.Supporting;
    public bool CombatActive=>CurrentStage==Stage.AwaitingLift||Supporting||CurrentStage==Stage.Leaving;
    public float LiftProgress {get;private set;}
    public int Health {get;private set;}=100;
    public int Retries {get;private set;}
    public bool Delivered {get;private set;}
    public bool CompanionsWaiting {get;private set;}
    Vector3 injuryPosition=new Vector3(-3,0,92);
    public Vector3 InjuryPosition=>injuryPosition;
    public Vector3 ReceptionPosition=>new Vector3(13,0,106);
    public Button ChoiceRescue {get;private set;}
    public Button ChoiceLeave {get;private set;}
    public Chapter3InjuryPose Pose {get;private set;}
    public Chapter3Ending Ending {get;private set;}
    public Chapter3RouteGuide FollowGuide {get;private set;}
    Chapter3SchoolController school;
    Chapter3SchoolBattle battle;
    Chapter3Player player;
    Chapter3Combat combat;
    Chapter3Presentation ui;
    GameObject choicePanel;
    readonly Chapter3PathMotor bawanMotor=new Chapter3PathMotor(),pihuMotor=new Chapter3PathMotor(),tadoMotor=new Chapter3PathMotor();
    readonly Dictionary<Chapter2Actor,Vector3> bypasses=new Dictionary<Chapter2Actor,Vector3>();
    int bawanIndex,pihuIndex,tadoIndex;
    bool forestPartyReady;
    float hurtAt=-10,noticeUntil;
    AudioSource footsteps;
    AudioClip leftStep,rightStep;
    Vector3 lastStepPosition;
    float walkedSinceStep;
    bool nextStepIsLeft;
    Collider[] pihuColliders;
    bool[] colliderEnabled;
    static Vector3 P(float x,float z)=>new Vector3(x,0,z);
    static readonly Vector3[] approach={P(0,82),P(0,85),P(-3,92)};
    static readonly Vector3[] exit={P(-3,94),P(0,98),P(8,103),P(13,106)};

    public void Begin(Chapter3SchoolController owner,Chapter3SchoolBattle encounter)
    {
        Suspend();school=owner;battle=encounter;player=school.player;combat=school.flow.combat;ui=school.ui;
        if(!Ending)Ending=GetComponent<Chapter3Ending>()??gameObject.AddComponent<Chapter3Ending>();
        Ending.PrepareEntrance(owner);
        Selected=Decision.None;Retries=0;Health=100;Delivered=false;LiftProgress=0;injuryPosition=P(-3,92);
        Pose=school.pihu.GetComponent<Chapter3InjuryPose>();if(!Pose)Pose=school.pihu.gameObject.AddComponent<Chapter3InjuryPose>();
        Pose.Configure(school.pihu);Pose.ResetPose();
        pihuColliders=school.pihu.GetComponentsInChildren<Collider>(true);colliderEnabled=new bool[pihuColliders.Length];
        for(int i=0;i<pihuColliders.Length;i++)colliderEnabled[i]=pihuColliders[i].enabled;
        if(!choicePanel)BuildChoice();choicePanel.SetActive(false);battle.Menu.Hide();
        bawanIndex=pihuIndex=tadoIndex=0;forestPartyReady=false;bawanMotor.Reset();pihuMotor.Reset();tadoMotor.Reset();
        combat.weapons.Suspend();combat.hud.SetActive(false);ui.Say("",null);
        CurrentStage=Stage.Advancing;player.speed=Chapter3Player.WalkSpeed;player.canMove=player.canLook=true;
        school.GetComponentInChildren<Chapter3SchoolAmbient>()?.FollowIntoForest(player.transform);
        PrepareAmbush(false);
        player.FocusOn(P(0,85)+Vector3.up*1.2f);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        ui.objective.text="與巴萬、比胡、達多沿林路離開學校";
        if(!FollowGuide)FollowGuide=gameObject.AddComponent<Chapter3RouteGuide>();
        FollowGuide.ShowAhead(player.transform.position,approach,player.transform);
    }
    void Update()
    {
        if(!Active||!school)return;
        UpdateAmbush();
        if(CurrentStage==Stage.Advancing){AdvanceTogether();return;}
        if(CurrentStage==Stage.Choice)
        {
            int choice=player.ReadChoice(2);
            if(choice==1)Choose(Decision.Rescue);
            else if(choice==2)Choose(Decision.Leave);
            return;
        }
        if(CurrentStage==Stage.Down){if(battle.Menu.CanConfirmRetry&&player.ConsumeRetryPress())Retry();return;}
        if(!CombatActive)return;
        if(noticeUntil>0&&Time.time>=noticeUntil&&!ui.VoiceBusy){noticeUntil=0;ui.Say("",null);}
        combat.playerTarget.position=player.TorsoPosition;
        MoveAlong(school.tado,tadoMotor,exit,ref tadoIndex,3.2f,false,Vector3.right*1.1f);
        if(Selected==Decision.Leave)
        {
            UpdateLeavingFootsteps();
            MoveAlong(school.bawan,bawanMotor,exit,ref bawanIndex,Chapter3Player.WalkSpeed,true,Vector3.left*1.1f);
        }
        else
        {
            Vector3 escort=player.transform.position+Vector3.left*1.8f+Vector3.forward*2;
            // Follow the moving formation slot continuously. A one-metre gate
            // made Bawan alternate full-speed strides and idle every few frames
            // while the supported player moved at 1.15 m/s.
            float gap=Flat(school.bawan.transform.position,escort);
            float pace=Supporting?Mathf.Min(Chapter3Player.WalkSpeed,1.15f+gap*.8f):Chapter3Player.WalkSpeed;
            if(school.bawan.Rig)school.bawan.Rig.smoothLocomotion=true;
            bawanMotor.Move(school.bawan,escort,pace,.01f);
            if(gap<.02f)school.bawan.Face(school.pihu.transform.position);
        }
        if(CurrentStage==Stage.AwaitingLift)
        {
            bool near=Flat(player.InteractionPosition,school.pihu.transform.position)<=2;
            WorkLift(player.HoldAction(CanLift),Time.deltaTime);
            if(!Supporting)
            {
                player.speed=combat.weapons.Aiming?1.7f:Chapter3Player.WalkSpeed;
                ui.objective.text="救援比胡 · 靠近並背起他";
                ui.hint.text=Flat(player.InteractionPosition,school.pihu.transform.position)<.65f?"退後半步，站到比胡身旁再按住"+player.HoldKey+"背起。":near?"按住"+player.HoldKey+"背起比胡　"+Mathf.FloorToInt(LiftProgress*100)+"%":"靠近比胡 · 先處理掩體後的警察，再背他離開";
            }
        }
        else if(Supporting)
        {
            if(!CarryTransition)
            {UpdateSupport();if(player.ActionPressed)PutDown();}
            ui.objective.text="背著比胡前往林間接應處";
            ui.hint.text=CarryTransition?"扶穩比胡，完成背起或放下的動作……":(player.IsVR?"左搖桿移動 · 右扳機放下比胡":"背比胡前往接應處，放下後可使用武器");
        }
        else
        {player.speed=combat.weapons.Aiming?1.7f:Chapter3Player.WalkSpeed;ui.objective.text="跟上巴萬，前往林間接應處";ui.hint.text="比胡留在林路轉折處 · "+combat.weapons.Controls;}
        UpdateHud();
        bool playerArrived=Flat(player.transform.position,ReceptionPosition)<2.6f;
        bool pihuArrived=Selected==Decision.Leave||(Supporting&&Flat(school.pihu.transform.position,ReceptionPosition)<3.5f);
        if(!CarryTransition&&playerArrived&&pihuArrived&&tadoIndex>=exit.Length&&Flat(school.bawan.transform.position,ReceptionPosition)<5)
            StartCoroutine(Handoff());
    }
    void AdvanceTogether()
    {
        // Finish each real campus route before two leaders leave the third
        // behind. The player can still reach the rear early; no actor warps.
        if(!forestPartyReady)
        {
            bool bawanReady=battle.ContinueToAssembly(school.bawan);
            bool pihuReady=battle.ContinueToAssembly(school.pihu);
            bool tadoReady=battle.ContinueToAssembly(school.tado);
            forestPartyReady=bawanReady&&pihuReady&&tadoReady;
            if(!forestPartyReady)
            {
                string pending=!tadoReady?school.tado.DisplayName:!bawanReady?school.bawan.DisplayName:school.pihu.DisplayName;
                var late=!tadoReady?school.tado:!bawanReady?school.bawan:school.pihu;
                ui.hint.text=pending+"正沿出口趕來（距離 "+Mathf.CeilToInt(Flat(late.transform.position,player.transform.position))+" 公尺），三人會一起走入林路。";
                CompanionsWaiting=true;return;
            }
        }
        // Everyone walks the same established rear route before the fixed event.
        CompanionsWaiting=false;
        if(battle.ContinueToAssembly(school.bawan))MoveAlong(school.bawan,bawanMotor,approach,ref bawanIndex,Chapter3Player.WalkSpeed,true,Vector3.left*1.15f);
        if(battle.ContinueToAssembly(school.pihu))MoveAlong(school.pihu,pihuMotor,approach,ref pihuIndex,Chapter3Player.WalkSpeed,true,Vector3.zero);
        if(battle.ContinueToAssembly(school.tado))MoveAlong(school.tado,tadoMotor,approach,ref tadoIndex,Chapter3Player.WalkSpeed,true,Vector3.right*1.15f);
        ui.hint.text=CompanionsWaiting?"同伴在前方等你，沿黃色箭頭走近後繼續。":"沿黃色箭頭前進，同伴會跟上";
        if(bawanIndex>=approach.Length&&pihuIndex>=approach.Length&&tadoIndex>=approach.Length&&Flat(player.transform.position,InjuryPosition)<5)
        {
            // The player may stand on the authored marker. Pihu can arrive
            // beside them and be injured there, without a snap to their feet.
            injuryPosition=school.pihu.transform.position;injuryPosition.y=0;
            StartCoroutine(Injury());
        }
    }
    IEnumerator Injury()
    {
        FollowGuide.Hide();
        CurrentStage=Stage.Injury;CompanionsWaiting=false;player.canMove=false;player.canLook=true;
        ui.objective.text="比胡受傷了";ui.hint.text="";player.FocusOn(InjuryPosition+Vector3.up*.9f);
        if (AmbushGuard)
        {
            ShowAmbushOfficer(true);
            ambushRevealing = true;
            for (float elapsed=0; elapsed<.72f; elapsed+=Time.deltaTime)
            {
                float rise=Mathf.SmoothStep(0,1,elapsed/.72f);
                AmbushGuard.StagedCrouch=1-rise;
                AmbushGuard.StagedAimWeight=rise;
                yield return null;
            }
            AmbushGuard.StagedCrouch=0;
            // A player standing in the narrow rock exit must not block the story cue.
            float exitDeadline = Time.time + 4.5f;
            while (ambushRevealing && Time.time < exitDeadline) yield return null;
            ambushRevealing = false;
            AmbushRevealed = true;
            AmbushGuard.FireStagedShot();
        }
        AmbushShotFired=true;
        ShowPihuHit(true);
        SetPihuCollision(false);
        for(float t=0;t<1.35f;t+=Time.deltaTime){Pose.SetInjured(Mathf.SmoothStep(0,1,t/1.35f));yield return null;}
        Pose.SetInjured(1);
        CurrentStage=Stage.InjuryDialogue;
        yield return Say(school.pihu,"啊……我的腿！我走不動了……",3.6f);
        yield return Say(school.bawan,"比胡！前面還有警察。你背他，我替你看著路！",4.5f);
        yield return Say(school.tado,"我先到前面的接應棚。把他帶過來！",3.5f);
        CurrentStage=Stage.Choice;ui.objective.text="決定是否救援比胡";ui.hint.text=player.IsVR?"左手 X 救援　｜　右手 A 留下比胡":"選擇是否救援比胡";
        choicePanel.SetActive(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
    public bool Choose(Decision decision)
    {
        if(CurrentStage!=Stage.Choice||decision==Decision.None)return false;
        Selected=decision;choicePanel.SetActive(false);ResetCheckpoint(false);return true;
    }
    void ResetCheckpoint(bool retry)
    {
        if(retry){ClearGuard();PrepareAmbush(true); ShowPihuHit(false);}
        bypasses.Clear();bawanMotor.Reset();pihuMotor.Reset();tadoMotor.Reset();bawanIndex=tadoIndex=0;
        Health=100;hurtAt=-10;noticeUntil=0;LiftProgress=0;Delivered=false;
        CarryTransition=false;Pose.SetCarried(0,player.transform,Vector3.forward);
        Pose.SetSupported(0,player.transform);Pose.SetInjured(1);SetPihuCollision(false);
        school.pihu.transform.position=InjuryPosition;school.pihu.Face(InjuryPosition+Vector3.back);
        if(retry)
        {
            school.bawan.transform.position=P(-5,93);school.tado.transform.position=P(-.8f,94);
            player.Warp(P(-3.7f,90.5f)+Vector3.up*.06f,InjuryPosition+Vector3.up*.7f);
        }
        if(AmbushGuard){AmbushGuard.StagedAimTarget=null;AmbushGuard.AttackEnabled=true;AmbushGuard.HoldFire(2);}
        CurrentStage=Selected==Decision.Rescue?Stage.AwaitingLift:Stage.Leaving;
        battle.Menu.Hide();combat.weapons.ResetEquipment();combat.hud.SetActive(true);combat.downPanel.SetActive(false);combat.hurtOverlay.color=Color.clear;
        player.canMove=player.canLook=true;player.speed=Chapter3Player.WalkSpeed;player.view.fieldOfView=60;
        ui.Say("",null);ui.fade.color=Color.clear;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
        if(Selected==Decision.Rescue)Notice(school.bawan.DisplayName,"把比胡背穩，沿著林路慢慢走。我跟著你們。",5.5f);
        else Notice(school.bawan.DisplayName,"……跟上。別再有人落在後面。",3.5f);
        if(Selected==Decision.Leave)
        {
            BeginLeavingFootsteps();
            FollowGuide.Show(player.transform.position,exit,player.transform,school.bawan.transform);
        }
    }
    void BeginLeavingFootsteps()
    {
        if(!footsteps)
        {
            footsteps=gameObject.AddComponent<AudioSource>();
            footsteps.playOnAwake=false;footsteps.loop=false;footsteps.spatialBlend=0;footsteps.volume=.33f;
            leftStep=Resources.Load<AudioClip>("Chapter3/Audio/footstep_grass_000");
            rightStep=Resources.Load<AudioClip>("Chapter3/Audio/footstep_grass_001");
        }
        lastStepPosition=player.transform.position;
        walkedSinceStep=.4f;nextStepIsLeft=true;
    }
    void UpdateLeavingFootsteps()
    {
        if(!footsteps)return;
        Vector3 position=player.transform.position;
        float distance=Flat(position,lastStepPosition);
        lastStepPosition=position;
        if(!player.canMove||distance>2f){walkedSinceStep=0;return;}
        const float stride=.85f;
        walkedSinceStep+=distance;
        if(walkedSinceStep<stride)return;
        walkedSinceStep%=stride;
        footsteps.clip=nextStepIsLeft?leftStep:rightStep;
        nextStepIsLeft=!nextStepIsLeft;
        if(footsteps.clip)footsteps.Play();
    }
    public bool CanLift
    {
        get
        {
            if(CurrentStage!=Stage.AwaitingLift||combat.weapons.Reloading||Time.time<hurtAt+.5f)return false;
            float distance=Flat(player.InteractionPosition,school.pihu.transform.position);
            return distance>=.65f&&distance<=2f;
        }
    }
    public bool WorkLift(bool held,float delta)
    {
        if(CurrentStage!=Stage.AwaitingLift)return false;
        if(!held||delta<=0||!CanLift)
        {LiftProgress=0;Pose.SetSupported(0,player.transform);return false;}
        LiftProgress=Mathf.Clamp01(LiftProgress+delta/2);
        if(LiftProgress<1)return false;
        carryForward=Vector3.ProjectOnPlane(player.transform.forward,Vector3.up).normalized;
        if(carryForward.sqrMagnitude<.1f)carryForward=Vector3.forward;
        Vector3 carryTarget=CarryPosition(player.transform.position,carryForward);
        if(!Chapter3PathMotor.Clear(school.pihu.transform.position,carryTarget))
        {LiftProgress=0;ui.hint.text="身後空間不足，稍微移到路中央再背起比胡。";return false;}
        CurrentStage=Stage.Supporting;combat.weapons.Suspend();player.view.fieldOfView=60;player.speed=1.15f;
        FollowGuide.Show(player.transform.position,exit,player.transform,school.tado.transform);
        SetPihuCollision(false);ui.Say("",null);noticeUntil=0;
        StartCoroutine(LiftOntoBack(carryTarget));
        return true;
    }
    void UpdateSupport()
    {
        Vector3 nextForward=Vector3.RotateTowards(carryForward,Vector3.ProjectOnPlane(player.transform.forward,Vector3.up).normalized,Time.deltaTime*2.8f,0);
        Vector3 target=CarryPosition(player.transform.position,nextForward);
        if(Chapter3PathMotor.Clear(school.pihu.transform.position,target))carryForward=nextForward;
        school.pihu.transform.position=CarryPosition(player.transform.position,carryForward);
        Pose.SetCarried(1,player.transform,carryForward);player.speed=1.15f;
    }
    public bool PutDown()
    {
        if(!Supporting||CarryTransition||!TryPutDownPosition(out var target))return false;
        StartCoroutine(PutDownCarried(target));return true;
    }
    public void Damage(int amount,Vector3 source)
    {
        if(!CombatActive||amount<=0)return;
        Health=Mathf.Max(0,Health-amount);hurtAt=Time.time;
        if(CurrentStage==Stage.AwaitingLift){LiftProgress=0;Pose.SetSupported(0,player.transform);}
        if(Health>0)return;
        if(footsteps)footsteps.Stop();
        StopAllCoroutines();CarryTransition=false;
        CurrentStage=Stage.Down;combat.weapons.Suspend();combat.hud.SetActive(false);combat.hurtOverlay.color=Color.clear;
        FollowGuide.Hide();
        player.canMove=player.canLook=false;player.view.fieldOfView=60;ui.Say("",null);ui.hint.text=player.IsVR?"按右手 A 從林路檢查點重試":"從林路檢查點重試";
        Pose.SetSupported(0,player.transform);
        battle.Menu.ShowResult("你受傷倒下了",Selected==Decision.Rescue?"回到比胡受傷處。\n救援選擇與攜帶的武器會保留。\n先處理警察，再背比胡走向接應處。":"回到林路檢查點。\n留下比胡的選擇與攜帶的武器會保留。",true);
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
    public bool Retry()
    {
        if(CurrentStage!=Stage.Down)return false;
        StopAllCoroutines();Retries++;ResetCheckpoint(true);return true;
    }
    IEnumerator Handoff()
    {
        FollowGuide.Hide();
        CurrentStage=Stage.Handoff;player.canMove=false;player.canLook=true;player.speed=Chapter3Player.WalkSpeed;
        combat.weapons.Suspend();combat.hud.SetActive(false);combat.hurtOverlay.color=Color.clear;ui.hint.text="";ui.Say("",null);
        if(Selected==Decision.Rescue)
        {
            // Tado comes to the actual pair before taking over; no offscreen warp.
            Vector3 target=ReceptionStand();
            float until=Time.time+6;
            while(Flat(school.tado.transform.position,target)>.3f&&Time.time<until){tadoMotor.Move(school.tado,target,2);yield return null;}
            school.tado.Face(school.pihu.transform.position);
            player.FocusOn(school.tado.transform.position+Vector3.up*1.2f);
            yield return Say(school.tado,"到了，我接住他。你先喘口氣。",3.8f);
            Transform cloth=school.stretcherCloth;
            var actor=school.pihu;
            Vector3 start=actor.transform.position;
            Vector3 destination=new Vector3(cloth.position.x,start.y,cloth.position.z);
            Pose.BeginStretcher(cloth);
            player.FocusOn(cloth.position);
            const float loweringTime=2.2f;
            for(float t=0;t<loweringTime;t+=Time.deltaTime)
            {
                float progress=Mathf.SmoothStep(0,1,t/loweringTime);
                actor.transform.position=Vector3.Lerp(start,destination,progress);
                Pose.LowerOntoStretcher(progress);
                yield return null;
            }
            actor.transform.position=destination;
            Pose.LowerOntoStretcher(1f);
            Delivered=true;
            yield return Say(school.pihu,"謝謝……我還撐得住。",3.5f);
        }
        else
        {
            player.FocusOn(school.tado.transform.position+Vector3.up*1.2f);
            yield return Say(school.tado,"你們到了……比胡呢？",3.5f);
            yield return Say(school.bawan,"他還留在後面的林路上。",3.5f);
        }
        CurrentStage=Stage.Complete;ClearGuard();
        if(!Ending)Ending=gameObject.GetComponent<Chapter3Ending>();
        if(!Ending)Ending=gameObject.AddComponent<Chapter3Ending>();
        Ending.Begin(school,this);
    }
    void UpdateHud()
    {
        combat.ShowHealth(Health);
        var w=combat.weapons;combat.ammoText.text=Supporting?"正在背負比胡 · 武器收起":w.Selected==Chapter3Weapons.Weapon.Knife?"獵刀":"村田十八年式  "+(w.Loaded?1:0)+" / 1   備彈 "+w.Reserve;
        combat.combatText.text=Supporting?"比胡在你背上\n前往接應棚 · "+player.InteractKey+" 可放下":CurrentStage==Stage.AwaitingLift?"背起比胡  "+Mathf.RoundToInt(LiftProgress*100)+"%":"沿林路前進，跟同伴保持距離";
        if(!Supporting)
        {
            if(w.Reloading)combat.combatText.text+="\n單發裝填  "+Mathf.CeilToInt(w.ReloadProgress*100)+"%";
            else if(!string.IsNullOrEmpty(w.Feedback))combat.combatText.text+="\n"+w.Feedback;
        }
        foreach(var e in battle.Enemies)if(e&&!e.Defeated&&e.Telegraphing)combat.combatText.text+="\n警察正在瞄準！";
        combat.hurtOverlay.color=new Color(.6f,.025f,.01f,Mathf.Clamp01(1-(Time.time-hurtAt)/.7f)*.32f);
    }
    public void Notice(string speaker,string line,float seconds)
    {if(!CombatActive)return;ui.Say(speaker,line);noticeUntil=Time.time+seconds;}
    IEnumerator Say(Chapter2Actor actor,string line,float duration)
    {
        if(actor!=school.pihu||!Delivered)actor.Face(player.transform.position);
        actor.speaking=true;ui.Say(actor.DisplayName,line);
        actor.GetComponent<Chapter2SpeechFace>()?.BeginLine(line,duration,null);
        yield return Chapter3Flow.WaitForLine(duration);actor.speaking=false;ui.Say("",null);
    }
    void MoveAlong(Chapter2Actor actor,Chapter3PathMotor motor,Vector3[] route,ref int index,float speed,bool waits,Vector3 offset)
    {
        if(index>=route.Length)return;
        var target=route[index]+offset;
        var toPlayer=Vector3.ProjectOnPlane(player.transform.position-actor.transform.position,Vector3.up);
        if(waits&&toPlayer.magnitude>7&&Vector3.Dot(toPlayer,target-actor.transform.position)<0){CompanionsWaiting=true;actor.Face(player.transform.position);return;}
        if(bypasses.TryGetValue(actor,out var bypass))
        {
            if(Flat(actor.transform.position,bypass)<.22f||Flat(player.transform.position,bypass)>3.5f||Flat(player.transform.position,bypass)<1)
                bypasses.Remove(actor);
            else {motor.Move(actor,bypass,speed);return;}
        }
        if(Flat(target,player.transform.position)<1.25f)
        {
            var apart=Vector3.ProjectOnPlane(target-player.transform.position,Vector3.up).normalized;
            if(apart.sqrMagnitude<.1f)apart=Vector3.ProjectOnPlane(actor.transform.position-player.transform.position,Vector3.up).normalized;
            if(apart.sqrMagnitude<.1f)apart=Vector3.left;
            target=player.transform.position+apart*1.25f;target.y=0;
        }
        Vector3 direction=Vector3.ProjectOnPlane(target-actor.transform.position,Vector3.up).normalized;
        float along=Vector3.Dot(toPlayer,direction);
        if(toPlayer.magnitude<2.2f&&along>0&&along<Flat(actor.transform.position,target)&&(toPlayer-direction*along).magnitude<1.05f)
        {
            Vector3 side=Vector3.Cross(Vector3.up,direction)*1.25f;
            foreach(var candidate in new[]{player.transform.position+side,player.transform.position-side})
                if(Chapter3PathMotor.Clear(actor.transform.position,candidate)){bypasses[actor]=candidate;motor.Move(actor,candidate,speed);return;}
            return;
        }
        motor.Move(actor,target,speed);if(Flat(actor.transform.position,target)<.25f)index++;
    }
    Vector3 ReceptionStand()
    {
        Vector3 center=school.pihu.transform.position;
        foreach(var offset in new[]{Vector3.forward,Vector3.right,Vector3.left,Vector3.back})
        {
            Vector3 candidate=center+offset*1.25f;
            if(Flat(candidate,player.transform.position)>1&&Chapter3PathMotor.Clear(school.tado.transform.position,candidate))return candidate;
        }
        // The companion has already physically reached the reception waypoint.
        // If the player occupies every nearby approach, speak from that safe spot.
        return school.tado.transform.position;
    }
    public Vector3 Constrain(Vector3 current,Vector3 desired)
    {
        if(CurrentStage==Stage.Advancing){desired.z=Mathf.Min(desired.z,94);return desired;}
        if(!CombatActive)return desired;
        // Keep the pair on the existing 4.3 m forest road; the body sweep still
        // handles rocks, posts and the school scenery.
        Vector3 closest=school.rescueRoute[0];float distance=float.PositiveInfinity;
        for(int i=1;i<school.rescueRoute.Length;i++)
        {
            var a=school.rescueRoute[i-1];var d=school.rescueRoute[i]-a;d.y=0;
            var point=a+d*Mathf.Clamp01(Vector3.Dot(desired-a,d)/d.sqrMagnitude);point.y=desired.y;
            float sq=(point-desired).sqrMagnitude;if(sq<distance){distance=sq;closest=point;}
        }
        float width=Supporting?1.35f:2.05f;
        if(distance>width*width)desired=closest+Vector3.ClampMagnitude(desired-closest,width);
        if(Supporting)
        {
            var pihuTarget=CarryPosition(desired,carryForward);
            if(!Chapter3PathMotor.Clear(school.pihu.transform.position,pihuTarget))
            {desired.x=current.x;desired.z=current.z;}
        }
        return desired;
    }
    void SetPihuCollision(bool enabled)
    {
        if(pihuColliders==null)return;
        for(int i=0;i<pihuColliders.Length;i++)if(pihuColliders[i])pihuColliders[i].enabled=enabled&&colliderEnabled[i];
    }
    void ClearGuard()
    {
        if(!battle)return;
        foreach(var enemy in battle.Enemies)if(enemy){enemy.gameObject.SetActive(false);Destroy(enemy.gameObject);}
        battle.Enemies.Clear();
    }
    public void Suspend()
    {
        ReleaseAmbush();
        if (woundMark) Destroy(woundMark);
        if(footsteps)footsteps.Stop();
        if(FollowGuide)FollowGuide.Hide();
        if(Ending)Ending.Suspend();
        StopAllCoroutines();bypasses.Clear();CurrentStage=Stage.Inactive;Selected=Decision.None;Delivered=false;LiftProgress=0;CompanionsWaiting=false;
        CarryTransition=false;carryForward=Vector3.forward;
        if(Pose)Pose.ResetPose();SetPihuCollision(true);if(choicePanel)choicePanel.SetActive(false);
        if(school){school.bawan.speaking=school.pihu.speaking=school.tado.speaking=false;}
        if(player){player.speed=Chapter3Player.WalkSpeed;player.view.fieldOfView=60;}
    }
    void OnDestroy(){if(choicePanel)Destroy(choicePanel); if(woundMaterial)Destroy(woundMaterial);}
    void BuildChoice()
    {
        var panel=Panel(ui.canvas.transform,"比胡救援選擇",new Vector2(.14f,.27f),new Vector2(.86f,.74f));choicePanel=panel.gameObject;
        Label(panel,"比胡受傷，無法繼續行走",32,new Vector2(.05f,.76f),new Vector2(.95f,.97f));
        ChoiceRescue=Button(panel,"左手 X　救援比胡",new Vector2(.05f,.46f),new Vector2(.48f,.69f));
        ChoiceLeave=Button(panel,"右手 A　留下比胡",new Vector2(.52f,.46f),new Vector2(.95f,.69f));
        Label(panel,"靠近後按住"+player.HoldKey+"背起，帶他到接應處。\n若途中倒下，重試仍保留救援選擇。",23,new Vector2(.055f,.10f),new Vector2(.475f,.42f));
        Label(panel,"讓比胡留在受傷處，\n跟巴萬走向接應棚。",23,new Vector2(.535f,.10f),new Vector2(.945f,.42f));
        ChoiceRescue.onClick.AddListener(()=>Choose(Decision.Rescue));ChoiceLeave.onClick.AddListener(()=>Choose(Decision.Leave));
    }
    RectTransform Panel(Transform parent,string label,Vector2 min,Vector2 max)
    {
        var g=new GameObject(label,typeof(RectTransform),typeof(Image));var r=(RectTransform)g.transform;r.SetParent(parent,false);
        r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;g.GetComponent<Image>().color=new Color(.025f,.045f,.038f,.97f);return r;
    }
    void Label(Transform parent,string value,int size,Vector2 min,Vector2 max)
    {
        var g=new GameObject(value,typeof(RectTransform),typeof(Text));var r=(RectTransform)g.transform;r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;
        var t=g.GetComponent<Text>();t.font=ui.subtitle.font;t.fontSize=size;t.color=new Color(.95f,.88f,.70f);t.text=value;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;
    }
    Button Button(Transform parent,string value,Vector2 min,Vector2 max)
    {
        var r=Panel(parent,value,min,max);r.GetComponent<Image>().color=new Color(.26f,.33f,.23f,1);
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();Label(r,value,26,new Vector2(.04f,0),new Vector2(.96f,1));return b;
    }
    static float Flat(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
}
