using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// School missions hand off to the forest rescue after the physical rendezvous.
public sealed partial class Chapter3SchoolBattle : MonoBehaviour
{
    public enum Stage { Inactive, AwaitingTado, Observing, Choice, Outbreak, Fighting, Down, Regroup, Complete }
    // Keep the original saved values; the third route is appended, not inserted.
    public enum Mission { None=0, Bawan=1, Pihu=2, Tado=3 }
    public Stage CurrentStage {get;private set;}
    public Mission Selected {get;private set;}
    public bool Fighting=>CurrentStage==Stage.Fighting;
    public bool CombatActive=>Fighting||(Rescue&&Rescue.CombatActive);
    public Chapter3Rescue Rescue {get;private set;}
    public bool OwnsFlow=>CurrentStage!=Stage.Inactive&&CurrentStage!=Stage.AwaitingTado;
    public bool Complete=>CurrentStage==Stage.Complete;
    public int Step {get;private set;}
    public int CheckpointStep {get;private set;}
    public bool ThreatRevealing {get;private set;}
    public bool CrossingArrived {get;private set;}
    public bool CompletionBlockedByThreat=>Fighting&&Selected==Mission.Pihu&&CrossingArrived&&!CurrentThreatCleared;
    public int Health {get;private set;}=100;
    public int EscortPressure {get;private set;}
    public int Retries {get;private set;}
    public bool Advancing {get;private set;}
    public bool Returning {get;private set;}
    public bool AtCrossing {get;private set;}
    public float WorkProgress {get;private set;}
    public Chapter3MissionUI Menu {get;private set;}
    public Chapter3RouteGuide FollowGuide {get;private set;}
    public readonly List<Chapter3Enemy> Enemies=new List<Chapter3Enemy>();
    readonly List<Chapter3Enemy> schoolCasualties=new List<Chapter3Enemy>();
    public Chapter3CompanionReaction[] Companions {get;private set;}
    public Transform[] Barricades {get;private set;}
    public Transform Ammo {get;private set;}
    bool CanUseSupply => Ammo && combat.weapons.CanRefill && Flat(player.InteractionPosition,Ammo.position)<2;
    TextMesh ammoLabel;
    Chapter3SchoolController school;
    Chapter3Combat combat;
    Chapter3Player player;
    Chapter3Presentation ui;
    Chapter3SchoolAmbient ambient;
    Chapter3SchoolCompanionPose pihuPose;
    readonly Chapter3PathMotor threatMotor=new Chapter3PathMotor();
    Transform[] threatCovers;
    Vector3[] threatPositions;
    bool[] threatIntroduced=new bool[2];
    Vector3 checkpointBawan,checkpointPihu,checkpointTado,checkpointPlayer;
    int checkpointOtherIndex,checkpointOtherEscortIndex;
    int observedEnemyShots;
    bool dangerWasVisible;
    float dangerPoseUntil,nextCoverCall;
    bool CurrentThreatCleared=>Step<Enemies.Count&&Enemies[Step]&&Enemies[Step].Defeated;
    Transform scenery, enemiesRoot;
    Chapter3PathMotor guideMotor=new Chapter3PathMotor(),tadoMotor=new Chapter3PathMotor(),otherMotor=new Chapter3PathMotor();
    int guideIndex,otherIndex,otherEscortIndex;
    readonly Dictionary<Chapter2Actor,Vector3> routeBypasses=new Dictionary<Chapter2Actor,Vector3>();
    Vector3[] activeRoute,otherRoute;
    Vector3 safePihu;
    bool sideRetreatReleased;
    Vector3[] sideRetreatRoute;
    const int SideRetreatHoldIndex=10; // Wait just outside the real rear opening.
    bool SideLeadersArrived=>guideIndex>=activeRoute.Length&&otherIndex>=otherRoute.Length;
    float noticeUntil,hurtAt=-10;
    AudioSource distantShots;
    static Vector3 P(float x,float z)=>new Vector3(x,0,z);
    static readonly Vector3[][] west={new[]{P(-7,-8),P(-23,-4),P(-27,8),P(-27,13)},new[]{P(-27,24),P(-27,35),P(-27,43)}};
    static readonly Vector3[][] east={new[]{P(27.5f,8),P(27.5f,14),P(30,23)},new[]{P(27.5f,24),P(27.5f,30),P(29,37),P(32,43),P(32,53)}};
    static readonly Vector3[] westExit={P(-27,54),P(-25,66),P(-12,74),P(-1.6f,78)};
    static readonly Vector3[] eastExit={P(27.5f,54),P(27.5f,60),P(25,68),P(12,74),P(1.6f,78)};
    static readonly Vector3[] eastSquad={P(8,-8),P(25,-4),P(27.5f,7),P(27.5f,14),P(27.5f,24),P(27.5f,30),P(29,37),P(32,43),P(32,53),P(27.5f,54),P(27.5f,60),P(25,68),P(12,74),P(1.6f,78)};
    public void Begin(Chapter3SchoolController owner)
    {
        routeBypasses.Clear();
        if(FollowGuide)FollowGuide.Hide();
        if(Rescue)Rescue.Suspend();
        school=owner;combat=school.flow.combat;player=school.player;ui=school.ui;
        ambient=school.GetComponentInChildren<Chapter3SchoolAmbient>(true);
        StopAllCoroutines();StopAssault();StopBreakthrough();ClearSchoolPoses();ClearEnemies();Selected=Mission.None;CurrentStage=Stage.AwaitingTado;Step=Retries=CheckpointStep=0;
        ThreatRevealing=CrossingArrived=false;
        Health=100;EscortPressure=0;WorkProgress=0;AtCrossing=Advancing=Returning=false;noticeUntil=0;
        if(!Menu)
        {
            Menu=Chapter3MissionUI.Build(ui);
            Menu.actionButton.onClick.AddListener(WhistleFromPrompt);
            Menu.tado.onClick.AddListener(()=>Choose(Mission.Tado));Menu.bawan.onClick.AddListener(()=>Choose(Mission.Bawan));Menu.pihu.onClick.AddListener(()=>Choose(Mission.Pihu));
            Menu.retry.onClick.AddListener(()=>Retry());Menu.replay.onClick.AddListener(()=>UnityEngine.SceneManagement.SceneManager.LoadScene("第三章"));
        }
        Menu.Hide();
        if(!scenery)BuildProps();ResetBreakthrough(0);scenery.gameObject.SetActive(true);
        if(ammoLabel)ammoLabel.gameObject.SetActive(false);
        BuildAssaultProps();assaultProps.gameObject.SetActive(true);
        PrepareCalmOfficers();
        if(ambient)ambient.ResetCalm();
        Companions=new Chapter3CompanionReaction[3];
        var actors=new[]{school.bawan,school.pihu,school.tado};
        for(int i=0;i<actors.Length;i++)
        {
            var reaction=actors[i].GetComponent<Chapter3CompanionReaction>();if(!reaction)reaction=actors[i].gameObject.AddComponent<Chapter3CompanionReaction>();
            reaction.combat=combat;reaction.actor=actors[i];reaction.ResetReaction();Companions[i]=reaction;
        }
        pihuPose=school.pihu.GetComponent<Chapter3SchoolCompanionPose>();if(!pihuPose)pihuPose=school.pihu.gameObject.AddComponent<Chapter3SchoolCompanionPose>();
        if(!distantShots){distantShots=gameObject.AddComponent<AudioSource>();distantShots.playOnAwake=false;distantShots.spatialBlend=0;distantShots.volume=.35f;}
    }
    public bool MeetTado()
    {
        if(CurrentStage!=Stage.AwaitingTado||Flat(player.transform.position,school.tado.transform.position)>3)return false;
        CurrentStage=Stage.Observing;StartCoroutine(Briefing());return true;
    }
    IEnumerator Briefing()
    {
        player.canMove=false;player.canLook=true;ui.objective.text="與達多商量分工";ui.hint.text="";
        // Proximity starts the conversation immediately, without a viewing task.
        yield return Say(school.tado,"前面就是學校了，裡面正在舉行運動會，大家都埋伏好了。",5.5f,true);
        yield return Say(school.tado,"等等聽到信號，我會進去運動場。巴萬打通左側通道，比胡負責右側掩護。你選一隊跟上。",8f,false);
        yield return Say(school.bawan,"跟緊各自的領隊，別落單。最後在校後空地集合。",4.2f,true);
        CurrentStage=Stage.Choice;ui.Say("",null);ui.hint.text=player.IsVR?"左手 X 達多　｜　右手 A 巴萬　｜　右手 B 比胡":"選擇要跟隨的同伴";ui.objective.text="決定分工";
        Menu.choice.SetActive(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
    public bool Choose(Mission mission)
    {
        if(CurrentStage!=Stage.Choice||(mission!=Mission.Tado&&mission!=Mission.Bawan&&mission!=Mission.Pihu))return false;
        school.ReleaseTadoCover();
        Selected=mission;CheckpointStep=0;Menu.Hide();CurrentStage=Stage.Outbreak;StartCoroutine(Outbreak());return true;
    }
    IEnumerator Outbreak()
    {
        ui.hint.text="";ui.objective.text="運動會場遭到襲擊";player.canMove=false;player.FocusOn(new Vector3(0,1.1f,23));
        if(Selected==Mission.Tado)PrepareCampusOfficers();
        if(combat.weapons.shotClip)distantShots.PlayOneShot(combat.weapons.shotClip,.48f);
        if(ambient)ambient.Panic();
        BeginOfficerResponse();
        for(int i=1;i<3;i++){yield return new WaitForSeconds(.65f);if(combat.weapons.shotClip)distantShots.PlayOneShot(combat.weapons.shotClip,.48f-i*.10f);}
        // Keep the camera on the actual school event, not only on the speaker.
        ui.Say("", "會場遭到襲擊，日本平民也遭到殺害。人群在槍聲與呼喊中四散。");
        yield return new WaitForSeconds(4.5f);ui.Say("",null);
        yield return Say(school.tado,"各隊照分工走！我進會場，巴萬走左邊，比胡走右邊。校後會合！",4.5f,false);
        var leader=Selected==Mission.Tado?school.tado:Selected==Mission.Bawan?school.bawan:school.pihu;
        yield return Say(leader,Selected==Mission.Tado?"跟緊我，從校門進去！別讓同伴落單，留意會場裡的動靜。":Selected==Mission.Bawan?"跟我來，打開側邊通路，讓同伴能從那邊撤出！":"跟我走右側。我聽你的信號前進，必要時叫我撤回！",4.5f,false);
        ResetMission(true);
    }
    void ResetMission(bool preserveArrival=false)
    {
        sideRetreatReleased=false;
        sideRetreatRoute=(Vector3[])assaultBackgroundRoute.Clone();
        // Meet on the exit side of the clearing. From either flank the player
        // can see Tado with the approaching party behind him in the same view.
        sideRetreatRoute[sideRetreatRoute.Length-1]=P(6,76);
        routeBypasses.Clear();
        if(Selected==Mission.Tado){ResetAssaultMission(preserveArrival);return;}
        StopAssault();ClearSchoolPoses();StopBreakthrough();guideMotor.Reset();tadoMotor.Reset();otherMotor.Reset();threatMotor.Reset();
        Step=CheckpointStep;guideIndex=0;otherIndex=otherEscortIndex=0;
        Health=100;EscortPressure=0;WorkProgress=0;AtCrossing=Advancing=Returning=false;hurtAt=-10;noticeUntil=0;
        ThreatRevealing=CrossingArrived=dangerWasVisible=false;dangerPoseUntil=nextCoverCall=0;observedEnemyShots=0;
        threatIntroduced=new bool[2];scenery.gameObject.SetActive(true);ResetBreakthrough(CheckpointStep);
        if(!preserveArrival)
        {
            school.bawan.transform.position=Step==0?P(-3,-8):checkpointBawan;
            school.pihu.transform.position=Step==0?P(1,-8):checkpointPihu;
            school.tado.transform.position=Step==0?P(0,-5):checkpointTado;
        }
        foreach(var c in Companions)c.ResetReaction();
        activeRoute=Selected==Mission.Bawan?west[Step]:Step==0?new[]{P(8,-8),P(25,-4),P(30,7)}:east[Step];
        otherRoute=Selected==Mission.Bawan?eastSquad:school.breakthroughRoute;
        otherIndex=Step==0?(Selected==Mission.Bawan?0:1):checkpointOtherIndex;
        otherEscortIndex=Step==0?0:checkpointOtherEscortIndex;
        if(Selected==Mission.Pihu&&Step>0){AtCrossing=true;safePihu=checkpointPihu;}
        // The other squad takes its own side of the same school, without teleporting.
        combat.SchoolEncounter=this;combat.playerTarget.position=player.TorsoPosition;
        player.chapter=null;player.station=null;player.combat=null;player.school=school;player.speed=Chapter3Player.WalkSpeed;
        if(!preserveArrival)player.Warp(Step==0?new Vector3(-2,.06f,-6):checkpointPlayer,
            Step==0?new Vector3(Selected==Mission.Bawan?-23:25,1.2f,-4):Selected==Mission.Bawan?new Vector3(-27,1.2f,43):new Vector3(29,1.2f,37));
        if(!preserveArrival)ResetOfficersForCheckpoint();
        CurrentStage=Stage.Fighting;Menu.Hide();ui.Say("",null);ui.fade.color=Color.clear;
        if(ammoLabel)ammoLabel.gameObject.SetActive(true);
        combat.hud.SetActive(true);combat.downPanel.SetActive(false);combat.hurtOverlay.color=Color.clear;combat.weapons.ResetEquipment();
        player.canMove=player.canLook=true;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
        MoveAmmo();RefreshFollowGuide();
        if(Selected==Mission.Pihu&&Step>0)RevealCurrentThreat();
        if(Step>0)Notice(Selected==Mission.Bawan?school.bawan.DisplayName:school.pihu.DisplayName,"從這裡繼續，前一段已經通過了。",3);
    }
    void Update()
    {
        if(!school||CurrentStage==Stage.Inactive)return;
        UpdateOfficerResponse();
        UpdateCampusOfficers();
        if(CurrentStage==Stage.Choice)
        {
            int choice=player.ReadChoice(3);
            if(choice==1)Choose(Mission.Tado);
            else if(choice==2)Choose(Mission.Bawan);
            else if(choice==3)Choose(Mission.Pihu);
        }
        if(CurrentStage==Stage.Down){if(Menu.CanConfirmRetry&&player.ConsumeRetryPress())Retry();return;}
        if(CurrentStage==Stage.Regroup)
        {
            ContinueToAssembly(school.bawan);ContinueToAssembly(school.pihu);ContinueToAssembly(school.tado);
            return;
        }
        if(!Fighting)return;
        if(noticeUntil>0&&Time.time>=noticeUntil&&!ui.VoiceBusy){noticeUntil=0;ui.Say("",null);}
        combat.playerTarget.position=player.TorsoPosition;
        if(Selected==Mission.Tado)UpdateAssault();else if(Selected==Mission.Bawan)UpdateBreakthrough();else UpdateCover();
        if(!Fighting)return;
        MoveOtherSquad();
        bool supply=CanUseSupply;
        if(supply&&!RetreatInputActive)
        {
            if(player.SupplyPressed)combat.weapons.Refill();
            if(player.IsVR&&(CanMoveBolt||CanAskBawan))ui.hint.text+=" · 左手 Y 補充備彈";
            else ui.hint.text=player.IsVR?"左手 Y 補充備彈":"在箱子旁補充備彈";
        }
        UpdateActionPrompt(supply);
        player.speed=combat.weapons.Aiming?1.7f:Chapter3Player.WalkSpeed;
        combat.ShowHealth(Health);
        var w=combat.weapons;combat.ammoText.text=w.Selected==Chapter3Weapons.Weapon.Rifle?"村田十八年式  "+(w.Loaded?1:0)+" / 1   備彈 "+w.Reserve:"獵刀";
        if(w.Reloading)combat.combatText.text+="\n單發裝填  "+Mathf.CeilToInt(w.ReloadProgress*100)+"%";
        else if(!string.IsNullOrEmpty(w.Feedback))combat.combatText.text+="\n"+w.Feedback;
        combat.hurtOverlay.color=new Color(.6f,.025f,.01f,Mathf.Clamp01(1-(Time.time-hurtAt)/.7f)*.32f);
    }
    public void Damage(int amount,Vector3 source)
    {
        if(Rescue&&Rescue.Active){Rescue.Damage(amount,source);return;}
        if(!Fighting||amount<=0)return;Health=Mathf.Max(0,Health-amount);hurtAt=Time.time;WorkProgress=0;
        if(Health==0)Fail("你受傷倒下了",CheckpointStep>0?"從第 "+(CheckpointStep+1)+" 段安全位置重試。\n已完成段落、任務與武器選擇保留。":"從目前任務起點重試。\n任務與武器選擇保留。");
    }
    void Fail(string title,string body)
    {
        if(FollowGuide)FollowGuide.Hide();if(AssaultGuide)AssaultGuide.Hide();
        CurrentStage=Stage.Down;Advancing=Returning=false;ThreatRevealing=false;StopAllCoroutines();StopBreakthrough();ClearSchoolPoses();combat.weapons.Suspend();combat.hud.SetActive(false);
        player.canMove=player.canLook=false;player.view.fieldOfView=60;combat.hurtOverlay.color=Color.clear;ui.Say("",null);ui.hint.text=player.IsVR?"按右手 A 重試目前任務":"重試目前任務";
        Menu.ShowResult(title,body,true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
    public bool Retry()
    {
        if(Rescue&&Rescue.Active)return Rescue.Retry();
        if(CurrentStage!=Stage.Down)return false;
        StopAllCoroutines();Retries++;ResetMission();return true;
    }
    void StartRegroup()
    {
        // Never freeze an unresolved guard into an idle bystander at handoff.
        if(Step<(Selected==Mission.Tado?AssaultCombatStages+1:2)||Enemies.Exists(e=>e&&!e.Defeated))return;
        StopBreakthrough();ClearSchoolPoses();Menu.HideAction();
        CurrentStage=Stage.Regroup;Advancing=Returning=false;combat.weapons.Suspend();combat.hud.SetActive(false);combat.hurtOverlay.color=Color.clear;
        foreach(var e in Enemies)if(e)e.escortTarget=null;
        player.view.fieldOfView=60;player.speed=Chapter3Player.WalkSpeed;ui.Say("",null);
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        // Tado may still be inside the school when the player reaches the rear.
        // Preserve his remaining exit corners instead of cutting through a wall.
        if(Selected!=Mission.Tado){activeRoute=Selected==Mission.Bawan?westExit:eastExit;guideIndex=0;guideMotor.Reset();}
        if(ambient)
        {
            if(Selected!=Mission.Tado)ambient.BeginWithdrawal(player.transform,school.tado.transform);
            else ambient.EndSkirmish();
        }
        RefreshFollowGuide();
        StartCoroutine(Regroup());
    }
    IEnumerator Regroup()
    {
        ui.objective.text="到校後空地，與另外兩隊匯合";
        while(Flat(player.transform.position,P(0,78))>4)
        {
            ui.hint.text="到校後黃色指引處集合";
            yield return null;
        }
        if(FollowGuide)FollowGuide.Hide();player.canMove=false;
        ui.objective.text="校後會合 · 準備沿林路撤離";ui.hint.text="";
        if(Selected!=Mission.Tado)
        {
            while(!SideLeadersArrived)
            {ui.hint.text="在空地等巴萬與比胡會合";yield return null;}
            ui.hint.text="";
        }
        else if(ambient)ambient.ReleaseWithdrawalAtAssembly();
        yield return Say(school.bawan,Selected==Mission.Bawan?"我們把左邊打通了，側門已經打開。你們都到了嗎？":"左邊的通道打通了，側門已經打開。我們在這裡接應。",4.2f,Flat(player.transform.position,school.bawan.transform.position)<8);
        yield return Say(school.pihu,Selected==Mission.Pihu?"到了！剛才他替我看住警察，我才能穿過右邊。":"右邊的族人也通過了，我從那邊撤過來。",4.2f,Flat(player.transform.position,school.pihu.transform.position)<8);
        if(Selected!=Mission.Tado)
        {
            sideRetreatReleased=true;
            if(ambient&&!ambient.Withdrawing)ambient.BeginWithdrawal(player.transform,school.tado.transform);
            ui.objective.text="校後會合 · 等達多帶族人撤出";
            while(otherEscortIndex<assaultBackgroundRoute.Length)
            {
                ui.hint.text="達多正帶著族人趕來";
                player.FocusOn(school.tado.transform.position+Vector3.up*1.2f);
                yield return null;
            }
            if(ambient){ambient.ReleaseWithdrawalLeaderAtAssembly();ambient.ReleaseWithdrawalAtAssembly();}
            ui.hint.text="";
        }
        yield return Say(school.tado,Selected==Mission.Tado?"大家正往校後撤，後面的人會跟上。先離開學校，沿林路走！":"我帶的人正從會場撤出。先離開學校，沿後面那條林路走！",4.5f,Flat(player.transform.position,school.tado.transform.position)<8);
        if(Selected!=Mission.Tado&&ambient)
        {
            // Let the player make room if they reached the clearing on a crowd
            // member's final slot; a frozen player must never block the reunion.
            player.canMove=true;
            while(!ambient.WithdrawalArrived)
            {ui.hint.text="等達多身後的族人到齊  "+ambient.WithdrawalArrivedCount+" / "+Chapter3SchoolAmbient.AmbusherCount+" · 可移到一旁讓出通道";yield return null;}
            ui.hint.text="";
        }
        CurrentStage=Stage.Complete;RetainSchoolCasualties();Menu.Hide();
        if(!Rescue)Rescue=gameObject.AddComponent<Chapter3Rescue>();
        Rescue.Begin(school,this);
    }
    // Rescue takes over only after each leader has walked the remaining route.
    public bool ContinueToAssembly(Chapter2Actor actor)
    {
        var guide=Selected==Mission.Tado?school.tado:Selected==Mission.Bawan?school.bawan:school.pihu;
        if(actor==guide)
        {
            if(Selected==Mission.Tado&&guideIndex<activeRoute.Length-1)
            {
                var corner=Chapter3SchoolAmbient.OpenWithdrawalCorner(activeRoute[guideIndex],activeRoute[guideIndex+1]);
                if((corner-activeRoute[guideIndex]).sqrMagnitude>.001f){activeRoute[guideIndex]=corner;guideMotor.Reset();}
            }
            MoveRoute(actor,guideMotor,activeRoute,ref guideIndex,false,Selected==Mission.Bawan?Vector3.left*1.15f:Vector3.zero);
            return guideIndex>=activeRoute.Length;
        }
        var other=Selected==Mission.Bawan?school.pihu:school.bawan;
        if(actor==other)
        {
            if(Selected==Mission.Bawan||UpdateBackgroundWestPassages())MoveRoute(actor,otherMotor,otherRoute,ref otherIndex,false);
            return otherIndex>=otherRoute.Length;
        }
        var route=Selected==Mission.Tado?eastSquad:sideRetreatRoute;
        if(Selected!=Mission.Tado&&!sideRetreatReleased&&otherEscortIndex>=SideRetreatHoldIndex)return false;
        if(Selected!=Mission.Tado&&otherEscortIndex<route.Length-1)
            route[otherEscortIndex]=Chapter3SchoolAmbient.OpenWithdrawalCorner(route[otherEscortIndex],route[otherEscortIndex+1]);
        MoveRoute(actor,tadoMotor,route,ref otherEscortIndex,false);
        return otherEscortIndex>=route.Length;
    }
    void MoveOtherSquad()
    {
        var other=Selected==Mission.Bawan?school.pihu:school.bawan;
        if(Selected==Mission.Bawan||UpdateBackgroundWestPassages())
            MoveRoute(other,otherMotor,otherRoute,ref otherIndex,false);
        // Leaders now keep their own assignment regardless of the chosen route.
        if(Selected==Mission.Tado)
            MoveRoute(school.pihu,tadoMotor,eastSquad,ref otherEscortIndex,false);
        else if(otherEscortIndex<SideRetreatHoldIndex)
            ContinueToAssembly(school.tado);
    }
    void UpdateActionPrompt(bool supply)
    {
        if(Selected==Mission.Tado)
        {
            if(RetreatInputActive&&!RetreatCalled&&Step==AssaultCombatStages)
            {
                if(whistlePromptFrame<0)
                {
                    whistlePromptFrame=Time.frameCount;
                    if(!player.IsVR){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
                }
                Menu.ShowAction(player.IsVR?"A":"",player.IsVR?"按下右手 A 吹口哨":"吹口哨","通知所有族人撤退",true);
            }
            else Menu.HideAction();
            return;
        }
        if(supply && !(player.IsVR && (CanMoveBolt || CanAskBawan)))
        {Menu.ShowAction(player.IsVR?"Y":"",player.SupplyKey+" 補充備彈","補充步槍的備用彈藥");return;}
        if(Selected==Mission.Pihu)
        {
            if(CrossingArrived&&!CurrentThreatCleared){Menu.ShowAction("!","比胡已到，先處理警察","通路安全後再一起前進");return;}
            if(!AtCrossing||ThreatRevealing||Returning||CrossingArrived){Menu.HideAction();return;}
            if(Flat(player.InteractionPosition,school.pihu.transform.position)>18)
                Menu.ShowAction("!","靠近比胡",player.IsVR?"靠近後向前揮動右手":"回到能照應他的位置，再按互動鍵示意");
            else Menu.ShowAction("",Advancing ? (player.IsVR ? "右手往回揮，示意比胡撤回" : "示意比胡撤回") : (player.IsVR ? "右手向前揮，示意比胡前進" : "示意比胡前進"),
                Advancing?"比胡正在穿越通道":CurrentThreatCleared?"警察已倒下，比胡正等你的信號":"先留意警察，準備好再示意");
            return;
        }
        if(Step==0)
        {
            var guard=BreakthroughGuard(0);
            if(!guard||!guard.Defeated){Menu.HideAction();return;}
            bool near=Flat(player.InteractionPosition,Barricades[0].position)<=3.4f;
            Menu.ShowAction(near?(player.IsVR?"A":""):"!",near?"按住"+player.HoldKey+"移開門閂":"走近便門的門閂",
                combat.weapons.Reloading?"等待裝填完成":near?"保持按住  "+Mathf.FloorToInt(WorkProgress/1.8f*100)+"%":"警察已倒下，沿箭頭到門邊");
            return;
        }
        if(Step!=1){Menu.HideAction();return;}
        bool blocking=Flat(player.InteractionPosition,GateWorkPosition)<1.05f;
        bool atHandle=guideIndex>=activeRoute.Length&&Flat(school.bawan.transform.position,GateWorkPosition)<=.35f;
        if(blocking)Menu.ShowAction("!","讓出門邊位置","站到通道旁，讓巴萬走到推門處");
        else if(!GateCommanded&&atHandle)
        {
            bool near=Flat(player.InteractionPosition,school.bawan.transform.position)<=4;
            Menu.ShowAction(near?(player.IsVR?"A":""):"!",near?"請巴萬推開側門":"靠近巴萬",
                player.IsVR?"到位後長按右手 A　"+Mathf.Clamp(Mathf.FloorToInt(gateConfirmSeconds/1.25f*100),0,100)+"%":"到他身旁示意開門，接著照應通道");
        }
        else if(GatePaused)Menu.ShowAction("!","巴萬暫停推門",Flat(player.transform.position,Barricades[1].position)>=13?"回到側門附近照應他":"留意警察，開門進度已保留");
        else if(GateWorking)Menu.ShowAction("…","照應正在推門的巴萬","側門開啟  "+Mathf.RoundToInt(GateWorkProgress*100)+"%");
        else Menu.HideAction();
    }
    void MoveRoute(Chapter2Actor actor,Chapter3PathMotor motor,Vector3[] route,ref int index,bool waitForPlayer,Vector3 offset=default,float maxSpeed=float.PositiveInfinity)
    {
        if(index>=route.Length)return;
        if(routeBypasses.TryGetValue(actor,out var bypass))
        {
            // Retain one side of the player until it is reached. Recomputing
            // a new tangent every frame could leave a returning squad circling
            // a player who is standing at the rear meeting point.
            if(Flat(actor.transform.position,bypass)<.2f||Flat(player.transform.position,bypass)>3.5f||Flat(player.transform.position,bypass)<.95f)
                routeBypasses.Remove(actor);
            else {motor.Move(actor,bypass,Mathf.Min(Chapter3Player.WalkSpeed,maxSpeed));return;}
        }
        var target=route[index]+offset;
        // Give a player standing on a waypoint room instead of walking a face
        // through the first-person camera. Keep the route's collision checks.
        var separation=Vector3.ProjectOnPlane(target-player.transform.position,Vector3.up);
        if(separation.magnitude<1.05f)
        {if(separation.sqrMagnitude<.01f)separation=Vector3.left;target=player.transform.position+separation.normalized*1.05f;target.y=0;}
        var toPlayer=Vector3.ProjectOnPlane(player.transform.position-actor.transform.position,Vector3.up);
        var direction=Vector3.ProjectOnPlane(target-actor.transform.position,Vector3.up).normalized;
        float along=Vector3.Dot(toPlayer,direction);
        // A waypoint can be beyond the player even if the waypoint itself is
        // clear. Sidestep before crossing the player's body, then resume it.
        if(toPlayer.magnitude<2.2f&&along>0&&along<Flat(actor.transform.position,target)&&
            (toPlayer-direction*along).magnitude<1.05f)
        {
            var side=Vector3.Cross(Vector3.up,direction)*1.25f;
            var right=player.transform.position+side;right.y=0;var left=player.transform.position-side;left.y=0;
            if(Chapter3PathMotor.Clear(actor.transform.position,right)){routeBypasses[actor]=right;motor.Move(actor,right,Mathf.Min(Chapter3Player.WalkSpeed,maxSpeed));return;}
            if(Chapter3PathMotor.Clear(actor.transform.position,left)){routeBypasses[actor]=left;motor.Move(actor,left,Mathf.Min(Chapter3Player.WalkSpeed,maxSpeed));return;}
            return;
        }
        bool playerAhead=Vector3.Dot(toPlayer,target-actor.transform.position)>0;
        if(Selected==Mission.Tado&&RetreatCalled&&Step==AssaultCombatStages&&actor==school.tado)
            playerAhead=player.transform.position.z>=actor.transform.position.z-1.5f;
        if(waitForPlayer&&toPlayer.magnitude>8&&!playerAhead){actor.Face(player.transform.position);return;}
        float speed=Chapter3Player.WalkSpeed;
        motor.Move(actor,target,Mathf.Min(speed,maxSpeed));
        if(Flat(actor.transform.position,target)<.23f)index++;
    }
    void CompleteMissionStep()
    {
        if(!Fighting||Step>=2||!CurrentThreatCleared)return;
        if(Selected==Mission.Pihu&&!CrossingArrived)return;
        Step++;CheckpointStep=Step;SaveOfficerCheckpoint();
        if(Step==2){StartRegroup();return;}
        checkpointBawan=school.bawan.transform.position;checkpointPihu=school.pihu.transform.position;checkpointTado=school.tado.transform.position;
        checkpointPlayer=Selected==Mission.Bawan?new Vector3(-27,.06f,19):new Vector3(27.5f,.06f,22.5f);
        checkpointOtherIndex=otherIndex;checkpointOtherEscortIndex=otherEscortIndex;
        guideIndex=0;guideMotor.Reset();EscortPressure=0;MoveAmmo();
        if(Selected==Mission.Bawan)
        {activeRoute=west[Step];}
        else
        {
            safePihu=checkpointPihu;activeRoute=east[Step];Advancing=Returning=CrossingArrived=false;
            pihuPose.ReportSafe();RevealCurrentThreat();
        }
        RefreshFollowGuide();
    }
    void RefreshFollowGuide()
    {
        if(!FollowGuide)FollowGuide=gameObject.AddComponent<Chapter3RouteGuide>();
        if(Selected==Mission.Tado&&CurrentStage!=Stage.Regroup){FollowGuide.Hide();return;}
        var guide=Selected==Mission.Tado?school.tado:Selected==Mission.Bawan?school.bawan:school.pihu;
        var route=(Vector3[])activeRoute.Clone();
        if(Selected==Mission.Bawan)for(int i=0;i<route.Length;i++)route[i]+=Vector3.left*1.15f;
        FollowGuide.Show(player.transform.position,route,player.transform,guide.transform);
    }
    void ClearSchoolPoses(){if(pihuPose)pihuPose.Clear();}
    int DefeatedCount(){int count=0;for(int i=0;i<Enemies.Count;i++)if(i<CheckpointStep||(Enemies[i]&&Enemies[i].Defeated))count++;return count;}
    public void Notice(string speaker,string line,float seconds)
    {if(Rescue&&Rescue.Active){Rescue.Notice(speaker,line,seconds);return;}if(!Fighting)return;noticeUntil=Time.time+seconds;ui.Say(speaker,line);}
    IEnumerator Say(Chapter2Actor actor,string line,float seconds,bool focus)
    {
        if(focus)player.FocusOn(actor.transform.position+Vector3.up*1.25f);
        actor.Face(player.transform.position);actor.speaking=true;ui.Say(actor.DisplayName,line);
        actor.GetComponent<Chapter2SpeechFace>()?.BeginLine(line,seconds,null);
        yield return Chapter3Flow.WaitForLine(seconds);actor.speaking=false;ui.Say("",null);
    }
    void MoveAmmo()
    {PlaceAmmo(Selected==Mission.Bawan?P(-29,Step==0?9:38):P(Step==0?33:32,Step==0?4:21));}
    void PlaceAmmo(Vector3 desired)
    {
        // Outbreak actors already walk before the encounter starts. Never
        // move a solid crate into a living actor at the next checkpoint.
        for(int ring=0;ring<=3;ring++)
        for(int direction=0;direction<(ring==0?1:8);direction++)
        {
            Vector3 candidate=desired+Quaternion.Euler(0,direction*45,0)*Vector3.forward*(ring*1.2f);
            bool free=true;
            foreach(var c in Physics.OverlapBox(candidate+Vector3.up*.325f,new Vector3(.75f,.55f,.7f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
            {
                if(c.transform.IsChildOf(Ammo)||c.bounds.max.y<.28f)continue;
                free=false;break;
            }
            if(free){Ammo.position=candidate;return;}
        }
        // Keep the existing box when every nearby placement is occupied.
    }
    void RetainSchoolCasualties()
    {
        // StartRegroup requires every school opponent to be defeated. Keep
        // their original bodies visible where they fell while the separate
        // forest encounter reuses the active enemy list.
        foreach(var enemy in Enemies)if(enemy)
        {enemy.AttackEnabled=false;enemy.escortTarget=null;schoolCasualties.Add(enemy);}
        Enemies.Clear();ClearOfficerStaging();
    }
    void ClearEnemies()
    {
        foreach(var e in Enemies)if(e){e.gameObject.SetActive(false);Destroy(e.gameObject);}
        foreach(var e in schoolCasualties)if(e){e.gameObject.SetActive(false);Destroy(e.gameObject);}
        Enemies.Clear();schoolCasualties.Clear();ClearOfficerStaging();
    }
    public void Suspend()
    {
        if(FollowGuide)FollowGuide.Hide();
        if(Rescue)Rescue.Suspend();
        StopAllCoroutines();StopAssault();StopBreakthrough();ClearSchoolPoses();ThreatRevealing=CrossingArrived=false;CurrentStage=Stage.Inactive;ClearEnemies();
        if(combat&&combat.SchoolEncounter==this)combat.SchoolEncounter=null;
        if(Menu)Menu.Hide();if(scenery)scenery.gameObject.SetActive(false);
        if(distantShots)distantShots.Stop();if(ambient)ambient.ResetCalm();
    }
    void OnDestroy(){if(Menu)Destroy(Menu.gameObject);if(retreatWhistle)Destroy(retreatWhistle);}
    public Vector3 Constrain(Vector3 current,Vector3 desired)
    {
        if(Rescue&&Rescue.Active)return Rescue.Constrain(current,desired);
        // Keep the approach before the mission briefing and choice;
        // the rear forest belongs to batch 5.
        if(CurrentStage==Stage.AwaitingTado)desired.z=Mathf.Min(desired.z,-1);
        // All four Tado encounters are active across the field. Their defeat
        // conditions advance the mission, not an invisible interior wall.
        if(Fighting&&Selected!=Mission.Tado&&Step<2)desired.z=Mathf.Min(desired.z,Selected==Mission.Bawan?(Step==0?23:55):(Step==0?29:60));
        if(CurrentStage!=Stage.Inactive)desired.z=Mathf.Min(desired.z,84);
        return desired;
    }
    void BuildProps()
    {
        scenery=new GameObject("運動會 · 側門與活動用品").transform;scenery.SetParent(school.transform,false);
        enemiesRoot=new GameObject("學校交戰 · 巡警").transform;enemiesRoot.SetParent(school.transform,false);
        Material wood=null,metal=null;
        foreach(var renderer in school.GetComponentsInChildren<Renderer>(true))foreach(var mat in renderer.sharedMaterials)
        {if(mat&&mat.name=="Weathered school cedar")wood=mat;if(mat&&mat.name=="Weathered iron")metal=mat;}
        // Materials are already included by the serialized school; no runtime
        // Shader.Find dependency or copied high-poly mesh assets.
        if(!metal)metal=wood;
        BuildBreakthroughProps(wood,metal);
        threatCovers=new Transform[2];
        for(int i=0;i<2;i++)threatCovers[i]=EventSupplies(scenery,P(i==0?31:36.5f,i==0?32:58),wood,metal,"倉房旁運動會器材");
        foreach(float z in new[]{10,26,56})EventSupplies(scenery,new Vector3(30.5f,0,z),wood,metal,"東側活動用品");
        EventSupplies(scenery,new Vector3(-29,0,5),wood,metal,"校門旁活動用品");
        EventSupplies(scenery,new Vector3(-24.6f,0,34),wood,metal,"校舍旁器材箱");
        Ammo=Crate(scenery,P(-29,9),new Vector3(.8f,.65f,.65f),wood,metal,"備用彈藥箱");
        var label=new GameObject("彈藥箱標示",typeof(TextMesh)).GetComponent<TextMesh>();ammoLabel=label;label.transform.SetParent(Ammo,false);label.transform.localPosition=new Vector3(0,.94f,0);
        label.text="彈藥";label.font=ui.subtitle.font;label.fontSize=64;label.characterSize=.085f;label.anchor=TextAnchor.MiddleCenter;label.color=new Color(1,.84f,.25f);
        label.GetComponent<Renderer>().sharedMaterial=label.font.material;
    }
    static Transform EventSupplies(Transform parent,Vector3 position,Material wood,Material iron,string name)
    {
        var root=new GameObject(name).transform;root.SetParent(parent,false);root.localPosition=position;
        // Unequal storage boxes and a low work table read as school supplies.
        // Their solid wooden volumes still provide local, readable cover.
        Crate(root,new Vector3(-.55f,0,0),new Vector3(1.1f,.85f,.95f),wood,iron,"收存器材的木箱");
        Crate(root,new Vector3(-.55f,.85f,.03f),new Vector3(.88f,.55f,.8f),wood,iron,"疊放的小器材箱");
        Box(root,new Vector3(.65f,.76f,0),new Vector3(1.25f,.10f,.8f),wood,"活動桌面");
        foreach(float x in new[]{.15f,1.15f})foreach(float z in new[]{-.28f,.28f})
            Box(root,new Vector3(x,.35f,z),new Vector3(.09f,.7f,.09f),wood,"活動桌腳");
        return root;
    }
    static Transform Crate(Transform parent,Vector3 position,Vector3 size,Material wood,Material iron,string name)
    {
        var root=new GameObject(name).transform;root.SetParent(parent,false);root.localPosition=position;
        Box(root,Vector3.up*size.y/2,size,wood,name);
        foreach(float x in new[]{-.32f,.32f})Box(root,new Vector3(size.x*x,size.y/2,-size.z/2-.012f),new Vector3(.06f,size.y,.025f),iron,"木箱箍帶");return root;
    }
    static Transform Box(Transform parent,Vector3 p,Vector3 size,Material mat,string name)
    {
        var box=GameObject.CreatePrimitive(PrimitiveType.Cube);box.name=name;box.transform.SetParent(parent,false);box.transform.localPosition=p;box.transform.localScale=size;
        if(mat)box.GetComponent<Renderer>().sharedMaterial=mat;return box.transform;
    }
    static float Flat(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
}

