using UnityEngine;
using System.Collections.Generic;

public class JellyMeshSafe : MonoBehaviour
{
    [Header("Jiggle Settings")]
    public float intensity = 0.6f;
    public float mass = 0.6f;
    public float stiffness = 0.6f;
    public float damping = 0.75f;

    private class JellyTarget
    {
        public Mesh originalMesh;
        public Mesh meshClone;
        public MeshFilter filter;
        public MeshRenderer renderer;
        public JellyVertex[] vertices;
        public Vector3[] vertexArray;
    }

    private List<JellyTarget> allTargets = new();

    void Start()
    {
        foreach (var filter in GetComponentsInChildren<MeshFilter>())
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null) continue;

            Mesh mesh = filter.sharedMesh;
            if (mesh == null) continue;

            if (!mesh.isReadable)
            {
                Debug.LogWarning($"[JellyMeshSafe] Mesh '{mesh.name}' không bật Read/Write, bỏ qua jiggle trên {filter.name}");
                continue;
            }

            var clone = Instantiate(mesh);
            filter.sharedMesh = clone;

            var verts = clone.vertices;
            var jv = new JellyVertex[verts.Length];
            for (int i = 0; i < verts.Length; ++i)
                jv[i] = new JellyVertex(i, filter.transform.TransformPoint(verts[i]));

            allTargets.Add(new JellyTarget
            {
                originalMesh = mesh,
                meshClone = clone,
                filter = filter,
                renderer = renderer,
                vertices = jv,
                vertexArray = verts
            });
        }

        if (allTargets.Count == 0)
            Debug.LogWarning($"[JellyMeshSafe] Không tìm thấy Mesh nào có thể jiggle trong {name}");
    }

    void FixedUpdate()
    {
        foreach (var t in allTargets)
        {
            if (t.meshClone == null || t.originalMesh == null) continue;

            var origVerts = t.originalMesh.vertices;
            for (int i = 0; i < t.vertices.Length; ++i)
            {
                Vector3 target = t.filter.transform.TransformPoint(origVerts[t.vertices[i].ID]);
                float localIntensity = (1 - (t.renderer.bounds.max.y - target.y) / t.renderer.bounds.size.y) * intensity * 0.3f;
                t.vertices[i].Shake(target, mass, stiffness, damping);
                target = t.filter.transform.InverseTransformPoint(t.vertices[i].Position);
                t.vertexArray[t.vertices[i].ID] = Vector3.Lerp(t.vertexArray[t.vertices[i].ID], target, localIntensity);
            }
            t.meshClone.vertices = t.vertexArray;
            t.meshClone.RecalculateNormals();
        }
    }

    private class JellyVertex
    {
        public int ID;
        public Vector3 Position;
        public Vector3 velocity, Force;

        public JellyVertex(int id, Vector3 pos)
        {
            ID = id; Position = pos;
        }

        public void Shake(Vector3 target, float m, float s, float d)
        {
            Force = (target - Position) * s;
            velocity = (velocity + Force / m) * d;
            Position += velocity;

            if ((velocity + Force / m).magnitude < 0.001f)
                Position = target;
        }
    }
}
