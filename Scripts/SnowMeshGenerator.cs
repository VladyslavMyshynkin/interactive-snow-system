using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class SnowMeshGenerator : MonoBehaviour
{
    [Header("References")]
    public Terrain terrain;
    public Transform player;
    public Material snowMaterial;

    [Header("Chunks")]
    public float chunkSize = 25f;

    [Header("LOD")]
    public int nearSegments = 100;
    public int middleSegments = 40;
    public int farSegments = 15;

    public float nearDistance = 75f;
    public float middleDistance = 175f;

    public float lodCheckInterval = 0.5f;

    [Header("Terrain Size (Automatic)")]
    public float width;
    public float length;

    private int chunksX;
    private int chunksZ;

    private float lodTimer = 0f;

    private Vector3 lastLODPlayerPosition;
    private bool hasLastLODPlayerPosition = false;

    // Look up chunks by their terrain grid coordinates.
    private readonly Dictionary<Vector2Int, SnowChunk> chunks = new Dictionary<Vector2Int, SnowChunk>();

    public bool IsReady { get; private set; }

    public int ChunksX => chunksX;
    public int ChunksZ => chunksZ;

    private class SnowChunk
    {
        public GameObject gameObject;
        public MeshFilter meshFilter;
        public MeshRenderer meshRenderer;

        public int chunkX;
        public int chunkZ;

        public float startX;
        public float startZ;

        public float actualWidth;
        public float actualLength;

        public int currentSegments = -1;

        public Dictionary<int, Mesh> cachedMeshes = new Dictionary<int, Mesh>();
    }

    void Start()
    {
        if (terrain == null)
        {
            Debug.LogError("SnowMeshGenerator: Terrain is not assigned.");

            enabled = false;
            return;
        }

        if (snowMaterial == null)
        {
            Debug.LogError("SnowMeshGenerator: Snow material is not assigned.");

            enabled = false;
            return;
        }

        TerrainData terrainData = terrain.terrainData;

        width = terrainData.size.x;

        length = terrainData.size.z;

        GenerateChunks();

        UpdateAllLODs(true);

        if (player != null)
        {
            lastLODPlayerPosition = player.position;

            hasLastLODPlayerPosition = true;
        }

        IsReady = true;

        Debug.Log("SnowMeshGenerator: Created chunks: " + chunksX + " x " + chunksZ + " = " + chunks.Count);
    }

    void Update()
    {
        if (!IsReady)
            return;

        if (player == null)
            return;

        lodTimer += Time.deltaTime;

        if (lodTimer < lodCheckInterval)
            return;

        lodTimer = 0f;

        if (hasLastLODPlayerPosition)
        {
            float dx = player.position.x - lastLODPlayerPosition.x;

            float dz = player.position.z - lastLODPlayerPosition.z;

            float sqrMovement = dx * dx + dz * dz;

            if (sqrMovement < 0.000001f)
                return;
        }

        lastLODPlayerPosition = player.position;

        hasLastLODPlayerPosition = true;

        UpdateAllLODs(false);
    }

    // Divide the terrain into chunks, including partial chunks at its edges.
    void GenerateChunks()
    {
        chunks.Clear();

        chunksX = Mathf.CeilToInt(width / chunkSize);

        chunksZ = Mathf.CeilToInt(length / chunkSize);

        for (int z = 0; z < chunksZ; z++)
        {
            for (int x = 0; x < chunksX; x++)
            {
                CreateChunk(x, z);
            }
        }
    }

    void CreateChunk(int chunkX, int chunkZ)
    {
        float startX = chunkX * chunkSize;

        float startZ = chunkZ * chunkSize;

        float actualWidth = Mathf.Min(chunkSize, width - startX);

        float actualLength = Mathf.Min(chunkSize, length - startZ);

        GameObject chunkObject = new GameObject("SnowChunk_" + chunkX + "_" + chunkZ);

        chunkObject.transform.SetParent(transform, false);

        chunkObject.transform.localPosition = Vector3.zero;

        chunkObject.transform.localRotation = Quaternion.identity;

        chunkObject.transform.localScale = Vector3.one;

        MeshFilter meshFilter = chunkObject.AddComponent<MeshFilter>();

        MeshRenderer meshRenderer = chunkObject.AddComponent<MeshRenderer>();

        meshRenderer.sharedMaterial = snowMaterial;

        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;

        meshRenderer.receiveShadows = true;

        SnowChunk chunk = new SnowChunk();

        chunk.gameObject = chunkObject;

        chunk.meshFilter = meshFilter;

        chunk.meshRenderer = meshRenderer;

        chunk.chunkX = chunkX;

        chunk.chunkZ = chunkZ;

        chunk.startX = startX;

        chunk.startZ = startZ;

        chunk.actualWidth = actualWidth;

        chunk.actualLength = actualLength;

        chunks.Add(new Vector2Int(chunkX, chunkZ), chunk);
    }

    // Choose mesh density from horizontal distance to the player.
    void UpdateAllLODs(bool force)
    {
        float nearDistanceSqr = nearDistance * nearDistance;

        float middleDistanceSqr = middleDistance * middleDistance;

        float playerX = player != null
                ? player.position.x
                : 0f;

        float playerZ = player != null
                ? player.position.z
                : 0f;

        foreach (KeyValuePair<Vector2Int, SnowChunk>
            pair in chunks)
        {
            SnowChunk chunk = pair.Value;

            Vector3 worldCenter = terrain.transform.TransformPoint(new Vector3(chunk.startX +
                        chunk.actualWidth * 0.5f,

                        0f,

                        chunk.startZ + chunk.actualLength * 0.5f));

            float sqrDistance;

            if (player != null)
            {
                float dx = playerX - worldCenter.x;

                float dz = playerZ - worldCenter.z;

                sqrDistance = dx * dx + dz * dz;
            }
            else
            {
                sqrDistance = float.MaxValue;
            }

            int wantedSegments;

            if (sqrDistance <= nearDistanceSqr)
            {
                wantedSegments = nearSegments;
            }
            else if (sqrDistance <= middleDistanceSqr)
            {
                wantedSegments = middleSegments;
            }
            else
            {
                wantedSegments = farSegments;
            }

            wantedSegments = Mathf.Max(2, wantedSegments);

            if (!force && chunk.currentSegments == wantedSegments)
            {
                continue;
            }

            SetChunkLOD(chunk, wantedSegments);
        }
    }

    void SetChunkLOD(SnowChunk chunk, int segments)
    {
        Mesh mesh;

        // Reuse a mesh if this detail level has already been generated.
        if (!chunk.cachedMeshes.TryGetValue(segments, out mesh))
        {
            mesh = CreateChunkMesh(chunk, segments);

            chunk.cachedMeshes.Add(segments, mesh);
        }

        chunk.meshFilter.sharedMesh = mesh;

        chunk.currentSegments = segments;
    }

    Mesh CreateChunkMesh(SnowChunk chunk, int segments)
    {
        int vertexCountPerSide = segments + 1;

        int vertexCount = vertexCountPerSide * vertexCountPerSide;

        // Store mesh positions, UV coordinates, and triangle indices.
        Vector3[] vertices = new Vector3[vertexCount];

        Vector2[] uv = new Vector2[vertexCount];

        int[] triangles = new int[segments * segments * 6];

        TerrainData terrainData = terrain.terrainData;

        int vertexIndex = 0;

        for (int z = 0;
             z <= segments;
             z++)
        {
            float localV = (float)z / segments;

            float terrainZ = chunk.startZ + localV * chunk.actualLength;

            for (int x = 0;
                 x <= segments;
                 x++)
            {
                float localU = (float)x / segments;

                float terrainX = chunk.startX + localU * chunk.actualWidth;

                float normalizedX = Mathf.Clamp01(terrainX / width);

                float normalizedZ = Mathf.Clamp01(terrainZ / length);

                float terrainHeight = terrainData.GetInterpolatedHeight(normalizedX, normalizedZ);

                Vector3 worldPosition = terrain.transform.TransformPoint(new Vector3(terrainX, terrainHeight,
                            terrainZ));

                Vector3 snowLocalPosition = transform.InverseTransformPoint(worldPosition);

                vertices[vertexIndex] = snowLocalPosition;

                uv[vertexIndex] = new Vector2(localU, localV);

                vertexIndex++;
            }
        }

        // Connect each grid cell with two triangles.
        int triangleIndex = 0;

        for (int z = 0;
             z < segments;
             z++)
        {
            for (int x = 0;
                 x < segments;
                 x++)
            {
                int bottomLeft = z * vertexCountPerSide + x;

                int bottomRight = bottomLeft + 1;

                int topLeft = bottomLeft + vertexCountPerSide;

                int topRight = topLeft + 1;

                triangles[triangleIndex++] = bottomLeft;

                triangles[triangleIndex++] = topLeft;

                triangles[triangleIndex++] = bottomRight;

                triangles[triangleIndex++] = bottomRight;

                triangles[triangleIndex++] = topLeft;

                triangles[triangleIndex++] = topRight;
            }
        }

        Mesh mesh = new Mesh();

        mesh.name = "SnowMesh_" + chunk.chunkX + "_" + chunk.chunkZ + "_LOD_" + segments;

        if (vertexCount > 65000)
        {
            mesh.indexFormat = IndexFormat.UInt32;
        }

        mesh.vertices = vertices;

        mesh.uv = uv;

        mesh.triangles = triangles;

        mesh.RecalculateNormals();

        mesh.RecalculateBounds();

        return mesh;
    }

    // Convert a world position to a chunk index.
    public bool WorldToChunkIndex(Vector3 worldPosition, out int chunkX, out int chunkZ)
    {
        chunkX = -1;
        chunkZ = -1;

        if (terrain == null)
            return false;

        Vector3 terrainLocal = terrain.transform.InverseTransformPoint(worldPosition);

        if (terrainLocal.x < 0f || terrainLocal.z < 0f || terrainLocal.x >= width || terrainLocal.z >= length)
        {
            return false;
        }

        chunkX = Mathf.FloorToInt(terrainLocal.x / chunkSize);

        chunkZ = Mathf.FloorToInt(terrainLocal.z / chunkSize);

        return
            chunkX >= 0 && chunkX < chunksX && chunkZ >= 0 && chunkZ < chunksZ;
    }

    public bool TryGetChunk(int chunkX, int chunkZ, out MeshFilter meshFilter, out MeshRenderer meshRenderer)
    {
        meshFilter = null;
        meshRenderer = null;

        SnowChunk chunk;

        if (!chunks.TryGetValue(new Vector2Int(chunkX, chunkZ), out chunk))
        {
            return false;
        }

        meshFilter = chunk.meshFilter;

        meshRenderer = chunk.meshRenderer;

        return true;
    }

    void OnDestroy()
    {
        foreach (KeyValuePair<Vector2Int, SnowChunk>
            pair in chunks)
        {
            SnowChunk chunk = pair.Value;

            foreach (KeyValuePair<int, Mesh>
                meshPair in chunk.cachedMeshes)
            {
                if (meshPair.Value != null)
                {
                    Destroy(meshPair.Value);
                }
            }

            chunk.cachedMeshes.Clear();
        }
    }
}
