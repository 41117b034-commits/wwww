using System;
using System.Collections.Generic;
using UnityEngine;

public partial class Chapter1PerformanceController
{
    [Serializable]
    private struct SceneryDetailPair
    {
        public Mesh distant;
        public Mesh near;
    }

    private struct WeddingSceneryPart
    {
        public MeshFilter filter;
        public Renderer renderer;
        public SceneryDetailPair meshes;
    }

    [SerializeField] private SceneryDetailPair[] sceneryDetail;
    private readonly List<WeddingSceneryPart> sceneryParts = new List<WeddingSceneryPart>();
    private float nextSceneryCheck;

    private void PrepareSceneryDetail()
    {
        if (sceneryDetail == null || sceneryDetail.Length == 0) return;
        var pairs = new Dictionary<Mesh, SceneryDetailPair>();
        foreach (var pair in sceneryDetail)
            if (pair.distant && pair.near) pairs[pair.distant] = pair;

        foreach (var root in gameObject.scene.GetRootGameObjects())
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh && pairs.TryGetValue(filter.sharedMesh, out var pair)
                && filter.TryGetComponent<MeshRenderer>(out var renderer))
                sceneryParts.Add(new WeddingSceneryPart { filter = filter, renderer = renderer, meshes = pair });
        }
        UpdateSceneryDetail();
    }

    private void UpdateSceneryDetail()
    {
        if (sceneryParts.Count == 0 || !chapterViewCamera || Time.unscaledTime < nextSceneryCheck) return;
        nextSceneryCheck = Time.unscaledTime + .12f;
        Vector3 eye = chapterViewCamera.transform.position;
        float projection = .5f / Mathf.Tan(chapterViewCamera.fieldOfView * .5f * Mathf.Deg2Rad);
        foreach (var part in sceneryParts)
        {
            if (!part.filter || !part.renderer || !part.renderer.gameObject.activeInHierarchy) continue;
            Mesh current = part.filter.sharedMesh;
            if (current != part.meshes.distant && current != part.meshes.near) continue;
            Bounds bounds = part.renderer.bounds;
            Vector3 size = bounds.size;
            float width = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * projection;
            // Use projected size so a large house keeps its woven wall detail further
            // away than a jar. Separate thresholds prevent flicker near the boundary.
            float threshold = current == part.meshes.near ? .135f : .165f;
            bool close = width * width > (bounds.center - eye).sqrMagnitude * threshold * threshold;
            Mesh wanted = close ? part.meshes.near : part.meshes.distant;
            if (current != wanted) part.filter.sharedMesh = wanted;
        }
    }
}
