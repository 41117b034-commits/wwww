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
        readonly List<Bounds> props = new List<Bounds>();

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
            if (owner.cupStandModel)
                props.Add(new Bounds(owner.cupRestPoint, new Vector3(.32f, .5f, .32f) * height));
        }

        public bool CanStand(Vector3 spot)
        {
            if (owner.GetFlatDistance(spot, fire) < height * .76f) return false;
            foreach (Bounds bounds in props)
            {
                Vector3 level = new Vector3(spot.x, bounds.center.y, spot.z);
                if (bounds.SqrDistance(level) < height * height * .021f) return false;
            }
            float floor;
            Vector3 local = terrain ? spot - terrain.transform.position : Vector3.zero;
            if (terrain && local.x >= 0f && local.z >= 0f
                && local.x <= terrain.terrainData.size.x && local.z <= terrain.terrainData.size.z)
                floor = terrain.SampleHeight(spot) + terrain.transform.position.y;
            else if (!owner.TryGetIncidentSurfaceY(spot, out floor)) return false;
            Vector3 low = new Vector3(spot.x, floor + .24f * height, spot.z);
            int count = Physics.OverlapCapsuleNonAlloc(low, low + Vector3.up * .51f * height,
                height * .15f, hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i];
                if (hit is TerrainCollider || hit is CharacterController || hit.GetComponentInParent<Animator>()
                    || hit.bounds.max.y < floor + height * .12f
                    || (owner.playerRoot && hit.transform.IsChildOf(owner.playerRoot))) continue;
                return false;
            }
            return count < hits.Length;
        }

        public bool OpenLane(Vector3 start, Vector3 end)
        {
            for (int i = 0; i <= 6; i++)
                if (!CanStand(Vector3.Lerp(start, end, i / 6f))) return false;
            return true;
        }
    }
}
