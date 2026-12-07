using UnityEngine;

// A presentation camera only: the player's collision body never jumps when a
// nearby speaker takes a turn. Combat callouts retain the aiming camera.
[DefaultExecutionOrder(4900)]
public sealed class Chapter3DialogueView : MonoBehaviour
{
    public const float Distance=2.6f;
    Chapter3Flow flow;
    Chapter2Actor actor;
    Vector3 home,side,selectedSide;
    static readonly float[] CameraAngles={0f,30f,-30f,60f,-60f,90f,-90f,135f,-135f,180f};
    Quaternion homeLook,homeHeading;
    readonly Collider[] overlaps = new Collider[32];
    readonly RaycastHit[] castHits = new RaycastHit[32];
    float nextCollisionCheck;
    Vector3 lastFocus;
    bool framed;
    public bool Framing=>framed;
    public float ActualDistance {get;private set;}
    bool ContinuousEnding
    {
        get
        {
            if(!flow||flow.Region!="School"||!flow.school)return false;
            var ending=flow.school.GetComponent<Chapter3Ending>();return ending&&ending.Active;
        }
    }
    public void Configure(Chapter3Flow owner){flow=owner;}
    public void Speak(string speaker,string text)
    {
        if(!flow||string.IsNullOrEmpty(text)||string.IsNullOrEmpty(speaker)){Release();return;}
        // Weapon warnings must never pull the crosshair away from a target.
        if(flow.player.IsVR||flow.combat.Fighting||ContinuousEnding){Release();return;}
        Chapter2Actor found=FindSpeaker(flow,speaker);
        if(!found){Release();return;}
        if(!framed){home=flow.player.view.transform.localPosition;homeLook=flow.player.view.transform.localRotation;homeHeading=flow.player.transform.rotation;}
        actor=found;framed=true;
        side=Vector3.ProjectOnPlane(flow.player.transform.position-actor.transform.position,Vector3.up).normalized;
        if(side.sqrMagnitude<.01f)side=-actor.facing.normalized;
        if(side.sqrMagnitude<.01f)side=Vector3.back;
        selectedSide=side;
        nextCollisionCheck=0;
        flow.player.DialogueFraming=true;
    }
    public static Chapter2Actor FindSpeaker(Chapter3Flow flow,string name)
    {
        if(!flow)return null;
        // Preview scenery can keep duplicate casts active in other regions.
        // Resolve the authoritative story cast, never the first matching name.
        Chapter2Actor[] cast;
        if(flow.Region=="Station")cast=new[]{flow.station.bawan,flow.station.pihu,flow.station.mona};
        else if(flow.Region=="Combat")cast=new[]{flow.combat.bawan,flow.combat.pihu};
        else
        {
            var ending=flow.school.GetComponent<Chapter3Ending>();
            cast=new[]{flow.school.bawan,flow.school.pihu,flow.school.tado,ending?ending.Mona:null};
        }
        foreach(var candidate in cast)if(candidate&&candidate.gameObject.activeInHierarchy&&candidate.DisplayName==name)return candidate;
        return null;
    }
    void LateUpdate()
    {
        if(!framed)return;
        if(!actor||!actor.gameObject.activeInHierarchy||flow.player.IsVR||flow.combat.Fighting||ContinuousEnding||
            (!flow.ui.subtitlePanel.activeInHierarchy&&!flow.ui.chat.activeInHierarchy)) {Release();return;}
        var rig=actor.Rig;
        Vector3 focus=rig&&rig.Head?rig.Head.position-Vector3.up*.15f:actor.transform.position+Vector3.up*1.35f;
        if (Time.unscaledTime >= nextCollisionCheck || (focus-lastFocus).sqrMagnitude > .09f)
        {
            Physics.SyncTransforms();
            bool clear=Clear(focus,focus+selectedSide*Distance);
            if (!clear) foreach (float angle in CameraAngles)
            {
                Vector3 direction=Quaternion.Euler(0,angle,0)*side;
                if (!Clear(focus,focus+direction*Distance)) continue;
                selectedSide=direction; clear=true; break;
            }
            if (!clear) { Release(); return; }
            nextCollisionCheck=Time.unscaledTime+.12f;
            lastFocus=focus;
        }
        Vector3 selected=focus+selectedSide*Distance;
        flow.player.view.transform.SetPositionAndRotation(selected,Quaternion.LookRotation(focus-selected));
        ActualDistance=Vector3.Distance(selected,focus);
    }
    bool Clear(Vector3 focus,Vector3 point)
    {
        // A cast does not report a collider that already encloses its origin;
        // explicitly keep the lens outside other characters and scenery.
        int count=Physics.OverlapSphereNonAlloc(point,.25f,overlaps,~0,QueryTriggerInteraction.Ignore);
        if(count==overlaps.Length)return false;
        for(int i=0;i<count;i++) if(Obstructs(overlaps[i]))return false;
        count=Physics.SphereCastNonAlloc(focus,.18f,(point-focus).normalized,castHits,Distance,~0,QueryTriggerInteraction.Ignore);
        if(count==castHits.Length)return false;
        for(int i=0;i<count;i++) if(Obstructs(castHits[i].collider))return false;
        return true;
    }
    bool Obstructs(Collider c)
    {
        if(!c||c.transform.IsChildOf(flow.player.transform)||c.transform.IsChildOf(actor.transform))return false;
        return c.bounds.max.y>=.28f;
    }
    public void Release()
    {
        if(framed&&flow&&flow.player)
        {
            var player=flow.player;
            if(!player.IsVR)
            {
                player.view.transform.localPosition=home;player.transform.rotation=homeHeading;player.view.transform.localRotation=homeLook;
                player.FocusOn(player.view.transform.position+player.view.transform.forward*10);
            }
            player.DialogueFraming=false;
        }
        framed=false;actor=null;ActualDistance=0;
    }
    void OnDisable(){Release();}
}
