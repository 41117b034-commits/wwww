using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class Chapter3Combat : MonoBehaviour
{
    public enum Stage { Inactive, Intro, Fighting, Fallen, Cleared, Complete }
    public Chapter3Flow flow;
    public Chapter3Player player;
    public Chapter3Presentation ui;
    public Chapter3Weapons weapons;
    public Chapter2Actor bawan,pihu;
    public GameObject[] enemyTemplates;
    public Transform runtimeEnemies,playerTarget,ammoPoint,exitPoint;
    public GameObject hud,downPanel;
    public Text healthText,ammoText,combatText;
    public Chapter3AimReticle crosshair;
    public Image hurtOverlay;
    public Button retry;
    public Vector3 spawn=new Vector3(0,.08f,-8);
    public float lineSeconds=4;
    public Stage CurrentStage {get;private set;}
    public Chapter3SchoolBattle SchoolEncounter {get;set;}
    public bool Fighting=>SchoolEncounter?SchoolEncounter.CombatActive:CurrentStage==Stage.Fighting;
    public int Health {get;private set;}=100;
    float deathShownAt;
    public int DefeatedCount {get;private set;}
    public bool Complete=>CurrentStage==Stage.Complete;
    readonly List<Chapter3Enemy> localEnemies=new List<Chapter3Enemy>();
    RaycastHit[] traceHits=new RaycastHit[32];
    Chapter3CompanionReaction[] localCompanions;
    public List<Chapter3Enemy> Enemies=>SchoolEncounter?SchoolEncounter.Enemies:localEnemies;
    public Chapter3CompanionReaction[] Companions=>SchoolEncounter?SchoolEncounter.Companions:localCompanions;
    public bool EscortWaiting {get;private set;}
    readonly Chapter3PathMotor leaderMotor=new Chapter3PathMotor(),rearMotor=new Chapter3PathMotor();
    float warningUntil;
    float hurtAt=-10;
    bool clearedRoutine;
    bool previewingPatrol;
    bool escortFacingActive;
    Vector3 leaderFacing,rearFacing;
    public Vector3 WorldPoint(Vector3 point)=>point+transform.position;
    public void Begin()
    {
        PrepareScenery();
        SchoolEncounter=null;StopAllCoroutines();ResetCheckpoint();CurrentStage=Stage.Intro;
        player.canMove=player.canLook=true;weapons.gameObject.SetActive(true);
        StartCoroutine(Introduction());
    }
    public void BeginFromStation(Vector3 leader,Vector3 rear,Vector3 leaderFacing,Vector3 rearFacing)
    {
        PrepareScenery();SchoolEncounter=null;StopAllCoroutines();
        ResetCheckpoint(false);
        bawan.transform.position=leader;pihu.transform.position=rear;
        bawan.Face(leader+leaderFacing);pihu.Face(rear+rearFacing);
        CurrentStage=Stage.Intro;player.canMove=player.canLook=true;weapons.gameObject.SetActive(true);
        StartCoroutine(ContinuousIntroduction());
    }
    IEnumerator ContinuousIntroduction(){yield return CoveredIntroduction();}
    IEnumerator Introduction(){yield return CoveredIntroduction();}
    void StartFighting(bool focus=true)
    {
        CurrentStage=Stage.Fighting;ui.Say("",null);ui.hint.text="";ui.objective.text="突破前方巡警，與同伴繼續前進";
        player.canMove=player.canLook=true;weapons.gameObject.SetActive(true);
        weapons.Present();UpdateCompanionCover();UpdateCoverGuide();
        if(focus)player.FocusOn(WorldPoint(new Vector3(0,1.3f,10)));
        Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
    }
    void ResetCheckpoint(bool relocate=true)
    {
        ClearCompanionCover();
        HideCoverGuide();OpeningPrepared=false;clearedRoutine=false;Health=100;DefeatedCount=0;hurtAt=-10;
        warningUntil=0;EscortWaiting=false;escortFacingActive=false;leaderMotor.Reset();rearMotor.Reset();
        bawan.transform.position=WorldPoint(new Vector3(-5.1f,0,-5));pihu.transform.position=WorldPoint(new Vector3(5.2f,0,-6));
        bawan.GroundHeight=pihu.GroundHeight=0;
        localCompanions=new[]{bawan.GetComponent<Chapter3CompanionReaction>(),pihu.GetComponent<Chapter3CompanionReaction>()};
        foreach(var companion in Companions)if(companion)companion.ResetReaction();
        if (!previewingPatrol) SpawnRoadPatrol();
        previewingPatrol = false;
        player.chapter=null;player.station=null;player.combat=this;player.speed=Chapter3Player.WalkSpeed;
        if(relocate)player.Warp(WorldPoint(spawn),WorldPoint(new Vector3(0,1.55f,8)));player.view.fieldOfView=60;
        weapons.ResetEquipment();ui.chat.SetActive(false);ui.ending.SetActive(false);ui.Say("",null);ui.fade.color=Color.clear;
        hud.SetActive(true);downPanel.SetActive(false);hurtOverlay.color=Color.clear;
        retry.onClick.RemoveListener(RetryEncounter);
        retry.onClick.AddListener(RetryEncounter);
    }
    internal void PreviewRoadPatrol()
    {
        SpawnRoadPatrol();
        previewingPatrol = true;
    }

    internal bool RoadPatrolActive(Chapter3Enemy officer)
    {
        return !SchoolEncounter && !officer.Defeated && !officer.LegWounded &&
            (previewingPatrol || CurrentStage == Stage.Intro || (Fighting && !CanAttack(officer)));
    }

    void SpawnRoadPatrol()
    {
        foreach (var enemy in localEnemies)
            if (enemy) { enemy.gameObject.SetActive(false); Destroy(enemy.gameObject); }
        localEnemies.Clear();
        for (int i = 0; i < enemyTemplates.Length; i++)
        {
            var template = enemyTemplates[i];
            var go = Instantiate(template, runtimeEnemies);
            go.name = template.name.Replace("範本", "");
            var enemy = go.GetComponent<Chapter3Enemy>();
            enemy.combat = this;
            go.AddComponent<Chapter3RoadPatrol>().Initialize(enemy, i);
            localEnemies.Add(enemy);
            go.SetActive(true);
        }
    }

    public void Suspend()
    {
        previewingPatrol = false;
        ClearCompanionCover();
        HideCoverGuide();SchoolEncounter=null;StopAllCoroutines();CurrentStage=Stage.Inactive;EscortWaiting=false;escortFacingActive=false;
        if(weapons)weapons.Suspend();if(hud)hud.SetActive(false);if(downPanel)downPanel.SetActive(false);if(hurtOverlay)hurtOverlay.color=Color.clear;
        if(bawan)bawan.speaking=false;if(pihu)pihu.speaking=false;
    }
    RectTransform healthFill;
    int shownLife = -1;
    public void ShowHealth(int amount)
    {
        if (!healthText || !hud) return;
        if (!healthFill)
        {
            RectTransform Panel(string label, Transform parent, Vector2 min, Vector2 max, Color tint)
            {
                var go = new GameObject(label, typeof(RectTransform), typeof(Image));
                var rect = (RectTransform)go.transform;
                rect.SetParent(parent,false); rect.anchorMin=min; rect.anchorMax=max;
                rect.offsetMin=rect.offsetMax=Vector2.zero;
                var image=go.GetComponent<Image>(); image.color=tint; image.raycastTarget=false;
                go.layer=parent.gameObject.layer;
                return rect;
            }
            var plate=Panel("玩家生命",ui.canvas.transform,new Vector2(.12f,.71f),new Vector2(.34f,.795f),new Color(.05f,.07f,.06f,.92f));
            plate.SetAsFirstSibling();
            var track=Panel("生命條",plate,new Vector2(.07f,.14f),new Vector2(.93f,.34f),new Color(.29f,.30f,.28f));
            healthFill=Panel("剩餘生命",track,Vector2.zero,Vector2.one,Color.white);
            var label=healthText.rectTransform;
            label.SetParent(plate,false);label.anchorMin=new Vector2(.07f,.38f);label.anchorMax=new Vector2(.96f,.98f);
            label.offsetMin=label.offsetMax=Vector2.zero;healthText.alignment=TextAnchor.MiddleLeft;
            healthText.resizeTextForBestFit=true;healthText.resizeTextMinSize=17;healthText.resizeTextMaxSize=29;
        }
        amount=Mathf.Clamp(amount,0,100);
        if (shownLife==amount) return;
        shownLife=amount;
        healthFill.anchorMax=new Vector2(amount/100f,1f);
        healthFill.GetComponent<Image>().color=amount<=25?new Color(1,.40f,.32f):amount<=50?new Color(1,.80f,.46f):new Color(.48f,.88f,.64f);
        healthText.text="生命　"+amount+" / 100";
    }

    void Update()
    {
        if(CurrentStage==Stage.Inactive)return;
        ui.ConfigureVR(player.IsVR);
        if(CurrentStage==Stage.Intro)UpdateCompanionCover();
        if(CurrentStage==Stage.Fallen)
        {
            if(Time.unscaledTime-deathShownAt>=1.5f)
            {
                retry.interactable=true;
                if(player.ConsumeRetryPress()||Keyboard.current?.enterKey.wasPressedThisFrame==true)
                    RetryEncounter();
            }
            return;
        }
        if(warningUntil>0&&Time.time>=warningUntil&&!ui.VoiceBusy){warningUntil=0;ui.Say("",null);}
        playerTarget.position=player.TorsoPosition;
        ShowHealth(Health);
        ammoText.text=weapons.Selected==Chapter3Weapons.Weapon.Rifle ? "村田十八年式  "+(weapons.Loaded?"1":"0")+" / 1   備彈 "+weapons.Reserve : "獵刀";
        string progress="前方巡警  "+DefeatedCount+" / "+enemyTemplates.Length;
        if(Fighting)
        {
            UpdateCompanionCover();UpdateCoverGuide();
            player.speed=weapons.Aiming?1.7f:Chapter3Player.WalkSpeed;
            bool near=weapons.CanRefill&&Vector3.Distance(player.InteractionPosition,ammoPoint.position)<2.2f;
            if(near&&player.SupplyPressed)weapons.Refill();
            string warning=Enemies.Exists(e=>e&&!e.Defeated&&e.Telegraphing)?"警察正在瞄準，移到岩石或木箱後！":"利用掩體接近敵人";
            combatText.text=weapons.Reloading?"單發裝填  "+Mathf.CeilToInt(weapons.ReloadProgress*100)+"%":!string.IsNullOrEmpty(weapons.Feedback)?weapons.Feedback:progress+"\n"+warning;
            string movement=player.IsVR?"左搖桿移動 · ":"";
            ui.hint.text=(near?(player.IsVR?"左手 Y 補充備彈 · ":"補充備彈 · "):movement)+weapons.Controls;
            if(DefeatedCount==enemyTemplates.Length&&!clearedRoutine){clearedRoutine=true;StartCoroutine(ClearEncounter());}
        }
        hurtOverlay.color=new Color(.6f,.025f,.01f,Mathf.Clamp01(1-(Time.time-hurtAt)/.7f)*.32f);
    }
    void LateUpdate()
    {
        if(!escortFacingActive||CurrentStage!=Stage.Cleared||SchoolEncounter||!player)return;
        // Actor.Update (order 4200) faces the preceding movement delta. Apply
        // escort attention after all Updates, including that final stopping step,
        // and before the shared rig's LateUpdate builds the visible limb pose.
        FaceEscortCompanion(bawan,ref leaderFacing);
        FaceEscortCompanion(pihu,ref rearFacing);
    }
    void FaceEscortCompanion(Chapter2Actor actor,ref Vector3 currentFacing)
    {
        if(!actor)return;
        Vector3 target=EscortWaiting?player.transform.position-actor.transform.position:actor.facing;
        target=Vector3.ProjectOnPlane(target,Vector3.up);
        if(target.sqrMagnitude<.001f)return;
        if(currentFacing.sqrMagnitude<.001f)currentFacing=actor.Rig?actor.Rig.Forward:target.normalized;
        currentFacing=Vector3.RotateTowards(currentFacing.normalized,target.normalized,140*Mathf.Deg2Rad*Time.deltaTime,0);
        actor.Face(actor.transform.position+currentFacing);
        if(EscortWaiting&&actor.Rig)actor.Rig.walking=false;
    }
    public void Damage(int amount,Vector3 source)
    {
        if(SchoolEncounter){SchoolEncounter.Damage(amount,source);return;}
        if(!Fighting)return;
        Health=Mathf.Max(0,Health-amount);hurtAt=Time.time;
        if(Health>0)return;
        CurrentStage=Stage.Fallen;
        StopAllCoroutines();
        ClearCompanionCover();HideCoverGuide();
        warningUntil=0;player.canMove=player.canLook=false;
        weapons.Suspend();player.view.fieldOfView=60;
        ui.Say("",null);hud.SetActive(false);hurtOverlay.color=Color.clear;
        ui.objective.text="山路交戰檢查點";ui.hint.text="";
        retry.GetComponentInChildren<Text>().text=player.IsVR?"右手 A　重試這場槍戰":"重試這場槍戰（R）";
        retry.interactable=false;
        deathShownAt=Time.unscaledTime;
        downPanel.SetActive(true);downPanel.transform.SetAsLastSibling();
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
    void RetryEncounter()
    {
        if(CurrentStage!=Stage.Fallen||Time.unscaledTime-deathShownAt<1.5f)return;
        ResetCheckpoint(false);
        player.Warp(OpeningPosition,WorldPoint(new Vector3(0,1.3f,10)));
        bawan.transform.position=CompanionCoverPoint(0);pihu.transform.position=CompanionCoverPoint(1);
        OpeningPrepared=true;StartFighting();
    }
    public void EnemyDefeated(){if(!SchoolEncounter)DefeatedCount++;}
    public bool CanAttack(Chapter3Enemy enemy)
    {
        if(!Fighting)return false;
        if(SchoolEncounter||weapons.Selected!=Chapter3Weapons.Weapon.Knife)return true;
        // Knife encounter: only the first surviving officer may aim or fire.
        foreach(var officer in localEnemies)if(officer&&!officer.Defeated)return officer==enemy;
        return false;
    }
    public void CompanionWarning(string speaker,string line,float duration)
    {
        if(SchoolEncounter){SchoolEncounter.Notice(speaker,line,duration);return;}
        if(!Fighting)return;
        warningUntil=Time.time+duration;ui.Say(speaker,line);
    }
    IEnumerator ClearEncounter()
    {
        ClearCompanionCover();HideCoverGuide();
        if(flow&&flow.Approach)
        {
            CurrentStage=Stage.Cleared;warningUntil=0;ui.Say("",null);weapons.Suspend();
            hud.SetActive(false);player.speed=Chapter3Player.WalkSpeed;player.view.fieldOfView=60;
            player.canMove=player.canLook=true;
            flow.Approach.BeginWalk();
            yield break;
        }
        CurrentStage=Stage.Cleared;warningUntil=0;ui.Say("",null);weapons.Suspend();player.canMove=false;player.speed=Chapter3Player.WalkSpeed;player.view.fieldOfView=60;
        hud.SetActive(false);
        yield return new WaitForSeconds(2);
        yield return Say(bawan,"前面的路通了，跟我沿林路走。比胡，留意後方的動靜。",lineSeconds);
        yield return Say(pihu,"我在。走吧，到學校外和達多會合。",lineSeconds);
        // Face up the same road as the police encounter. Bring the leader into
        // that view, then let him lead towards the school instead of following behind.
        Vector3 forwardView=exitPoint.position+Vector3.up*1.4f;
        forwardView.z=Mathf.Max(forwardView.z,player.transform.position.z+8);
        player.FocusOn(forwardView);
        ui.objective.text="與同伴會合，準備繼續向前";combatText.text="巴萬正在前方集合，比胡會跟上。";
        Vector3 rally=new Vector3(0,0,Mathf.Clamp(player.transform.position.z+3,-3,25));
        Vector3 rear=rally+new Vector3(1.2f,0,-1.7f);
        while(Flat(bawan.transform.position,rally)>.18f||Flat(pihu.transform.position,rear)>.18f)
        {leaderMotor.Move(bawan,rally,Chapter3Player.WalkSpeed);rearMotor.Move(pihu,rear,Chapter3Player.WalkSpeed);yield return null;}
        bawan.Face(exitPoint.position);pihu.Face(exitPoint.position);
        leaderFacing=bawan.facing.normalized;rearFacing=pihu.facing.normalized;escortFacingActive=true;
        if(bawan.Rig)bawan.Rig.smoothLocomotion=true;if(pihu.Rig)pihu.Rig.smoothLocomotion=true;
        player.canMove=player.canLook=true;ui.objective.text="跟隨巴萬向前走，前往學校";combatText.text="巡警已退下，巴萬在前方帶路。";
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        while(Flat(player.transform.position,exitPoint.position)>2.5f||Flat(bawan.transform.position,exitPoint.position)>.35f||Flat(pihu.transform.position,exitPoint.position)>2.3f)
        {
            float gap=Flat(player.transform.position,bawan.transform.position);
            // Separate stop/restart distances prevent repeated turns while the
            // player hovers near the waiting boundary. Both companions pause.
            EscortWaiting=gap>(EscortWaiting?4.6f:5.5f);
            ui.hint.text=EscortWaiting?"巴萬與比胡在前方等你，走近後繼續。":"跟上巴萬";
            if(!EscortWaiting)
            {
                leaderMotor.Move(bawan,exitPoint.position,Chapter3Player.WalkSpeed);
                rearMotor.Move(pihu,bawan.transform.position+new Vector3(1.2f,0,-1.7f),Chapter3Player.WalkSpeed);
            }
            yield return null;
        }
        EscortWaiting=false;escortFacingActive=false;
        player.canMove=player.canLook=false;
        ui.fade.color=Color.clear;hud.SetActive(false);ui.Say("",null);ui.hint.text="";CurrentStage=Stage.Complete;
        if(flow&&flow.school){flow.EnterSchool();yield break;}
        var texts=ui.ending.GetComponentsInChildren<Text>();texts[0].text="繼續前往霧社";texts[1].text="巴萬與比胡都在隊伍中。\n\n下一段：學校與運動會場";
        ui.replay.GetComponentInChildren<Text>().text="重玩第三章";ui.ending.SetActive(true);
        // Batch 3 continues here; never write chapter completion or Pihu's later outcome.
    }
    static float Flat(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
    IEnumerator Say(Chapter2Actor actor,string text,float duration)
    {
        ui.Say(actor.DisplayName,text);actor.speaking=true;actor.Face(player.transform.position);player.FocusOn(actor.transform.position+Vector3.up*1.2f);
        actor.GetComponent<Chapter2SpeechFace>()?.BeginLine(text,duration,null);
        yield return Chapter3Flow.WaitForLine(duration);actor.speaking=false;ui.Say("",null);
    }
    public bool Trace(Vector3 origin,Vector3 direction,float distance,out RaycastHit result)
    {
        int count=RayHits(origin,direction,distance,QueryTriggerInteraction.Collide);
        result=default;
        float nearest=float.PositiveInfinity;
        for(int i=0;i<count;i++)
        {
            var hit=traceHits[i];
            if(hit.distance>=nearest)continue;
            if(hit.collider.transform.IsChildOf(player.transform)||hit.collider.transform.IsChildOf(weapons.transform))continue;
            if(hit.collider.TryGetComponent<ChapterNpcBody>(out _) && hit.collider.GetComponentInParent<Chapter3Enemy>())continue;
            var posed=hit.collider.GetComponent<Chapter3CompanionHitZone>();
            if(hit.collider.isTrigger&&!posed)continue;
            var companion=hit.collider.GetComponentInParent<Chapter3CompanionReaction>();
            if(companion&&companion.HasPoseHitZones&&!posed)continue;
            nearest=hit.distance;result=hit;
        }
        return nearest<float.PositiveInfinity;
    }
    public bool ClearLine(Vector3 from,Vector3 to,Chapter3Enemy source)
    {
        Vector3 d=to-from;
        int count=RayHits(from,d.normalized,d.magnitude,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++)
        {
            var hit=traceHits[i];
            if(hit.collider.transform.IsChildOf(player.transform)||hit.collider.transform.IsChildOf(source.transform)||
                (source.escortTarget&&hit.collider.transform.IsChildOf(source.escortTarget)))continue;
            return false;
        }
        return true;
    }
    int RayHits(Vector3 origin,Vector3 direction,float distance,QueryTriggerInteraction triggers)
    {
        int count;
        while((count=Physics.RaycastNonAlloc(origin,direction,traceHits,distance,~0,triggers))==traceHits.Length)
            System.Array.Resize(ref traceHits,traceHits.Length*2);
        return count;
    }
    public Vector3 Constrain(Vector3 current,Vector3 desired)
    {
        if(CurrentStage==Stage.Intro)
            desired.z=Mathf.Min(desired.z,transform.position.z+OpeningFrontZ);
        if(flow&&flow.Approach&&flow.Approach.Active)return flow.Approach.Constrain(current,desired);
        if(flow&&flow.StationLink&&desired.z<WorldPoint(new Vector3(0,0,-9)).z)
        {
            return flow.station.Constrain(current,desired);
        }
        Vector3 local=desired-transform.position;
        local.x=Mathf.Clamp(local.x,-7,7);local.z=Mathf.Clamp(local.z,-12,30);return local+transform.position;
    }
}
