using UnityEngine;

// A third playable responsibility inside the same school: enter the event,
// advance with Tado, then signal every participant to withdraw together.
public sealed partial class Chapter3SchoolBattle
{
    public bool RetreatCalled { get; private set; }
    public bool RetreatArrived => RetreatCalled && ambient && ambient.WithdrawalArrived;
    public int RetreatArrivedCount => ambient ? ambient.WithdrawalArrivedCount : 0;
    public int RetreatSignalCount {get;private set;}
    public AudioSource RetreatSignalSource => retreatSignal;
    // Keep the earlier public mission queries compatible with saved tooling.
    public bool StragglerCalled => RetreatCalled;
    public bool StragglerArrived => RetreatArrived;
    public Vector3 StragglerPosition => P(12,32);
    public bool TeacherSupportPending=>ambient&&!ambient.TeacherSupportComplete;
    // Both input readers can query the completed encounter before the mission
    // advances its step this frame. The same A press has exactly one owner.
    public bool RetreatInputActive => Fighting && Selected == Mission.Tado &&
        (RetreatCalled || (ambient && ambient.TeacherSupportComplete && !Enemies.Exists(e => e && !e.Defeated)));
    int whistlePromptFrame = -1;
    public Vector3 AssaultObjective => Step == AssaultCombatStages && !StragglerCalled ?
        TeacherSupportPending?ambient.PendingTeacherSupportPosition:P(24.2f,45.4f)
        : activeRoute != null && activeRoute.Length > 0 ? activeRoute[activeRoute.Length - 1] : P(0, 76);
    public Vector3[] AssaultWaypoints => RetreatCalled&&playerWithdrawalRoute!=null?playerWithdrawalRoute:
        Step == AssaultCombatStages && !StragglerCalled ? new[] { AssaultObjective } : activeRoute;
    Vector3[] playerWithdrawalRoute;
    public Chapter3RouteGuide AssaultGuide { get; private set; }

    static readonly Vector3[][] assaultApproach = {
        new[] { P(0,-3), P(0,3), P(-4,8), P(-5,16) },
        new[] { P(-4,23), P(-5,28) }
    };
    static readonly Vector3[] assaultWithdrawal = {
        P(13,33), P(18,44.8f), P(24.2f,45.4f), P(24.2f,61), P(22,66), P(12,72), P(0,76)
    };
    static readonly Vector3[] assaultBackgroundRoute = {
        P(0,-3), P(0,3), P(-4,8), P(-5,16), P(-4,23), P(-3,29), P(4,32),
        P(13,33), P(18,44.8f), P(24.2f,45.4f), P(24.2f,61), P(22,66), P(12,72), P(0,76)
    };
    bool OtherSquadsArrived => otherRoute != null && otherIndex >= otherRoute.Length
        && otherEscortIndex >= (Selected == Mission.Tado ? eastSquad.Length : assaultBackgroundRoute.Length);

    Transform assaultProps;
    int withdrawalEntryIndex;
    float nextAssaultCall;
    AudioSource retreatSignal;
    AudioClip retreatWhistle;

