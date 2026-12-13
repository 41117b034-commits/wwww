using UnityEngine;

public sealed partial class Chapter4RearGuard
{
    // Distances along the outdoor retreat route. Each junction belongs to one fresh performer.
    static readonly float[] Junctions = { 20f, 40f, 59f, 96f, 117f, 137f };
    static readonly float[] JunctionShifts = { 0f, 2f, -2f, 4f, -4f };
    readonly Vector3[][] sidePaths = new Vector3[Junctions.Length][];
    readonly float[] joinDistances = new float[Junctions.Length];
    readonly float[] joinOffsets = new float[Junctions.Length];
    int usedSidePaths;
    float gapTime, nextSideEntry;

    internal Vector3[] SidePath(int id) => id >= 0 && id < sidePaths.Length ? sidePaths[id] : null;

    void BuildSidePaths()
    {
        Physics.SyncTransforms();
        var flow = Chapter.evacuation;
        for (int id = 0; id < Junctions.Length; id++)
        {
            if (Junctions[id] >= flow.ApproachLength - 24f) break;
            // Use the terrain and solid scenery to seat a walkable spur on either verge.
            for (int attempt = 0; attempt < JunctionShifts.Length * 2 && sidePaths[id] == null; attempt++)
            {
                float side = (id + attempt) % 2 == 0 ? -1f : 1f;
                float join = Junctions[id] + JunctionShifts[attempt / 2];
                var points = new[] { At(join - 6f, side * 9f), At(join - 4.6f, side * 6.3f),
                    At(join - 2.4f, side * 3.8f), At(join, side * 1.2f) };
                if (!WalkableSpur(points)) continue;
                sidePaths[id] = points; joinDistances[id] = join; joinOffsets[id] = side * 1.2f;
                flow.Action.Trail(points, "後方林間支路 " + (id + 1), .95f);
            }
        }
    }

    bool WalkableSpur(Vector3[] points)
    {
        var terrain = Chapter.evacuation.terrain;
        var walker = enemies[0];
        for (int i = 0; i < points.Length; i++)
        {
            if (!terrain.Raycast(new Ray(points[i] + Vector3.up * 40f, Vector3.down), out var hit, 80f) || hit.normal.y < .68f)
                return false;
            points[i] = hit.point + Vector3.up * .02f;
            if (!walker.Fits(points[i]) || (i > 0 && !walker.ClearStep(points[i - 1], points[i]))) return false;
        }
        return true;
    }

    internal bool BehindPlayer(Vector3 point, float margin)
    {
        var flow = Chapter.evacuation;
        Vector3 player = Chapter.player.IsVR ? Chapter.player.view.transform.position : Chapter.player.transform.position;
        float progress = flow.PlayerProgress;
        if (Chapter.player.IsVR) progress = Mathf.Min(progress, flow.ProjectProgress(player, 0f, flow.RouteLength));
        if (flow.ProjectProgress(point, 0f, flow.RouteLength) > progress - margin) return false;
        // Road direction is independent of where the player is looking, including when looking back in VR.
        var forward = Vector3.ProjectOnPlane(flow.PointOnRoute(progress + 1f) - flow.PointOnRoute(progress - 1f), Vector3.up).normalized;
        return Vector3.Dot(point - player, forward) < -1f;
    }

    void TickSidePaths(float dt)
    {
        var flow = Chapter.evacuation;
        if (Assisting || flow.PlayerProgress < 28f || flow.PlayerProgress > flow.ApproachLength - 8f || Clock < nextSideEntry)
        {
            gapTime = 0f;
            return;
        }
        float front = float.NegativeInfinity;
        foreach (var officer in enemies)
        {
            if (officer.EnteringFromSide) { gapTime = 0f; return; }
            if (officer.Engaged && !officer.Down) front = Mathf.Max(front, officer.RouteProgress);
        }
        if (float.IsNegativeInfinity(front) || flow.PlayerProgress - front < 24f || NearestDistance < 20f)
        {
            gapTime = 0f;
            return;
        }
        gapTime += dt;
        if (gapTime < 2f) return;
        // Prefer the most recently passed junction. Never place an actor on the main trail.
        for (int id = sidePaths.Length - 1; id >= 0; id--)
        {
            var path = sidePaths[id];
            if (path == null || (usedSidePaths & (1 << id)) != 0 ||
                joinDistances[id] > flow.RearProgress - 2f || flow.PlayerProgress - joinDistances[id] > 39f) continue;
            bool passed = true;
            foreach (var point in path) if (!BehindPlayer(point, 9f)) { passed = false; break; }
            if (!passed) continue;
            float start = flow.ProjectProgress(path[0], 0f, flow.RouteLength);
            var officer = CreatePursuer(2, path[0], start);
            officer.StartSidePath(id, path, joinOffsets[id]);
            usedSidePaths |= 1 << id;
            gapTime = 0f; nextSideEntry = Clock + 16f;
            return;
        }
        gapTime = 1.4f;
    }
}
