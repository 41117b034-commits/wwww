using System.Collections;
using UnityEngine;

// Each crossing has its own visible threat, command and safe arrival.
public sealed partial class Chapter3SchoolBattle
{
    void RevealCurrentThreat()
    {
        ThreatRevealing=false;
        if(Step>=Enemies.Count||!Enemies[Step]||Enemies[Step].Defeated||threatIntroduced[Step])return;
        int step=Step;var enemy=Enemies[step];threatIntroduced[step]=true;
        enemy.AttackEnabled=false;ThreatRevealing=true;
        threatMotor.Reset();observedEnemyShots=0;dangerWasVisible=false;dangerPoseUntil=0;
        StartCoroutine(RevealThreat(enemy,step));
    }
    IEnumerator RevealThreat(Chapter3Enemy enemy,int step)
    {
        if(step>0)
        {
            Notice(school.pihu.DisplayName,"這一段到了，先在掩體後等！前面還有警察。",3);
            yield return new WaitForSeconds(2.5f);
        }
        if(!Fighting||Step!=step)yield break;
        while(Fighting&&Step==step&&enemy&&!enemy.Defeated&&!OfficerSettled(step))
            yield return null;
        if(!Fighting||Step!=step)yield break;
        ThreatRevealing=false;
        if(enemy&&!enemy.Defeated)
        {
            enemy.AttackEnabled=true;
            enemy.HoldFire(school.flow.CarriedWeapon==Chapter3Weapons.Weapon.Knife?5:3.5f);
            Notice(school.pihu.DisplayName,"他停下來了！先看清他的動作，我等你的信號。",3.5f);
        }
    }
    void UpdateCover()
    {
        if(!AtCrossing)
        {
            MoveRoute(school.pihu,guideMotor,activeRoute,ref guideIndex,true);
            if(guideIndex>=activeRoute.Length)
            {
                AtCrossing=true;
                guideIndex=0;activeRoute=east[Step];RevealCurrentThreat();
                RefreshFollowGuide();
            }
        }
        else
        {
            if(CanSignalEscort)
            {
                if(player.IsVR ? player.ReadEscortWave() : player.ActionPressed)CommandEscort();
            }
            else player.ResetEscortWave();
            if(Advancing)
            {
                MoveRoute(school.pihu,guideMotor,activeRoute,ref guideIndex,false);
                if(guideIndex>=activeRoute.Length)
                {
                    Advancing=false;CrossingArrived=true;pihuPose.ReportSafe();
                    Notice(school.pihu.DisplayName,"我到掩體了，這一段安全了！",3);
                }
            }
            if(CrossingArrived&&CurrentThreatCleared){CompleteMissionStep();if(!Fighting)return;}
        }
        UpdateCoverReactions();
        ui.objective.text=Step==0?"照應比胡，穿過東側第一段通路":"跟比胡穿過第二段通路，到校後會合";
        string order;
        if(!AtCrossing)order="先跟比胡到東側掩體";
        else if(Advancing)order="比胡正在前往下一個掩體";
        else if(CurrentThreatCleared)order="這一段已安全，比胡在等你的信號";
        else order="比胡在掩體等候，先處理這一段的警察";
        combat.combatText.text=order;
        ui.hint.text=CanSignalEscort ? EscortAdvanceHint : combat.weapons.Controls;
    }
    void UpdateCoverReactions()
    {
        var guard=Step<Enemies.Count?Enemies[Step]:null;
        bool danger=guard&&guard.gameObject.activeInHierarchy&&!guard.Defeated&&guard.Telegraphing;
        if(guard&&guard.Shots>observedEnemyShots)
        {
            observedEnemyShots=guard.Shots;dangerPoseUntil=Time.time+1.2f;
            if(Time.time>=nextCoverCall)
            {nextCoverCall=Time.time+3;Notice(school.pihu.DisplayName,"他開過槍了！看住前方，等你的信號！",2.5f);}
        }
        if(danger&&!dangerWasVisible&&Time.time>=nextCoverCall)
        {nextCoverCall=Time.time+3;Notice(school.pihu.DisplayName,"先壓低身體，他正在瞄準！",2.6f);}
        dangerWasVisible=danger;
        pihuPose.SetUnderFire(danger||Time.time<dangerPoseUntil);
    }
    bool CanSignalEscort => Fighting && Selected==Mission.Pihu && AtCrossing && !Advancing && !CrossingArrived && CurrentThreatCleared;
    string EscortAdvanceHint => player.IsVR ? "右手向前揮，示意比胡前進" : "按 E 示意比胡前進";
    public bool CommandEscort()
    {
        if(!CanSignalEscort)return false;
        Advancing=true;
        player.ResetEscortWave();
        pihuPose.SignalForward(1.6f);
        Notice(school.pihu.DisplayName,"好，我聽清楚了。我們彼此照應。",2.5f);
        return true;
    }
}
