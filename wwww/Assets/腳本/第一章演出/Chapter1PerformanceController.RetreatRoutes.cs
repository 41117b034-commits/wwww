using System.Collections.Generic;
using UnityEngine;

public partial class Chapter1PerformanceController
{
    // Check the entire width of each short backstep against the actual sets.
    private sealed class WeddingRetreatRoutes
    {
        readonly Chapter1PerformanceController owner;
        readonly Vector3 fire;
        readonly float height;
        readonly Terrain terrain;
        readonly Collider[] hits = new Collider[32];
        readonly RaycastHit[] sweepHits = new RaycastHit[32];
        readonly List<Bounds> props = new List<Bounds>();
        readonly List<Bounds> furnitureClearance = new List<Bounds>();

        public WeddingRetreatRoutes(Chapter1PerformanceController owner, Vector3 fire, float height)
        {
            this.owner = owner;
            this.fire = fire;
            this.height = height;
            terrain = FindTerrainSurface(fire, out _);
            if (owner.incidentGroundWineProps != null)
                foreach (Transform prop in owner.incidentGroundWineProps)
                    if (prop && prop.TryGetComponent(out Renderer renderer)) props.Add(renderer.bounds);
            // Both tables are decorative meshes, so the physics query alone
            // cannot keep a guest from standing inside them.
            if (owner.feastBowl && owner.feastBowl.parent)
                foreach (Renderer part in owner.feastBowl.parent.GetComponentsInChildren<Renderer>())
                    props.Add(part.bounds);
            if (owner.openWeddingWineJars != null)
                foreach (var jar in owner.openWeddingWineJars)
                    if (jar && TryGetVisibleBounds(jar.transform, out var bounds)) props.Add(bounds);
            Transform stand = owner.cupStandModel ? owner.FindTransformByName("WeddingCupTable") : null;
            if (stand && TryGetVisibleBounds(stand, out var tableBounds)) props.Add(tableBounds);
            foreach (var prop in props)
            {
                var box = prop;
                box.Expand(new Vector3(.33f, 0f, .33f) * height);
                if (!furnitureClearance.Contains(box)) furnitureClearance.Add(box);
            }
        }

        public bool CanStand(Vector3 spot)
        {
            if (owner.GetFlatDistance(spot, fire) < height * .76f) return false;
            foreach (Bounds bounds in props)
            {
                Vector3 level = new Vector3(spot.x, bounds.center.y, spot.z);
                if (bounds.SqrDistance(level) < height * height * .021f) return false;
            }
            if (!FloorAt(spot, out float floor)) return false;
            Vector3 low = new Vector3(spot.x, floor + .24f * height, spot.z);
            int count = Physics.OverlapCapsuleNonAlloc(low, low + Vector3.up * .51f * height,
                height * .15f, hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (BlocksBody(hits[i], floor)) return false;
            }
            return count < hits.Length;
        }

        bool FloorAt(Vector3 spot, out float floor)
        {
            Vector3 local = terrain ? spot - terrain.transform.position : Vector3.zero;
            if (terrain && local.x >= 0f && local.z >= 0f &&
                local.x <= terrain.terrainData.size.x && local.z <= terrain.terrainData.size.z)
            {
                floor = terrain.SampleHeight(spot) + terrain.transform.position.y;
                return true;
            }
            return owner.TryGetIncidentSurfaceY(spot, out floor);
        }

        bool BlocksBody(Collider hit, float floor) =>
            !(hit is TerrainCollider) && !(hit is CharacterController) && !hit.GetComponentInParent<Animator>()
            && hit.bounds.max.y >= floor + height * .12f && !(owner.playerRoot && hit.transform.IsChildOf(owner.playerRoot));

        public Vector3 ClearStart(Vector3 spot, Vector3 companion = default)
        {
            if (ClearAt(spot, companion)) return spot;
            Vector3 radial = Vector3.ProjectOnPlane(spot - fire, Vector3.up).normalized;
            if (radial == Vector3.zero) radial = Vector3.forward;
            for (int ring = 1; ring <= 10; ring++)
            for (int i = 0; i < 16; i++)
            {
                float turn = ((i + 1) / 2) * (i % 2 == 0 ? 22.5f : -22.5f);
                Vector3 candidate = spot + Quaternion.AngleAxis(turn, Vector3.up) * radial * (height * .10f * ring);
                if (ClearAt(candidate, companion)) return candidate;
            }
            return spot;
        }

        bool ClearAt(Vector3 spot, Vector3 companion)
        {
            return CanWalkAt(spot) && (companion == Vector3.zero ||
                (CanWalkAt(spot + companion) && CanWalkAt(spot - companion)));
        }

        bool CanWalkAt(Vector3 spot)
        {
            foreach (var box in furnitureClearance)
                if (box.Contains(new Vector3(spot.x, box.center.y, spot.z))) return false;
            return CanStand(spot);
        }

        public List<Vector3> Follow(List<Vector3> marks, Vector3 companion = default)
        {
            var path = new List<Vector3> { marks[0] };
            for (int i = 1; i < marks.Count; i++)
            {
                Vector3 start = path[path.Count - 1], end = ClearStart(marks[i], companion);
                end.y = start.y;
                if (OpenLane(start, end, companion)) path.Add(end);
                else Detour(path, start, end, companion);
            }
            if (path.Count == 1) path.Add(path[0]);
            return path;
        }

