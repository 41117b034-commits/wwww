using System;
using UnityEngine;

// Root-ring vertices are stored in model space so the non-readable forest imports
// can stay on the GPU. Instances retain their individual rotation and scale.
public sealed class Chapter3TreeRoots : ScriptableObject
{
    [Serializable] public struct Entry { public Mesh mesh; public Vector3[] vertices; }
    public Entry[] entries;
    public Vector3[] ForMesh(Mesh mesh)
    {
        foreach(var entry in entries)if(entry.mesh==mesh)return entry.vertices;
        return null;
    }
}