    void ResetAssaultMission(bool preserveArrival=false)
    {
        routeBypasses.Clear();
        StopAssault(); ClearSchoolPoses(); StopBreakthrough();
        guideMotor.Reset(); tadoMotor.Reset(); otherMotor.Reset(); threatMotor.Reset();
        Step = CheckpointStep; guideIndex = 0;
        Health = 100; EscortPressure = 0; WorkProgress = 0; hurtAt = -10; noticeUntil = 0;
        AtCrossing = Advancing = Returning = ThreatRevealing = CrossingArrived = false;
        RetreatCalled = false; whistlePromptFrame = -1; nextAssaultCall = 0;
        scenery.gameObject.SetActive(true); ResetBreakthrough(CheckpointStep);
        BuildAssaultProps(); assaultProps.gameObject.SetActive(true);

        if(!preserveArrival)
        {
            school.bawan.transform.position = Step == 0 ? P(-3,-8) : checkpointBawan;
            school.pihu.transform.position = Step == 0 ? P(3,-8) : checkpointPihu;
            school.tado.transform.position = Step == 0 ? P(0,-5) : checkpointTado;
        }
        foreach (var companion in Companions) companion.ResetReaction();
        activeRoute = RouteFromTado(Step < AssaultCombatStages ? assaultApproach[Step] : assaultWithdrawal);
        otherRoute = school.breakthroughRoute;
        otherIndex = Step == 0 ? 1 : checkpointOtherIndex;
        otherEscortIndex = Step == 0 ? 0 : checkpointOtherEscortIndex;

        combat.SchoolEncounter = this;
        player.chapter = null; player.station = null; player.combat = null; player.school = school; player.speed = Chapter3Player.WalkSpeed;
        if(!preserveArrival)player.Warp(Step == 0 ? new Vector3(-2,.06f,-6) : checkpointPlayer,
            Step == 0 ? new Vector3(0,1.2f,12) : Step == 1 ? new Vector3(4,1.2f,32) : new Vector3(12,1.2f,32));
        combat.playerTarget.position = player.view.transform.position - Vector3.up * .38f;

        if(!preserveArrival)RestoreCampusOfficers();
        foreach(var officer in Enemies)if(officer)officer.attackInterval=5.2f;
        CurrentStage = Stage.Fighting; Menu.Hide(); ui.Say("",null); ui.fade.color = Color.clear;
        if(ammoLabel)ammoLabel.gameObject.SetActive(true);
        combat.hud.SetActive(true); combat.downPanel.SetActive(false); combat.hurtOverlay.color = Color.clear;
        combat.weapons.ResetEquipment(); player.canMove = player.canLook = true;
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        PrepareAssaultStage();
        if (Step > 0) Notice(school.tado.DisplayName,"從這裡繼續，前一段已經通過了。",3);
    }

