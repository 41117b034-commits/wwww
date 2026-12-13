using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

[InitializeOnLoad]
public static class Chapter3ReceptionReplay
{
    const string Active = "Chapter3ReceptionReplay.Active";
    const string PreviousScene = "Chapter3ReceptionReplay.PreviousScene";
    const string Passed = "Chapter3ReceptionReplay.Passed";

    static Chapter3ReceptionReplay()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Active, false)) return;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(PreviousScene, ""));
            SessionState.EraseBool(Active);
            SessionState.EraseString(PreviousScene);
            bool passed = SessionState.GetBool(Passed, false);
            SessionState.EraseBool(Passed);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        };
    }

    [MenuItem("Tools/Chapter 3/Replay the reception endings")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var chapter = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/第三章.unity");
        if (!chapter) throw new InvalidOperationException("找不到第三章場景");
        SessionState.SetString(PreviousScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetBool(Active, true);
        SessionState.SetBool(Passed, false);
        EditorSceneManager.playModeStartScene = chapter;
        Debug.Log("[Chapter3Reception] 開始載入第三章");
        EditorApplication.isPlaying = true;
    }

    internal static void Finish(bool passed)
    {
        SessionState.SetBool(Passed, passed);
        EditorApplication.isPlaying = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Attach()
    {
        if (SessionState.GetBool(Active, false))
            new GameObject("第三章接應回放").AddComponent<Chapter3ReceptionProbe>();
    }
}

public sealed class Chapter3ReceptionProbe : MonoBehaviour
{
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    Chapter3Flow flow;
    Chapter3Rescue rescue;
    Chapter3Player Player => flow.player;
    float previousSpeed;
    bool previousBackground;

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        previousSpeed = Time.timeScale;
        previousBackground = Application.runInBackground;
        Application.runInBackground = true;
    }

    IEnumerator Start()
    {
        var steps = new Stack<IEnumerator>();
        steps.Push(CheckBoth());
        while (steps.Count > 0)
        {
            var step = steps.Peek();
            try
            {
                if (!step.MoveNext()) { steps.Pop(); continue; }
            }
            catch (Exception error)
            {
                Debug.LogError("[Chapter3Reception] " + error);
                StopReplay(false);
                yield break;
            }
            if (step.Current is IEnumerator nested) steps.Push(nested);
            else yield return step.Current;
        }
        Debug.Log("[Chapter3Reception] PASS");
        StopReplay(true);
    }

    void StopReplay(bool passed)
    {
        Time.timeScale = previousSpeed;
        Application.runInBackground = previousBackground;
        Chapter3ReceptionReplay.Finish(passed);
    }

    IEnumerator CheckBoth()
    {
        var args = Environment.GetCommandLineArgs();
        int branchIndex = Array.IndexOf(args, "-chapter3Branch");
        if (branchIndex >= 0)
        {
            if (branchIndex + 1 >= args.Length || !Enum.TryParse(args[branchIndex + 1], true, out Chapter3Rescue.Decision choice)
                || (choice != Chapter3Rescue.Decision.Rescue && choice != Chapter3Rescue.Decision.Leave))
                throw new ArgumentException("Specify Rescue or Leave after -chapter3Branch.");
            yield return CheckEnding(choice);
            yield break;
        }
        yield return CheckEnding(Chapter3Rescue.Decision.Rescue);
        yield return Resources.UnloadUnusedAssets();
        SceneManager.LoadScene("第三章");
        yield return null;
        yield return CheckEnding(Chapter3Rescue.Decision.Leave);
    }

    IEnumerator CheckEnding(Chapter3Rescue.Decision choice)
    {
        yield return null;
        flow = FindFirstObjectByType<Chapter3Flow>();
        Require(flow, "第三章場景");
        Debug.Log("[Chapter3Reception] 分支 " + choice);
        var yard = Array.Find(flow.stationRegion.GetComponentsInChildren<MeshFilter>(true), m => m.name == "駐在所連續路面");
        Require(yard && yard.sharedMesh.GetIndexCount(0) > 0 && yard.GetComponent<Renderer>().sharedMaterials[0] == flow.mountainTrail
            && flow.mountainTrail && flow.mountainTrail.GetTexture("_BaseMap") && flow.mountainTrail.GetTexture("_Layout"),
            "駐在所開場院地有碎石材質");
        yield return WaitFor(() => flow.station.bawan.speaking && flow.ui.subtitle.text.Contains("到馬赫坡駐在所"), 30f, "巴萬開場介紹");
        Time.timeScale = 1f;
        flow.Carry(Chapter3Weapons.Weapon.Rifle);
        flow.EnterSchool();
        for (int frame = 0; frame < 5; frame++) yield return null;
        var school = flow.school;
        var battle = school.Battle;
        school.StopAllCoroutines();
        battle.StopAllCoroutines();
        // Restore just the mission and injury checkpoint. All walking, handoffs,
        // dialogue and the transition to chapter selection run through the game.
        typeof(Chapter3SchoolBattle).GetProperty(nameof(battle.CurrentStage)).SetValue(battle, Chapter3SchoolBattle.Stage.Choice);
        Require(battle.Choose(Chapter3SchoolBattle.Mission.Bawan), "選擇巴萬");
        battle.StopAllCoroutines();
        typeof(Chapter3SchoolBattle).GetMethod("ResetMission", Members).Invoke(battle, new object[] { false });
        battle.StopAllCoroutines();
        typeof(Chapter3SchoolBattle).GetProperty(nameof(battle.CurrentStage)).SetValue(battle, Chapter3SchoolBattle.Stage.Complete);
        rescue = battle.Rescue ? battle.Rescue : school.gameObject.AddComponent<Chapter3Rescue>();
        typeof(Chapter3SchoolBattle).GetProperty(nameof(battle.Rescue)).SetValue(battle, rescue);
        rescue.Begin(school, battle);
        rescue.Ending.PersistResult = false;
        Vector3 injury = rescue.InjuryPosition;
        school.tado.transform.position = injury + Vector3.right * 2f;
        school.pihu.transform.position = injury;
        Player.Warp(injury + Vector3.back * 1.35f, injury);
        // Exercise both a companion crossing the sightline and Bawan's ordinary place in the forest formation.
        school.bawan.transform.position = choice == Chapter3Rescue.Decision.Rescue
            ? Vector3.Lerp(Player.InteractionPosition, rescue.AmbushFiringPosition, .48f)
            : injury + Vector3.left * 1.15f;
        var injurySequence = (IEnumerator)typeof(Chapter3Rescue).GetMethod("Injury", Members).Invoke(rescue, null);
        rescue.StartCoroutine(injurySequence);
        yield return CheckAmbushPerformance();
        var choiceButton = choice == Chapter3Rescue.Decision.Rescue ? rescue.ChoiceRescue : rescue.ChoiceLeave;
        Require(choiceButton.isActiveAndEnabled && choiceButton.IsInteractable(), "救援選項可以操作");
        choiceButton.onClick.Invoke();
        Require(rescue.Selected == choice && rescue.CombatActive, "選擇 " + choice);
        var guard = rescue.AmbushGuard;
        var torso = Array.Find(guard.GetComponentsInChildren<Chapter3EnemyHitZone>(),
            zone => zone.Region == Chapter3EnemyHitZone.BodyRegion.Body && zone.GetComponent<BoxCollider>());
        Require(torso, "警察身體命中區");
        Vector3 eyePosition = Player.view.transform.position;
        Vector3 sight = torso.Centre - eyePosition;
        Physics.SyncTransforms();
        Require(flow.combat.Trace(eyePosition, sight.normalized, sight.magnitude + .3f, out var hit)
            && hit.collider.GetComponentInParent<Chapter3Enemy>() == guard, "巴萬已讓開玩家和警察之間的位置");
        if (Player.IsVR) guard.HitByRifle(hit.collider.GetComponent<Chapter3EnemyHitZone>(), eyePosition);
        else
        {
            Player.FocusOn(torso.Centre);
            Require(flow.combat.weapons.Attack(), "玩家使用步槍");
        }
        Require(guard.Defeated, "林路警察倒下");
        var body = guard.GetComponentInChildren<ChapterNpcBody>();
        Require(body && body.GetComponent<CapsuleCollider>().enabled, "倒地後保留實體身體碰撞");
        yield return null;
        if (choice == Chapter3Rescue.Decision.Rescue)
        {
            Require(rescue.WorkLift(true, 2f), "背起比胡");
            yield return WaitFor(() => rescue.Supporting && !rescue.CarryTransition, 8f, "背起完成");
            yield return null;
            var rider = school.pihu;
            var eye = Player.view.transform.position;
            float behind = Vector3.Dot(Player.InteractionPosition - rider.transform.position, rescue.CarryFacing);
            Require(behind > .4f && behind < .6f && rider.Rig.LeftHand.position.y < eye.y - .10f
                && rider.Rig.RightHand.position.y < eye.y - .10f, "比胡靠在背後，雙手低於眼睛");
            var support = rescue.GetComponent<Chapter3CarryHands>();
            if (Player.IsVR)
            {
                Require(Player.TryGetHandPose(XRNode.LeftHand, out _) && Player.TryGetHandPose(XRNode.RightHand, out _), "雙手追蹤有效");
                var leftGrip = support ? support.transform.Find("背負比胡的雙手/左手托腿") : null;
                var rightGrip = support ? support.transform.Find("背負比胡的雙手/右手托腿") : null;
                Require(leftGrip && leftGrip.gameObject.activeInHierarchy && rightGrip && rightGrip.gameObject.activeInHierarchy,
                    "左右托腿手掌已顯示");
            }
            Require(rescue.PutDown(), "中途放下");
            yield return WaitFor(() => rescue.CurrentStage == Chapter3Rescue.Stage.AwaitingLift, 8f, "放下完成");
            yield return null;
            var grips = support ? support.transform.Find("背負比胡的雙手") : null;
            Require(!grips || !grips.gameObject.activeInHierarchy, "放下後托腿手掌已收起");
            Require(rescue.WorkLift(true, 2f), "再次背起");
            yield return WaitFor(() => !rescue.CarryTransition, 8f, "再次背起完成");
        }
        foreach (var corner in new[]{new Vector3(-3,0,94), new Vector3(0,0,98), new Vector3(8,0,103), rescue.ReceptionPosition})
        {
            float deadline = Time.realtimeSinceStartup + 24f;
            while (rescue.CombatActive)
            {
                Vector3 travel = Vector3.ProjectOnPlane(corner - Player.transform.position, Vector3.up);
                if (travel.magnitude < .55f) break;
                if (Time.realtimeSinceStartup > deadline) throw new Exception("走不到接應路標 " + corner + "，玩家 " + Player.transform.position);
                Player.Move(Vector3.ClampMagnitude(travel, Player.speed * Time.deltaTime) - Vector3.up * .06f);
                yield return null;
            }
        }
        yield return WaitFor(() => rescue.CurrentStage == Chapter3Rescue.Stage.Handoff, 20f, "接應");
        yield return WaitFor(() => rescue.Ending.Result != null, 90f, "接應對話結束");
        Require(rescue.Delivered == (choice == Chapter3Rescue.Decision.Rescue), "比胡結局 " + choice);
        var ending = rescue.Ending;
        Require(ending.Mona && ending.Mona.transform.position.z > 111f, "莫那在接應棚後等候");
        yield return WaitFor(() => ending.Mona.transform.position.x > 18f && ending.Mona.transform.position.z < 110f, 150f, "莫那已走出棚側");
        yield return WaitFor(() => ending.CurrentStage == Chapter3Ending.Stage.RollCall && flow.ui.speaker.text == ending.Mona.DisplayName
            && flow.ui.subtitle.text.Contains("各有幾個"), 45f, "莫那出棚點名");
        Require(ending.Mona.transform.position.z < 106f, "莫那走到隊伍前 " + ending.Mona.transform.position);
        if (choice == Chapter3Rescue.Decision.Leave)
            Require(ending.DeathConfirmed && ending.LossReported, "達多已返回林路確認並回報");
        foreach (string report in new[] { ending.LeftReport, ending.CentralReport, ending.RightReport })
            yield return WaitFor(() => flow.ui.subtitle.text == report, 60f, report);
        yield return WaitFor(() => ending.RollCallCompleted, 70f, "完成點名 " + choice);
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "選擇章節ˊ", 40f, "結束後返回選章");
    }

    IEnumerator CheckAmbushPerformance()
    {
        var guard = rescue.AmbushGuard;
        var bawan = flow.school.bawan.Rig;
        float reach = 0f, palmGap = float.PositiveInfinity;
        bool sawReport = false, sawLowering = false;
        yield return WaitFor(() =>
        {
            if (guard.Shots == 1 && guard.StagedAimTarget == flow.school.pihu)
            {
                sawReport |= guard.StagedAimWeight > .98f;
                sawLowering |= guard.StagedAimWeight > .05f && guard.StagedAimWeight < .95f;
            }
            if (bawan.pushTarget && bawan.pushWeight > .8f)
            {
                reach = Mathf.Max(reach, bawan.pushWeight);
                palmGap = Mathf.Min(palmGap, Vector3.Distance(bawan.PropPalmPosition(false), guard.actor.Rig.ShoveChest));
            }
            return rescue.CurrentStage == Chapter3Rescue.Stage.Choice;
        }, 75f, "比胡受傷、救援選項出現");
        float step = Vector3.ProjectOnPlane(guard.transform.position - rescue.AmbushFiringPosition, Vector3.up).magnitude;
        Require(rescue.AmbushShotFired && guard.Shots == 1 && sawReport && sawLowering, "林路劇情只響一槍，隨後放低槍口");
        Require(reach > .9f && palmGap < .20f && step > .14f,
            $"巴萬徒手上前、警察退步（伸手 {reach:F2}，手掌間距 {palmGap:F2}，退步 {step:F2} 公尺）");
        Require(!bawan.pushTarget && bawan.pushWeight == 0f && !guard.Defeated, "收手後接回救援選擇");
    }

    IEnumerator WaitFor(Func<bool> ready, float seconds, string label)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (!ready())
        {
            if (Time.realtimeSinceStartup > deadline)
                throw new Exception(label + " 超時。字幕「" + flow.ui.subtitle.text + "」，玩家 " + Player.InteractionPosition
                    + (rescue ? "，接應 " + rescue.CurrentStage + "，達多 " + flow.school.tado.transform.position : "")
                    + (rescue && rescue.Ending ? "，結局 " + rescue.Ending.CurrentStage : "")
                    + (rescue && rescue.Ending && rescue.Ending.Mona ? "，莫那 " + rescue.Ending.Mona.transform.position : ""));
            yield return null;
        }
        Debug.Log("[Chapter3Reception] " + label);
    }

    static void Require(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Debug.Log("[Chapter3Reception] " + label);
    }
}