        void Detour(List<Vector3> path, Vector3 start, Vector3 end, Vector3 companion)
        {
            // Only blocked legs need a search. The authored marks keep entrances,
            // retreat positions and the sides of the procession in their original order.
            float cell = height * .24f;
            const int margin = 10;
            int dx = Mathf.RoundToInt((end.x - start.x) / cell);
            int dz = Mathf.RoundToInt((end.z - start.z) / cell);
            int width = Mathf.Abs(dx) + margin * 2 + 1, depth = Mathf.Abs(dz) + margin * 2 + 1;
            int ox = margin - Mathf.Min(0, dx), oz = margin - Mathf.Min(0, dz);
            int first = oz * width + ox, count = width * depth;
            Vector3 Point(int n) => start + new Vector3(n % width - ox, 0f, n / width - oz) * cell;
            var clearance = new byte[count];
            bool Free(int n)
            {
                if (clearance[n] == 0) clearance[n] = (byte)(ClearAt(Point(n), companion) ? 1 : 2);
                return clearance[n] == 1;
            }
            var queue = new SortedSet<(float score, int id)>();
            var parent = new int[count];
            var cost = new float[count];
            var done = new bool[count];
            for (int i = 0; i < count; i++) cost[i] = float.PositiveInfinity;
            cost[first] = 0f;
            int nearest = first;
            float remaining = Vector3.Distance(start, end);
            bool reached = false, clearStart = ClearAt(start, companion);
            queue.Add((remaining, first));
            while (queue.Count > 0)
            {
                var next = queue.Min;
                queue.Remove(next);
                int n = next.id;
                if (done[n]) continue;
                done[n] = true;
                float distance = Vector3.Distance(Point(n), end);
                if (distance < remaining) { nearest = n; remaining = distance; }
                if (distance < cell * 1.5f && OpenLane(Point(n), end, companion))
                { nearest = n; reached = true; break; }
                for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                {
                    int col = n % width + x, row = n / width + z;
                    if ((x == 0 && z == 0) || col < 0 || col >= width || row < 0 || row >= depth) continue;
                    int to = row * width + col;
                    if (done[to] || !Free(to)) continue;
                    bool diagonal = x != 0 && z != 0;
                    if (diagonal && (!Free(n + x) || !Free(n + z * width))) continue;
                    float score = cost[n] + cell * (diagonal ? 1.414214f : 1f);
                    if (score >= cost[to]) continue;
                    if ((n != first || clearStart) && !OpenLane(Point(n), Point(to), companion)) continue;
                    cost[to] = score;
                    parent[to] = n;
                    queue.Add((score + Vector3.Distance(Point(to), end), to));
                }
            }
            var steps = new List<Vector3>();
            if (reached) steps.Add(end);
            for (int n = nearest; n != first; n = parent[n]) steps.Add(Point(n));
            for (int i = steps.Count - 1; i >= 0; i--)
            {
                while (i > 0 && OpenLane(path[path.Count - 1], steps[i - 1], companion)) i--;
                path.Add(steps[i]);
            }
        }

        public bool OpenLane(Vector3 start, Vector3 end, Vector3 companion = default)
        {
            return CanTraverse(start, end) && (companion == Vector3.zero ||
                (CanTraverse(start + companion, end + companion) && CanTraverse(start - companion, end - companion)));
        }

        bool CanTraverse(Vector3 start, Vector3 end)
        {
            if (!CanWalkAt(start) || !CanWalkAt(end)) return false;
            Vector3 flat = Vector3.ProjectOnPlane(end - start, Vector3.up);
            float length = flat.magnitude;
            if (length < .001f) return true;
            Vector3 forward = flat / length;
            // Test along the entire segment. A diagonally approached jar can sit
            // between two otherwise clear samples. Leave a little shoulder clearance.
            float clearance = height * .165f;
            foreach (var box in furnitureClearance)
            {
                var from = new Vector3(start.x, box.center.y, start.z);
                if (box.IntersectRay(new Ray(from, forward), out float contact) && contact <= length) return false;
            }
            float along = Mathf.Clamp(Vector3.Dot(fire - start, forward), 0f, length);
            if (owner.GetFlatDistance(start + forward * along, fire) < height * .76f) return false;

            // Sweep the actor's full width, following the floor over changes of slope.
            if (!FloorAt(start, out float previousFloor)) return false;
            Vector3 prev = new Vector3(start.x, previousFloor + .24f * height, start.z);
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / (height * .5f)));
            var up = Vector3.up * (.51f * height);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 point = Vector3.Lerp(start, end, i / (float)steps);
                if (!FloorAt(point, out float floor)) return false;
                point.y = floor + .24f * height;
                Vector3 step = point - prev;
                int count = Physics.CapsuleCastNonAlloc(prev, prev + up, clearance, step.normalized, sweepHits,
                    step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (count == sweepHits.Length) return false;
                for (int j = 0; j < count; j++)
                    if (BlocksBody(sweepHits[j].collider, Mathf.Min(previousFloor, floor))) return false;
                prev = point;
                previousFloor = floor;
            }
            return true;
        }
    }
}