    void BuildAssaultProps()
    {
        if (assaultProps) return;
        assaultProps = new GameObject("運動會 · 會場用品").transform;
        assaultProps.SetParent(scenery,false);
        Material wood = null, metal = null;
        foreach (var renderer in scenery.GetComponentsInChildren<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
            {
                if (material && material.name == "Weathered school cedar") wood = material;
                if (material && material.name == "Weathered iron") metal = material;
            }
        if (!metal) metal = wood;
        EventSupplies(assaultProps,P(-7,10),wood,metal,"會場入口器材與桌子");
        EventSupplies(assaultProps,P(1,24),wood,metal,"運動場邊活動用品");
    }

    void PrepareAssaultStage()
    {
        PlaceAmmo(Step == 0 ? P(-8,7) : Step == 1 ? P(8,29) : P(-7,32));
        if (!AssaultGuide) AssaultGuide = gameObject.AddComponent<Chapter3RouteGuide>();
        if (Step == AssaultCombatStages && ambient)
        {
            ambient.HideStraggler();AssaultGuide.Hide();
        }
        else
        {
            if (ambient) ambient.HideStraggler();
            AssaultGuide.Show(player.transform.position,activeRoute,player.transform,school.tado.transform);
        }
    }

    void UpdateAssault()
    {
        if (Step > AssaultCombatStages) return;
        // Encounters may be cleared in any order across the open campus.
        // A defeated group never requires the player to walk back to its rally.
        while(Step<AssaultCombatStages&&AssaultStageCleared())AdvanceAssaultStage();
        if (Step < AssaultCombatStages)
        {
            MoveRoute(school.tado,guideMotor,activeRoute,ref guideIndex,true);
            ui.objective.text = Step == 0 ? "支援前場與警察交戰的族人" : "趕到西側，支援另一組交戰族人";
            ui.hint.text = "支援交戰族人，擊倒兩名警察與兩名交戰男教師 · " + combat.weapons.Controls;
            combat.combatText.text = "校內支援 · 警察  "+CampusDefeatedCount+" / "+AssaultCombatStages+
                " · 教師支援  "+(ambient?ambient.TeacherSupportDefeatedCount:0)+" / "+Chapter3SchoolAmbient.RequiredTeacherSupportCount;
            return;
        }

        if(!RetreatCalled&&TeacherSupportPending)
        {
            ui.objective.text="支援會場裡仍在交戰的族人";
            ui.hint.text="擊倒與族人交戰的兩名男教師後，再吹哨集合 · "+combat.weapons.Controls;
            combat.combatText.text="警察已清除 · 教師支援  "+ambient.TeacherSupportDefeatedCount+" / "+Chapter3SchoolAmbient.RequiredTeacherSupportCount;
            school.tado.Face(ambient.PendingTeacherSupportPosition);
            if(player.ActionPressed||Time.time>=nextAssaultCall)
            {
                nextAssaultCall=Time.time+12;
                Notice(school.tado.DisplayName,"還有族人在和教師交戰，先過去幫忙，再吹哨集合！",4);
            }
            return;
        }

        ui.objective.text = RetreatCalled ? "帶全體族人撤出學校，到校後集合" : "發出撤退信號，帶全體族人撤到校後";
        if (!StragglerCalled)
        {
            // Tado catches up on foot as soon as the campus is cleared.
            if(guideIndex<=withdrawalEntryIndex)MoveRoute(school.tado,guideMotor,activeRoute,ref guideIndex,false);
            else school.tado.Face(player.transform.position);
            if (Time.time >= nextAssaultCall)
            {
                nextAssaultCall = Time.time + 12;
                Notice(school.tado.DisplayName,"吹哨叫大家撤退！把會場裡的人都帶走，我們從校舍旁退出去。",5);
            }
            ui.hint.text = "";
            combat.combatText.text = "發出信號後，全體族人會停手並跟隊撤出";
            if (player.IsVR ? player.RightAPressed : player.ActionPressed) WhistleFromPrompt();
            return;
        }

        MoveRetreatFollower();
        ui.hint.text = player.IsVR ? "用左搖桿沿黃色箭頭跟隨領隊撤退" : "跟隨領隊撤退，其餘族人跟在你後方 · 沿黃色箭頭前進 · WASD 移動";
        combat.combatText.text = "前往校後集合點，抵達後繼續沿林路撤離";
        if (ambient.PlayerAtWithdrawalAssembly)
        {
            ambient.ReleaseWithdrawalAtAssembly();
            Step = CheckpointStep = AssaultCombatStages+1; AssaultGuide.Hide();
            StartRegroup();
        }
    }

    void MoveRetreatFollower()
    {
        if(guideIndex>=activeRoute.Length)return;
        if(guideIndex<activeRoute.Length-1)
        {
            Vector3 corner=Chapter3SchoolAmbient.OpenWithdrawalCorner(activeRoute[guideIndex],activeRoute[guideIndex+1]);
            if((corner-activeRoute[guideIndex]).sqrMagnitude>.001f){activeRoute[guideIndex]=corner;guideMotor.Reset();}
        }
        if(ambient.PlayerAtWithdrawalAssembly){MoveRoute(school.tado,guideMotor,activeRoute,ref guideIndex,false);return;}
        bool pastGate=Chapter3SchoolAmbient.WithdrawalProgress(school.tado.transform.position)>=Chapter3SchoolAmbient.WithdrawalProgress(P(24.2f,45.4f));
        MoveRoute(school.tado,guideMotor,activeRoute,ref guideIndex,pastGate);
    }

    public bool CallStraggler()=>CallRetreat();
    void WhistleFromPrompt()
    {
        // The press that made the signal available belongs to the previous action.
        if (whistlePromptFrame >= 0 && Time.frameCount > whistlePromptFrame) CallRetreat();
    }
    public bool CallRetreat()
    {
        if (!RetreatInputActive || Step != AssaultCombatStages || RetreatCalled) return false;
        if(!ambient.BeginWithdrawal(player.transform))return false;
        RetreatCalled = true; guideMotor.Reset(); Menu.HideAction();
        if (!player.IsVR) { Cursor.lockState=CursorLockMode.Locked; Cursor.visible=false; }
        PlayRetreatWhistle();
        // The leader may still be walking old combat waypoints. Ground arrows
        // belong to the player's exit route, never that leader's catch-up path.
        playerWithdrawalRoute=Chapter3SchoolAmbient.PlayerWithdrawalRoute(player.transform.position);
        AssaultGuide.ShowAhead(player.transform.position,playerWithdrawalRoute,player.transform);
        Notice("你","（口哨聲）大家撤退！跟上我們，到校後集合！",4.5f);
        return true;
    }

    void PlayRetreatWhistle()
    {
        if(!retreatSignal){retreatSignal=gameObject.AddComponent<AudioSource>();retreatSignal.playOnAwake=false;retreatSignal.spatialBlend=0;retreatSignal.volume=.65f;}
        if(!retreatWhistle)
        {
            const int rate=22050;var samples=new float[(int)(rate*1.6f)];
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)rate,start=t<.3f?0:t<.65f?.38f:.76f;
                float duration=start<.7f?.24f:.68f,u=t-start;
                if(u<0||u>=duration)continue;
                float envelope=Mathf.Min(1,u/.025f)*Mathf.Min(1,(duration-u)/.06f);
                float phase=2*Mathf.PI*(1850*u+22*u*u+.18f*Mathf.Sin(2*Mathf.PI*12*u));
                samples[i]=.35f*envelope*(Mathf.Sin(phase)+.12f*Mathf.Sin(phase*2));
            }
            retreatWhistle=AudioClip.Create("全員撤退 · 兩短一長口哨",samples.Length,1,rate,false);retreatWhistle.SetData(samples,0);
        }
        retreatSignal.PlayOneShot(retreatWhistle);RetreatSignalCount++;
    }

    void AdvanceAssaultStage()
    {
        Step++; CheckpointStep = Step;
        SaveOfficerCheckpoint();
        checkpointBawan = school.bawan.transform.position; checkpointPihu = school.pihu.transform.position;
        checkpointTado = school.tado.transform.position;
        checkpointPlayer = player.transform.position;
        checkpointOtherIndex = otherIndex; checkpointOtherEscortIndex = otherEscortIndex;
        guideIndex = 0; guideMotor.Reset();
        activeRoute = RouteFromTado(Step < AssaultCombatStages ? assaultApproach[Step] : assaultWithdrawal);
        PrepareAssaultStage();
        Notice(school.tado.DisplayName,Step == 1 ? "西邊還有人被警察追著，跟我過去幫忙！" :
            TeacherSupportPending?"兩處的警察都倒下了！還有族人在和教師交戰，先過去支援！":
            "兩處的警察都倒下了，交戰的教師也倒下了！吹哨叫所有族人跟我們一起撤出去。",4);
    }

    Vector3[] RouteFromTado(Vector3[] next)
    {
        // Clearing a distant group must not discard the entrance/campus
        // corners a lagging Tado still needs to walk around fences and props.
        var route=new System.Collections.Generic.List<Vector3>();
        float z=school.tado.transform.position.z;
        foreach(var point in assaultBackgroundRoute)
        {
            if(point.z>=next[0].z)break;
            if(point.z>z+.5f)route.Add(point);
        }
        withdrawalEntryIndex=route.Count;
        route.AddRange(next);return route.ToArray();
    }

    void StopAssault()
    {
        if (AssaultGuide) AssaultGuide.Hide();
        if (ambient) ambient.HideStraggler();
        if(ambient)ambient.CancelWithdrawal(CurrentStage==Stage.Down);
        if(retreatSignal)retreatSignal.Stop();
        RetreatCalled = false;RetreatSignalCount=0;playerWithdrawalRoute=null;
    }
}
